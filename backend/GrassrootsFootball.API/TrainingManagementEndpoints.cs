using System.Globalization;
using System.Security.Claims;
using GrassrootsFootball.Domain.Entities;
using GrassrootsFootball.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GrassrootsFootball.API;

public static class TrainingManagementEndpoints
{
    private static readonly string[] StartTimeFormats = { @"hh\:mm", @"hh\:mm\:ss" };

    public static IEndpointRouteBuilder MapTrainingManagementEndpoints(this IEndpointRouteBuilder app)
    {
        var training = app.MapGroup("/api/training")
            .RequireAuthorization(policy => policy.RequireRole("Administrator", "Coach"));

        training.MapGet("/sessions", ListSessionsAsync).WithName("ListTrainingSessions");
        training.MapGet("/sessions/{sessionId:guid}", GetSessionAsync).WithName("GetTrainingSession");
        training.MapPost("/sessions", CreateSessionAsync).WithName("CreateTrainingSession");
        training.MapPut("/sessions/{sessionId:guid}", UpdateSessionAsync).WithName("UpdateTrainingSession");
        training.MapGet("/{sessionId:guid}/attendance", GetAttendanceAsync).WithName("GetTrainingAttendance");
        training.MapPost("/attendance", RecordAttendanceAsync).WithName("RecordTrainingAttendance");

        return app;
    }

    private static async Task<IResult> ListSessionsAsync(ApplicationDbContext db, HttpContext httpContext, Guid? teamId)
    {
        var manager = await ResolveManagerAsync(httpContext, db);
        if (manager is null)
        {
            return Results.Forbid();
        }

        var academyId = manager.AcademyId;
        var query = SessionsWithDetails(db).Where(ts => ts.Team.AcademyId == academyId);

        if (teamId.HasValue)
        {
            query = query.Where(ts => ts.TeamId == teamId.Value);
        }

        var sessions = await query
            .OrderByDescending(ts => ts.SessionDate)
            .ToListAsync();

        return Results.Ok(sessions.Select(MapSession));
    }

    private static async Task<IResult> GetSessionAsync(Guid sessionId, ApplicationDbContext db, HttpContext httpContext)
    {
        var session = await SessionsWithDetails(db).FirstOrDefaultAsync(ts => ts.Id == sessionId);
        if (session is null)
        {
            return SessionNotFound();
        }

        var manager = await ResolveManagerAsync(httpContext, db);
        if (manager is null || !manager.CanViewAcademy(session.Team.AcademyId))
        {
            return Results.Forbid();
        }

        return Results.Ok(MapSession(session));
    }

    private static async Task<IResult> CreateSessionAsync(CreateTrainingSessionRequest request, ApplicationDbContext db, HttpContext httpContext)
    {
        var errors = ValidateSessionRequest(request.SessionDate, request.StartTime, request.DurationMinutes, request.Focus, request.Notes, out var startTime);
        if (!request.TeamId.HasValue || request.TeamId.Value == Guid.Empty)
        {
            errors["teamId"] = new[] { "Team is required." };
        }

        if (errors.Count > 0)
        {
            return ValidationFailed(errors);
        }

        var manager = await ResolveManagerAsync(httpContext, db);
        if (manager is null)
        {
            return Results.Forbid();
        }

        var team = await db.Teams.FirstOrDefaultAsync(t => t.Id == request.TeamId!.Value);
        if (team is null)
        {
            return Results.NotFound(new { message = "Team was not found." });
        }

        if (!manager.CanManageTeam(team))
        {
            return Results.Forbid();
        }

        var creationError = TrainingManagementRules.ValidateSessionCreation(team);
        if (creationError is not null)
        {
            return ValidationFailed("teamId", creationError);
        }

        var session = new TrainingSession
        {
            Team = team,
            SessionDate = request.SessionDate!.Value,
            StartTime = startTime,
            DurationMinutes = request.DurationMinutes!.Value,
            Focus = request.Focus!.Trim(),
            Notes = TrimToNull(request.Notes),
            CreatedAt = DateTime.UtcNow,
        };

        if (request.CoachId.HasValue && request.CoachId.Value != Guid.Empty)
        {
            var coachResult = await ResolveSessionCoachAsync(db, team, request.CoachId.Value);
            if (coachResult.Error is not null)
            {
                return coachResult.Error;
            }

            session.Coach = coachResult.Coach;
        }
        else if (!manager.IsAdministrator)
        {
            session.Coach = await db.Coaches.FirstAsync(c => c.Id == manager.Coach!.Id);
        }

        db.TrainingSessions.Add(session);
        await db.SaveChangesAsync();

        return Results.Created($"/api/training/sessions/{session.Id}", MapSession(session));
    }

