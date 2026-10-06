namespace GrassrootsFootball.Domain.Entities;

public sealed record AttendanceStatisticsSummary
{
    public int TotalSessions { get; init; }
    public int TotalRecords { get; init; }
    public int PresentCount { get; init; }
    public int AbsentCount { get; init; }
    public int ExcusedCount { get; init; }
    public double AttendancePercentage { get; init; }
}

public static class AttendanceStatisticsCalculator
{
    public static AttendanceStatisticsSummary CalculateForPlayer(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);

        var records = player.TrainingAttendances
            .Where(a => a.PlayerId == player.Id)
            .ToList();

        return BuildSummary(records);
    }

    public static AttendanceStatisticsSummary CalculateForTeam(Team team)
    {
        ArgumentNullException.ThrowIfNull(team);

        var records = team.TrainingSessions
            .SelectMany(s => s.Attendance)
            .Concat(team.Players.SelectMany(p => p.TrainingAttendances))
            .GroupBy(a => a.Id)
            .Select(g => g.First())
            .ToList();

        return BuildSummary(records);
    }

    private static AttendanceStatisticsSummary BuildSummary(IReadOnlyCollection<TrainingAttendance> records)
    {
        var totalRecords = records.Count;
        var totalSessions = records
            .Select(a => a.TrainingSessionId)
            .Distinct()
            .Count();

        var presentCount = records.Count(a => a.Status == AttendanceStatus.Present);
        var absentCount = records.Count(a => a.Status == AttendanceStatus.Absent);
        var excusedCount = records.Count(a => a.Status == AttendanceStatus.Excused);

        var attendancePercentage = totalRecords == 0
            ? 0d
            : Math.Round((double)presentCount / totalRecords * 100, 2);

        return new AttendanceStatisticsSummary
        {
            TotalSessions = totalSessions,
            TotalRecords = totalRecords,
            PresentCount = presentCount,
            AbsentCount = absentCount,
            ExcusedCount = excusedCount,
            AttendancePercentage = attendancePercentage,
        };
    }
}
