using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GrassrootsFootball.API;
using GrassrootsFootball.Domain.Entities;
using GrassrootsFootball.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GrassrootsFootball.Tests;

// Fixtures are played against external clubs that are typed in by name. Opponents never need an
// account, an academy or a team record on this platform; results and statistics stay attached to
// our team and our players.
public class ExternalOpponentFixtureTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Password = "Password123!";

    private readonly WebApplicationFactory<Program> _factory;

    public ExternalOpponentFixtureTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public async Task Fixture_Against_An_External_Club_Records_Result_And_Statistics_Without_Opponent_Records()
    {
        var (teamId, playerId) = await SeedTeamWithPlayerAsync();
        using var admin = await LoginAsync("Administrator");
        var opponent = $"Riverside United {Guid.NewGuid():N}";
        var kickOff = new DateTime(2026, 11, 14, 15, 30, 0, DateTimeKind.Utc);

        var create = await admin.PostAsJsonAsync("/api/matches", new
        {
            teamId,
            opponent = $"  {opponent}  ",
            matchDate = kickOff,
            competition = "Regional League",
            venue = "Riverside Park",
            isHome = false,
        });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var matchId = created.GetProperty("id").GetGuid();
        Assert.Equal(opponent, created.GetProperty("opponent").GetString());
        Assert.False(created.GetProperty("isHome").GetBoolean());
        Assert.Equal(kickOff, created.GetProperty("matchDate").GetDateTime().ToUniversalTime());
        Assert.Equal(teamId, created.GetProperty("teamId").GetGuid());

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.False(await db.Academies.AnyAsync(a => a.Name.Contains(opponent)));
            Assert.False(await db.Teams.AnyAsync(t => t.Name.Contains(opponent)));
            Assert.False(await db.Users.AnyAsync(u => u.Email!.Contains(opponent)));
        }

        var update = await admin.PutAsJsonAsync($"/api/matches/{matchId}", new
        {
            teamId,
            opponent = $"{opponent} Reserves",
            matchDate = kickOff,
            competition = "Regional League",
            venue = "Home Ground",
            result = "2-1",
            isHome = true,
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var fetched = await admin.GetFromJsonAsync<JsonElement>($"/api/matches/{matchId}");
        Assert.Equal($"{opponent} Reserves", fetched.GetProperty("opponent").GetString());
        Assert.True(fetched.GetProperty("isHome").GetBoolean());
        Assert.Equal("2-1", fetched.GetProperty("result").GetString());

        var statistics = await admin.PostAsJsonAsync($"/api/matches/{matchId}/player-statistics", new { playerId, starts = true, minutesPlayed = 90, goals = 2, assists = 1, substitutions = 0 });
        Assert.Equal(HttpStatusCode.OK, statistics.StatusCode);

        var matchStatistics = await admin.GetFromJsonAsync<JsonElement>($"/api/matches/{matchId}/player-statistics");
        var row = Assert.Single(matchStatistics.EnumerateArray());
        Assert.Equal(playerId, row.GetProperty("playerId").GetGuid());
        Assert.Equal(2, row.GetProperty("goals").GetInt32());

        var season = await admin.GetFromJsonAsync<JsonElement>($"/api/players/{playerId}/season-statistics");
        Assert.Equal(1, season.GetProperty("totalMatches").GetInt32());
        Assert.Equal(90, season.GetProperty("totalMinutes").GetInt32());
        Assert.Equal(2, season.GetProperty("totalGoals").GetInt32());
    }

    [Fact]
    public async Task Coach_Can_Schedule_A_Fixture_Against_An_External_Club_For_Their_Team()
    {
        var coachEmail = $"fixture-coach-{Guid.NewGuid():N}@example.com";
        var (teamId, _) = await SeedTeamWithPlayerAsync(coachEmail);
        using var coach = await LoginAsync("Coach", coachEmail);

        var create = await coach.PostAsJsonAsync("/api/matches", new
        {
            teamId,
            opponent = "Hillside Rovers",
            matchDate = DateTime.UtcNow.AddDays(10),
            competition = "Friendly",
            isHome = true,
        });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
    }

    [Fact]
    public async Task Fixture_Without_Home_Or_Away_Is_Stored_As_Unknown()
    {
        var (teamId, _) = await SeedTeamWithPlayerAsync();
        using var admin = await LoginAsync("Administrator");

        var create = await admin.PostAsJsonAsync("/api/matches", new { teamId, opponent = "Valley FC", matchDate = DateTime.UtcNow.AddDays(3), competition = "Cup" });

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("isHome").ValueKind);
    }

    [Fact]
    public async Task Fixture_Details_Are_Validated()
    {
        var (teamId, _) = await SeedTeamWithPlayerAsync();
        using var admin = await LoginAsync("Administrator");
        var foreignTeamId = await SeedForeignTeamAsync();
        var date = DateTime.UtcNow.AddDays(5);

        await AssertBadRequestAsync(admin, new { teamId = Guid.Empty, opponent = "Valley FC", matchDate = date, competition = "Cup" }, "Team is required.");
        await AssertBadRequestAsync(admin, new { teamId, opponent = "   ", matchDate = date, competition = "Cup" }, "Opponent is required.");
        await AssertBadRequestAsync(admin, new { teamId, opponent = new string('x', 201), matchDate = date, competition = "Cup" }, "Opponent name cannot be longer than 200 characters.");
        await AssertBadRequestAsync(admin, new { teamId, opponent = "Valley FC", matchDate = date, competition = "" }, "Competition is required.");
        await AssertBadRequestAsync(admin, new { teamId, opponent = "Valley FC", competition = "Cup" }, "Match date and kick-off time are required.");
        await AssertBadRequestAsync(admin, new { teamId, opponent = "Valley FC", matchDate = date, competition = "Cup", venue = new string('v', 201) }, "Venue cannot be longer than 200 characters.");

        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync("/api/matches", new { teamId = Guid.NewGuid(), opponent = "Valley FC", matchDate = date, competition = "Cup" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync("/api/matches", new { teamId = foreignTeamId, opponent = "Valley FC", matchDate = date, competition = "Cup" })).StatusCode);
    }

    private static async Task AssertBadRequestAsync(HttpClient client, object body, string expectedMessage)
    {
        var response = await client.PostAsJsonAsync("/api/matches", body);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(expectedMessage, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString());
    }

    private async Task<HttpClient> LoginAsync(string role, string? email = null)
    {
        email ??= $"fixture-{Guid.NewGuid():N}@example.com";
        await TestAccounts.CreateUserAsync(_factory, email, Password, role);

        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    // A team in this platform's academy with one player, coached by a coach with the given email.
    private async Task<(Guid TeamId, Guid PlayerId)> SeedTeamWithPlayerAsync(string? coachEmail = null)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var academy = await TestDatabase.OurAcademyAsync(db);
        var coach = new Coach { FirstName = "Fixture", LastName = Guid.NewGuid().ToString("N"), Email = coachEmail ?? $"fixture-coach-{Guid.NewGuid():N}@example.com", Academy = academy };
        var team = new Team { Name = $"Team-{Guid.NewGuid():N}", AgeGroup = "U15", Academy = academy, Coach = coach, IsActive = true };
        var player = new Player { FirstName = "Fixture", LastName = Guid.NewGuid().ToString("N"), Academy = academy, Team = team, IsActive = true };
        db.AddRange(coach, team, player);
        await db.SaveChangesAsync();
        return (team.Id, player.Id);
    }

    private async Task<Guid> SeedForeignTeamAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var academy = await TestDatabase.AddForeignAcademyAsync(db);
        var team = new Team { Name = $"Team-{Guid.NewGuid():N}", AgeGroup = "U15", Academy = academy, IsActive = true };
        db.Teams.Add(team);
        await db.SaveChangesAsync();
        return team.Id;
    }
}
