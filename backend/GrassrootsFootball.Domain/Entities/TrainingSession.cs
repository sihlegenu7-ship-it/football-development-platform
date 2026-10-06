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
}
