using GrassrootsFootball.Domain.Entities;

namespace GrassrootsFootball.Tests;

public class Issue8PlayerManagementTests
{
    [Fact]
    public void Player_Should_Belong_To_Academy_And_Team()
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
            FirstName = "Maya",
            LastName = "Ndlovu",
            Email = "maya.ndlovu@example.com",
            Academy = academy,
        };

        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = "U17 Gold",
            AgeGroup = "U17",
            Academy = academy,
            Coach = coach,
            IsActive = true,
        };

        var player = new Player
        {
            Id = Guid.NewGuid(),
            FirstName = "Liam",
            LastName = "Khumalo",
            DateOfBirth = new DateOnly(2010, 5, 12),
            Academy = academy,
            Team = team,
            IsActive = true,
        };

        academy.Teams.Add(team);
        academy.Coaches.Add(coach);
        team.Players.Add(player);

        Assert.Equal("Cape Town Academy", academy.Name);
        Assert.Equal(team.Id, player.TeamId);
        Assert.Equal(academy.Id, player.AcademyId);
        Assert.Contains(player, team.Players);
    }
}
