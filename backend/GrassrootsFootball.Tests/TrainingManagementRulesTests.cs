using GrassrootsFootball.Domain.Entities;

namespace GrassrootsFootball.Tests;

public class TrainingManagementRulesTests
{
    [Fact]
    public void ValidateSessionDetails_Accepts_Valid_Details()
    {
        var errors = TrainingManagementRules.ValidateSessionDetails(
            DateTime.UtcNow.Date, TimeSpan.FromHours(1), 1, Placeholder("Focus"), Placeholder("Notes"));

        Assert.Empty(errors);
    }

    [Fact]
    public void ValidateSessionDetails_Rejects_Missing_And_Out_Of_Range_Values()
    {
        var errors = TrainingManagementRules.ValidateSessionDetails(
            default, TimeSpan.FromHours(24), 0, " ", new string('x', TrainingManagementRules.NotesMaxLength + 1));

        Assert.True(errors.ContainsKey("sessionDate"));
        Assert.True(errors.ContainsKey("startTime"));
        Assert.True(errors.ContainsKey("durationMinutes"));
        Assert.True(errors.ContainsKey("focus"));
        Assert.True(errors.ContainsKey("notes"));
    }

    [Fact]
    public void ValidateSessionDetails_Rejects_Negative_Start_Time_Long_Duration_And_Long_Focus()
    {
        var errors = TrainingManagementRules.ValidateSessionDetails(
            DateTime.UtcNow.Date,
            TimeSpan.FromMinutes(-1),
            TrainingManagementRules.MaxDurationMinutes + 1,
            new string('x', TrainingManagementRules.FocusMaxLength + 1),
            null);

        Assert.True(errors.ContainsKey("startTime"));
        Assert.True(errors.ContainsKey("durationMinutes"));
        Assert.True(errors.ContainsKey("focus"));
    }

    [Theory]
    [InlineData("Present", AttendanceStatus.Present)]
    [InlineData(" absent ", AttendanceStatus.Absent)]
    [InlineData("EXCUSED", AttendanceStatus.Excused)]
    public void TryParseAttendanceStatus_Accepts_Known_Statuses(string input, AttendanceStatus expected)
    {
        Assert.True(TrainingManagementRules.TryParseAttendanceStatus(input, out var status));
        Assert.Equal(expected, status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Late")]
    [InlineData("0")]
    [InlineData("99")]
    public void TryParseAttendanceStatus_Rejects_Unknown_Statuses(string? input)
    {
        Assert.False(TrainingManagementRules.TryParseAttendanceStatus(input, out _));
    }

    [Fact]
    public void ValidateSessionCreation_Rejects_Inactive_Team()
    {
        var team = NewTeam(NewAcademy());
        Assert.Null(TrainingManagementRules.ValidateSessionCreation(team));

        team.Deactivate();
        Assert.NotNull(TrainingManagementRules.ValidateSessionCreation(team));
    }

    [Fact]
    public void ValidateSessionCoach_Rejects_Coach_From_Another_Academy()
    {
        var academy = NewAcademy();
        var team = NewTeam(academy);

        Assert.Null(TrainingManagementRules.ValidateSessionCoach(team, NewCoach(academy)));
        Assert.NotNull(TrainingManagementRules.ValidateSessionCoach(team, NewCoach(NewAcademy())));
    }

    [Fact]
    public void RecordAttendance_Adds_Then_Updates_A_Single_Record_Per_Player()
    {
        var academy = NewAcademy();
        var team = NewTeam(academy);
        var session = NewSession(team);
        var player = NewPlayer(academy, team);

        var first = session.RecordAttendance(player, AttendanceStatus.Absent, Placeholder("Note"), DateTime.UtcNow);
        var second = session.RecordAttendance(player, AttendanceStatus.Excused, null, DateTime.UtcNow);

        Assert.Same(first, second);
        Assert.Single(session.Attendance);
        Assert.Equal(AttendanceStatus.Excused, second.Status);
        Assert.Null(second.Notes);
    }

    [Fact]
    public void RecordAttendance_Rejects_New_Record_For_Player_Outside_Team_Or_Inactive()
    {
        var academy = NewAcademy();
        var team = NewTeam(academy);
        var session = NewSession(team);
        var otherTeamPlayer = NewPlayer(academy, NewTeam(academy));
        var inactivePlayer = NewPlayer(academy, team);
        inactivePlayer.Deactivate();

        Assert.Throws<InvalidOperationException>(() => session.RecordAttendance(otherTeamPlayer, AttendanceStatus.Present, null, DateTime.UtcNow));
        Assert.Throws<InvalidOperationException>(() => session.RecordAttendance(inactivePlayer, AttendanceStatus.Present, null, DateTime.UtcNow));
        Assert.Empty(session.Attendance);
    }

    [Fact]
    public void RecordAttendance_Allows_Correcting_Existing_Record_After_Player_Moves_Or_Is_Deactivated()
    {
        var academy = NewAcademy();
        var team = NewTeam(academy);
        var session = NewSession(team);
        var player = NewPlayer(academy, team);
        session.RecordAttendance(player, AttendanceStatus.Present, null, DateTime.UtcNow);

        player.AssignToTeam(NewTeam(academy));
        player.Deactivate();
        var corrected = session.RecordAttendance(player, AttendanceStatus.Excused, null, DateTime.UtcNow);

        Assert.Equal(AttendanceStatus.Excused, corrected.Status);
        Assert.Single(session.Attendance);
    }

    private static string Placeholder(string label) => $"{label}-{Guid.NewGuid():N}";

    private static Academy NewAcademy() => new() { Name = Placeholder("Academy"), IsActive = true };

    private static Team NewTeam(Academy academy) => new() { Name = Placeholder("Team"), AgeGroup = Placeholder("Age"), Academy = academy, IsActive = true };

    private static Coach NewCoach(Academy academy) => new()
    {
        FirstName = Placeholder("CoachFirst"),
        LastName = Placeholder("CoachLast"),
        Email = $"user-{Guid.NewGuid():N}@example.com",
        Academy = academy,
    };

    private static Player NewPlayer(Academy academy, Team team) => new()
    {
        FirstName = Placeholder("First"),
        LastName = Placeholder("Last"),
        Academy = academy,
        Team = team,
        IsActive = true,
    };

    private static TrainingSession NewSession(Team team) => new()
    {
        Team = team,
        SessionDate = DateTime.UtcNow.Date,
        StartTime = TimeSpan.FromHours(1),
        DurationMinutes = 1,
        Focus = Placeholder("Focus"),
    };
}
