using GrassrootsFootball.Domain.Entities;

namespace GrassrootsFootball.Tests;

public class Issue13TrainingAttendanceTests
{
    [Fact]
    public void TrainingSession_Should_Track_Attendance_Per_Player()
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
            FirstName = "Liam",
            LastName = "Khumalo",
            DateOfBirth = new DateOnly(2010, 5, 12),
            Academy = academy,
            Team = team,
            IsActive = true,
        };

        var session = new TrainingSession
        {
            Id = Guid.NewGuid(),
            Team = team,
            Coach = coach,
            SessionDate = new DateTime(2026, 4, 18),
            StartTime = TimeSpan.FromHours(17) + TimeSpan.FromMinutes(30),
            DurationMinutes = 60,
            Focus = "Passing under pressure",
            Notes = "Focused technical passing drills",
        };

        var attendance = new TrainingAttendance
        {
            Id = Guid.NewGuid(),
            TrainingSession = session,
            Player = player,
            Status = AttendanceStatus.Present,
            Notes = "Strong first-half movement",
        };

        session.Attendance.Add(attendance);

        Assert.Equal(team.Id, session.TeamId);
        Assert.Equal(coach.Id, session.CoachId);
        Assert.Equal("Passing under pressure", session.Focus);
        Assert.Contains(attendance, session.Attendance);
        Assert.Equal(AttendanceStatus.Present, attendance.Status);
        Assert.Equal(player.Id, attendance.PlayerId);
    }
}
