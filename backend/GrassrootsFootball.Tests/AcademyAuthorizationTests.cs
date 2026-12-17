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

// Regression coverage for cross-academy reads and writes: list, detail, statistics, report and
// match endpoints only required a logged-in user, so a coach could read or change another
// academy's players, matches and attendance.
public class AcademyAuthorizationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Password = "Password123!";

    private readonly WebApplicationFactory<Program> _factory;

    public AcademyAuthorizationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public async Task Coach_Lists_Contain_Only_Their_Own_Academy()
    {
        var a = await SeedAcademyAsync();
        var b = await SeedAcademyAsync(foreign: true);
        using var coach = await LoginAsync(a.CoachEmail, "Coach");

        var players = await GetArrayAsync(coach, "/api/players");
        Assert.Contains(players, p => p.GetProperty("id").GetGuid() == a.PlayerId);
        Assert.DoesNotContain(players, p => p.GetProperty("id").GetGuid() == b.PlayerId);
        Assert.All(players, p => Assert.Equal(a.AcademyName, p.GetProperty("academyName").GetString()));

        var matches = await GetArrayAsync(coach, "/api/matches");
        Assert.Contains(matches, m => m.GetProperty("id").GetGuid() == a.MatchId);
        Assert.DoesNotContain(matches, m => m.GetProperty("id").GetGuid() == b.MatchId);

        Assert.Empty(await GetArrayAsync(coach, $"/api/matches?teamId={b.TeamId}"));

        var teams = await GetArrayAsync(coach, "/api/teams");
        Assert.All(teams, t => Assert.Equal(a.AcademyId, t.GetProperty("academyId").GetGuid()));

        var academies = await GetArrayAsync(coach, "/api/academies");
        Assert.Equal(a.AcademyId, Assert.Single(academies).GetProperty("id").GetGuid());

        var overview = await coach.GetFromJsonAsync<JsonElement>("/api/overview");
        Assert.Equal(1, overview.GetProperty("academyCount").GetInt32());
    }

    [Fact]
    public async Task Coach_Cannot_Read_Another_Academys_Records_By_Id()
    {
        var a = await SeedAcademyAsync();
        var b = await SeedAcademyAsync(foreign: true);
        using var coach = await LoginAsync(a.CoachEmail, "Coach");

        foreach (var url in DetailUrls(b))
        {
            var response = await coach.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{url} returned {(int)response.StatusCode}");
        }
    }

    [Fact]
    public async Task Coach_Can_Read_Their_Own_Academys_Records_By_Id()
    {
        var a = await SeedAcademyAsync();
        using var coach = await LoginAsync(a.CoachEmail, "Coach");

        foreach (var url in DetailUrls(a))
        {
            var response = await coach.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url} returned {(int)response.StatusCode}");
        }
    }

    [Fact]
    public async Task Coach_Cannot_Create_Change_Or_Delete_Another_Academys_Matches()
    {
        var a = await SeedAcademyAsync();
        var b = await SeedAcademyAsync(foreign: true);
        using var coach = await LoginAsync(a.CoachEmail, "Coach");

        var create = await coach.PostAsJsonAsync("/api/matches", MatchBody(b.TeamId));
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);

        var update = await coach.PutAsJsonAsync($"/api/matches/{b.MatchId}", MatchBody(b.TeamId));
        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);

        var moveOwnMatchAcross = await coach.PutAsJsonAsync($"/api/matches/{a.MatchId}", MatchBody(b.TeamId));
        Assert.Equal(HttpStatusCode.Forbidden, moveOwnMatchAcross.StatusCode);

        var statistics = await coach.PostAsJsonAsync($"/api/matches/{b.MatchId}/player-statistics", new { playerId = b.PlayerId, starts = true, minutesPlayed = 90, goals = 5, assists = 0, substitutions = 0 });
        Assert.Equal(HttpStatusCode.Forbidden, statistics.StatusCode);

        var delete = await coach.DeleteAsync($"/api/matches/{b.MatchId}");
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(b.TeamId, (await db.Matches.AsNoTracking().FirstAsync(m => m.Id == b.MatchId)).TeamId);
        Assert.Equal(a.TeamId, (await db.Matches.AsNoTracking().FirstAsync(m => m.Id == a.MatchId)).TeamId);
        Assert.Equal(1, (await db.PlayerMatchStatistics.AsNoTracking().SingleAsync(s => s.MatchId == b.MatchId)).MinutesPlayed);
    }

    [Fact]
    public async Task Coach_Can_Still_Create_Matches_For_Their_Own_Academy()
    {
        var a = await SeedAcademyAsync();
        using var coach = await LoginAsync(a.CoachEmail, "Coach");

        var create = await coach.PostAsJsonAsync("/api/matches", MatchBody(a.TeamId));

        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
    }

    [Fact]
    public async Task Administrator_Reads_The_Selected_Academy_But_Nothing_Outside_It()
    {
        var a = await SeedAcademyAsync();
        var b = await SeedAcademyAsync(foreign: true);
        using var admin = await LoginAsync(UniqueEmail(), "Administrator");
        admin.DefaultRequestHeaders.Add(OurAcademy.HeaderName, a.AcademyId.ToString());

        var players = await GetArrayAsync(admin, "/api/players");
        Assert.Contains(players, p => p.GetProperty("id").GetGuid() == a.PlayerId);
        Assert.DoesNotContain(players, p => p.GetProperty("id").GetGuid() == b.PlayerId);

        var matches = await GetArrayAsync(admin, "/api/matches");
        Assert.Contains(matches, m => m.GetProperty("id").GetGuid() == a.MatchId);
        Assert.DoesNotContain(matches, m => m.GetProperty("id").GetGuid() == b.MatchId);

        // The academy list is the switcher: administrators see every academy.
        var academies = await GetArrayAsync(admin, "/api/academies");
        Assert.Contains(academies, x => x.GetProperty("id").GetGuid() == a.AcademyId);
        Assert.Contains(academies, x => x.GetProperty("id").GetGuid() == b.AcademyId);

        foreach (var url in DetailUrls(a))
        {
            var response = await admin.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url} returned {(int)response.StatusCode}");
        }

        foreach (var url in DetailUrls(b))
        {
            var response = await admin.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{url} returned {(int)response.StatusCode}");
        }

        var foreignMatchDelete = await admin.DeleteAsync($"/api/matches/{b.MatchId}");
        Assert.Equal(HttpStatusCode.Forbidden, foreignMatchDelete.StatusCode);
    }

    [Fact]
    public async Task Administrator_Switching_Academy_Sees_The_Other_Academy_Instead()
    {
        var a = await SeedAcademyAsync();
        var b = await SeedAcademyAsync(foreign: true);
        using var admin = await LoginAsync(UniqueEmail(), "Administrator");
        admin.DefaultRequestHeaders.Add(OurAcademy.HeaderName, b.AcademyId.ToString());

        var players = await GetArrayAsync(admin, "/api/players");
        Assert.Contains(players, p => p.GetProperty("id").GetGuid() == b.PlayerId);
        Assert.DoesNotContain(players, p => p.GetProperty("id").GetGuid() == a.PlayerId);

        foreach (var url in DetailUrls(b))
        {
            var response = await admin.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url} returned {(int)response.StatusCode}");
        }

        foreach (var url in DetailUrls(a))
        {
            var response = await admin.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{url} returned {(int)response.StatusCode}");
        }
    }

    [Fact]
    public async Task Administrator_Selecting_An_Unknown_Academy_Gets_No_Data()
    {
        await SeedAcademyAsync();
        using var admin = await LoginAsync(UniqueEmail(), "Administrator");
        admin.DefaultRequestHeaders.Add(OurAcademy.HeaderName, Guid.NewGuid().ToString());

        var response = await admin.GetAsync("/api/academy");
        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Coach_Of_Another_Academy_Sees_Only_That_Academy()
    {
        var a = await SeedAcademyAsync();
        var b = await SeedAcademyAsync(foreign: true);
        using var otherCoach = await LoginAsync(b.CoachEmail, "Coach");

        // A coach cannot pick another academy: the header is ignored for coaches.
        otherCoach.DefaultRequestHeaders.Add(OurAcademy.HeaderName, a.AcademyId.ToString());

        foreach (var url in ListUrls.Concat(DetailUrls(b)))
        {
            var response = await otherCoach.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{url} returned {(int)response.StatusCode}");
        }

        foreach (var url in DetailUrls(a))
        {
            var response = await otherCoach.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{url} returned {(int)response.StatusCode}");
        }

        var players = await GetArrayAsync(otherCoach, "/api/players");
        Assert.DoesNotContain(players, p => p.GetProperty("id").GetGuid() == a.PlayerId);
    }

    [Fact]
    public async Task Coach_Login_Without_A_Coach_Record_Gets_No_Academy_Data()
    {
        var a = await SeedAcademyAsync();
        using var coach = await LoginAsync(UniqueEmail(), "Coach");

        foreach (var url in ListUrls.Concat(DetailUrls(a)))
        {
            var response = await coach.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{url} returned {(int)response.StatusCode}");
        }
    }

    [Fact]
    public async Task Coach_Login_Matching_Two_Coach_Records_Gets_No_Academy_Data()
    {
        var a = await SeedAcademyAsync();
        var b = await SeedAcademyAsync(foreign: true);

        // Legacy data the API now refuses: academy B's coach record differs from A's only by case.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var coachB = await db.Coaches.FirstAsync(c => c.Email == b.CoachEmail);
            coachB.Email = a.CoachEmail.ToUpperInvariant();
            await db.SaveChangesAsync();
        }

        using var coach = await LoginAsync(a.CoachEmail, "Coach");

        foreach (var url in ListUrls.Concat(DetailUrls(a)).Concat(DetailUrls(b)))
        {
            var response = await coach.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{url} returned {(int)response.StatusCode}");
        }

        using var training = await coach.GetAsync("/api/training/sessions");
        Assert.Equal(HttpStatusCode.Forbidden, training.StatusCode);
        using var player = await coach.GetAsync($"/api/players/{a.PlayerId}");
        Assert.Equal(HttpStatusCode.Forbidden, player.StatusCode);
        using var team = await coach.GetAsync($"/api/teams/{a.TeamId}");
        Assert.Equal(HttpStatusCode.Forbidden, team.StatusCode);
        using var assessments = await coach.GetAsync($"/api/players/{a.PlayerId}/assessments");
        Assert.Equal(HttpStatusCode.Forbidden, assessments.StatusCode);
    }

    [Fact]
    public async Task Login_Without_Coach_Role_Is_Not_Scoped_From_A_Matching_Coach_Record()
    {
        var a = await SeedAcademyAsync();
        using var viewer = await LoginAsync(a.CoachEmail, "Viewer");

        foreach (var url in ListUrls.Concat(DetailUrls(a)))
        {
            var response = await viewer.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.Forbidden, $"{url} returned {(int)response.StatusCode}");
        }
    }

    [Fact]
    public async Task Unknown_Ids_Return_Not_Found_For_A_Coach()
    {
        var a = await SeedAcademyAsync();
        using var coach = await LoginAsync(a.CoachEmail, "Coach");

        Assert.Equal(HttpStatusCode.NotFound, (await coach.GetAsync($"/api/players/{Guid.NewGuid()}/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await coach.GetAsync($"/api/matches/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await coach.GetAsync($"/api/attendance/team/{Guid.NewGuid()}")).StatusCode);
    }

    private static readonly string[] ListUrls =
    {
        "/api/overview",
        "/api/academies",
        "/api/players",
        "/api/teams",
        "/api/matches",
    };

    private static IEnumerable<string> DetailUrls(SeededAcademy academy) => new[]
    {
        $"/api/players/{academy.PlayerId}/profile",
        $"/api/players/{academy.PlayerId}/report",
        $"/api/players/{academy.PlayerId}/development-report",
        $"/api/players/{academy.PlayerId}/season-statistics",
        $"/api/attendance/player/{academy.PlayerId}",
        $"/api/attendance/team/{academy.TeamId}",
        $"/api/matches/{academy.MatchId}",
        $"/api/matches/{academy.MatchId}/player-statistics",
    };

    private static object MatchBody(Guid teamId) => new
    {
        teamId,
        opponent = $"Opponent-{Guid.NewGuid():N}",
        matchDate = DateTime.UtcNow.AddDays(7),
        competition = "League",
    };

    private async Task<HttpClient> LoginAsync(string email, string role)
    {
        await TestAccounts.CreateUserAsync(_factory, email, Password, role);

        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("token").GetString());
        return client;
    }

    private static async Task<JsonElement[]> GetArrayAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToArray();
    }

    // A coach, a team they coach, a player, a match with that player's statistics, and a training
    // session with recorded attendance, in this platform's academy or in a foreign academy row.
    private async Task<SeededAcademy> SeedAcademyAsync(bool foreign = false)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var academy = foreign ? await TestDatabase.AddForeignAcademyAsync(db) : await TestDatabase.OurAcademyAsync(db);
        var coach = new Coach { FirstName = "Coach", LastName = Guid.NewGuid().ToString("N"), Email = UniqueEmail(), Academy = academy };
        var team = new Team { Name = $"Team-{Guid.NewGuid():N}", AgeGroup = "U12", Academy = academy, Coach = coach, IsActive = true };
        var player = new Player { FirstName = "Player", LastName = Guid.NewGuid().ToString("N"), Academy = academy, Team = team, IsActive = true };
        var match = new Match { Team = team, Opponent = "Opponent", Competition = "League", MatchDate = DateTime.UtcNow.AddDays(-7) };
        var statistic = new PlayerMatchStatistic { Match = match, Player = player, MinutesPlayed = 1 };
        var session = new TrainingSession { Team = team, Coach = coach, SessionDate = DateTime.UtcNow.AddDays(-3), StartTime = TimeSpan.FromHours(17), DurationMinutes = 60, Focus = "Passing" };
        session.Attendance.Add(new TrainingAttendance { TrainingSession = session, Player = player, Status = AttendanceStatus.Present, RecordedAt = DateTime.UtcNow });

        db.Coaches.Add(coach);
        db.Teams.Add(team);
        db.Players.Add(player);
        db.Matches.Add(match);
        db.PlayerMatchStatistics.Add(statistic);
        db.TrainingSessions.Add(session);
        await db.SaveChangesAsync();

        return new SeededAcademy(academy.Id, academy.Name, coach.Email, team.Id, player.Id, match.Id);
    }

    private static string UniqueEmail() => $"academy-auth-{Guid.NewGuid():N}@example.com";

    private sealed record SeededAcademy(Guid AcademyId, string AcademyName, string CoachEmail, Guid TeamId, Guid PlayerId, Guid MatchId);
}
