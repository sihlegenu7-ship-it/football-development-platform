namespace GrassrootsFootball.Domain.Entities;

public class TrainingSession
{
    private Team? _team;
    private Coach? _coach;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TeamId { get; private set; }
    public Guid? CoachId { get; private set; }
    public DateTime SessionDate { get; set; } = DateTime.UtcNow;
    public TimeSpan StartTime { get; set; } = TimeSpan.FromHours(17);
    public int DurationMinutes { get; set; } = 60;
    public string Focus { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Team Team
    {
        get => _team ?? throw new InvalidOperationException("Team is not assigned.");
        set
        {
            _team = value;
            TeamId = value.Id;
        }
    }

    public Coach? Coach
    {
        get => _coach;
        set
        {
            _coach = value;
            CoachId = value?.Id;
        }
    }

    public ICollection<TrainingAttendance> Attendance { get; set; } = new List<TrainingAttendance>();

    // Keeps one record per player. New records require an active player in the
    // session's team; existing records stay correctable after transfers or deactivation.
    public TrainingAttendance RecordAttendance(Player player, AttendanceStatus status, string? notes, DateTime recordedAt)
    {
        ArgumentNullException.ThrowIfNull(player);

        var record = Attendance.FirstOrDefault(a => a.PlayerId == player.Id);
        if (record is null)
        {
            var error = TrainingManagementRules.ValidateNewAttendance(this, player);
            if (error is not null)
            {
                throw new InvalidOperationException(error);
            }

            record = new TrainingAttendance { TrainingSession = this, Player = player };
            Attendance.Add(record);
        }

        record.Status = status;
        record.Notes = notes;
        record.RecordedAt = recordedAt;
        return record;
    }
}
