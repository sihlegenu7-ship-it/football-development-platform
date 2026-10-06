using GrassrootsFootball.Domain.Entities;

namespace GrassrootsFootball.Tests;

public class Issue15PlayerProfilesTests
{
    [Fact]
    public void Player_Profile_Should_Aggregate_Assessments_Goals_And_Attendance_History()
    {
        var academy = new Academy
        {
            Id = Guid.NewGuid(),
            Name = "Cape Town Academy",
            IsActive = true,
        };

        var coach = new Coach
        {
            Id = Guid.NewGuid(),
            FirstName = "Ava",
            LastName = "Smith",
            Email = "ava.smith@example.com",
            Academy = academy,
        };

        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = "U17 Development Squad",
            AgeGroup = "U17",
            Academy = academy,
            Coach = coach,
            IsActive = true,
        };

        var player = new Player
        {
            Id = Guid.NewGuid(),
            FirstName = "Liam",
            LastName = "van der Merwe",
            PreferredFoot = "Right",
            DateOfBirth = new DateOnly(2010, 4, 12),
            Academy = academy,
            Team = team,
            IsActive = true,
            CreatedAt = new DateTime(2024, 4, 2, 9, 0, 0, DateTimeKind.Utc),
        };

        var technicalAssessment = new PlayerAssessment
        {
            Id = Guid.NewGuid(),
            Player = player,
            Coach = coach,
            AssessmentDate = new DateTime(2026, 2, 15, 0, 0, 0, DateTimeKind.Utc),
            Category = "Technical",
            Area = "Passing",
            Score = 78,
            Notes = "Passing tempo improved with better decision-making.",
        };

        var tacticalAssessment = new PlayerAssessment
        {
            Id = Guid.NewGuid(),
            Player = player,
            Coach = coach,
            AssessmentDate = new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc),
            Category = "Tactical",
            Area = "Positioning",
            Score = 82,
            Notes = "Showing better positioning without the ball.",
        };

        var goal = new DevelopmentGoal
        {
            Id = Guid.NewGuid(),
            Player = player,
            Coach = coach,
            Title = "Passing accuracy",
            Description = "Increase the number of accurate passes in central midfield.",
            Category = "Technical",
            CurrentValue = 68,
            TargetValue = 80,
            Deadline = new DateTime(2026, 8, 30, 0, 0, 0, DateTimeKind.Utc),
            Status = "Active",
            CoachNotes = "Prioritise receiving under pressure.",
        };

        var session = new TrainingSession
        {
            Id = Guid.NewGuid(),
            Team = team,
            Coach = coach,
            SessionDate = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc),
            StartTime = new TimeSpan(17, 30, 0),
            DurationMinutes = 60,
            Focus = "Passing under pressure",
            Notes = "Focus on tempo and first-touch decisions.",
        };

        var attendance = new TrainingAttendance
        {
            Id = Guid.NewGuid(),
            TrainingSession = session,
            Player = player,
            Status = AttendanceStatus.Present,
            Notes = "Strong session.",
            RecordedAt = new DateTime(2026, 6, 1, 17, 45, 0, DateTimeKind.Utc),
        };

        var match = new Match
        {
            Id = Guid.NewGuid(),
            Opponent = "Riverview FC",
            MatchDate = new DateTime(2026, 5, 28, 0, 0, 0, DateTimeKind.Utc),
            Competition = "League",
            Result = "Win 3-1",
            Venue = "Home",
            Team = team,
        };

        var matchStat = new PlayerMatchStatistic
        {
            Id = Guid.NewGuid(),
            Match = match,
            Player = player,
            Starts = true,
            MinutesPlayed = 90,
            Goals = 1,
            Assists = 1,
            Substitutions = 0,
        };

        player.Assessments.Add(technicalAssessment);
        player.Assessments.Add(tacticalAssessment);
        player.DevelopmentGoals.Add(goal);
        player.TrainingAttendances.Add(attendance);
        player.MatchStatistics.Add(matchStat);

        var summary = PlayerProfileBuilder.BuildFor(player);

        Assert.Equal("Liam van der Merwe", summary.Name);
        Assert.Equal("U17 Development Squad", summary.TeamName);
        Assert.Equal("Right", summary.PreferredFoot);
        Assert.Equal(80, summary.Progress);
        Assert.Equal(100, summary.AttendancePercentage);
        Assert.Equal("On track", summary.Status);
        Assert.Equal(2, summary.Assessments.Count);
        Assert.Contains(summary.Assessments, a => a.Category == "Technical" && a.Score == 78);
        Assert.Contains(summary.DevelopmentGoals, g => g.Title == "Passing accuracy" && g.CurrentValue == 68);
        Assert.Contains(summary.RecentMatches, m => m.Opponent == "Riverview FC" && m.MinutesPlayed == 90);
        Assert.Contains(summary.DevelopmentHistory, h => h.Label == "Technical" && h.Value == 78);
    }
}
