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

public class AcademyTeamManagementTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public AcademyTeamManagementTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public async Task AcademyAndTeamManagement_RequireAuthentication()
    {
        using var client = _factory.CreateClient();
        var id = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/academies", new { name = Placeholder("Academy") })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/academies/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync($"/api/academies/{id}", new { name = Placeholder("Academy") })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync($"/api/academies/{id}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/teams", new { name = Placeholder("Team") })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/teams/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync($"/api/teams/{id}", new { name = Placeholder("Team") })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync($"/api/teams/{id}/deactivate", null)).StatusCode);
    }

    [Fact]
    public async Task Coach_Cannot_Create_Update_Or_Deactivate_Academies_Or_Teams()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id);

        using var client = AuthorizedClient(coachUser.Token);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/academies", new { name = Placeholder("Academy") })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/academies/{academy.Id}", new { name = Placeholder("Academy") })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/api/academies/{academy.Id}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/teams", new { name = Placeholder("Team"), ageGroup = Placeholder("Age"), academyId = academy.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/teams/{team.Id}", new { name = Placeholder("Team"), ageGroup = Placeholder("Age") })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/api/teams/{team.Id}/deactivate", null)).StatusCode);

        var storedTeam = await LoadTeamAsync(team.Id);
        Assert.True(storedTeam.IsActive);
        Assert.Equal(team.Name, storedTeam.Name);
    }

    [Fact]
    public async Task Coach_Can_View_Own_Academy_And_Team_Only()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id);
        var otherAcademy = await SeedAcademyAsync();
        var otherTeam = await SeedTeamAsync(otherAcademy.Id, coachId: null);

        using var client = AuthorizedClient(coachUser.Token);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/academies/{academy.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/teams/{team.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/academies/{otherAcademy.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/teams/{otherTeam.Id}")).StatusCode);
    }

    [Fact]
    public async Task Administrator_Can_Create_Retrieve_And_Update_Academy()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var name = Placeholder("Academy");
        var email = PlaceholderEmail();

        using var client = AuthorizedClient(admin.Token);

        var createResponse = await client.PostAsJsonAsync("/api/academies", new
        {
            name,
            description = Placeholder("Description"),
            location = Placeholder("Location"),
            contactEmail = email,
            contactPhone = Placeholder("Phone")[..20],
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<AcademyResponse>();
        Assert.NotNull(created);
        Assert.Equal(name, created!.Name);
        Assert.Equal(email, created.ContactEmail);
        Assert.True(created.IsActive);
        Assert.Equal($"/api/academies/{created.Id}", createResponse.Headers.Location?.OriginalString);

        var fetched = await (await client.GetAsync($"/api/academies/{created.Id}")).Content.ReadFromJsonAsync<AcademyResponse>();
        Assert.Equal(name, fetched!.Name);

        var updatedName = Placeholder("Academy");
        var updateResponse = await client.PutAsJsonAsync($"/api/academies/{created.Id}", new { name = updatedName, location = Placeholder("Location") });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<AcademyResponse>();
        Assert.Equal(updatedName, updated!.Name);
        Assert.Null(updated.ContactEmail);

        var list = await client.GetFromJsonAsync<List<AcademyResponse>>("/api/academies");
        Assert.Contains(list!, a => a.Id == created.Id && a.Name == updatedName);
    }

    [Fact]
    public async Task Academy_Validation_Duplicates_And_Missing_Records()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var existing = await SeedAcademyAsync();
        var other = await SeedAcademyAsync();

        using var client = AuthorizedClient(admin.Token);

        var invalid = await client.PostAsJsonAsync("/api/academies", new { name = "", contactEmail = "not-an-email" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var errors = await ReadErrorsAsync(invalid);
        Assert.Contains("name", errors);
        Assert.Contains("contactEmail", errors);

        var duplicate = await client.PostAsJsonAsync("/api/academies", new { name = existing.Name.ToUpperInvariant() });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var renameToDuplicate = await client.PutAsJsonAsync($"/api/academies/{other.Id}", new { name = existing.Name });
        Assert.Equal(HttpStatusCode.Conflict, renameToDuplicate.StatusCode);

        var keepOwnName = await client.PutAsJsonAsync($"/api/academies/{existing.Id}", new { name = existing.Name });
        Assert.Equal(HttpStatusCode.OK, keepOwnName.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/academies/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"/api/academies/{Guid.NewGuid()}", new { name = Placeholder("Academy") })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/academies/{Guid.NewGuid()}/deactivate", null)).StatusCode);
    }

    [Fact]
    public async Task Deactivating_Academy_Preserves_Records_And_Blocks_New_Teams_And_Players()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, PlaceholderEmail());
        var team = await SeedTeamAsync(academy.Id, coach.Id);
        var player = await SeedPlayerAsync(academy.Id, team.Id);

        using var client = AuthorizedClient(admin.Token);

        var response = await client.PostAsync($"/api/academies/{academy.Id}/deactivate", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var deactivated = await response.Content.ReadFromJsonAsync<AcademyResponse>();
        Assert.False(deactivated!.IsActive);
        Assert.Equal(1, deactivated.TeamCount);
        Assert.Equal(1, deactivated.CoachCount);
        Assert.Equal(1, deactivated.PlayerCount);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/academies/{academy.Id}/deactivate", null)).StatusCode);

        var storedPlayer = await LoadPlayerAsync(player.Id);
        Assert.Equal(team.Id, storedPlayer.TeamId);
        Assert.True(storedPlayer.IsActive);

        var newTeam = await client.PostAsJsonAsync("/api/teams", new { name = Placeholder("Team"), ageGroup = Placeholder("Age"), academyId = academy.Id });
        Assert.Equal(HttpStatusCode.BadRequest, newTeam.StatusCode);

        var newPlayer = await client.PostAsJsonAsync("/api/players", new { firstName = Placeholder("First"), lastName = Placeholder("Last"), academyId = academy.Id });
        Assert.Equal(HttpStatusCode.BadRequest, newPlayer.StatusCode);
    }

    [Fact]
    public async Task Administrator_Can_Create_Retrieve_And_Update_Team()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, PlaceholderEmail());
        var name = Placeholder("Team");
        var ageGroup = Placeholder("Age");

        using var client = AuthorizedClient(admin.Token);

        var createResponse = await client.PostAsJsonAsync("/api/teams", new { name, ageGroup, academyId = academy.Id, coachId = coach.Id });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<TeamResponse>();
        Assert.NotNull(created);
        Assert.Equal(name, created!.Name);
        Assert.Equal(ageGroup, created.AgeGroup);
        Assert.Equal(academy.Id, created.AcademyId);
        Assert.Equal(coach.Id, created.CoachId);
        Assert.True(created.IsActive);
        Assert.Equal($"/api/teams/{created.Id}", createResponse.Headers.Location?.OriginalString);

        var fetched = await (await client.GetAsync($"/api/teams/{created.Id}")).Content.ReadFromJsonAsync<TeamResponse>();
        Assert.Equal(academy.Name, fetched!.AcademyName);

        var updatedName = Placeholder("Team");
        var updatedAge = Placeholder("Age");
        var updateResponse = await client.PutAsJsonAsync($"/api/teams/{created.Id}", new { name = updatedName, ageGroup = updatedAge });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);
        var updated = await updateResponse.Content.ReadFromJsonAsync<TeamResponse>();
        Assert.Equal(updatedName, updated!.Name);
        Assert.Equal(updatedAge, updated.AgeGroup);
        Assert.Equal(coach.Id, updated.CoachId);
    }

    [Fact]
    public async Task Administrator_Can_Create_Team_Without_Coach_And_Move_Player_Into_It()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var originalTeam = await SeedTeamAsync(academy.Id, coachId: null);
        var player = await SeedPlayerAsync(academy.Id, originalTeam.Id);

        using var client = AuthorizedClient(admin.Token);

        var createResponse = await client.PostAsJsonAsync("/api/teams", new { name = Placeholder("Team"), ageGroup = Placeholder("Age"), academyId = academy.Id });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<TeamResponse>();
        Assert.Null(created!.CoachId);

        var move = await client.PostAsJsonAsync($"/api/players/{player.Id}/team", new { teamId = created.Id });
        Assert.Equal(HttpStatusCode.OK, move.StatusCode);
        Assert.Equal(created.Id, (await LoadPlayerAsync(player.Id)).TeamId);
    }

    [Fact]
    public async Task Team_Validation_References_And_Duplicates()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var otherAcademy = await SeedAcademyAsync();
        var otherAcademyCoach = await SeedCoachAsync(otherAcademy.Id, PlaceholderEmail());
        var existing = await SeedTeamAsync(academy.Id, coachId: null);
        var sibling = await SeedTeamAsync(academy.Id, coachId: null);

        using var client = AuthorizedClient(admin.Token);

        var invalid = await client.PostAsJsonAsync("/api/teams", new { name = "", ageGroup = "", academyId = academy.Id });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var errors = await ReadErrorsAsync(invalid);
        Assert.Contains("name", errors);
        Assert.Contains("ageGroup", errors);

        var missingAcademy = await client.PostAsJsonAsync("/api/teams", new { name = Placeholder("Team"), ageGroup = Placeholder("Age") });
        Assert.Equal(HttpStatusCode.BadRequest, missingAcademy.StatusCode);
        Assert.Contains("academyId", await ReadErrorsAsync(missingAcademy));

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/teams", new { name = Placeholder("Team"), ageGroup = Placeholder("Age"), academyId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/teams", new { name = Placeholder("Team"), ageGroup = Placeholder("Age"), academyId = academy.Id, coachId = Guid.NewGuid() })).StatusCode);

        var crossAcademyCoach = await client.PostAsJsonAsync("/api/teams", new { name = Placeholder("Team"), ageGroup = Placeholder("Age"), academyId = academy.Id, coachId = otherAcademyCoach.Id });
        Assert.Equal(HttpStatusCode.BadRequest, crossAcademyCoach.StatusCode);
        Assert.Contains("coachId", await ReadErrorsAsync(crossAcademyCoach));

        var duplicate = await client.PostAsJsonAsync("/api/teams", new { name = existing.Name.ToUpperInvariant(), ageGroup = Placeholder("Age"), academyId = academy.Id });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var sameNameOtherAcademy = await client.PostAsJsonAsync("/api/teams", new { name = existing.Name, ageGroup = Placeholder("Age"), academyId = otherAcademy.Id });
        Assert.Equal(HttpStatusCode.Created, sameNameOtherAcademy.StatusCode);

        var renameToDuplicate = await client.PutAsJsonAsync($"/api/teams/{sibling.Id}", new { name = existing.Name, ageGroup = Placeholder("Age") });
        Assert.Equal(HttpStatusCode.Conflict, renameToDuplicate.StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/teams/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"/api/teams/{Guid.NewGuid()}", new { name = Placeholder("Team"), ageGroup = Placeholder("Age") })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/teams/{Guid.NewGuid()}/deactivate", null)).StatusCode);
    }

    [Fact]
    public async Task Deactivating_Team_Preserves_Players_And_History_And_Blocks_New_Assignments()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, PlaceholderEmail());
        var team = await SeedTeamAsync(academy.Id, coach.Id);
        var activeTeam = await SeedTeamAsync(academy.Id, coachId: null);
        var player = await SeedPlayerAsync(academy.Id, team.Id);
        var unassignedPlayer = await SeedPlayerAsync(academy.Id, teamId: null);
        var matchId = await SeedMatchWithStatisticAsync(team.Id, player.Id);

        using var client = AuthorizedClient(admin.Token);

        var response = await client.PostAsync($"/api/teams/{team.Id}/deactivate", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var deactivated = await response.Content.ReadFromJsonAsync<TeamResponse>();
        Assert.False(deactivated!.IsActive);
        Assert.Equal(coach.Id, deactivated.CoachId);
        Assert.Equal(1, deactivated.PlayerCount);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/teams/{team.Id}/deactivate", null)).StatusCode);

        Assert.Equal(team.Id, (await LoadPlayerAsync(player.Id)).TeamId);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.True(await db.Matches.AnyAsync(m => m.Id == matchId && m.TeamId == team.Id));
            Assert.True(await db.PlayerMatchStatistics.AnyAsync(s => s.MatchId == matchId && s.PlayerId == player.Id));
        }

        var assignToInactive = await client.PostAsJsonAsync($"/api/players/{unassignedPlayer.Id}/team", new { teamId = team.Id });
        Assert.Equal(HttpStatusCode.BadRequest, assignToInactive.StatusCode);

        var moveOut = await client.PostAsJsonAsync($"/api/players/{player.Id}/team", new { teamId = activeTeam.Id });
        Assert.Equal(HttpStatusCode.OK, moveOut.StatusCode);
    }

    private static string Placeholder(string label) => $"{label}-{Guid.NewGuid():N}";

    private static string PlaceholderEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private HttpClient AuthorizedClient(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<HashSet<string>> ReadErrorsAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(document.RootElement.TryGetProperty("errors", out var errors));
        return errors.EnumerateObject().Select(p => p.Name).ToHashSet();
    }

    private async Task<LoginResponse> RegisterAndLoginAsync(string role)
    {
        using var client = _factory.CreateClient();
        var email = PlaceholderEmail();
        var password = $"Pw{Guid.NewGuid():N}!A1";

        var registerResponse = await client.PostAsJsonAsync("/api/auth/register", new { Email = email, Password = password, Role = role });
        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var login = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        login!.Email = email;
        return login;
    }

    private async Task<Academy> SeedAcademyAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var academy = new Academy { Name = Placeholder("Academy"), ContactEmail = PlaceholderEmail(), IsActive = true };
        db.Academies.Add(academy);
        await db.SaveChangesAsync();
        return academy;
    }

    private async Task<Coach> SeedCoachAsync(Guid academyId, string email)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var coach = new Coach
        {
            FirstName = Placeholder("CoachFirst"),
            LastName = Placeholder("CoachLast"),
            Email = email,
            Academy = await db.Academies.FirstAsync(a => a.Id == academyId),
        };
        db.Coaches.Add(coach);
        await db.SaveChangesAsync();
        return coach;
    }

    private async Task<Team> SeedTeamAsync(Guid academyId, Guid? coachId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var team = new Team
        {
            Name = Placeholder("Team"),
            AgeGroup = Placeholder("Age"),
            Academy = await db.Academies.FirstAsync(a => a.Id == academyId),
            Coach = coachId.HasValue ? await db.Coaches.FirstAsync(c => c.Id == coachId.Value) : null,
            IsActive = true,
        };
        db.Teams.Add(team);
        await db.SaveChangesAsync();
        return team;
    }

    private async Task<Player> SeedPlayerAsync(Guid academyId, Guid? teamId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var player = new Player
        {
            FirstName = Placeholder("First"),
            LastName = Placeholder("Last"),
            Academy = await db.Academies.FirstAsync(a => a.Id == academyId),
            Team = teamId.HasValue ? await db.Teams.FirstAsync(t => t.Id == teamId.Value) : null,
            IsActive = true,
        };
        db.Players.Add(player);
        await db.SaveChangesAsync();
        return player;
    }

    private async Task<Guid> SeedMatchWithStatisticAsync(Guid teamId, Guid playerId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var match = new Match
        {
            Team = await db.Teams.FirstAsync(t => t.Id == teamId),
            Opponent = Placeholder("Opponent"),
            Competition = Placeholder("Competition"),
            MatchDate = DateTime.UtcNow.AddDays(-7),
        };
        db.Matches.Add(match);
        db.PlayerMatchStatistics.Add(new PlayerMatchStatistic { Match = match, Player = await db.Players.FirstAsync(p => p.Id == playerId), MinutesPlayed = 1 });
        await db.SaveChangesAsync();
        return match.Id;
    }

    private async Task<Team> LoadTeamAsync(Guid teamId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Teams.AsNoTracking().FirstAsync(t => t.Id == teamId);
    }

    private async Task<Player> LoadPlayerAsync(Guid playerId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Players.AsNoTracking().FirstAsync(p => p.Id == playerId);
    }

    private sealed class LoginResponse
    {
        public string Token { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
    }

    private sealed class AcademyResponse
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? ContactEmail { get; set; }
        public bool IsActive { get; set; }
        public int TeamCount { get; set; }
        public int CoachCount { get; set; }
        public int PlayerCount { get; set; }
    }

    private sealed class TeamResponse
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string AgeGroup { get; set; } = string.Empty;
        public Guid AcademyId { get; set; }
        public string AcademyName { get; set; } = string.Empty;
        public Guid? CoachId { get; set; }
        public bool IsActive { get; set; }
        public int PlayerCount { get; set; }
    }
}
