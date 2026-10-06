namespace GrassrootsFootball.Domain.Entities;

public enum AttendanceStatus
{
    Present,
    Absent,
    Excused
}

public class TrainingAttendance
{
    private TrainingSession? _trainingSession;
    private Player? _player;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TrainingSessionId { get; private set; }
    public Guid PlayerId { get; private set; }
    public AttendanceStatus Status { get; set; } = AttendanceStatus.Present;
    public string? Notes { get; set; }
    public DateTime RecordedAt { get; set; } = DateTime.UtcNow;

    public TrainingSession TrainingSession
    {
        get => _trainingSession ?? throw new InvalidOperationException("Training session is not assigned.");
        set
        {
            _trainingSession = value;
            TrainingSessionId = value.Id;
        }
    }

    public Player Player
    {
        get => _player ?? throw new InvalidOperationException("Player is not assigned.");
        set
        {
            _player = value;
            PlayerId = value.Id;
        }
    }
}
