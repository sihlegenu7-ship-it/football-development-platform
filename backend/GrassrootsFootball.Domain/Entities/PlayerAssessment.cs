namespace GrassrootsFootball.Domain.Entities;

public class PlayerAssessment
{
    private Player? _player;
    private Coach? _coach;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; private set; }
    public Guid CoachId { get; private set; }
    public DateTime AssessmentDate { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public int Score { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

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
