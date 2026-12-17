using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GrassrootsFootball.API;
using GrassrootsFootball.Domain.Entities;
using GrassrootsFootball.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GrassrootsFootball.Tests;

public class PlayerMatchStatisticsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public PlayerMatchStatisticsTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public async Task MatchStatistics_RequireAuthentication()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync($"/api/matches/{Guid.NewGuid()}/player-statistics");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Only_The_Teams_Own_Coach_Can_Record_Statistics_In_The_Same_Academy()
    {
        var academy = await SeedAcademyAsync();
        var ownCoach = await RegisterCoachAsync(academy.Id);
        var otherCoach = await RegisterCoachAsync(academy.Id);
        var team = await SeedTeamAsync(academy.Id, $"Team-{Guid.NewGuid():N}", ownCoach.CoachId);
        var player = await SeedPlayerAsync(academy.Id, team.Id, "First", "Last");
        var match = await SeedMatchAsync(team.Id, "Opponent");
        var body = new { playerId = player.Id, starts = true, minutesPlayed = 60, goals = 2, assists = 1, substitutions = 0 };

        using var otherClient = AuthorizedClient(otherCoach.Token);
        var refused = await otherClient.PostAsJsonAsync($"/api/matches/{match.Id}/player-statistics", body);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.False(await db.PlayerMatchStatistics.AnyAsync(s => s.MatchId == match.Id));
        }

        // Other coaches can still read them; the team's own coach can record them.
        Assert.Equal(HttpStatusCode.OK, (await otherClient.GetAsync($"/api/matches/{match.Id}/player-statistics")).StatusCode);

        using var ownClient = AuthorizedClient(ownCoach.Token);
        Assert.Equal(HttpStatusCode.OK, (await ownClient.PostAsJsonAsync($"/api/matches/{match.Id}/player-statistics", body)).StatusCode);
    }

    [Fact]
    public async Task Administrator_Can_Record_And_Retrieve_Player_Match_Statistics()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var team = await SeedTeamAsync(academy.Id, "U15 Development");
        var player = await SeedPlayerAsync(academy.Id, team.Id, "Liam", "Ndlovu");
        var match = await SeedMatchAsync(team.Id, "Kaizer Chiefs");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.Token);

        var postResponse = await client.PostAsJsonAsync($"/api/matches/{match.Id}/player-statistics", new
        {
            playerId = player.Id,
            starts = true,
            minutesPlayed = 78,
            goals = 2,
            assists = 1,
            substitutions = 1
        });

        Assert.Equal(HttpStatusCode.OK, postResponse.StatusCode);

        var created = await postResponse.Content.ReadFromJsonAsync<PlayerMatchStatisticsResponse>();
        Assert.NotNull(created);
        Assert.Equal(player.Id, created!.PlayerId);
        Assert.Equal(2, created.Goals);

        var getResponse = await client.GetAsync($"/api/matches/{match.Id}/player-statistics");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var statistics = await getResponse.Content.ReadFromJsonAsync<List<PlayerMatchStatisticsResponse>>();
        Assert.NotNull(statistics);
        Assert.Contains(statistics!, item => item.PlayerId == player.Id && item.MinutesPlayed == 78 && item.Goals == 2);
    }

    [Fact]
    public async Task Duplicate_PlayerMatch_Statistics_Are_Updated_Instead_Of_Creating_Duplicates()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var team = await SeedTeamAsync(academy.Id, "U17 Team");
        var player = await SeedPlayerAsync(academy.Id, team.Id, "Sam", "Mokoena");
        var match = await SeedMatchAsync(team.Id, "Orlando Pirates");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.Token);

        var firstPost = await client.PostAsJsonAsync($"/api/matches/{match.Id}/player-statistics", new
        {
            playerId = player.Id,
            starts = false,
            minutesPlayed = 38,
            goals = 1,
            assists = 0,
            substitutions = 1
        });

        var secondPost = await client.PostAsJsonAsync($"/api/matches/{match.Id}/player-statistics", new
        {
            playerId = player.Id,
            starts = true,
            minutesPlayed = 90,
            goals = 3,
            assists = 2,
            substitutions = 0
        });

        Assert.Equal(HttpStatusCode.OK, firstPost.StatusCode);
        Assert.Equal(HttpStatusCode.OK, secondPost.StatusCode);

        var getResponse = await client.GetAsync($"/api/matches/{match.Id}/player-statistics");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var statistics = await getResponse.Content.ReadFromJsonAsync<List<PlayerMatchStatisticsResponse>>();
        Assert.NotNull(statistics);
        Assert.Single(statistics!);
        Assert.Equal(3, statistics[0].Goals);
        Assert.Equal(90, statistics[0].MinutesPlayed);
    }

    [Fact]
    public async Task Invalid_Player_And_Negative_Stat_Values_Are_Rejected()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var team = await SeedTeamAsync(academy.Id, "U13 Team");
        var player = await SeedPlayerAsync(academy.Id, team.Id, "Aphiwe", "Molefe");
        var match = await SeedMatchAsync(team.Id, "Cape Town City");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.Token);

        var missingPlayerResponse = await client.PostAsJsonAsync($"/api/matches/{match.Id}/player-statistics", new
        {
            playerId = Guid.NewGuid(),
            starts = true,
            minutesPlayed = 45,
            goals = 0,
            assists = 1,
            substitutions = 0
        });

        Assert.Equal(HttpStatusCode.NotFound, missingPlayerResponse.StatusCode);

        var negativeMinutesResponse = await client.PostAsJsonAsync($"/api/matches/{match.Id}/player-statistics", new
        {
            playerId = player.Id,
            starts = true,
            minutesPlayed = -5,
            goals = 0,
            assists = 0,
            substitutions = 0
        });

        Assert.Equal(HttpStatusCode.BadRequest, negativeMinutesResponse.StatusCode);
    }

    [Fact]
    public async Task Season_Statistics_Are_Derived_From_Stored_Match_Records()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var team = await SeedTeamAsync(academy.Id, "U16 Development");
        var player = await SeedPlayerAsync(academy.Id, team.Id, "Neo", "Khumalo");
        var firstMatch = await SeedMatchAsync(team.Id, "Stellenbosch FC");
        var secondMatch = await SeedMatchAsync(team.Id, "Pretoria United");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.Token);

        await client.PostAsJsonAsync($"/api/matches/{firstMatch.Id}/player-statistics", new
        {
            playerId = player.Id,
            starts = true,
            minutesPlayed = 45,
            goals = 2,
            assists = 1,
            substitutions = 1
        });

        await client.PostAsJsonAsync($"/api/matches/{secondMatch.Id}/player-statistics", new
        {
            playerId = player.Id,
            starts = true,
            minutesPlayed = 60,
            goals = 1,
            assists = 3,
            substitutions = 2
        });

        var seasonResponse = await client.GetAsync($"/api/players/{player.Id}/season-statistics?season=2024%20Season");

        Assert.Equal(HttpStatusCode.OK, seasonResponse.StatusCode);

        var summary = await seasonResponse.Content.ReadFromJsonAsync<SeasonStatisticsResponse>();
        Assert.NotNull(summary);
        Assert.Equal(2, summary!.TotalMatches);
        Assert.Equal(105, summary.TotalMinutes);
        Assert.Equal(3, summary.TotalGoals);
        Assert.Equal(4, summary.TotalAssists);
        Assert.Equal(3, summary.TotalSubstitutions);
        Assert.Equal("2024 Season", summary.Season);
    }

    [Fact]
    public async Task Administrator_Can_Create_And_List_Matches()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var team = await SeedTeamAsync(academy.Id, "U18 Development");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin.Token);

        var createResponse = await client.PostAsJsonAsync("/api/matches", new
        {
            teamId = team.Id,
            opponent = "Riverview FC",
            matchDate = new DateTime(2026, 5, 18, 18, 30, 0, DateTimeKind.Utc),
            competition = "League",
            venue = "Home Ground",
            result = "3-1 Win",
            notes = "Strong second-half performance"
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<MatchResponse>();
        Assert.NotNull(created);
        Assert.Equal(team.Id, created!.TeamId);
        Assert.Equal("Riverview FC", created.Opponent);

        var listResponse = await client.GetAsync("/api/matches");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        var matches = await listResponse.Content.ReadFromJsonAsync<List<MatchResponse>>();
        Assert.NotNull(matches);
        Assert.Contains(matches!, item => item.TeamId == team.Id && item.Opponent == "Riverview FC");
    }

    private async Task<LoginResponse> RegisterAndLoginAsync(string role)
    {
        using var client = _factory.CreateClient();

        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@example.com";
        var password = "Password123!";

        await TestAccounts.CreateUserAsync(_factory, email, password, role);

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            Email = email,
            Password = password
        });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var loginContent = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(loginContent);
        Assert.False(string.IsNullOrWhiteSpace(loginContent!.Token));

        return loginContent;
    }

    private async Task<Academy> SeedAcademyAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await TestDatabase.OurAcademyAsync(db);
    }

    private async Task<(string Token, Guid CoachId)> RegisterCoachAsync(Guid academyId)
    {
        var email = $"coach-{Guid.NewGuid():N}@example.com";
        const string password = "Password123!";
        await TestAccounts.CreateUserAsync(_factory, email, password, "Coach");

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var coach = new Coach
            {
                FirstName = "Coach",
                LastName = Guid.NewGuid().ToString("N"),
                Email = email,
                Academy = await db.Academies.FirstAsync(a => a.Id == academyId),
            };
            db.Coaches.Add(coach);
            await db.SaveChangesAsync();

            using var client = _factory.CreateClient();
            var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = password });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            var content = await login.Content.ReadFromJsonAsync<LoginResponse>();
            return (content!.Token, coach.Id);
        }
    }

    private HttpClient AuthorizedClient(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<Team> SeedTeamAsync(Guid academyId, string name, Guid? coachId = null)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var academy = await db.Academies.FirstAsync(a => a.Id == academyId);
        var team = new Team
        {
            Name = name,
            AgeGroup = "U15",
            Academy = academy,
            Coach = coachId.HasValue ? await db.Coaches.FirstAsync(c => c.Id == coachId.Value) : null,
        };

        db.Teams.Add(team);
        await db.SaveChangesAsync();

        return team;
    }

    private async Task<Player> SeedPlayerAsync(Guid academyId, Guid teamId, string firstName, string lastName)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var academy = await db.Academies.FirstAsync(a => a.Id == academyId);
        var team = await db.Teams.FirstAsync(t => t.Id == teamId);

        var player = new Player
        {
            FirstName = firstName,
            LastName = lastName,
            PreferredFoot = "Right",
            Academy = academy,
            Team = team
        };

        db.Players.Add(player);
        await db.SaveChangesAsync();

        return player;
    }

    private async Task<Match> SeedMatchAsync(Guid teamId, string opponent)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var team = await db.Teams.FirstAsync(t => t.Id == teamId);
        var match = new Match
        {
            Opponent = opponent,
            Competition = "League",
            MatchDate = DateTime.UtcNow.AddDays(-7),
            Venue = "Home Stadium",
            Result = "3-2",
            Team = team
        };

        db.Matches.Add(match);
        await db.SaveChangesAsync();

        return match;
    }

    private sealed class LoginResponse
    {
        public string Token { get; set; } = string.Empty;
        public string ExpiresAt { get; set; } = string.Empty;
        public UserResponse User { get; set; } = new();
    }

    private sealed class MatchResponse
    {
        public Guid Id { get; set; }
        public Guid TeamId { get; set; }
        public string TeamName { get; set; } = string.Empty;
        public string Opponent { get; set; } = string.Empty;
        public DateTime MatchDate { get; set; }
        public string Competition { get; set; } = string.Empty;
        public string? Venue { get; set; }
        public string? Result { get; set; }
        public string? Notes { get; set; }
    }

    private sealed class UserResponse
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public List<string> Roles { get; set; } = new();
    }

    private sealed class PlayerMatchStatisticsResponse
    {
        public Guid Id { get; set; }
        public Guid MatchId { get; set; }
        public Guid PlayerId { get; set; }
        public string PlayerName { get; set; } = string.Empty;
        public bool Starts { get; set; }
        public int MinutesPlayed { get; set; }
        public int Goals { get; set; }
        public int Assists { get; set; }
        public int Substitutions { get; set; }
    }

    private sealed class SeasonStatisticsResponse
    {
        public Guid PlayerId { get; set; }
        public string PlayerName { get; set; } = string.Empty;
        public string Season { get; set; } = string.Empty;
        public int TotalMatches { get; set; }
        public int TotalMinutes { get; set; }
        public int TotalGoals { get; set; }
        public int TotalAssists { get; set; }
        public int TotalSubstitutions { get; set; }
        public int TotalStarts { get; set; }
    }
}
