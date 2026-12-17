using GrassrootsFootball.Domain.Entities;

namespace GrassrootsFootball.Tests;

public class AcademyTeamManagementRulesTests
{
    [Fact]
    public void ValidateAcademyDetails_Accepts_Valid_Details()
    {
        var errors = AcademyManagementRules.ValidateAcademyDetails(
            Placeholder("Academy"), Placeholder("Description"), Placeholder("Location"), PlaceholderEmail(), Placeholder("Phone")[..20]);

        Assert.Empty(errors);
    }

    [Fact]
    public void ValidateAcademyDetails_Rejects_Missing_Name_Invalid_Email_And_Long_Fields()
    {
        var errors = AcademyManagementRules.ValidateAcademyDetails(
            " ",
            new string('x', AcademyManagementRules.DescriptionMaxLength + 1),
            new string('x', AcademyManagementRules.LocationMaxLength + 1),
            "not-an-email",
            new string('x', AcademyManagementRules.ContactPhoneMaxLength + 1));

        Assert.True(errors.ContainsKey("name"));
        Assert.True(errors.ContainsKey("description"));
        Assert.True(errors.ContainsKey("location"));
        Assert.True(errors.ContainsKey("contactEmail"));
        Assert.True(errors.ContainsKey("contactPhone"));
    }

    [Fact]
    public void ValidateAcademyDetails_Allows_Optional_Fields_To_Be_Empty()
    {
        var errors = AcademyManagementRules.ValidateAcademyDetails(Placeholder("Academy"), null, null, null, null);

        Assert.Empty(errors);
    }

    [Fact]
    public void ValidateTeamDetails_Rejects_Missing_And_Long_Values()
    {
        var missing = AcademyManagementRules.ValidateTeamDetails("", null);
        Assert.True(missing.ContainsKey("name"));
        Assert.True(missing.ContainsKey("ageGroup"));

        var tooLong = AcademyManagementRules.ValidateTeamDetails(
            new string('x', AcademyManagementRules.TeamNameMaxLength + 1),
            new string('x', AcademyManagementRules.AgeGroupMaxLength + 1));
        Assert.True(tooLong.ContainsKey("name"));
        Assert.True(tooLong.ContainsKey("ageGroup"));

        Assert.Empty(AcademyManagementRules.ValidateTeamDetails(Placeholder("Team"), "U15"));
    }

    [Theory]
    [InlineData("U9", "U9")]
    [InlineData("Under 9", "U9")]
    [InlineData("U11", "U11")]
    [InlineData("u13", "U13")]
    [InlineData("Under 15", "U15")]
    [InlineData("under-17", "U17")]
    [InlineData(" U-19 ", "U19")]
    [InlineData("First team", "First team")]
    [InlineData("FIRST TEAM", "First team")]
    [InlineData("Firsts", "First team")]
    public void NormalizeAgeGroup_Maps_Accepted_Spellings_To_The_Section(string input, string expected)
    {
        Assert.Equal(expected, AcademyManagementRules.NormalizeAgeGroup(input));
        Assert.Empty(AcademyManagementRules.ValidateTeamDetails(Placeholder("Team"), input));
    }

    [Theory]
    [InlineData("U8")]
    [InlineData("U10")]
    [InlineData("U12")]
    [InlineData("U21")]
    [InlineData("Seniors")]
    [InlineData("U")]
    public void ValidateTeamDetails_Rejects_Age_Groups_Outside_The_Sections(string input)
    {
        Assert.Null(AcademyManagementRules.NormalizeAgeGroup(input));
        var errors = AcademyManagementRules.ValidateTeamDetails(Placeholder("Team"), input);
        Assert.True(errors.ContainsKey("ageGroup"));
        Assert.Contains("U9, U11, U13, U15, U17, U19, First team", errors["ageGroup"][0]);
    }

    [Fact]
    public void ValidateTeamCreation_Rejects_Inactive_Academy()
    {
        var academy = NewAcademy();
        Assert.Null(AcademyManagementRules.ValidateTeamCreation(academy));

        academy.Deactivate();
        Assert.NotNull(AcademyManagementRules.ValidateTeamCreation(academy));
    }

    [Fact]
    public void AssignCoach_Sets_Coach_From_Same_Academy()
    {
        var academy = NewAcademy();
        var team = NewTeam(academy);
        var coach = NewCoach(academy);

        team.AssignCoach(coach);

        Assert.Equal(coach.Id, team.CoachId);
    }

    [Fact]
    public void AssignCoach_Rejects_Coach_From_Other_Academy_And_Inactive_Team()
    {
        var academy = NewAcademy();
        var team = NewTeam(academy);

        Assert.Throws<InvalidOperationException>(() => team.AssignCoach(NewCoach(NewAcademy())));
        Assert.Null(team.CoachId);

        team.Deactivate();
        Assert.Throws<InvalidOperationException>(() => team.AssignCoach(NewCoach(academy)));
    }

    [Fact]
    public void Deactivating_Team_Keeps_Players_Coach_And_History()
    {
        var academy = NewAcademy();
        var coach = NewCoach(academy);
        var team = NewTeam(academy);
        team.AssignCoach(coach);
        var player = new Player { FirstName = Placeholder("First"), LastName = Placeholder("Last"), Academy = academy, Team = team };
        team.Players.Add(player);
        var match = new Match { Team = team, Opponent = Placeholder("Opponent"), Competition = Placeholder("Competition") };
        team.Matches.Add(match);

        team.Deactivate();

        Assert.False(team.IsActive);
        Assert.Equal(coach.Id, team.CoachId);
        Assert.Equal(team.Id, player.TeamId);
        Assert.Contains(match, team.Matches);
    }

    [Fact]
    public void Deactivating_Academy_Keeps_Teams_Coaches_And_Players()
    {
        var academy = NewAcademy();
        var team = NewTeam(academy);
        var coach = NewCoach(academy);
        academy.Teams.Add(team);
        academy.Coaches.Add(coach);

        academy.Deactivate();

        Assert.False(academy.IsActive);
        Assert.Contains(team, academy.Teams);
        Assert.Contains(coach, academy.Coaches);
        Assert.True(team.IsActive);
    }

    private static string Placeholder(string label) => $"{label}-{Guid.NewGuid():N}";

    private static string PlaceholderEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private static Academy NewAcademy() => new() { Name = Placeholder("Academy"), IsActive = true };

    private static Team NewTeam(Academy academy) => new() { Name = Placeholder("Team"), AgeGroup = Placeholder("Age"), Academy = academy, IsActive = true };

    private static Coach NewCoach(Academy academy) => new()
    {
        FirstName = Placeholder("CoachFirst"),
        LastName = Placeholder("CoachLast"),
        Email = PlaceholderEmail(),
        Academy = academy,
    };
}
