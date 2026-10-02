using GrassrootsFootball.Domain.Entities;

namespace GrassrootsFootball.Tests;

public class Issue11PlayerDevelopmentTests
{
    [Fact]
    public void Player_Should_Hold_Assessments_And_Development_Goals()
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

        var assessment = new PlayerAssessment
        {
            Id = Guid.NewGuid(),
            Player = player,
            Coach = coach,
            AssessmentDate = new DateTime(2026, 2, 12),
            Category = "Technical",
            Area = "Passing",
            Score = 78,
            Notes = "Improved decision-making under pressure",
        };

        var goal = new DevelopmentGoal
        {
            Id = Guid.NewGuid(),
            Player = player,
            Coach = coach,
            Title = "Increase passing accuracy",
            Description = "Improve pass completion in central midfield",
            Category = "Technical",
            CurrentValue = 68,
            TargetValue = 80,
            Deadline = new DateTime(2026, 6, 30),
            Status = "Active",
            CoachNotes = "Focus on tempo and receiving under pressure",
        };

        player.Assessments.Add(assessment);
        player.DevelopmentGoals.Add(goal);

        Assert.Equal(player.Id, assessment.PlayerId);
        Assert.Equal(coach.Id, assessment.CoachId);
        Assert.Equal("Technical", assessment.Category);
        Assert.Equal(78, assessment.Score);
        Assert.Contains(goal, player.DevelopmentGoals);
        Assert.Equal("Increase passing accuracy", goal.Title);
        Assert.Equal(80, goal.TargetValue);
    }
}
