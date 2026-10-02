using GrassrootsFootball.Domain.Entities;

namespace GrassrootsFootball.Tests;

public class Issue7ManagementTests
{
    [Fact]
    public void Academy_Should_Contain_Teams_And_Coaches()
    {
        var academy = new Academy
        {
            Id = Guid.NewGuid(),
            Name = "Western Cape Academy",
            Description = "Youth development academy",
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

        academy.Coaches.Add(coach);
        academy.Teams.Add(team);

        Assert.Equal("Western Cape Academy", academy.Name);
        Assert.Contains(coach, academy.Coaches);
        Assert.Contains(team, academy.Teams);
        Assert.Equal(academy.Id, team.AcademyId);
        Assert.Equal(coach.Id, team.CoachId);
    }
}
