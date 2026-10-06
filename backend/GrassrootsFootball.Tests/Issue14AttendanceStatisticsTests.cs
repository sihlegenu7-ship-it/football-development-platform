using GrassrootsFootball.Domain.Entities;

namespace GrassrootsFootball.Tests;

public class Issue14AttendanceStatisticsTests
{
    [Fact]
    public void Player_Attendance_Should_Be_Derived_From_Recorded_Session_Records()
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

        var session1 = new TrainingSession
        {
            Id = Guid.NewGuid(),
            Team = team,
            Coach = coach,
            SessionDate = new DateTime(2026, 4, 18),
            StartTime = TimeSpan.FromHours(17),
            DurationMinutes = 60,
            Focus = "Passing under pressure",
        };

        var session2 = new TrainingSession
        {
            Id = Guid.NewGuid(),
            Team = team,
            Coach = coach,
            SessionDate = new DateTime(2026, 4, 25),
            StartTime = TimeSpan.FromHours(17),
            DurationMinutes = 60,
            Focus = "Technical finishing",
        };

        var present = new TrainingAttendance
        {
            Id = Guid.NewGuid(),
            TrainingSession = session1,
            Player = player,
            Status = AttendanceStatus.Present,
            Notes = "Strong technical execution",
        };

        var absent = new TrainingAttendance
        {
            Id = Guid.NewGuid(),
            TrainingSession = session2,
            Player = player,
            Status = AttendanceStatus.Absent,
            Notes = "School commitment",
        };

        player.TrainingAttendances.Add(present);
        player.TrainingAttendances.Add(absent);

        var summary = AttendanceStatisticsCalculator.CalculateForPlayer(player);

        Assert.Equal(2, summary.TotalRecords);
        Assert.Equal(2, summary.TotalSessions);
        Assert.Equal(1, summary.PresentCount);
        Assert.Equal(1, summary.AbsentCount);
        Assert.Equal(50, summary.AttendancePercentage);
    }

    [Fact]
    public void Team_Attendance_Should_Use_Recorded_History_Across_All_Players()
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
            Name = "U17 Gold",
            AgeGroup = "U17",
            Academy = academy,
            Coach = coach,
            IsActive = true,
        };

        var playerA = new Player
        {
            Id = Guid.NewGuid(),
            FirstName = "Liam",
            LastName = "Khumalo",
            DateOfBirth = new DateOnly(2010, 5, 12),
            Academy = academy,
            Team = team,
            IsActive = true,
        };

        var playerB = new Player
        {
            Id = Guid.NewGuid(),
            FirstName = "Zane",
            LastName = "Mokoena",
            DateOfBirth = new DateOnly(2011, 3, 8),
            Academy = academy,
            Team = team,
            IsActive = true,
        };

        team.Players.Add(playerA);
        team.Players.Add(playerB);

        var session = new TrainingSession
        {
            Id = Guid.NewGuid(),
            Team = team,
            Coach = coach,
            SessionDate = new DateTime(2026, 4, 18),
            StartTime = TimeSpan.FromHours(18),
            DurationMinutes = 60,
            Focus = "Transition play",
        };

        var present = new TrainingAttendance
        {
            Id = Guid.NewGuid(),
            TrainingSession = session,
            Player = playerA,
            Status = AttendanceStatus.Present,
        };

        var absent = new TrainingAttendance
        {
            Id = Guid.NewGuid(),
            TrainingSession = session,
            Player = playerB,
            Status = AttendanceStatus.Absent,
        };

        session.Attendance.Add(present);
        session.Attendance.Add(absent);
        team.TrainingSessions.Add(session);

        var summary = AttendanceStatisticsCalculator.CalculateForTeam(team);

        Assert.Equal(2, summary.TotalRecords);
        Assert.Equal(1, summary.TotalSessions);
        Assert.Equal(1, summary.PresentCount);
        Assert.Equal(1, summary.AbsentCount);
        Assert.Equal(50, summary.AttendancePercentage);
    }
}
