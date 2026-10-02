namespace GrassrootsFootball.Domain.Entities;

public class DevelopmentReport
{
    private Player? _player;
    private Coach? _coach;
    private Team? _team;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; private set; }
    public Guid CoachId { get; private set; }
    public Guid? TeamId { get; private set; }
    public string Season { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public int TotalMinutesPlayed { get; set; }
    public int Goals { get; set; }
    public int Assists { get; set; }
    public double AttendancePercentage { get; set; }
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;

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

    public Team? Team
    {
        get => _team;
        set
        {
            _team = value;
            TeamId = value?.Id;
        }
    }
}
