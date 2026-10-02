using GrassrootsFootball.Domain.Entities;

namespace GrassrootsFootball.Tests;

public class Issue9TrainingAttendanceTests
{
    [Fact]
    public void TrainingSession_Should_Track_Player_Attendance_For_A_Team()
    {
        var academy = new Academy
        {
            Id = Guid.NewGuid(),
            Name = "Johannesburg Academy",
            IsActive = true,
        };

        var coach = new Coach
        {
            Id = Guid.NewGuid(),
            FirstName = "Nandi",
            LastName = "Mokoena",
            Email = "nandi.mokoena@example.com",
            Academy = academy,
        };

        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = "U16 Red",
            AgeGroup = "U16",
            Academy = academy,
            Coach = coach,
            IsActive = true,
        };

        var player = new Player
        {
            Id = Guid.NewGuid(),
            FirstName = "Sipho",
            LastName = "Dlamini",
            DateOfBirth = new DateOnly(2011, 3, 14),
            Academy = academy,
            Team = team,
            IsActive = true,
        };

        var session = new TrainingSession
        {
            Id = Guid.NewGuid(),
            Team = team,
            SessionDate = DateOnly.FromDateTime(DateTime.UtcNow),
            StartTime = TimeOnly.FromDateTime(DateTime.UtcNow),
            DurationMinutes = 60,
            Focus = "Passing and pressing",
            Notes = "Working on quick combination play.",
        };

        var attendance = new AttendanceRecord
        {
            Id = Guid.NewGuid(),
            TrainingSession = session,
            Player = player,
            Status = AttendanceStatus.Present,
            RecordedAt = DateTime.UtcNow,
        };

        session.AttendanceRecords.Add(attendance);

        Assert.Equal(team.Id, session.TeamId);
        Assert.Equal(session.Id, attendance.TrainingSessionId);
        Assert.Equal(player.Id, attendance.PlayerId);
        Assert.Equal(AttendanceStatus.Present, attendance.Status);
        Assert.Contains(attendance, session.AttendanceRecords);
    }
}
