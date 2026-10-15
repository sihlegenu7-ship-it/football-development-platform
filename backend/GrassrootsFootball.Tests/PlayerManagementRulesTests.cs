using GrassrootsFootball.Domain.Entities;

namespace GrassrootsFootball.Tests;

public class PlayerManagementRulesTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public void ValidateDetails_Accepts_Valid_Player_Details()
    {
        var errors = PlayerManagementRules.ValidateDetails(
            Placeholder("First"), Placeholder("Last"), "Right", Today.AddYears(-12), Today);

        Assert.Empty(errors);
    }

    [Fact]
    public void ValidateDetails_Rejects_Missing_Names_Invalid_Foot_And_Future_Birth_Date()
    {
        var errors = PlayerManagementRules.ValidateDetails(
            " ", null, "Unknown", Today.AddDays(1), Today);

        Assert.True(errors.ContainsKey("firstName"));
        Assert.True(errors.ContainsKey("lastName"));
        Assert.True(errors.ContainsKey("preferredFoot"));
        Assert.True(errors.ContainsKey("dateOfBirth"));
    }

    [Fact]
    public void ValidateDetails_Rejects_Names_Longer_Than_Maximum()
    {
        var tooLong = new string('x', PlayerManagementRules.NameMaxLength + 1);

        var errors = PlayerManagementRules.ValidateDetails(tooLong, tooLong, null, null, Today);

        Assert.True(errors.ContainsKey("firstName"));
        Assert.True(errors.ContainsKey("lastName"));
    }

    [Theory]
    [InlineData("left", "Left")]
    [InlineData(" RIGHT ", "Right")]
    [InlineData("both", "Both")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void NormalizePreferredFoot_Returns_Canonical_Value(string? input, string? expected)
    {
        Assert.Equal(expected, PlayerManagementRules.NormalizePreferredFoot(input));
    }

    [Fact]
    public void AssignToTeam_Moves_Player_And_Keeps_History()
    {
        var academy = NewAcademy();
        var originalTeam = NewTeam(academy);
        var newTeam = NewTeam(academy);
        var player = NewPlayer(academy, originalTeam);
        var assessment = new PlayerAssessment { Player = player, Category = Placeholder("Category"), Area = Placeholder("Area"), Score = 50 };
        player.Assessments.Add(assessment);

        player.AssignToTeam(newTeam);

        Assert.Equal(newTeam.Id, player.TeamId);
        Assert.Equal(academy.Id, player.AcademyId);
        Assert.Contains(assessment, player.Assessments);
    }

    [Fact]
    public void AssignToTeam_Rejects_Team_From_Another_Academy()
    {
        var academy = NewAcademy();
        var player = NewPlayer(academy, NewTeam(academy));
        var otherAcademyTeam = NewTeam(NewAcademy());

        Assert.NotNull(PlayerManagementRules.ValidateTeamAssignment(player, otherAcademyTeam));
        Assert.Throws<InvalidOperationException>(() => player.AssignToTeam(otherAcademyTeam));
    }

    [Fact]
    public void AssignToTeam_Rejects_Inactive_Team_And_Inactive_Player()
    {
        var academy = NewAcademy();
        var player = NewPlayer(academy, NewTeam(academy));
        var inactiveTeam = NewTeam(academy);
        inactiveTeam.IsActive = false;

        Assert.Throws<InvalidOperationException>(() => player.AssignToTeam(inactiveTeam));

        player.Deactivate();
        Assert.Throws<InvalidOperationException>(() => player.AssignToTeam(NewTeam(academy)));
    }

    [Fact]
    public void Deactivate_Keeps_Team_And_History_Records()
    {
        var academy = NewAcademy();
        var team = NewTeam(academy);
        var player = NewPlayer(academy, team);
        var goal = new DevelopmentGoal { Player = player, Title = Placeholder("Goal"), Category = Placeholder("Category"), Status = "Active" };
        player.DevelopmentGoals.Add(goal);

        player.Deactivate();

        Assert.False(player.IsActive);
        Assert.Equal(team.Id, player.TeamId);
        Assert.Contains(goal, player.DevelopmentGoals);
    }

    private static string Placeholder(string label) => $"{label}-{Guid.NewGuid():N}";

    private static Academy NewAcademy() => new() { Name = Placeholder("Academy") };

    private static Team NewTeam(Academy academy) => new()
    {
        Name = Placeholder("Team"),
        AgeGroup = Placeholder("AgeGroup"),
        Academy = academy,
        IsActive = true,
    };

    private static Player NewPlayer(Academy academy, Team team) => new()
    {
        FirstName = Placeholder("First"),
        LastName = Placeholder("Last"),
        Academy = academy,
        Team = team,
        IsActive = true,
    };
}
