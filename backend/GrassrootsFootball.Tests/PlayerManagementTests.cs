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

public class PlayerManagementTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public PlayerManagementTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public async Task PlayerManagement_RequiresAuthentication()
    {
        using var client = _factory.CreateClient();
        var playerId = Guid.NewGuid();

        var create = await client.PostAsJsonAsync("/api/players", new { firstName = Placeholder("First"), lastName = Placeholder("Last") });
        var get = await client.GetAsync($"/api/players/{playerId}");
        var update = await client.PutAsJsonAsync($"/api/players/{playerId}", new { firstName = Placeholder("First"), lastName = Placeholder("Last") });
        var assign = await client.PostAsJsonAsync($"/api/players/{playerId}/team", new { teamId = Guid.NewGuid() });
        var deactivate = await client.PostAsync($"/api/players/{playerId}/deactivate", null);
        var reactivate = await client.PostAsync($"/api/players/{playerId}/reactivate", null);
        Assert.Equal(HttpStatusCode.Unauthorized, reactivate.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/players/{playerId}/match-stats")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync($"/api/players/{playerId}/match-stats/{Guid.NewGuid()}", new { goals = 1 })).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, get.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, update.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, assign.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, deactivate.StatusCode);
    }

    [Fact]
    public async Task Administrator_Can_Create_And_Retrieve_Player()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var team = await SeedTeamAsync(academy.Id, coachId: null);
        var firstName = Placeholder("First");
        var lastName = Placeholder("Last");

        using var client = AuthorizedClient(admin.Token);

        var createResponse = await client.PostAsJsonAsync("/api/players", new
        {
            firstName,
            lastName,
            preferredFoot = "left",
            dateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-12),
            academyId = academy.Id,
            teamId = team.Id,
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<PlayerResponse>();
        Assert.NotNull(created);
        Assert.Equal(firstName, created!.FirstName);
        Assert.Equal("Left", created.PreferredFoot);
        Assert.Equal(academy.Id, created.AcademyId);
        Assert.Equal(team.Id, created.TeamId);
        Assert.True(created.IsActive);
        Assert.Equal($"/api/players/{created.Id}", createResponse.Headers.Location?.OriginalString);

        var getResponse = await client.GetAsync($"/api/players/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var fetched = await getResponse.Content.ReadFromJsonAsync<PlayerResponse>();
        Assert.Equal(lastName, fetched!.LastName);
        Assert.Equal(team.Name, fetched.TeamName);
    }

    [Fact]
    public async Task Administrator_Can_Create_Player_Without_Team()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();

        using var client = AuthorizedClient(admin.Token);

        var response = await client.PostAsJsonAsync("/api/players", new
        {
            firstName = Placeholder("First"),
            lastName = Placeholder("Last"),
            academyId = academy.Id,
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<PlayerResponse>();
        Assert.Null(created!.TeamId);
    }

    [Fact]
    public async Task Create_Player_With_Invalid_Data_Returns_Field_Errors()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();

        using var client = AuthorizedClient(admin.Token);

        var response = await client.PostAsJsonAsync("/api/players", new
        {
            firstName = "",
            lastName = (string?)null,
            preferredFoot = "Unknown",
            dateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5),
            academyId = academy.Id,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await ReadErrorsAsync(response);
        Assert.Contains("firstName", errors);
        Assert.Contains("lastName", errors);
        Assert.Contains("preferredFoot", errors);
        Assert.Contains("dateOfBirth", errors);
    }

    [Fact]
    public async Task Create_Player_Validates_Academy_And_Team_References()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var otherAcademy = await SeedForeignAcademyAsync();
        var otherAcademyTeam = await SeedTeamAsync(otherAcademy.Id, coachId: null);

        using var client = AuthorizedClient(admin.Token);

        // Without an academy the player joins this platform's academy.
        var missingAcademy = await client.PostAsJsonAsync("/api/players", new { firstName = Placeholder("First"), lastName = Placeholder("Last") });
        Assert.Equal(HttpStatusCode.Created, missingAcademy.StatusCode);
        Assert.Equal(academy.Id, (await missingAcademy.Content.ReadFromJsonAsync<PlayerResponse>())!.AcademyId);

        var unknownAcademy = await client.PostAsJsonAsync("/api/players", new { firstName = Placeholder("First"), lastName = Placeholder("Last"), academyId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.BadRequest, unknownAcademy.StatusCode);
        Assert.Contains("academyId", await ReadErrorsAsync(unknownAcademy));

        var foreignAcademy = await client.PostAsJsonAsync("/api/players", new { firstName = Placeholder("First"), lastName = Placeholder("Last"), academyId = otherAcademy.Id });
        Assert.Equal(HttpStatusCode.BadRequest, foreignAcademy.StatusCode);

        var unknownTeam = await client.PostAsJsonAsync("/api/players", new { firstName = Placeholder("First"), lastName = Placeholder("Last"), academyId = academy.Id, teamId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.NotFound, unknownTeam.StatusCode);

        var crossAcademyTeam = await client.PostAsJsonAsync("/api/players", new { firstName = Placeholder("First"), lastName = Placeholder("Last"), academyId = academy.Id, teamId = otherAcademyTeam.Id });
        Assert.Equal(HttpStatusCode.Forbidden, crossAcademyTeam.StatusCode);
    }

    [Fact]
    public async Task Coach_Can_Create_Player_Only_In_Own_Team()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var ownTeam = await SeedTeamAsync(academy.Id, coach.Id);
        var otherCoach = await SeedCoachAsync(academy.Id, PlaceholderEmail());
        var otherCoachTeam = await SeedTeamAsync(academy.Id, otherCoach.Id);

        using var client = AuthorizedClient(coachUser.Token);

        var ownTeamResponse = await client.PostAsJsonAsync("/api/players", new { firstName = Placeholder("First"), lastName = Placeholder("Last"), teamId = ownTeam.Id });
        Assert.Equal(HttpStatusCode.Created, ownTeamResponse.StatusCode);
        var created = await ownTeamResponse.Content.ReadFromJsonAsync<PlayerResponse>();
        Assert.Equal(academy.Id, created!.AcademyId);

        var otherTeamResponse = await client.PostAsJsonAsync("/api/players", new { firstName = Placeholder("First"), lastName = Placeholder("Last"), teamId = otherCoachTeam.Id });
        Assert.Equal(HttpStatusCode.Forbidden, otherTeamResponse.StatusCode);

        var noTeamResponse = await client.PostAsJsonAsync("/api/players", new { firstName = Placeholder("First"), lastName = Placeholder("Last") });
        Assert.Equal(HttpStatusCode.BadRequest, noTeamResponse.StatusCode);
    }

    [Fact]
    public async Task Coach_Cannot_Create_Player_In_Another_Academy()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        await SeedTeamAsync(academy.Id, coach.Id);
        var otherAcademy = await SeedForeignAcademyAsync();
        var otherAcademyTeam = await SeedTeamAsync(otherAcademy.Id, coachId: null);

        using var client = AuthorizedClient(coachUser.Token);

        var response = await client.PostAsJsonAsync("/api/players", new
        {
            firstName = Placeholder("First"),
            lastName = Placeholder("Last"),
            academyId = otherAcademy.Id,
            teamId = otherAcademyTeam.Id,
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("academyId", await ReadErrorsAsync(response));

        var foreignTeamOnly = await client.PostAsJsonAsync("/api/players", new { firstName = Placeholder("First"), lastName = Placeholder("Last"), teamId = otherAcademyTeam.Id });
        Assert.Equal(HttpStatusCode.Forbidden, foreignTeamOnly.StatusCode);
    }

    [Fact]
    public async Task Coach_Without_Coach_Record_Cannot_Manage_Players()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var team = await SeedTeamAsync(academy.Id, coachId: null);
        var player = await SeedPlayerAsync(academy.Id, team.Id);

        using var client = AuthorizedClient(coachUser.Token);

        var create = await client.PostAsJsonAsync("/api/players", new { firstName = Placeholder("First"), lastName = Placeholder("Last"), teamId = team.Id });
        var deactivate = await client.PostAsync($"/api/players/{player.Id}/deactivate", null);

        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deactivate.StatusCode);
    }

    [Fact]
    public async Task Coach_Can_Update_Own_Player_Details()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id);
        var player = await SeedPlayerAsync(academy.Id, team.Id);
        var updatedFirstName = Placeholder("First");
        var updatedLastName = Placeholder("Last");
        var updatedBirthDate = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-11);

        using var client = AuthorizedClient(coachUser.Token);

        var response = await client.PutAsJsonAsync($"/api/players/{player.Id}", new
        {
            firstName = updatedFirstName,
            lastName = updatedLastName,
            preferredFoot = "Both",
            dateOfBirth = updatedBirthDate,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<PlayerResponse>();
        Assert.Equal(updatedFirstName, updated!.FirstName);
        Assert.Equal(updatedLastName, updated.LastName);
        Assert.Equal("Both", updated.PreferredFoot);
        Assert.Equal(updatedBirthDate, updated.DateOfBirth);
        Assert.Equal(team.Id, updated.TeamId);
    }

    [Fact]
    public async Task Update_Player_Returns_NotFound_And_Validation_Errors()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var player = await SeedPlayerAsync(academy.Id, teamId: null);

        using var client = AuthorizedClient(admin.Token);

        var missing = await client.PutAsJsonAsync($"/api/players/{Guid.NewGuid()}", new { firstName = Placeholder("First"), lastName = Placeholder("Last") });
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var invalid = await client.PutAsJsonAsync($"/api/players/{player.Id}", new { firstName = "", lastName = Placeholder("Last") });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("firstName", await ReadErrorsAsync(invalid));
    }

    [Fact]
    public async Task Coach_Cannot_Manage_Player_From_Other_Academy_Or_Other_Coach_Team()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var ownTeam = await SeedTeamAsync(academy.Id, coach.Id);

        var otherCoach = await SeedCoachAsync(academy.Id, PlaceholderEmail());
        var otherCoachTeam = await SeedTeamAsync(academy.Id, otherCoach.Id);
        var sameAcademyPlayer = await SeedPlayerAsync(academy.Id, otherCoachTeam.Id);

        var otherAcademy = await SeedForeignAcademyAsync();
        var otherAcademyTeam = await SeedTeamAsync(otherAcademy.Id, coachId: null);
        var otherAcademyPlayer = await SeedPlayerAsync(otherAcademy.Id, otherAcademyTeam.Id);

        using var client = AuthorizedClient(coachUser.Token);
        var update = new { firstName = Placeholder("First"), lastName = Placeholder("Last") };

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/players/{otherAcademyPlayer.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/players/{otherAcademyPlayer.Id}", update)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"/api/players/{otherAcademyPlayer.Id}/team", new { teamId = ownTeam.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/api/players/{otherAcademyPlayer.Id}/deactivate", null)).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/players/{sameAcademyPlayer.Id}", update)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"/api/players/{sameAcademyPlayer.Id}/team", new { teamId = ownTeam.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/api/players/{sameAcademyPlayer.Id}/deactivate", null)).StatusCode);

        var unchanged = await LoadPlayerAsync(otherAcademyPlayer.Id);
        Assert.True(unchanged.IsActive);
        Assert.Equal(otherAcademyTeam.Id, unchanged.TeamId);
        Assert.Equal(otherCoachTeam.Id, (await LoadPlayerAsync(sameAcademyPlayer.Id)).TeamId);
    }

    [Fact]
    public async Task Moving_Player_Between_Teams_Preserves_Development_History()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var originalTeam = await SeedTeamAsync(academy.Id, coach.Id);
        var newTeam = await SeedTeamAsync(academy.Id, coach.Id);
        var player = await SeedPlayerAsync(academy.Id, originalTeam.Id);
        var history = await SeedHistoryAsync(player.Id, originalTeam.Id, coach.Id);

        using var client = AuthorizedClient(coachUser.Token);

        var response = await client.PostAsJsonAsync($"/api/players/{player.Id}/team", new { teamId = newTeam.Id });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var moved = await response.Content.ReadFromJsonAsync<PlayerResponse>();
        Assert.Equal(newTeam.Id, moved!.TeamId);
        Assert.Equal(newTeam.Name, moved.TeamName);

        await AssertHistoryPreservedAsync(player.Id, originalTeam.Id, history);

        var profile = await client.GetAsync($"/api/players/{player.Id}/profile");
        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
    }

    [Fact]
    public async Task Team_Assignment_Validates_Target_Team()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var team = await SeedTeamAsync(academy.Id, coachId: null);
        var inactiveTeam = await SeedTeamAsync(academy.Id, coachId: null, isActive: false);
        var otherAcademyTeam = await SeedTeamAsync((await SeedForeignAcademyAsync()).Id, coachId: null);
        var player = await SeedPlayerAsync(academy.Id, team.Id);

        using var client = AuthorizedClient(admin.Token);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"/api/players/{player.Id}/team", new { teamId = Guid.Empty })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"/api/players/{player.Id}/team", new { teamId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync($"/api/players/{Guid.NewGuid()}/team", new { teamId = team.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"/api/players/{player.Id}/team", new { teamId = otherAcademyTeam.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"/api/players/{player.Id}/team", new { teamId = inactiveTeam.Id })).StatusCode);

        Assert.Equal(team.Id, (await LoadPlayerAsync(player.Id)).TeamId);
    }

    [Fact]
    public async Task Coach_Cannot_Move_Own_Player_Into_Team_They_Do_Not_Coach()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var ownTeam = await SeedTeamAsync(academy.Id, coach.Id);
        var otherCoachTeam = await SeedTeamAsync(academy.Id, (await SeedCoachAsync(academy.Id, PlaceholderEmail())).Id);
        var player = await SeedPlayerAsync(academy.Id, ownTeam.Id);

        using var client = AuthorizedClient(coachUser.Token);

        var response = await client.PostAsJsonAsync($"/api/players/{player.Id}/team", new { teamId = otherCoachTeam.Id });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ownTeam.Id, (await LoadPlayerAsync(player.Id)).TeamId);
    }

    [Fact]
    public async Task Administrator_Can_Move_Player_Between_Coaches_Teams()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var firstTeam = await SeedTeamAsync(academy.Id, (await SeedCoachAsync(academy.Id, PlaceholderEmail())).Id);
        var secondTeam = await SeedTeamAsync(academy.Id, (await SeedCoachAsync(academy.Id, PlaceholderEmail())).Id);
        var player = await SeedPlayerAsync(academy.Id, firstTeam.Id);

        using var client = AuthorizedClient(admin.Token);

        var response = await client.PostAsJsonAsync($"/api/players/{player.Id}/team", new { teamId = secondTeam.Id });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(secondTeam.Id, (await LoadPlayerAsync(player.Id)).TeamId);
    }

    [Fact]
    public async Task Deactivating_Player_Keeps_History_And_Blocks_Team_Changes()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id);
        var otherTeam = await SeedTeamAsync(academy.Id, coach.Id);
        var player = await SeedPlayerAsync(academy.Id, team.Id);
        var history = await SeedHistoryAsync(player.Id, team.Id, coach.Id);

        using var client = AuthorizedClient(coachUser.Token);

        var response = await client.PostAsync($"/api/players/{player.Id}/deactivate", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var deactivated = await response.Content.ReadFromJsonAsync<PlayerResponse>();
        Assert.False(deactivated!.IsActive);
        Assert.Equal(team.Id, deactivated.TeamId);

        var stored = await LoadPlayerAsync(player.Id);
        Assert.False(stored.IsActive);
        await AssertHistoryPreservedAsync(player.Id, team.Id, history);

        var repeat = await client.PostAsync($"/api/players/{player.Id}/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);

        var move = await client.PostAsJsonAsync($"/api/players/{player.Id}/team", new { teamId = otherTeam.Id });
        Assert.Equal(HttpStatusCode.BadRequest, move.StatusCode);

        var missing = await client.PostAsync($"/api/players/{Guid.NewGuid()}/deactivate", null);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Reactivating_Player_Restores_Them_With_History_And_Team()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id);
        var player = await SeedPlayerAsync(academy.Id, team.Id);
        var history = await SeedHistoryAsync(player.Id, team.Id, coach.Id);

        using var client = AuthorizedClient(coachUser.Token);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/players/{player.Id}/deactivate", null)).StatusCode);

        var response = await client.PostAsync($"/api/players/{player.Id}/reactivate", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var reactivated = await response.Content.ReadFromJsonAsync<PlayerResponse>();
        Assert.True(reactivated!.IsActive);
        Assert.Equal(team.Id, reactivated.TeamId);
        await AssertHistoryPreservedAsync(player.Id, team.Id, history);

        // Repeating it changes nothing; an unknown player is not found.
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/players/{player.Id}/reactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/players/{Guid.NewGuid()}/reactivate", null)).StatusCode);
    }

    [Fact]
    public async Task Reactivated_Player_Whose_Team_Was_Deactivated_Comes_Back_Without_Team()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var team = await SeedTeamAsync(academy.Id, coachId: null);
        var player = await SeedPlayerAsync(academy.Id, team.Id);

        using var client = AuthorizedClient(admin.Token);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/players/{player.Id}/deactivate", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/teams/{team.Id}/deactivate", null)).StatusCode);

        var reactivated = await (await client.PostAsync($"/api/players/{player.Id}/reactivate", null)).Content.ReadFromJsonAsync<PlayerResponse>();

        Assert.True(reactivated!.IsActive);
        Assert.Null(reactivated.TeamId);
    }

    [Fact]
    public async Task Coach_Cannot_Reactivate_Player_From_Another_Coaches_Team()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        await SeedCoachAsync(academy.Id, coachUser.Email);
        var otherCoach = await SeedCoachAsync(academy.Id, PlaceholderEmail());
        var otherTeam = await SeedTeamAsync(academy.Id, otherCoach.Id);
        var player = await SeedPlayerAsync(academy.Id, otherTeam.Id);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            (await db.Players.FirstAsync(p => p.Id == player.Id)).Deactivate();
            await db.SaveChangesAsync();
        }

        using var client = AuthorizedClient(coachUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/api/players/{player.Id}/reactivate", null)).StatusCode);
        Assert.False((await LoadPlayerAsync(player.Id)).IsActive);
    }

    [Fact]
    public async Task Player_Position_Is_Saved_And_Validated()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var team = await SeedTeamAsync(academy.Id, coachId: null);
        using var client = AuthorizedClient(admin.Token);

        var create = await client.PostAsJsonAsync("/api/players", new { firstName = Placeholder("First"), lastName = Placeholder("Last"), teamId = team.Id, position = "goalkeeper" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Goalkeeper", created.GetProperty("position").GetString());
        var playerId = created.GetProperty("id").GetGuid();

        var invalid = await client.PutAsJsonAsync($"/api/players/{playerId}", new { firstName = Placeholder("First"), lastName = Placeholder("Last"), position = "Striker" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("position", await ReadErrorsAsync(invalid));

        var changed = await client.PutAsJsonAsync($"/api/players/{playerId}", new { firstName = Placeholder("First"), lastName = Placeholder("Last"), position = "Forward" });
        Assert.Equal("Forward", (await changed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("position").GetString());
        Assert.Equal("Forward", (await LoadPlayerAsync(playerId)).Position);
    }

    [Fact]
    public async Task Own_Coach_Records_Goals_Assists_And_Goalkeeper_Clean_Sheets()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id);
        var keeper = await SeedPlayerAsync(academy.Id, team.Id, PlayerManagementRules.Goalkeeper);
        var striker = await SeedPlayerAsync(academy.Id, team.Id, "Forward");
        var played = await SeedMatchAsync(team.Id, DateTime.UtcNow.AddDays(-3));
        var secondPlayed = await SeedMatchAsync(team.Id, DateTime.UtcNow.AddDays(-10));
        var future = await SeedMatchAsync(team.Id, DateTime.UtcNow.AddDays(5));

        using var client = AuthorizedClient(coachUser.Token);

        var before = await (await client.GetAsync($"/api/players/{keeper.Id}/match-stats")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(before.GetProperty("canEdit").GetBoolean());
        Assert.True(before.GetProperty("isGoalkeeper").GetBoolean());
        var available = before.GetProperty("availableMatches").EnumerateArray().Select(m => m.GetProperty("matchId").GetGuid()).ToList();
        Assert.Equal(new[] { played.Id, secondPlayed.Id }, available);

        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/players/{keeper.Id}/match-stats/{played.Id}", new { goals = 0, assists = 1, cleanSheet = true })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/players/{keeper.Id}/match-stats/{secondPlayed.Id}", new { goals = 0, assists = 0, cleanSheet = true })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/players/{striker.Id}/match-stats/{played.Id}", new { goals = 2, assists = 1, cleanSheet = false })).StatusCode);

        // Saving again updates the same record rather than adding another.
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/players/{striker.Id}/match-stats/{played.Id}", new { goals = 3, assists = 1, cleanSheet = false })).StatusCode);

        var keeperStats = await (await client.GetAsync($"/api/players/{keeper.Id}/match-stats")).Content.ReadFromJsonAsync<JsonElement>();
        var keeperTotals = keeperStats.GetProperty("totals");
        Assert.Equal(2, keeperTotals.GetProperty("matches").GetInt32());
        Assert.Equal(2, keeperTotals.GetProperty("cleanSheets").GetInt32());
        Assert.Equal(1, keeperTotals.GetProperty("assists").GetInt32());
        Assert.Empty(keeperStats.GetProperty("availableMatches").EnumerateArray());

        var strikerTotals = (await (await client.GetAsync($"/api/players/{striker.Id}/match-stats")).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totals");
        Assert.Equal(1, strikerTotals.GetProperty("matches").GetInt32());
        Assert.Equal(3, strikerTotals.GetProperty("goals").GetInt32());
        Assert.Equal(0, strikerTotals.GetProperty("cleanSheets").GetInt32());

        // Clean sheets are for goalkeepers only, and stats only for matches already played.
        var outfieldCleanSheet = await client.PutAsJsonAsync($"/api/players/{striker.Id}/match-stats/{secondPlayed.Id}", new { goals = 0, assists = 0, cleanSheet = true });
        Assert.Equal(HttpStatusCode.BadRequest, outfieldCleanSheet.StatusCode);
        Assert.Contains("cleanSheet", await ReadErrorsAsync(outfieldCleanSheet));

        var futureMatch = await client.PutAsJsonAsync($"/api/players/{striker.Id}/match-stats/{future.Id}", new { goals = 1, assists = 0, cleanSheet = false });
        Assert.Equal(HttpStatusCode.BadRequest, futureMatch.StatusCode);
        Assert.Contains("matchId", await ReadErrorsAsync(futureMatch));

        var tooMany = await client.PutAsJsonAsync($"/api/players/{striker.Id}/match-stats/{secondPlayed.Id}", new { goals = 99, assists = -1, cleanSheet = false });
        var tooManyErrors = await ReadErrorsAsync(tooMany);
        Assert.Contains("goals", tooManyErrors);
        Assert.Contains("assists", tooManyErrors);

        // Removing a record takes it out of the totals.
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/players/{keeper.Id}/match-stats/{secondPlayed.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/players/{keeper.Id}/match-stats/{secondPlayed.Id}")).StatusCode);
        var afterDelete = (await (await client.GetAsync($"/api/players/{keeper.Id}/match-stats")).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("totals");
        Assert.Equal(1, afterDelete.GetProperty("cleanSheets").GetInt32());
    }

    [Fact]
    public async Task Other_Coaches_Can_See_But_Not_Change_Match_Stats()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        await SeedCoachAsync(academy.Id, coachUser.Email);
        var otherCoach = await SeedCoachAsync(academy.Id, PlaceholderEmail());
        var otherTeam = await SeedTeamAsync(academy.Id, otherCoach.Id);
        var ownTeam = await SeedTeamAsync(academy.Id, coachId: null);
        var player = await SeedPlayerAsync(academy.Id, otherTeam.Id, PlayerManagementRules.Goalkeeper);
        var match = await SeedMatchAsync(otherTeam.Id, DateTime.UtcNow.AddDays(-2));
        var unrelatedMatch = await SeedMatchAsync(ownTeam.Id, DateTime.UtcNow.AddDays(-2));

        using var client = AuthorizedClient(coachUser.Token);

        var view = await client.GetAsync($"/api/players/{player.Id}/match-stats");
        Assert.Equal(HttpStatusCode.OK, view.StatusCode);
        var stats = await view.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(stats.GetProperty("canEdit").GetBoolean());
        Assert.Empty(stats.GetProperty("availableMatches").EnumerateArray());

        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/players/{player.Id}/match-stats/{match.Id}", new { goals = 1, assists = 0, cleanSheet = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.DeleteAsync($"/api/players/{player.Id}/match-stats/{match.Id}")).StatusCode);

        // Even an administrator cannot record stats against another team's match.
        var admin = await RegisterAndLoginAsync("Administrator");
        using var adminClient = AuthorizedClient(admin.Token);
        var wrongTeam = await adminClient.PutAsJsonAsync($"/api/players/{player.Id}/match-stats/{unrelatedMatch.Id}", new { goals = 1, assists = 0, cleanSheet = false });
        Assert.Equal(HttpStatusCode.BadRequest, wrongTeam.StatusCode);
        Assert.Contains("matchId", await ReadErrorsAsync(wrongTeam));

        Assert.Equal(HttpStatusCode.NotFound, (await adminClient.PutAsJsonAsync($"/api/players/{player.Id}/match-stats/{Guid.NewGuid()}", new { goals = 1, assists = 0, cleanSheet = false })).StatusCode);
    }

    [Fact]
    public async Task Own_Coach_Can_Record_Guardian_And_Consent_But_Other_Coaches_Cannot_See_It()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var otherCoachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        await SeedCoachAsync(academy.Id, otherCoachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id);
        var player = await SeedPlayerAsync(academy.Id, team.Id);
        var consentDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-3);

        using var client = AuthorizedClient(coachUser.Token);
        var save = await client.PutAsJsonAsync($"/api/players/{player.Id}/guardian", new
        {
            guardianName = " Guardian Example ",
            guardianRelationship = "Mother",
            guardianPhone = "073 000 0000",
            guardianEmail = "",
            consentGiven = true,
            consentDate,
        });
        Assert.Equal(HttpStatusCode.OK, save.StatusCode);

        var stored = await LoadPlayerAsync(player.Id);
        Assert.Equal("Guardian Example", stored.GuardianName);
        Assert.Null(stored.GuardianEmail);
        Assert.True(stored.ConsentGiven);
        Assert.Equal(consentDate, stored.ConsentDate);

        using var readBack = JsonDocument.Parse(await client.GetStringAsync($"/api/players/{player.Id}/guardian"));
        Assert.Equal("073 000 0000", readBack.RootElement.GetProperty("guardianPhone").GetString());

        // Another coach sees that consent is recorded, but never the guardian's details.
        using var otherClient = AuthorizedClient(otherCoachUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.GetAsync($"/api/players/{player.Id}/guardian")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await otherClient.PutAsJsonAsync($"/api/players/{player.Id}/guardian", new { consentGiven = false })).StatusCode);

        var list = await otherClient.GetStringAsync("/api/players");
        using var listed = JsonDocument.Parse(list);
        var row = listed.RootElement.EnumerateArray().Single(p => p.GetProperty("id").GetGuid() == player.Id);
        Assert.True(row.GetProperty("consentGiven").GetBoolean());
        Assert.DoesNotContain("073 000 0000", list);
        Assert.DoesNotContain("Guardian Example", list);
    }

    [Fact]
    public async Task Consent_Needs_Guardian_Contact_And_A_Past_Date_And_Can_Be_Withdrawn()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var player = await SeedPlayerAsync(academy.Id, teamId: null);
        using var client = AuthorizedClient(admin.Token);

        var missing = await client.PutAsJsonAsync($"/api/players/{player.Id}/guardian", new { consentGiven = true });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        var errors = await ReadErrorsAsync(missing);
        Assert.Contains("guardianName", errors);
        Assert.Contains("guardianPhone", errors);
        Assert.Contains("consentDate", errors);

        var future = await client.PutAsJsonAsync($"/api/players/{player.Id}/guardian", new
        {
            guardianName = Placeholder("Guardian"),
            guardianPhone = "not a phone",
            consentGiven = true,
            consentDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2),
        });
        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
        Assert.Contains("consentDate", await ReadErrorsAsync(future));

        var given = await client.PutAsJsonAsync($"/api/players/{player.Id}/guardian", new
        {
            guardianName = Placeholder("Guardian"),
            guardianEmail = PlaceholderEmail(),
            consentGiven = true,
            consentDate = DateOnly.FromDateTime(DateTime.UtcNow),
        });
        Assert.Equal(HttpStatusCode.OK, given.StatusCode);

        var withdrawn = await client.PutAsJsonAsync($"/api/players/{player.Id}/guardian", new
        {
            guardianName = Placeholder("Guardian"),
            consentGiven = false,
            consentDate = DateOnly.FromDateTime(DateTime.UtcNow),
        });
        Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
        var stored = await LoadPlayerAsync(player.Id);
        Assert.False(stored.ConsentGiven);
        Assert.Null(stored.ConsentDate);
    }

    [Fact]
    public async Task Guardian_Endpoints_Require_Authentication()
    {
        using var client = _factory.CreateClient();
        var playerId = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/players/{playerId}/guardian")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync($"/api/players/{playerId}/guardian", new { consentGiven = false })).StatusCode);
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

        await TestAccounts.CreateUserAsync(_factory, email, password, role);

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var login = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(login);
        login!.Email = email;
        return login;
    }

    // This platform's academy. Tests seed their teams, coaches and players into it.
    private async Task<Academy> SeedAcademyAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await TestDatabase.OurAcademyAsync(db);
    }

    // Another academy row, standing for data outside this platform's academy.
    private async Task<Academy> SeedForeignAcademyAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await TestDatabase.AddForeignAcademyAsync(db);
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

    private async Task<Team> SeedTeamAsync(Guid academyId, Guid? coachId, bool isActive = true)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var team = new Team
        {
            Name = Placeholder("Team"),
            AgeGroup = Placeholder("Age"),
            Academy = await db.Academies.FirstAsync(a => a.Id == academyId),
            Coach = coachId.HasValue ? await db.Coaches.FirstAsync(c => c.Id == coachId.Value) : null,
            IsActive = isActive,
        };
        db.Teams.Add(team);
        await db.SaveChangesAsync();
        return team;
    }

    private async Task<Player> SeedPlayerAsync(Guid academyId, Guid? teamId, string? position = null)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var player = new Player
        {
            FirstName = Placeholder("First"),
            LastName = Placeholder("Last"),
            Academy = await db.Academies.FirstAsync(a => a.Id == academyId),
            Team = teamId.HasValue ? await db.Teams.FirstAsync(t => t.Id == teamId.Value) : null,
            Position = position,
            IsActive = true,
        };
        db.Players.Add(player);
        await db.SaveChangesAsync();
        return player;
    }

    private async Task<Match> SeedMatchAsync(Guid teamId, DateTime matchDate)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var match = new Match
        {
            Team = await db.Teams.FirstAsync(t => t.Id == teamId),
            Opponent = Placeholder("Opponent"),
            Competition = Placeholder("Competition"),
            MatchDate = matchDate,
        };
        db.Matches.Add(match);
        await db.SaveChangesAsync();
        return match;
    }

    private async Task<Player> LoadPlayerAsync(Guid playerId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Players.AsNoTracking().FirstAsync(p => p.Id == playerId);
    }

    private async Task<SeededHistory> SeedHistoryAsync(Guid playerId, Guid teamId, Guid coachId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var player = await db.Players.FirstAsync(p => p.Id == playerId);
        var team = await db.Teams.FirstAsync(t => t.Id == teamId);
        var coach = await db.Coaches.FirstAsync(c => c.Id == coachId);

        var assessment = new PlayerAssessment
        {
            Player = player,
            Coach = coach,
            AssessmentDate = DateTime.UtcNow.AddDays(-30),
            Category = Placeholder("Category"),
            Area = Placeholder("Area"),
            Score = 50,
        };

        var goal = new DevelopmentGoal
        {
            Player = player,
            Coach = coach,
            Title = Placeholder("Goal"),
            Category = Placeholder("Category"),
            CurrentValue = 1,
            TargetValue = 2,
            Deadline = DateTime.UtcNow.AddDays(30),
            Status = "Active",
        };

        var session = new TrainingSession
        {
            Team = team,
            Coach = coach,
            SessionDate = DateTime.UtcNow.AddDays(-7),
            StartTime = TimeSpan.FromHours(1),
            DurationMinutes = 1,
            Focus = Placeholder("Focus"),
        };
        var attendance = new TrainingAttendance { TrainingSession = session, Player = player, Status = AttendanceStatus.Present, RecordedAt = DateTime.UtcNow };
        session.Attendance.Add(attendance);

        var match = new Match
        {
            Team = team,
            Opponent = Placeholder("Opponent"),
            Competition = Placeholder("Competition"),
            MatchDate = DateTime.UtcNow.AddDays(-14),
        };
        var statistic = new PlayerMatchStatistic { Match = match, Player = player, MinutesPlayed = 1 };

        db.PlayerAssessments.Add(assessment);
        db.DevelopmentGoals.Add(goal);
        db.TrainingSessions.Add(session);
        db.Matches.Add(match);
        db.PlayerMatchStatistics.Add(statistic);
        await db.SaveChangesAsync();

        return new SeededHistory(assessment.Id, goal.Id, attendance.Id, statistic.Id);
    }

    private async Task AssertHistoryPreservedAsync(Guid playerId, Guid originalTeamId, SeededHistory history)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        Assert.True(await db.PlayerAssessments.AnyAsync(a => a.Id == history.AssessmentId && a.PlayerId == playerId));
        Assert.True(await db.DevelopmentGoals.AnyAsync(g => g.Id == history.GoalId && g.PlayerId == playerId));

        var attendance = await db.TrainingAttendances.Include(a => a.TrainingSession).FirstAsync(a => a.Id == history.AttendanceId);
        Assert.Equal(playerId, attendance.PlayerId);
        Assert.Equal(originalTeamId, attendance.TrainingSession.TeamId);

        var statistic = await db.PlayerMatchStatistics.Include(s => s.Match).FirstAsync(s => s.Id == history.StatisticId);
        Assert.Equal(playerId, statistic.PlayerId);
        Assert.Equal(originalTeamId, statistic.Match.TeamId);
    }

    private sealed record SeededHistory(Guid AssessmentId, Guid GoalId, Guid AttendanceId, Guid StatisticId);

    private sealed class LoginResponse
    {
        public string Token { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
    }

    private sealed class PlayerResponse
    {
        public Guid Id { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string? PreferredFoot { get; set; }
        public DateOnly? DateOfBirth { get; set; }
        public Guid AcademyId { get; set; }
        public Guid? TeamId { get; set; }
        public string? TeamName { get; set; }
        public bool IsActive { get; set; }
    }
}
