namespace GrassrootsFootball.Domain.Entities;

public sealed record PlayerProfileAssessmentItem
{
    public Guid Id { get; init; }
    public DateTime AssessmentDate { get; init; }
    public string Category { get; init; } = string.Empty;
    public string Area { get; init; } = string.Empty;
    public int Score { get; init; }
    public string? Notes { get; init; }
    public string CoachName { get; init; } = string.Empty;
}

public sealed record PlayerProfileGoalItem
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string Category { get; init; } = string.Empty;
    public int CurrentValue { get; init; }
    public int TargetValue { get; init; }
    public DateTime Deadline { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? CoachNotes { get; init; }
    public string CoachName { get; init; } = string.Empty;
    public int Progress { get; init; }
}

public sealed record PlayerProfileDevelopmentHistoryItem
{
    public string Label { get; init; } = string.Empty;
    public int Value { get; init; }
}

public sealed record PlayerProfileMatchItem
{
    public Guid Id { get; init; }
    public string Opponent { get; init; } = string.Empty;
    public string Result { get; init; } = string.Empty;
    public string Competition { get; init; } = string.Empty;
    public DateTime MatchDate { get; init; }
    public bool Starts { get; init; }
    public int MinutesPlayed { get; init; }
    public int Goals { get; init; }
    public int Assists { get; init; }
}

public sealed record PlayerProfileSummary
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string TeamName { get; init; } = string.Empty;
    public string? PreferredFoot { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public int Age { get; init; }
    public string Position { get; init; } = "Position not recorded";
    public DateTime JoinDate { get; init; }
    public double AttendancePercentage { get; init; }
    public string Status { get; init; } = "On track";
    public int Progress { get; init; }
    public string DevelopmentSummary { get; init; } = string.Empty;
    public string RecentAssessment { get; init; } = string.Empty;
    public List<PlayerProfileAssessmentItem> Assessments { get; init; } = [];
    public List<PlayerProfileDevelopmentHistoryItem> DevelopmentHistory { get; init; } = [];
    public List<PlayerProfileGoalItem> DevelopmentGoals { get; init; } = [];
    public List<PlayerProfileMatchItem> RecentMatches { get; init; } = [];
}

public static class PlayerProfileBuilder
{
    public static PlayerProfileSummary BuildFor(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);

        var attendanceSummary = AttendanceStatisticsCalculator.CalculateForPlayer(player);
        var assessments = player.Assessments
            .OrderByDescending(a => a.AssessmentDate)
            .Select(a => new PlayerProfileAssessmentItem
            {
                Id = a.Id,
                AssessmentDate = a.AssessmentDate,
                Category = a.Category,
                Area = a.Area,
                Score = a.Score,
                Notes = a.Notes,
                CoachName = a.Coach != null ? $"{a.Coach.FirstName} {a.Coach.LastName}".Trim() : string.Empty,
            })
            .ToList();

        var goals = player.DevelopmentGoals
            .OrderBy(g => g.Deadline)
            .Select(g => new PlayerProfileGoalItem
            {
                Id = g.Id,
                Title = g.Title,
                Description = g.Description,
                Category = g.Category,
                CurrentValue = g.CurrentValue,
                TargetValue = g.TargetValue,
                Deadline = g.Deadline,
                Status = g.Status,
                CoachNotes = g.CoachNotes,
                CoachName = g.Coach != null ? $"{g.Coach.FirstName} {g.Coach.LastName}".Trim() : string.Empty,
                Progress = g.TargetValue == 0 ? 0 : (int)Math.Clamp(Math.Round((double)g.CurrentValue / g.TargetValue * 100), 0, 100),
            })
            .ToList();

        var progress = assessments.Count > 0
            ? (int)Math.Round(assessments.Average(a => a.Score))
            : 0;

        var developmentHistory = assessments
            .GroupBy(a => a.Category)
            .Select(g => new PlayerProfileDevelopmentHistoryItem
            {
                Label = g.Key,
                Value = g.Any() ? (int)Math.Round(g.Average(a => a.Score)) : 0,
            })
            .OrderByDescending(h => h.Value)
            .ToList();

        var matches = player.MatchStatistics
            .OrderByDescending(s => s.Match.MatchDate)
            .Take(3)
            .Select(s => new PlayerProfileMatchItem
            {
                Id = s.Id,
                Opponent = s.Match.Opponent,
                Result = s.Match.Result ?? "No result recorded",
                Competition = s.Match.Competition,
                MatchDate = s.Match.MatchDate,
                Starts = s.Starts,
                MinutesPlayed = s.MinutesPlayed,
                Goals = s.Goals,
                Assists = s.Assists,
            })
            .ToList();

        var mostRecentAssessment = assessments.FirstOrDefault();
        var status = GetStatus(attendanceSummary.AttendancePercentage, progress);

        return new PlayerProfileSummary
        {
            Id = player.Id,
            Name = $"{player.FirstName} {player.LastName}".Trim(),
            TeamName = player.Team?.Name ?? "Unassigned",
            PreferredFoot = player.PreferredFoot,
            DateOfBirth = player.DateOfBirth,
            Age = CalculateAge(player.DateOfBirth),
            Position = player.Position ?? "Position not recorded",
            JoinDate = player.CreatedAt,
            AttendancePercentage = attendanceSummary.AttendancePercentage,
            Status = status,
            Progress = progress,
            DevelopmentSummary = mostRecentAssessment is null
                ? "Player development record is being established."
                : $"{mostRecentAssessment.Category} focus: {mostRecentAssessment.Notes ?? "No assessment notes recorded."}",
            RecentAssessment = mostRecentAssessment is null
                ? "No recent assessment recorded."
                : (mostRecentAssessment.Notes ?? "No assessment notes recorded."),
            Assessments = assessments,
            DevelopmentHistory = developmentHistory,
            DevelopmentGoals = goals,
            RecentMatches = matches,
        };
    }

    private static string GetStatus(double attendancePercentage, int progress)
    {
        if (attendancePercentage >= 85 && progress >= 75)
        {
            return "On track";
        }

        if (attendancePercentage >= 70 || progress >= 60)
        {
            return "Improving";
        }

        return "Focus area";
    }

    private static int CalculateAge(DateOnly? dateOfBirth)
    {
        if (dateOfBirth is null)
        {
            return 0;
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - dateOfBirth.Value.Year;

        if (today < dateOfBirth.Value.AddYears(age))
        {
            age--;
        }

        return age;
    }
}
