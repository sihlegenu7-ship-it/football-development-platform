namespace GrassrootsFootball.Domain.Entities;

public class Player
{
    private Academy? _academy;
    private Team? _team;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? PreferredFoot { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public Guid AcademyId { get; private set; }
    public Guid? TeamId { get; private set; }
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

    public Team? Team
    {
        get => _team;
        set
        {
            _team = value;
            TeamId = value?.Id;
        }
    }

    public void AssignToTeam(Team team)
    {
        var error = PlayerManagementRules.ValidateTeamAssignment(this, team);
        if (error is not null)
        {
            throw new InvalidOperationException(error);
        }

        Team = team;
    }

    // Deactivation is a soft state change: team, assessments, goals, attendance
    // and match statistics stay linked so development history remains intact.
    public void Deactivate()
    {
        IsActive = false;
    }

    public ICollection<PlayerMatchStatistic> MatchStatistics { get; set; } = new List<PlayerMatchStatistic>();
    public ICollection<PlayerAssessment> Assessments { get; set; } = new List<PlayerAssessment>();
    public ICollection<DevelopmentGoal> DevelopmentGoals { get; set; } = new List<DevelopmentGoal>();
    public ICollection<TrainingAttendance> TrainingAttendances { get; set; } = new List<TrainingAttendance>();
    public ICollection<DevelopmentReport> DevelopmentReports { get; set; } = new List<DevelopmentReport>();
}
