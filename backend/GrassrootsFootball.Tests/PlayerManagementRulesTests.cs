using GrassrootsFootball.Domain.Entities;

namespace GrassrootsFootball.Tests;

public class PlayerManagementRulesTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow);

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("goalkeeper", "Goalkeeper")]
    [InlineData(" Forward ", "Forward")]
    [InlineData("Striker", null)]
    public void NormalizePosition_Accepts_Known_Positions(string? input, string? expected)
    {
        Assert.Equal(expected, PlayerManagementRules.NormalizePosition(input));
    }

    [Fact]
    public void ValidatePosition_Allows_Blank_But_Rejects_Unknown()
    {
        Assert.Null(PlayerManagementRules.ValidatePosition(null));
        Assert.Null(PlayerManagementRules.ValidatePosition("Midfielder"));
        Assert.NotNull(PlayerManagementRules.ValidatePosition("Winger"));
    }

    [Fact]
    public void ValidateMatchStats_Applies_Limits_Goalkeeper_And_Date_Rules()
    {
        var today = new DateOnly(2026, 6, 15);
        var played = new DateTime(2026, 6, 15, 18, 0, 0);

        Assert.Empty(PlayerManagementRules.ValidateMatchStats(2, 1, false, isGoalkeeper: false, played, today));
        Assert.Empty(PlayerManagementRules.ValidateMatchStats(0, 0, true, isGoalkeeper: true, played, today));
        Assert.Empty(PlayerManagementRules.ValidateMatchStats(PlayerManagementRules.MaxGoalsOrAssistsPerMatch, 0, false, false, played, today));

        Assert.Contains("cleanSheet", PlayerManagementRules.ValidateMatchStats(0, 0, true, isGoalkeeper: false, played, today).Keys);
        Assert.Contains("goals", PlayerManagementRules.ValidateMatchStats(-1, 0, false, false, played, today).Keys);
        Assert.Contains("goals", PlayerManagementRules.ValidateMatchStats(PlayerManagementRules.MaxGoalsOrAssistsPerMatch + 1, 0, false, false, played, today).Keys);
        Assert.Contains("assists", PlayerManagementRules.ValidateMatchStats(0, -1, false, false, played, today).Keys);
        Assert.Contains("matchId", PlayerManagementRules.ValidateMatchStats(0, 0, false, false, played.AddDays(1), today).Keys);
    }

    [Fact]
    public void IsGoalkeeper_Depends_On_Position()
    {
        Assert.True(PlayerManagementRules.IsGoalkeeper(new Player { Position = PlayerManagementRules.Goalkeeper }));
        Assert.False(PlayerManagementRules.IsGoalkeeper(new Player { Position = "Defender" }));
        Assert.False(PlayerManagementRules.IsGoalkeeper(new Player()));
    }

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

    [Fact]
    public void ValidateGuardian_Allows_Empty_Details_Without_Consent()
    {
        Assert.Empty(PlayerManagementRules.ValidateGuardian(null, null, null, null, false, null, Today));
    }

    [Theory]
    [InlineData("073 123 4567")]
    [InlineData("+27 73 123 4567")]
    [InlineData("(011) 555-0101")]
    public void ValidateGuardian_Accepts_Common_Phone_Formats(string phone)
    {
        Assert.Empty(PlayerManagementRules.ValidateGuardian("Guardian", "Mother", phone, null, true, Today, Today));
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("073 123 4567 ext 9")]
    [InlineData("call me")]
    public void ValidateGuardian_Rejects_Invalid_Phone(string phone)
    {
        Assert.True(PlayerManagementRules.ValidateGuardian("Guardian", null, phone, null, false, null, Today).ContainsKey("guardianPhone"));
    }

    [Theory]
    [InlineData("no-at-sign")]
    [InlineData("a@b")]
    [InlineData("two@@example.com")]
    public void ValidateGuardian_Rejects_Invalid_Email(string email)
    {
        Assert.True(PlayerManagementRules.ValidateGuardian("Guardian", null, null, email, false, null, Today).ContainsKey("guardianEmail"));
    }

    [Fact]
    public void ValidateGuardian_Consent_Needs_Name_Contact_And_Date_Not_In_Future()
    {
        var missing = PlayerManagementRules.ValidateGuardian(null, null, null, null, true, null, Today);
        Assert.True(missing.ContainsKey("guardianName"));
        Assert.True(missing.ContainsKey("guardianPhone"));
        Assert.True(missing.ContainsKey("consentDate"));

        var future = PlayerManagementRules.ValidateGuardian("Guardian", null, null, "guardian@example.com", true, Today.AddDays(1), Today);
        Assert.Equal(new[] { "consentDate" }, future.Keys);
    }

    private static Player NewPlayer(Academy academy, Team team) => new()
    {
        FirstName = Placeholder("First"),
        LastName = Placeholder("Last"),
        Academy = academy,
        Team = team,
        IsActive = true,
    };
}
