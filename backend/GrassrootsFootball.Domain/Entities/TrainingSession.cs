namespace GrassrootsFootball.Domain.Entities;

public class TrainingSession
{
    private Team? _team;

    public Guid Id { get; set; } = Guid.NewGuid();
    public DateOnly SessionDate { get; set; }
    public TimeOnly StartTime { get; set; }
    public int DurationMinutes { get; set; }
    public string Focus { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public Guid TeamId { get; private set; }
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

    public ICollection<AttendanceRecord> AttendanceRecords { get; set; } = new List<AttendanceRecord>();
}
