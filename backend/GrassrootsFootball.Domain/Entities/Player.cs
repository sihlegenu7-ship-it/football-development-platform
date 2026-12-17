namespace GrassrootsFootball.Domain.Entities;

public class Player
{
    private Academy? _academy;
    private Team? _team;

    public Guid Id { get; set; } = Guid.NewGuid();
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? PreferredFoot { get; set; }

    // Goalkeeper, Defender, Midfielder or Forward. Only goalkeepers can be credited with clean sheets.
    public string? Position { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public Guid AcademyId { get; private set; }
    public Guid? TeamId { get; private set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Parent or guardian contact and their permission (POPIA consent) to keep a child's details.
    // Only administrators and the player's own coach can read or change these.
    public string? GuardianName { get; set; }
    public string? GuardianRelationship { get; set; }
    public string? GuardianPhone { get; set; }
    public string? GuardianEmail { get; set; }
    public bool ConsentGiven { get; set; }
    public DateOnly? ConsentDate { get; set; }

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

    // Undoes a deactivation; all history is still linked. The player returns to their old team only
    // if that team is still active, otherwise they come back with no team.
    public void Reactivate()
    {
        IsActive = true;
        if (Team is { IsActive: false })
        {
            Team = null;
        }
    }

    public ICollection<PlayerMatchStatistic> MatchStatistics { get; set; } = new List<PlayerMatchStatistic>();
    public ICollection<PlayerAssessment> Assessments { get; set; } = new List<PlayerAssessment>();
    public ICollection<DevelopmentGoal> DevelopmentGoals { get; set; } = new List<DevelopmentGoal>();
    public ICollection<TrainingAttendance> TrainingAttendances { get; set; } = new List<TrainingAttendance>();
    public ICollection<DevelopmentReport> DevelopmentReports { get; set; } = new List<DevelopmentReport>();
}
