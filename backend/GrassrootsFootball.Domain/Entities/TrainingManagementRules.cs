namespace GrassrootsFootball.Domain.Entities;

public static class TrainingManagementRules
{
    public const int FocusMaxLength = 200;
    public const int NotesMaxLength = 1000;
    public const int AttendanceNotesMaxLength = 500;
    public const int MaxDurationMinutes = 24 * 60;

    public static IReadOnlyDictionary<string, string[]> ValidateSessionDetails(
        DateTime sessionDate,
        TimeSpan startTime,
        int durationMinutes,
        string? focus,
        string? notes)
    {
        var errors = new Dictionary<string, string[]>();

        if (sessionDate == default)
        {
            errors["sessionDate"] = new[] { "Session date is required." };
        }

        if (startTime < TimeSpan.Zero || startTime >= TimeSpan.FromDays(1))
        {
            errors["startTime"] = new[] { "Start time must be a time of day between 00:00 and 23:59." };
        }

        if (durationMinutes < 1 || durationMinutes > MaxDurationMinutes)
        {
            errors["durationMinutes"] = new[] { $"Duration must be between 1 and {MaxDurationMinutes} minutes." };
        }

        if (string.IsNullOrWhiteSpace(focus))
        {
            errors["focus"] = new[] { "Training focus is required." };
        }
        else if (focus.Trim().Length > FocusMaxLength)
        {
            errors["focus"] = new[] { $"Training focus cannot be longer than {FocusMaxLength} characters." };
        }

        if (notes is not null && notes.Trim().Length > NotesMaxLength)
        {
            errors["notes"] = new[] { $"Notes cannot be longer than {NotesMaxLength} characters." };
        }

        return errors;
    }

    public static string? ValidateSessionCreation(Team team)
    {
        ArgumentNullException.ThrowIfNull(team);

        return team.IsActive ? null : "Training sessions cannot be scheduled for an inactive team.";
    }

    public static string? ValidateSessionCoach(Team team, Coach coach)
    {
        ArgumentNullException.ThrowIfNull(team);
        ArgumentNullException.ThrowIfNull(coach);

        return coach.AcademyId == team.AcademyId ? null : "Coach must belong to the same academy as the team.";
    }

    // Only status names are accepted; numeric strings such as "0" are rejected.
    public static bool TryParseAttendanceStatus(string? value, out AttendanceStatus status)
    {
        status = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        foreach (var candidate in Enum.GetValues<AttendanceStatus>())
        {
            if (candidate.ToString().Equals(trimmed, StringComparison.OrdinalIgnoreCase))
            {
                status = candidate;
                return true;
            }
        }

        return false;
    }

    public static string? ValidateNewAttendance(TrainingSession session, Player player)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(player);

        if (!player.IsActive)
        {
            return "Attendance cannot be recorded for an inactive player.";
        }

        if (player.TeamId != session.TeamId)
        {
            return "Player must belong to the session's team.";
        }

        return null;
    }
}
