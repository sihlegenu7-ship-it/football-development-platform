namespace GrassrootsFootball.Domain.Entities;

public class PlayerMatchStatistic
{
    private Match? _match;
    private Player? _player;

    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MatchId { get; private set; }
    public Guid PlayerId { get; private set; }
    public bool Starts { get; set; }
    public int MinutesPlayed { get; set; }
    public int Goals { get; set; }
    public int Assists { get; set; }
    public int Substitutions { get; set; }

    // Goalkeepers only: the team conceded no goals while they were in goal.
    public bool CleanSheet { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Match Match
    {
        get => _match ?? throw new InvalidOperationException("Match is not assigned.");
        set
        {
            _match = value;
            MatchId = value.Id;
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
