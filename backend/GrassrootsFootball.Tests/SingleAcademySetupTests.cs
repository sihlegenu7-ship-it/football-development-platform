using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using GrassrootsFootball.API;
using GrassrootsFootball.Domain.Entities;
using GrassrootsFootball.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GrassrootsFootball.Tests;

// Setting up academies. The platform hosts several; each test runs the API against its own new
// SQLite file, as a fresh non-development deployment would, so creating and deactivating academies
// cannot affect other tests.
public class SingleAcademySetupTests : IDisposable
{
    private readonly string _databasePath = Path.Combine(AppContext.BaseDirectory, $"single-academy-{Guid.NewGuid():N}.db");
    private readonly string _signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    private readonly string _adminEmail = $"first-admin-{Guid.NewGuid():N}@example.com";
    private readonly string _adminPassword = $"Pw{Guid.NewGuid():N}!A1";

    [Fact]
    public async Task Administrator_Sets_Up_The_Academy_Once()
    {
        using var host = CreateHost();
        using var client = await AdministratorClientAsync(host);

        var beforeSetup = await client.GetAsync("/api/academy");
        Assert.Equal(HttpStatusCode.NotFound, beforeSetup.StatusCode);
        Assert.Contains("No academy has been set up", await MessageAsync(beforeSetup));
        Assert.Equal(0, (await client.GetFromJsonAsync<JsonElement>("/api/overview")).GetProperty("academyCount").GetInt32());
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/teams", new { name = "U12", ageGroup = "U13" })).StatusCode);

        var invalid = await client.PostAsJsonAsync("/api/academies", new { name = "", contactEmail = "not-an-email" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var errors = (await invalid.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("name", out _));
        Assert.True(errors.TryGetProperty("contactEmail", out _));

        var create = await client.PostAsJsonAsync("/api/academies", new { name = "Our Academy", location = "Somewhere", contactEmail = "office@example.com" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var academyId = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Assert.Equal($"/api/academies/{academyId}", create.Headers.Location?.OriginalString);

        var ours = await client.GetFromJsonAsync<JsonElement>("/api/academy");
        Assert.Equal(academyId, ours.GetProperty("id").GetGuid());
        Assert.Equal("Our Academy", ours.GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/academies/{academyId}")).StatusCode);

        var update = await client.PutAsJsonAsync($"/api/academies/{academyId}", new { name = "Our Academy Renamed", location = "Elsewhere" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = await update.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Our Academy Renamed", updated.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Null, updated.GetProperty("contactEmail").ValueKind);

        var list = await client.GetFromJsonAsync<JsonElement>("/api/academies");
        Assert.Equal(academyId, Assert.Single(list.EnumerateArray()).GetProperty("id").GetGuid());

        // More academies can join the platform; names stay unique.
        var second = await client.PostAsJsonAsync("/api/academies", new { name = "Another Academy" });
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/academies", new { name = "our academy renamed" })).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/academies/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"/api/academies/{Guid.NewGuid()}", new { name = "Unknown" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/academies/{Guid.NewGuid()}/deactivate", null)).StatusCode);

        using var db = OpenDatabase();
        Assert.Equal(2, await db.Academies.CountAsync());
    }

    [Fact]
    public async Task Teams_Coaches_And_Players_Join_Our_Academy_Without_Choosing_It()
    {
        using var host = CreateHost();
        using var client = await AdministratorClientAsync(host);
        var academyId = await CreateAcademyAsync(client);

        var coach = await client.PostAsJsonAsync("/api/coaches", new { firstName = "Thandi", lastName = "Coach", email = $"coach-{Guid.NewGuid():N}@example.com" });
        Assert.Equal(HttpStatusCode.Created, coach.StatusCode);
        var coachId = (await coach.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var team = await client.PostAsJsonAsync("/api/teams", new { name = "U14", ageGroup = "U15", coachId });
        Assert.Equal(HttpStatusCode.Created, team.StatusCode);
        var teamBody = await team.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(academyId, teamBody.GetProperty("academyId").GetGuid());

        var player = await client.PostAsJsonAsync("/api/players", new { firstName = "Sipho", lastName = "Player", teamId = teamBody.GetProperty("id").GetGuid() });
        Assert.Equal(HttpStatusCode.Created, player.StatusCode);
        Assert.Equal(academyId, (await player.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("academyId").GetGuid());

        using var db = OpenDatabase();
        Assert.True(await db.Coaches.AnyAsync(c => c.Id == coachId && c.AcademyId == academyId));
    }

    [Fact]
    public async Task Deactivating_The_Academy_Preserves_Records_And_Blocks_New_Teams_And_Players()
    {
        using var host = CreateHost();
        using var client = await AdministratorClientAsync(host);
        var academyId = await CreateAcademyAsync(client);

        var coachId = (await (await client.PostAsJsonAsync("/api/coaches", new { firstName = "Lebo", lastName = "Coach", email = $"coach-{Guid.NewGuid():N}@example.com" }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var teamId = (await (await client.PostAsJsonAsync("/api/teams", new { name = "U16", ageGroup = "U17", coachId }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var playerId = (await (await client.PostAsJsonAsync("/api/players", new { firstName = "Kabelo", lastName = "Player", teamId }))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var deactivate = await client.PostAsync($"/api/academies/{academyId}/deactivate", null);
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        var deactivated = await deactivate.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(deactivated.GetProperty("isActive").GetBoolean());
        Assert.Equal(1, deactivated.GetProperty("teamCount").GetInt32());
        Assert.Equal(1, deactivated.GetProperty("coachCount").GetInt32());
        Assert.Equal(1, deactivated.GetProperty("playerCount").GetInt32());

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/academies/{academyId}/deactivate", null)).StatusCode);

        using (var db = OpenDatabase())
        {
            var player = await db.Players.AsNoTracking().FirstAsync(p => p.Id == playerId);
            Assert.Equal(teamId, player.TeamId);
            Assert.True(player.IsActive);
        }

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/teams", new { name = "U18", ageGroup = "U19" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/players", new { firstName = "New", lastName = "Player" })).StatusCode);
    }

    [Fact]
    public async Task Administrators_Work_In_The_Selected_Academy_And_Manage_Every_Academy()
    {
        Guid firstId;
        Guid secondId;

        using (var host = CreateHost())
        {
            using var client = await AdministratorClientAsync(host);

            using (var db = OpenDatabase())
            {
                var first = new Academy { Name = "Alpha Academy", IsActive = true };
                var second = new Academy { Name = "Bravo Academy", IsActive = true };
                db.Academies.AddRange(first, second);
                await db.SaveChangesAsync();
                (firstId, secondId) = (first.Id, second.Id);
            }

            // Nothing selected: the first academy by name. The list shows both.
            Assert.Equal(firstId, (await client.GetFromJsonAsync<JsonElement>("/api/academy")).GetProperty("id").GetGuid());
            Assert.Equal(2, (await client.GetFromJsonAsync<JsonElement>("/api/academies")).GetArrayLength());

            // Selecting the second academy: new teams join it.
            client.DefaultRequestHeaders.Add(OurAcademy.HeaderName, secondId.ToString());
            Assert.Equal(secondId, (await client.GetFromJsonAsync<JsonElement>("/api/academy")).GetProperty("id").GetGuid());
            var team = await client.PostAsJsonAsync("/api/teams", new { name = "U10", ageGroup = "U11" });
            Assert.Equal(HttpStatusCode.Created, team.StatusCode);
            Assert.Equal(secondId, (await team.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("academyId").GetGuid());

            // Administrators open and edit any academy, whichever is selected.
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/academies/{firstId}")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"/api/academies/{firstId}", new { name = "Alpha Academy", location = "Evaton" })).StatusCode);
        }

        using (var configured = CreateHost(academyId: secondId.ToString()))
        {
            using var client = await AdministratorClientAsync(configured);

            // Academy:Id sets the default for administrators who have not picked one.
            Assert.Equal(secondId, (await client.GetFromJsonAsync<JsonElement>("/api/academy")).GetProperty("id").GetGuid());
        }
    }

    [Fact]
    public async Task Academy_Branding_Is_Saved_And_Checked()
    {
        using var host = CreateHost();
        using var client = await AdministratorClientAsync(host);

        var invalid = await client.PostAsJsonAsync("/api/academies", new { name = "Branded", logoUrl = "//evil.example.com/x.png", brandColour = "blue" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var errors = (await invalid.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("logoUrl", out _));
        Assert.True(errors.TryGetProperty("brandColour", out _));

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/academies", new { name = "Branded", logoUrl = "http://example.com/x.png" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/academies", new { name = "Branded", logoUrl = "javascript:alert(1)" })).StatusCode);

        var create = await client.PostAsJsonAsync("/api/academies", new { name = "Branded", logoUrl = "/images/club/crest.png", brandColour = "#6CAADD" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var academy = await create.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("/images/club/crest.png", academy.GetProperty("logoUrl").GetString());
        Assert.Equal("#6caadd", academy.GetProperty("brandColour").GetString());

        // Clearing the branding.
        var id = academy.GetProperty("id").GetGuid();
        var cleared = await (await client.PutAsJsonAsync($"/api/academies/{id}", new { name = "Branded" })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("logoUrl").ValueKind);
        Assert.Equal(JsonValueKind.Null, cleared.GetProperty("brandColour").ValueKind);
    }

    [Fact]
    public void A_Malformed_Academy_Id_Stops_Startup()
    {
        using var host = CreateHost(academyId: "not-an-id");

        var exception = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains("Academy:Id", Messages(exception));
    }

    [Fact]
    public async Task An_Existing_Database_Gains_The_Home_Away_Column_And_Keeps_Its_Fixtures()
    {
        Guid legacyMatchId;
        using (var host = CreateHost())
        using (await AdministratorClientAsync(host))
        {
        }

        // Rebuild the state of a database created before home/away existed.
        using (var db = OpenDatabase())
        {
            var academy = new Academy { Name = "Our Academy", IsActive = true };
            var team = new Team { Name = "U15", AgeGroup = "U15", Academy = academy, IsActive = true };
            var match = new Match { Team = team, Opponent = "Old Rivals FC", Competition = "League", MatchDate = DateTime.UtcNow.AddDays(-30), Result = "1-1" };
            db.AddRange(academy, team, match);
            await db.SaveChangesAsync();
            legacyMatchId = match.Id;

            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Matches\" DROP COLUMN \"IsHome\"");
            Assert.False(await HasIsHomeColumnAsync(db));
        }

        SqliteConnection.ClearAllPools();

        using (var upgraded = CreateHost())
        {
            using var client = await AdministratorClientAsync(upgraded);

            var matches = await client.GetFromJsonAsync<JsonElement>("/api/matches");
            var legacy = Assert.Single(matches.EnumerateArray(), m => m.GetProperty("id").GetGuid() == legacyMatchId);
            Assert.Equal("Old Rivals FC", legacy.GetProperty("opponent").GetString());
            Assert.Equal(JsonValueKind.Null, legacy.GetProperty("isHome").ValueKind);

            var newFixture = await client.PostAsJsonAsync("/api/matches", new
            {
                teamId = legacy.GetProperty("teamId").GetGuid(),
                opponent = "New Rivals FC",
                matchDate = DateTime.UtcNow.AddDays(7),
                competition = "Cup",
                isHome = true,
            });
            Assert.Equal(HttpStatusCode.Created, newFixture.StatusCode);
            Assert.True((await newFixture.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("isHome").GetBoolean());
        }

        using var check = OpenDatabase();
        Assert.True(await HasIsHomeColumnAsync(check));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
    }

    private WebApplicationFactory<Program> CreateHost(string academyId = "")
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_databasePath}");
            builder.UseSetting("JwtSettings:SecretKey", _signingKey);
            builder.UseSetting("InitialAdministrator:Email", _adminEmail);
            builder.UseSetting("InitialAdministrator:Password", _adminPassword);
            builder.UseSetting("Academy:Id", academyId);
        });
    }

    private async Task<HttpClient> AdministratorClientAsync(WebApplicationFactory<Program> host)
    {
        var client = host.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = _adminEmail, Password = _adminPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<Guid> CreateAcademyAsync(HttpClient client)
    {
        var create = await client.PostAsJsonAsync("/api/academies", new { name = "Our Academy" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        return (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private ApplicationDbContext OpenDatabase()
    {
        return new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite($"Data Source={_databasePath}").Options);
    }

    private static async Task<bool> HasIsHomeColumnAsync(ApplicationDbContext db)
    {
        return await db.Database
            .SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM pragma_table_info('Matches') WHERE name = 'IsHome'")
            .SingleAsync() > 0;
    }

    private static async Task<string> MessageAsync(HttpResponseMessage response)
    {
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString() ?? string.Empty;
    }

    private static string Messages(Exception exception)
    {
        var messages = new List<string>();
        for (var current = exception; current is not null; current = current.InnerException)
        {
            messages.Add(current.Message);
        }

        return string.Join(" | ", messages);
    }
}
