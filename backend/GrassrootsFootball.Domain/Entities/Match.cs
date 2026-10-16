namespace GrassrootsFootball.Domain.Entities;

public class Match
{
    private Team? _team;

    public Guid Id { get; set; } = Guid.NewGuid();
    // The opposing club is an external club typed in by name; it has no account, academy or team
    // record on this platform.
    public string Opponent { get; set; } = string.Empty;

    // Null for fixtures recorded before home/away was tracked.
    public bool? IsHome { get; set; }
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
