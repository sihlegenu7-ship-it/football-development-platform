namespace GrassrootsFootball.Domain.Entities;

public sealed record PlayerDevelopmentReportAssessmentSummary
{
    public string Category { get; init; } = string.Empty;
    public int AverageScore { get; init; }
    public int LatestScore { get; init; }
    public string? LatestNotes { get; init; }
}

public sealed record PlayerDevelopmentReportGoalSummary
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public int CurrentValue { get; init; }
    public int TargetValue { get; init; }
    public DateTime Deadline { get; init; }
    public string Status { get; init; } = string.Empty;
    public int Progress { get; init; }
    public string? CoachNotes { get; init; }
}

public sealed record PlayerDevelopmentReport
{
    public Guid PlayerId { get; init; }
    public string PlayerName { get; init; } = string.Empty;
    public string TeamName { get; init; } = string.Empty;
    public string Position { get; init; } = "Position not recorded";
    public string Season { get; init; } = "Current Season";
    public int TotalMinutesPlayed { get; init; }
    public int Goals { get; init; }
    public int Assists { get; init; }
    public double AttendancePercentage { get; init; }
    public string Summary { get; init; } = string.Empty;
    public string CoachComments { get; init; } = string.Empty;
    public List<PlayerDevelopmentReportAssessmentSummary> TechnicalDevelopmentHistory { get; init; } = [];
    public List<PlayerDevelopmentReportAssessmentSummary> TacticalDevelopmentHistory { get; init; } = [];
    public List<PlayerDevelopmentReportAssessmentSummary> PhysicalDevelopmentHistory { get; init; } = [];
    public List<PlayerDevelopmentReportAssessmentSummary> MentalDevelopmentHistory { get; init; } = [];
    public List<PlayerDevelopmentReportGoalSummary> ActiveGoals { get; init; } = [];
    public List<PlayerDevelopmentReportGoalSummary> CompletedGoals { get; init; } = [];
}

public static class PlayerDevelopmentReportBuilder
{
    public static PlayerDevelopmentReport BuildFor(Player player, string season = "Current Season")
    {
        ArgumentNullException.ThrowIfNull(player);

        var attendanceSummary = AttendanceStatisticsCalculator.CalculateForPlayer(player);
        var totalMinutesPlayed = player.MatchStatistics.Sum(s => s.MinutesPlayed);
        var goals = player.MatchStatistics.Sum(s => s.Goals);
        var assists = player.MatchStatistics.Sum(s => s.Assists);

        var technicalHistory = BuildCategoryHistory(player.Assessments, "Technical");
        var tacticalHistory = BuildCategoryHistory(player.Assessments, "Tactical");
        var physicalHistory = BuildCategoryHistory(player.Assessments, "Physical");
        var mentalHistory = BuildCategoryHistory(player.Assessments, "Mental / Behaviour");

        var activeGoals = player.DevelopmentGoals
            .Where(goal => !string.Equals(goal.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            .OrderBy(goal => goal.Deadline)
            .Select(goal => new PlayerDevelopmentReportGoalSummary
            {
                Id = goal.Id,
                Title = goal.Title,
                Category = goal.Category,
                CurrentValue = goal.CurrentValue,
                TargetValue = goal.TargetValue,
                Deadline = goal.Deadline,
                Status = goal.Status,
                Progress = goal.TargetValue == 0 ? 0 : (int)Math.Clamp(Math.Round((double)goal.CurrentValue / goal.TargetValue * 100), 0, 100),
                CoachNotes = goal.CoachNotes,
            })
            .ToList();

        var completedGoals = player.DevelopmentGoals
            .Where(goal => string.Equals(goal.Status, "Completed", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(goal => goal.UpdatedAt)
            .Select(goal => new PlayerDevelopmentReportGoalSummary
            {
                Id = goal.Id,
                Title = goal.Title,
                Category = goal.Category,
                CurrentValue = goal.CurrentValue,
                TargetValue = goal.TargetValue,
                Deadline = goal.Deadline,
                Status = goal.Status,
                Progress = goal.TargetValue == 0 ? 0 : (int)Math.Clamp(Math.Round((double)goal.CurrentValue / goal.TargetValue * 100), 0, 100),
                CoachNotes = goal.CoachNotes,
            })
            .ToList();

        var summary = $"{player.FirstName} {player.LastName} has recorded {goals} goals, {assists} assists, and {attendanceSummary.AttendancePercentage}% training attendance across the current review period.";

        return new PlayerDevelopmentReport
        {
            PlayerId = player.Id,
            PlayerName = $"{player.FirstName} {player.LastName}".Trim(),
            TeamName = player.Team?.Name ?? "Unassigned",
            Position = "Position not recorded",
            Season = string.IsNullOrWhiteSpace(season) ? "Current Season" : season,
            TotalMinutesPlayed = totalMinutesPlayed,
            Goals = goals,
            Assists = assists,
            AttendancePercentage = attendanceSummary.AttendancePercentage,
            Summary = summary,
            CoachComments = GetCoachComments(player),
            TechnicalDevelopmentHistory = technicalHistory,
            TacticalDevelopmentHistory = tacticalHistory,
            PhysicalDevelopmentHistory = physicalHistory,
            MentalDevelopmentHistory = mentalHistory,
            ActiveGoals = activeGoals,
            CompletedGoals = completedGoals,
        };
    }

    private static List<PlayerDevelopmentReportAssessmentSummary> BuildCategoryHistory(
        IEnumerable<PlayerAssessment> assessments,
        string category)
    {
        var items = assessments
            .Where(a => string.Equals(a.Category, category, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(a => a.AssessmentDate)
            .ToList();

        if (items.Count == 0)
        {
            return [];
        }

        var latest = items.First();

        return
        [
            new PlayerDevelopmentReportAssessmentSummary
            {
                Category = category,
                AverageScore = (int)Math.Round(items.Average(a => a.Score)),
                LatestScore = latest.Score,
                LatestNotes = latest.Notes,
            }
        ];
    }

    private static string GetCoachComments(Player player)
    {
        var technicalComment = player.Assessments
            .Where(a => string.Equals(a.Category, "Technical", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(a => a.AssessmentDate)
            .FirstOrDefault();

        if (!string.IsNullOrWhiteSpace(technicalComment?.Notes))
        {
            return technicalComment.Notes;
        }

        return player.Assessments
            .OrderByDescending(a => a.AssessmentDate)
            .FirstOrDefault()?.Notes ?? "No coach comments recorded.";
    }
}