    private static async Task<IResult> UpdateSessionAsync(Guid sessionId, UpdateTrainingSessionRequest request, ApplicationDbContext db, HttpContext httpContext)
    {
        var errors = ValidateSessionRequest(request.SessionDate, request.StartTime, request.DurationMinutes, request.Focus, request.Notes, out var startTime);
        if (errors.Count > 0)
        {
            return ValidationFailed(errors);
        }

        var session = await SessionsWithDetails(db).FirstOrDefaultAsync(ts => ts.Id == sessionId);
        if (session is null)
        {
            return SessionNotFound();
        }

        var manager = await ResolveManagerAsync(httpContext, db);
        if (manager is null || !manager.CanManageTeam(session.Team))
        {
            return Results.Forbid();
        }

        // The team is fixed after creation so recorded attendance stays tied to the right squad.
        // An omitted coach leaves the current assignment unchanged.
        if (request.CoachId.HasValue && request.CoachId.Value != Guid.Empty)
        {
            var coachResult = await ResolveSessionCoachAsync(db, session.Team, request.CoachId.Value);
            if (coachResult.Error is not null)
            {
                return coachResult.Error;
            }

            session.Coach = coachResult.Coach;
        }

        session.SessionDate = request.SessionDate!.Value;
        session.StartTime = startTime;
        session.DurationMinutes = request.DurationMinutes!.Value;
        session.Focus = request.Focus!.Trim();
        session.Notes = TrimToNull(request.Notes);

        await db.SaveChangesAsync();

        return Results.Ok(MapSession(session));
    }

    private static async Task<IResult> GetAttendanceAsync(Guid sessionId, ApplicationDbContext db, HttpContext httpContext)
    {
        var session = await db.TrainingSessions
            .Include(ts => ts.Team)
            .Include(ts => ts.Attendance)
            .ThenInclude(a => a.Player)
            .FirstOrDefaultAsync(ts => ts.Id == sessionId);

        if (session is null)
        {
            return SessionNotFound();
        }

        var manager = await ResolveManagerAsync(httpContext, db);
        if (manager is null || !manager.CanViewAcademy(session.Team.AcademyId))
        {
            return Results.Forbid();
        }

        var rows = session.Attendance
            .OrderBy(a => a.Player.LastName)
            .ThenBy(a => a.Player.FirstName)
            .Select(a => new
            {
                id = a.Id,
                playerId = a.PlayerId,
                playerName = $"{a.Player.FirstName} {a.Player.LastName}",
                status = a.Status.ToString(),
                notes = a.Notes,
            });

        return Results.Ok(rows);
    }

    private static async Task<IResult> RecordAttendanceAsync(RecordAttendanceRequest request, ApplicationDbContext db, HttpContext httpContext)
    {
        var errors = new Dictionary<string, string[]>();

        if (!request.SessionId.HasValue || request.SessionId.Value == Guid.Empty)
        {
            errors["sessionId"] = new[] { "Training session is required." };
        }

        if (!request.PlayerId.HasValue || request.PlayerId.Value == Guid.Empty)
        {
            errors["playerId"] = new[] { "Player is required." };
        }

        if (!TrainingManagementRules.TryParseAttendanceStatus(request.Status, out var status))
        {
            errors["status"] = new[] { "Status must be Present, Absent, or Excused." };
        }

        if (request.Notes is not null && request.Notes.Trim().Length > TrainingManagementRules.AttendanceNotesMaxLength)
        {
            errors["notes"] = new[] { $"Notes cannot be longer than {TrainingManagementRules.AttendanceNotesMaxLength} characters." };
        }

        if (errors.Count > 0)
        {
            return ValidationFailed(errors);
        }

        var session = await db.TrainingSessions
            .Include(ts => ts.Team)
            .Include(ts => ts.Attendance)
            .FirstOrDefaultAsync(ts => ts.Id == request.SessionId!.Value);

        if (session is null)
        {
            return SessionNotFound();
        }

        var player = await db.Players.FirstOrDefaultAsync(p => p.Id == request.PlayerId!.Value);
        if (player is null)
        {
            return Results.NotFound(new { message = "Player was not found." });
        }

        var manager = await ResolveManagerAsync(httpContext, db);
        if (manager is null || !manager.CanManageTeam(session.Team))
        {
            return Results.Forbid();
        }

        var isNewRecord = session.Attendance.All(a => a.PlayerId != player.Id);
        if (isNewRecord)
        {
            var attendanceError = TrainingManagementRules.ValidateNewAttendance(session, player);
            if (attendanceError is not null)
            {
                return ValidationFailed("playerId", attendanceError);
            }
        }

        var record = session.RecordAttendance(player, status, TrimToNull(request.Notes), DateTime.UtcNow);
        if (isNewRecord)
        {
            // The entity generates its own Id, so EF would otherwise treat the new row as an update.
            db.TrainingAttendances.Add(record);
        }

        await db.SaveChangesAsync();

        return Results.Ok(new
        {
            id = record.Id,
            sessionId = session.Id,
            playerId = player.Id,
            status = record.Status.ToString(),
            notes = record.Notes,
            recordedAt = record.RecordedAt,
        });
    }

