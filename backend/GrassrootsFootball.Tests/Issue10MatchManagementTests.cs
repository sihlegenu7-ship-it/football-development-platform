using GrassrootsFootball.Domain.Entities;

namespace GrassrootsFootball.Tests;

public class Issue10MatchManagementTests
{
    [Fact]
    public void Match_Should_Track_Team_Opponent_And_Player_Statistics()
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

        var match = new Match
        {
            Id = Guid.NewGuid(),
            Team = team,
            Opponent = "Riverside FC",
            MatchDate = new DateTime(2026, 4, 18, 18, 30, 0),
            Competition = "League",
            Venue = "Home Ground",
            Result = "3-1 Win",
            Notes = "Strong second-half performance",
        };

        var playerStat = new PlayerMatchStatistic
        {
            Id = Guid.NewGuid(),
            Match = match,
            Player = player,
            Starts = true,
            MinutesPlayed = 90,
            Goals = 2,
            Assists = 1,
            Substitutions = 0,
        };

        team.Players.Add(player);
        match.PlayerStatistics.Add(playerStat);

        Assert.Equal(team.Id, match.TeamId);
        Assert.Equal("Riverside FC", match.Opponent);
        Assert.Equal("League", match.Competition);
        Assert.Equal("3-1 Win", match.Result);
        Assert.Contains(playerStat, match.PlayerStatistics);
        Assert.Equal(2, playerStat.Goals);
        Assert.Equal(90, playerStat.MinutesPlayed);
    }
}
