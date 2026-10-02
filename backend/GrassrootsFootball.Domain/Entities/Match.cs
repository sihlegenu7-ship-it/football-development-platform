namespace GrassrootsFootball.Domain.Entities;

public class Match
{
    private Team? _team;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Opponent { get; set; } = string.Empty;
    public DateTime MatchDate { get; set; }
    public string Competition { get; set; } = string.Empty;
    public string? Venue { get; set; }
    public string? Result { get; set; }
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

    public ICollection<PlayerMatchStatistic> PlayerStatistics { get; set; } = new List<PlayerMatchStatistic>();
}