    private static IQueryable<TrainingSession> SessionsWithDetails(ApplicationDbContext db)
    {
        return db.TrainingSessions
            .Include(ts => ts.Team)
            .Include(ts => ts.Coach)
            .Include(ts => ts.Attendance);
    }

    private static Dictionary<string, string[]> ValidateSessionRequest(
        DateTime? sessionDate,
        string? startTimeText,
        int? durationMinutes,
        string? focus,
        string? notes,
        out TimeSpan startTime)
    {
        var startTimeParsed = TimeSpan.TryParseExact(startTimeText?.Trim(), StartTimeFormats, CultureInfo.InvariantCulture, out startTime);

        var errors = new Dictionary<string, string[]>(TrainingManagementRules.ValidateSessionDetails(
            sessionDate ?? default,
            startTimeParsed ? startTime : TimeSpan.Zero,
            durationMinutes ?? 0,
            focus,
            notes));

        if (!startTimeParsed)
        {
            errors["startTime"] = new[] { "Start time is required in HH:mm format (00:00 to 23:59)." };
        }

        return errors;
    }

    private static async Task<(Coach? Coach, IResult? Error)> ResolveSessionCoachAsync(ApplicationDbContext db, Team team, Guid coachId)
    {
        var coach = await db.Coaches.FirstOrDefaultAsync(c => c.Id == coachId);
        if (coach is null)
        {
            return (null, Results.NotFound(new { message = "Coach was not found." }));
        }

        var coachError = TrainingManagementRules.ValidateSessionCoach(team, coach);
        return coachError is null ? (coach, null) : (null, ValidationFailed("coachId", coachError));
    }

    private static async Task<TrainingManager?> ResolveManagerAsync(HttpContext httpContext, ApplicationDbContext db)
    {
        var ourAcademyId = await httpContext.RequestServices.GetRequiredService<OurAcademy>().GetIdAsync();
        if (ourAcademyId is null)
        {
            return null;
        }

        if (httpContext.User.IsInRole("Administrator"))
        {
            return new TrainingManager(true, null, ourAcademyId.Value);
        }

        var email = httpContext.User.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        var coach = await CoachLookup.FindForLoginAsync(db.Coaches.AsNoTracking(), email);
        return coach is null || coach.AcademyId != ourAcademyId ? null : new TrainingManager(false, coach, ourAcademyId.Value);
    }

    private static string? TrimToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static IResult SessionNotFound() => Results.NotFound(new { message = "Training session was not found." });

    private static IResult ValidationFailed(string field, string error)
    {
        return ValidationFailed(new Dictionary<string, string[]> { [field] = new[] { error } });
    }

    private static IResult ValidationFailed(IReadOnlyDictionary<string, string[]> errors)
    {
        return Results.BadRequest(new { message = "Training request is invalid.", errors });
    }

    private static object MapSession(TrainingSession session)
    {
        var total = session.Attendance.Count;
        var present = session.Attendance.Count(a => a.Status == AttendanceStatus.Present);
        var attendanceRate = total == 0 ? 0 : Math.Round((double)present / total * 100, 1);

        return new
        {
            id = session.Id,
            teamId = session.TeamId,
            teamName = session.Team.Name,
            coachId = session.CoachId,
            coachName = session.Coach != null ? $"{session.Coach.FirstName} {session.Coach.LastName}" : null,
            sessionDate = session.SessionDate,
            startTime = session.StartTime.ToString(@"hh\:mm"),
            durationMinutes = session.DurationMinutes,
            focus = session.Focus,
            notes = session.Notes,
            attendanceRate,
            totalPlayers = total,
        };
    }

    // Everything is confined to this platform's academy. Administrators manage all of its training.
    // Coaches manage sessions and attendance for the teams they coach and may view all of it.
    private sealed record TrainingManager(bool IsAdministrator, Coach? Coach, Guid AcademyId)
    {
        public bool CanManageTeam(Team team) =>
            team.AcademyId == AcademyId && (IsAdministrator || (Coach is not null && team.CoachId == Coach.Id));

        public bool CanViewAcademy(Guid academyId) => academyId == AcademyId;
    }

    private sealed record CreateTrainingSessionRequest(
        Guid? TeamId,
        Guid? CoachId,
        DateTime? SessionDate,
        string? StartTime,
        int? DurationMinutes,
        string? Focus,
        string? Notes);

    private sealed record UpdateTrainingSessionRequest(
        Guid? CoachId,
        DateTime? SessionDate,
        string? StartTime,
        int? DurationMinutes,
        string? Focus,
        string? Notes);

    private sealed record RecordAttendanceRequest(
        Guid? SessionId,
        Guid? PlayerId,
        string? Status,
        string? Notes);
}
