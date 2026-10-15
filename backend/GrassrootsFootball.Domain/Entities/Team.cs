namespace GrassrootsFootball.Domain.Entities;

public class Team
{
    private Academy? _academy;
    private Coach? _coach;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string AgeGroup { get; set; } = string.Empty;
    public Guid AcademyId { get; private set; }
    public Guid? CoachId { get; private set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Academy Academy
    {
        get => _academy ?? throw new InvalidOperationException("Academy is not assigned.");
        set
        {
            _academy = value;
            AcademyId = value.Id;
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

    public void AssignCoach(Coach coach)
    {
        var error = AcademyManagementRules.ValidateCoachAssignment(this, coach);
        if (error is not null)
        {
            throw new InvalidOperationException(error);
        }

        Coach = coach;
    }

    // Deactivation is a soft state change: players, coach, matches and training
    // sessions stay linked so development history remains intact.
    public void Deactivate()
    {
        IsActive = false;
    }

    public ICollection<Player> Players { get; set; } = new List<Player>();
    public ICollection<Match> Matches { get; set; } = new List<Match>();
    public ICollection<TrainingSession> TrainingSessions { get; set; } = new List<TrainingSession>();
    public ICollection<DevelopmentReport> DevelopmentReports { get; set; } = new List<DevelopmentReport>();
}
