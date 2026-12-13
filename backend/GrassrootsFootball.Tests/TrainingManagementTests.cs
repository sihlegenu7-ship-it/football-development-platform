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

public class TrainingManagementTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public TrainingManagementTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public async Task Training_Endpoints_Require_Authentication()
    {
        using var client = _factory.CreateClient();
        var id = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/training/sessions")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/training/sessions/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/training/sessions", ValidSession(id))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PutAsJsonAsync($"/api/training/sessions/{id}", ValidSessionUpdate())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/training/{id}/attendance")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/training/attendance", new { sessionId = id, playerId = id, status = "Present" })).StatusCode);
    }

    [Fact]
    public async Task Coach_Can_Create_And_View_Session_For_Own_Team()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id);
        var focus = Placeholder("Focus");

        using var client = AuthorizedClient(coachUser.Token);

        var response = await client.PostAsJsonAsync("/api/training/sessions", new
        {
            teamId = team.Id,
            sessionDate = DateTime.UtcNow.Date.AddDays(1),
            startTime = "01:30:00",
            durationMinutes = 1,
            focus,
            notes = Placeholder("Notes"),
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.NotNull(created);
        Assert.Equal(team.Id, created!.TeamId);
        Assert.Equal(coach.Id, created.CoachId);
        Assert.Equal(focus, created.Focus);
        Assert.Equal("01:30", created.StartTime);
        Assert.Equal($"/api/training/sessions/{created.Id}", response.Headers.Location?.OriginalString);

        var fetched = await client.GetFromJsonAsync<SessionResponse>($"/api/training/sessions/{created.Id}");
        Assert.Equal(focus, fetched!.Focus);
        Assert.Equal(team.Name, fetched.TeamName);
    }

    [Fact]
    public async Task Create_Session_Returns_Field_Errors_For_Invalid_Details()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var team = await SeedTeamAsync(academy.Id, coachId: null);

        using var client = AuthorizedClient(admin.Token);

        var response = await client.PostAsJsonAsync("/api/training/sessions", new
        {
            teamId = team.Id,
            startTime = "25:00:00",
            durationMinutes = 0,
            focus = "",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await ReadErrorsAsync(response);
        Assert.Contains("sessionDate", errors);
        Assert.Contains("startTime", errors);
        Assert.Contains("durationMinutes", errors);
        Assert.Contains("focus", errors);
    }

    [Fact]
    public async Task Create_Session_Validates_Team_And_Coach_References()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var team = await SeedTeamAsync(academy.Id, coachId: null);
        var inactiveTeam = await SeedTeamAsync(academy.Id, coachId: null, isActive: false);
        var otherAcademyCoach = await SeedCoachAsync((await SeedForeignAcademyAsync()).Id, PlaceholderEmail());
        var sameAcademyCoach = await SeedCoachAsync(academy.Id, PlaceholderEmail());

        using var client = AuthorizedClient(admin.Token);

        var missingTeam = await client.PostAsJsonAsync("/api/training/sessions", ValidSession(Guid.Empty));
        Assert.Equal(HttpStatusCode.BadRequest, missingTeam.StatusCode);
        Assert.Contains("teamId", await ReadErrorsAsync(missingTeam));

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/training/sessions", ValidSession(Guid.NewGuid()))).StatusCode);

        var inactive = await client.PostAsJsonAsync("/api/training/sessions", ValidSession(inactiveTeam.Id));
        Assert.Equal(HttpStatusCode.BadRequest, inactive.StatusCode);
        Assert.Contains("teamId", await ReadErrorsAsync(inactive));

        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/training/sessions", ValidSession(team.Id, Guid.NewGuid()))).StatusCode);

        var crossAcademyCoach = await client.PostAsJsonAsync("/api/training/sessions", ValidSession(team.Id, otherAcademyCoach.Id));
        Assert.Equal(HttpStatusCode.BadRequest, crossAcademyCoach.StatusCode);
        Assert.Contains("coachId", await ReadErrorsAsync(crossAcademyCoach));

        var withCoach = await client.PostAsJsonAsync("/api/training/sessions", ValidSession(team.Id, sameAcademyCoach.Id));
        Assert.Equal(HttpStatusCode.Created, withCoach.StatusCode);
        Assert.Equal(sameAcademyCoach.Id, (await withCoach.Content.ReadFromJsonAsync<SessionResponse>())!.CoachId);

        var withoutCoach = await client.PostAsJsonAsync("/api/training/sessions", ValidSession(team.Id));
        Assert.Equal(HttpStatusCode.Created, withoutCoach.StatusCode);
        Assert.Null((await withoutCoach.Content.ReadFromJsonAsync<SessionResponse>())!.CoachId);
    }

    [Fact]
    public async Task Coach_Cannot_Create_Sessions_For_Teams_They_Do_Not_Coach()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        await SeedCoachAsync(academy.Id, coachUser.Email);
        var otherCoachTeam = await SeedTeamAsync(academy.Id, (await SeedCoachAsync(academy.Id, PlaceholderEmail())).Id);
        var otherAcademyTeam = await SeedTeamAsync((await SeedForeignAcademyAsync()).Id, coachId: null);

        var noRecordUser = await RegisterAndLoginAsync("Coach");

        using var client = AuthorizedClient(coachUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/training/sessions", ValidSession(otherCoachTeam.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/training/sessions", ValidSession(otherAcademyTeam.Id))).StatusCode);

        using var noRecordClient = AuthorizedClient(noRecordUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, (await noRecordClient.PostAsJsonAsync("/api/training/sessions", ValidSession(otherCoachTeam.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await noRecordClient.GetAsync("/api/training/sessions")).StatusCode);
    }

    [Fact]
    public async Task Coach_Can_Update_Own_Session_Without_Changing_Team_Or_Attendance()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id);
        var player = await SeedPlayerAsync(academy.Id, team.Id);
        var session = await SeedSessionAsync(team.Id, coach.Id);
        await SeedAttendanceAsync(session.Id, player.Id, AttendanceStatus.Present);
        var updatedFocus = Placeholder("Focus");

        using var client = AuthorizedClient(coachUser.Token);

        var response = await client.PutAsJsonAsync($"/api/training/sessions/{session.Id}", new
        {
            sessionDate = DateTime.UtcNow.Date.AddDays(2),
            startTime = "02:15:00",
            durationMinutes = 2,
            focus = updatedFocus,
            notes = (string?)null,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<SessionResponse>();
        Assert.Equal(updatedFocus, updated!.Focus);
        Assert.Equal("02:15", updated.StartTime);
        Assert.Equal(2, updated.DurationMinutes);
        Assert.Null(updated.Notes);
        Assert.Equal(team.Id, updated.TeamId);
        Assert.Equal(coach.Id, updated.CoachId);
        Assert.Equal(1, updated.TotalPlayers);

        var rows = await client.GetFromJsonAsync<List<AttendanceRow>>($"/api/training/{session.Id}/attendance");
        Assert.Contains(rows!, r => r.PlayerId == player.Id && r.Status == "Present");
    }

    [Fact]
    public async Task Update_Session_Validates_And_Enforces_Access()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var ownSession = await SeedSessionAsync((await SeedTeamAsync(academy.Id, coach.Id)).Id, coach.Id);
        var otherCoach = await SeedCoachAsync(academy.Id, PlaceholderEmail());
        var otherSession = await SeedSessionAsync((await SeedTeamAsync(academy.Id, otherCoach.Id)).Id, otherCoach.Id);
        var otherAcademyCoach = await SeedCoachAsync((await SeedForeignAcademyAsync()).Id, PlaceholderEmail());

        using var client = AuthorizedClient(coachUser.Token);

        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync($"/api/training/sessions/{Guid.NewGuid()}", ValidSessionUpdate())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync($"/api/training/sessions/{otherSession.Id}", ValidSessionUpdate())).StatusCode);

        var invalid = await client.PutAsJsonAsync($"/api/training/sessions/{ownSession.Id}", new { sessionDate = DateTime.UtcNow.Date, startTime = "01:00:00", durationMinutes = -5, focus = Placeholder("Focus") });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("durationMinutes", await ReadErrorsAsync(invalid));

        var crossAcademyCoach = await client.PutAsJsonAsync($"/api/training/sessions/{ownSession.Id}", new { sessionDate = DateTime.UtcNow.Date, startTime = "01:00:00", durationMinutes = 1, focus = Placeholder("Focus"), coachId = otherAcademyCoach.Id });
        Assert.Equal(HttpStatusCode.BadRequest, crossAcademyCoach.StatusCode);

        var stored = await LoadSessionAsync(otherSession.Id);
        Assert.Equal(otherSession.Focus, stored.Focus);
    }

    [Fact]
    public async Task Coach_Can_Record_And_Update_Attendance_For_Own_Session()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id);
        var player = await SeedPlayerAsync(academy.Id, team.Id);
        var session = await SeedSessionAsync(team.Id, coach.Id);
        var note = Placeholder("Note");

        using var client = AuthorizedClient(coachUser.Token);

        var record = await client.PostAsJsonAsync("/api/training/attendance", new { sessionId = session.Id, playerId = player.Id, status = "absent", notes = note });
        Assert.Equal(HttpStatusCode.OK, record.StatusCode);
        var recorded = await record.Content.ReadFromJsonAsync<AttendanceRecordResponse>();
        Assert.Equal("Absent", recorded!.Status);
        Assert.Equal(note, recorded.Notes);

        var correct = await client.PostAsJsonAsync("/api/training/attendance", new { sessionId = session.Id, playerId = player.Id, status = "Excused" });
        Assert.Equal(HttpStatusCode.OK, correct.StatusCode);

        var rows = await client.GetFromJsonAsync<List<AttendanceRow>>($"/api/training/{session.Id}/attendance");
        var row = Assert.Single(rows!);
        Assert.Equal("Excused", row.Status);
        Assert.Null(row.Notes);

        var summary = await client.GetFromJsonAsync<SessionResponse>($"/api/training/sessions/{session.Id}");
        Assert.Equal(1, summary!.TotalPlayers);
        Assert.Equal(0, summary.AttendanceRate);
    }

    [Fact]
    public async Task Record_Attendance_Validates_Input_And_Player_Membership()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var team = await SeedTeamAsync(academy.Id, coachId: null);
        var otherTeam = await SeedTeamAsync(academy.Id, coachId: null);
        var player = await SeedPlayerAsync(academy.Id, team.Id);
        var otherTeamPlayer = await SeedPlayerAsync(academy.Id, otherTeam.Id);
        var inactivePlayer = await SeedPlayerAsync(academy.Id, team.Id, isActive: false);
        var session = await SeedSessionAsync(team.Id, coachId: null);

        using var client = AuthorizedClient(admin.Token);

        async Task<HttpResponseMessage> Record(object body) => await client.PostAsJsonAsync("/api/training/attendance", body);

        var emptyIds = await Record(new { sessionId = Guid.Empty, playerId = Guid.Empty, status = "Present" });
        Assert.Equal(HttpStatusCode.BadRequest, emptyIds.StatusCode);
        var emptyIdErrors = await ReadErrorsAsync(emptyIds);
        Assert.Contains("sessionId", emptyIdErrors);
        Assert.Contains("playerId", emptyIdErrors);

        var badStatus = await Record(new { sessionId = session.Id, playerId = player.Id, status = "Late" });
        Assert.Equal(HttpStatusCode.BadRequest, badStatus.StatusCode);
        Assert.Contains("status", await ReadErrorsAsync(badStatus));

        var longNotes = await Record(new { sessionId = session.Id, playerId = player.Id, status = "Present", notes = new string('x', TrainingManagementRules.AttendanceNotesMaxLength + 1) });
        Assert.Equal(HttpStatusCode.BadRequest, longNotes.StatusCode);
        Assert.Contains("notes", await ReadErrorsAsync(longNotes));

        Assert.Equal(HttpStatusCode.NotFound, (await Record(new { sessionId = Guid.NewGuid(), playerId = player.Id, status = "Present" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Record(new { sessionId = session.Id, playerId = Guid.NewGuid(), status = "Present" })).StatusCode);

        var wrongTeam = await Record(new { sessionId = session.Id, playerId = otherTeamPlayer.Id, status = "Present" });
        Assert.Equal(HttpStatusCode.BadRequest, wrongTeam.StatusCode);
        Assert.Contains("playerId", await ReadErrorsAsync(wrongTeam));

        Assert.Equal(HttpStatusCode.BadRequest, (await Record(new { sessionId = session.Id, playerId = inactivePlayer.Id, status = "Present" })).StatusCode);

        Assert.Empty(await client.GetFromJsonAsync<List<AttendanceRow>>($"/api/training/{session.Id}/attendance") ?? new());
    }

    [Fact]
    public async Task Coach_Cannot_Record_Or_View_Attendance_Outside_Their_Access()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        await SeedCoachAsync(academy.Id, coachUser.Email);
        var otherCoach = await SeedCoachAsync(academy.Id, PlaceholderEmail());
        var sameAcademyTeam = await SeedTeamAsync(academy.Id, otherCoach.Id);
        var sameAcademyPlayer = await SeedPlayerAsync(academy.Id, sameAcademyTeam.Id);
        var sameAcademySession = await SeedSessionAsync(sameAcademyTeam.Id, otherCoach.Id);

        var otherAcademy = await SeedForeignAcademyAsync();
        var otherAcademyTeam = await SeedTeamAsync(otherAcademy.Id, coachId: null);
        var otherAcademySession = await SeedSessionAsync(otherAcademyTeam.Id, coachId: null);

        using var client = AuthorizedClient(coachUser.Token);

        var record = await client.PostAsJsonAsync("/api/training/attendance", new { sessionId = sameAcademySession.Id, playerId = sameAcademyPlayer.Id, status = "Present" });
        Assert.Equal(HttpStatusCode.Forbidden, record.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/training/{sameAcademySession.Id}/attendance")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/training/{otherAcademySession.Id}/attendance")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/training/sessions/{otherAcademySession.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/training/{Guid.NewGuid()}/attendance")).StatusCode);
    }

    [Fact]
    public async Task Attendance_History_Survives_Player_Moving_Teams()
    {
        var admin = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var originalTeam = await SeedTeamAsync(academy.Id, coachId: null);
        var newTeam = await SeedTeamAsync(academy.Id, coachId: null);
        var player = await SeedPlayerAsync(academy.Id, originalTeam.Id);
        var pastSession = await SeedSessionAsync(originalTeam.Id, coachId: null);
        var laterSession = await SeedSessionAsync(originalTeam.Id, coachId: null);
        await SeedAttendanceAsync(pastSession.Id, player.Id, AttendanceStatus.Present);

        using var client = AuthorizedClient(admin.Token);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync($"/api/players/{player.Id}/team", new { teamId = newTeam.Id })).StatusCode);

        var history = await client.GetFromJsonAsync<List<AttendanceRow>>($"/api/training/{pastSession.Id}/attendance");
        Assert.Contains(history!, r => r.PlayerId == player.Id && r.Status == "Present");

        var correction = await client.PostAsJsonAsync("/api/training/attendance", new { sessionId = pastSession.Id, playerId = player.Id, status = "Excused" });
        Assert.Equal(HttpStatusCode.OK, correction.StatusCode);

        var newRecordOnOldTeam = await client.PostAsJsonAsync("/api/training/attendance", new { sessionId = laterSession.Id, playerId = player.Id, status = "Present" });
        Assert.Equal(HttpStatusCode.BadRequest, newRecordOnOldTeam.StatusCode);

        var playerSummary = await client.GetFromJsonAsync<JsonElement>($"/api/attendance/player/{player.Id}");
        Assert.Equal(1, playerSummary.GetProperty("totalRecords").GetInt32());
    }

    [Fact]
    public async Task Session_List_Is_Scoped_To_Coach_Academy_And_Filters_By_Team()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        var academy = await SeedAcademyAsync();
        var coach = await SeedCoachAsync(academy.Id, coachUser.Email);
        var ownTeam = await SeedTeamAsync(academy.Id, coach.Id);
        var sameAcademyTeam = await SeedTeamAsync(academy.Id, coachId: null);
        var ownSession = await SeedSessionAsync(ownTeam.Id, coach.Id);
        var sameAcademySession = await SeedSessionAsync(sameAcademyTeam.Id, coachId: null);
        var otherAcademySession = await SeedSessionAsync((await SeedTeamAsync((await SeedForeignAcademyAsync()).Id, coachId: null)).Id, coachId: null);

        using var coachClient = AuthorizedClient(coachUser.Token);
        var coachList = await coachClient.GetFromJsonAsync<List<SessionResponse>>("/api/training/sessions");
        Assert.Contains(coachList!, s => s.Id == ownSession.Id);
        Assert.Contains(coachList!, s => s.Id == sameAcademySession.Id);
        Assert.DoesNotContain(coachList!, s => s.Id == otherAcademySession.Id);

        var filtered = await coachClient.GetFromJsonAsync<List<SessionResponse>>($"/api/training/sessions?teamId={ownTeam.Id}");
        Assert.All(filtered!, s => Assert.Equal(ownTeam.Id, s.TeamId));
        Assert.Contains(filtered!, s => s.Id == ownSession.Id);

        var admin = await RegisterAndLoginAsync("Administrator");
        using var adminClient = AuthorizedClient(admin.Token);
        var adminList = await adminClient.GetFromJsonAsync<List<SessionResponse>>("/api/training/sessions");
        Assert.Contains(adminList!, s => s.Id == ownSession.Id);
        Assert.Contains(adminList!, s => s.Id == sameAcademySession.Id);
        Assert.DoesNotContain(adminList!, s => s.Id == otherAcademySession.Id);
    }

    private static object ValidSession(Guid teamId, Guid? coachId = null) => new
    {
        teamId,
        coachId,
        sessionDate = DateTime.UtcNow.Date,
        startTime = "01:00:00",
        durationMinutes = 1,
        focus = Placeholder("Focus"),
    };

    private static object ValidSessionUpdate() => new
    {
        sessionDate = DateTime.UtcNow.Date,
        startTime = "01:00:00",
        durationMinutes = 1,
        focus = Placeholder("Focus"),
    };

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

    private async Task<Player> SeedPlayerAsync(Guid academyId, Guid teamId, bool isActive = true)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var player = new Player
        {
            FirstName = Placeholder("First"),
            LastName = Placeholder("Last"),
            Academy = await db.Academies.FirstAsync(a => a.Id == academyId),
            Team = await db.Teams.FirstAsync(t => t.Id == teamId),
            IsActive = isActive,
        };
        db.Players.Add(player);
        await db.SaveChangesAsync();
        return player;
    }

    private async Task<TrainingSession> SeedSessionAsync(Guid teamId, Guid? coachId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var session = new TrainingSession
        {
            Team = await db.Teams.FirstAsync(t => t.Id == teamId),
            Coach = coachId.HasValue ? await db.Coaches.FirstAsync(c => c.Id == coachId.Value) : null,
            SessionDate = DateTime.UtcNow.Date.AddDays(-1),
            StartTime = TimeSpan.FromHours(1),
            DurationMinutes = 1,
            Focus = Placeholder("Focus"),
        };
        db.TrainingSessions.Add(session);
        await db.SaveChangesAsync();
        return session;
    }

    private async Task SeedAttendanceAsync(Guid sessionId, Guid playerId, AttendanceStatus status)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        db.TrainingAttendances.Add(new TrainingAttendance
        {
            TrainingSession = await db.TrainingSessions.FirstAsync(s => s.Id == sessionId),
            Player = await db.Players.FirstAsync(p => p.Id == playerId),
            Status = status,
            RecordedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    private async Task<TrainingSession> LoadSessionAsync(Guid sessionId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.TrainingSessions.AsNoTracking().FirstAsync(s => s.Id == sessionId);
    }

    private sealed class LoginResponse
    {
        public string Token { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
    }

    private sealed class SessionResponse
    {
        public Guid Id { get; set; }
        public Guid TeamId { get; set; }
        public string TeamName { get; set; } = string.Empty;
        public Guid? CoachId { get; set; }
        public string StartTime { get; set; } = string.Empty;
        public int DurationMinutes { get; set; }
        public string Focus { get; set; } = string.Empty;
        public string? Notes { get; set; }
        public double AttendanceRate { get; set; }
        public int TotalPlayers { get; set; }
    }

    private sealed class AttendanceRow
    {
        public Guid PlayerId { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? Notes { get; set; }
    }

    private sealed class AttendanceRecordResponse
    {
        public string Status { get; set; } = string.Empty;
        public string? Notes { get; set; }
    }
}
