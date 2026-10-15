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

// Regression coverage for the first-attendance crash: recording a player's first attendance
// for a session returned HTTP 500 (DbUpdateConcurrencyException) because TrainingAttendance
// assigns its own Guid key, so EF Core treated the row discovered through the session's
// Attendance navigation as an existing row and issued an UPDATE that matched nothing.
public class TrainingAttendanceRegressionTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public TrainingAttendanceRegressionTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public async Task Original_Navigation_Only_Add_Fails_On_First_Attendance()
    {
        var (sessionId, playerId) = await SeedSessionWithPlayerAsync();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        // Same steps as the original POST /api/training/attendance implementation on main.
        var session = await db.TrainingSessions
            .Include(ts => ts.Attendance)
            .FirstAsync(ts => ts.Id == sessionId);
        var player = await db.Players.FindAsync(playerId);
        session.Attendance.Add(new TrainingAttendance
        {
            Player = player!,
            Status = AttendanceStatus.Present,
            RecordedAt = DateTime.UtcNow,
        });

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db.SaveChangesAsync());
        Assert.Equal(0, await CountAttendanceAsync(sessionId));
    }

    [Fact]
    public async Task RecordAttendance_With_Explicit_Add_Persists_First_Attendance()
    {
        var (sessionId, playerId) = await SeedSessionWithPlayerAsync();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var session = await db.TrainingSessions.Include(ts => ts.Attendance).FirstAsync(ts => ts.Id == sessionId);
            var player = await db.Players.FirstAsync(p => p.Id == playerId);

            var record = session.RecordAttendance(player, AttendanceStatus.Present, null, DateTime.UtcNow);
            db.TrainingAttendances.Add(record);

            await db.SaveChangesAsync();
        }

        Assert.Equal(1, await CountAttendanceAsync(sessionId));
    }

    [Fact]
    public async Task First_Attendance_Through_Api_Is_Persisted_And_Then_Corrected_In_Place()
    {
        var (sessionId, playerId) = await SeedSessionWithPlayerAsync();
        var admin = await RegisterAndLoginAsync();

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", admin);

        var first = await client.PostAsJsonAsync("/api/training/attendance", new { sessionId, playerId, status = "Present" });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(1, await CountAttendanceAsync(sessionId));

        var correction = await client.PostAsJsonAsync("/api/training/attendance", new { sessionId, playerId, status = "Absent" });
        Assert.Equal(HttpStatusCode.OK, correction.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var stored = await db.TrainingAttendances.AsNoTracking().SingleAsync(a => a.TrainingSessionId == sessionId);
        Assert.Equal(playerId, stored.PlayerId);
        Assert.Equal(AttendanceStatus.Absent, stored.Status);
    }

    private static string Placeholder(string label) => $"{label}-{Guid.NewGuid():N}";

    private async Task<(Guid SessionId, Guid PlayerId)> SeedSessionWithPlayerAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var academy = new Academy { Name = Placeholder("Academy"), IsActive = true };
        var team = new Team { Name = Placeholder("Team"), AgeGroup = Placeholder("Age"), Academy = academy, IsActive = true };
        var player = new Player { FirstName = Placeholder("First"), LastName = Placeholder("Last"), Academy = academy, Team = team, IsActive = true };
        var session = new TrainingSession
        {
            Team = team,
            SessionDate = DateTime.UtcNow.Date,
            StartTime = TimeSpan.FromHours(1),
            DurationMinutes = 1,
            Focus = Placeholder("Focus"),
        };

        db.AddRange(academy, team, player, session);
        await db.SaveChangesAsync();
        return (session.Id, player.Id);
    }

    private async Task<int> CountAttendanceAsync(Guid sessionId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.TrainingAttendances.CountAsync(a => a.TrainingSessionId == sessionId);
    }

    private async Task<string> RegisterAndLoginAsync()
    {
        using var client = _factory.CreateClient();
        var email = $"user-{Guid.NewGuid():N}@example.com";
        var password = $"Pw{Guid.NewGuid():N}!A1";

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/auth/register", new { Email = email, Password = password, Role = "Administrator" })).StatusCode);
        var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var body = await login.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        return body!["token"].ToString()!;
    }
}
