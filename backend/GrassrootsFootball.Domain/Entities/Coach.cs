namespace GrassrootsFootball.Domain.Entities;

public class Coach
{
    private Academy? _academy;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public Guid AcademyId { get; private set; }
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

    public ICollection<Team> Teams { get; set; } = new List<Team>();
    public ICollection<TrainingSession> TrainingSessions { get; set; } = new List<TrainingSession>();
    public ICollection<PlayerAssessment> Assessments { get; set; } = new List<PlayerAssessment>();
    public ICollection<DevelopmentGoal> DevelopmentGoals { get; set; } = new List<DevelopmentGoal>();
    public ICollection<DevelopmentReport> DevelopmentReports { get; set; } = new List<DevelopmentReport>();
}
