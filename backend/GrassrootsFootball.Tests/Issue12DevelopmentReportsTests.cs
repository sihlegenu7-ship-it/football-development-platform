using GrassrootsFootball.Domain.Entities;

namespace GrassrootsFootball.Tests;

public class Issue12DevelopmentReportsTests
{
    [Fact]
    public void Development_Report_Should_Store_Player_Season_And_Performance_Data()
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
            Name = "U15 Blue",
            AgeGroup = "U15",
            Academy = academy,
            Coach = coach,
            IsActive = true,
        };

        var player = new Player
        {
            Id = Guid.NewGuid(),
            FirstName = "Zane",
            LastName = "Mokoena",
            DateOfBirth = new DateOnly(2011, 3, 8),
            Academy = academy,
            Team = team,
            IsActive = true,
        };

        var report = new DevelopmentReport
        {
            Id = Guid.NewGuid(),
            Player = player,
            Coach = coach,
            Team = team,
            Season = "2026 Season",
            Summary = "Player is developing well in technical execution and confidence.",
            TotalMinutesPlayed = 1240,
            Goals = 9,
            Assists = 7,
            AttendancePercentage = 94.5,
        };

        player.DevelopmentReports.Add(report);
        coach.DevelopmentReports.Add(report);
        team.DevelopmentReports.Add(report);

        Assert.Equal(player.Id, report.PlayerId);
        Assert.Equal(coach.Id, report.CoachId);
        Assert.Equal(team.Id, report.TeamId);
        Assert.Equal("2026 Season", report.Season);
        Assert.Equal(1240, report.TotalMinutesPlayed);
        Assert.Equal(9, report.Goals);
        Assert.Equal(94.5, report.AttendancePercentage);
    }
}
