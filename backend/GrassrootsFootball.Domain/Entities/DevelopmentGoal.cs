namespace GrassrootsFootball.Domain.Entities;

public class DevelopmentGoal
{
    private Player? _player;
    private Coach? _coach;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; private set; }
    public Guid CoachId { get; private set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Category { get; set; } = string.Empty;
    public int CurrentValue { get; set; }
    public int TargetValue { get; set; }
    public DateTime Deadline { get; set; }
    public string Status { get; set; } = "Active";
    public string? CoachNotes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Player Player
    {
        get => _player ?? throw new InvalidOperationException("Player is not assigned.");
        set
        {
            _player = value;
            PlayerId = value.Id;
        }
    }

    public Coach Coach
    {
        get => _coach ?? throw new InvalidOperationException("Coach is not assigned.");
        set
        {
            _coach = value;
            CoachId = value.Id;
        }
    }
}
