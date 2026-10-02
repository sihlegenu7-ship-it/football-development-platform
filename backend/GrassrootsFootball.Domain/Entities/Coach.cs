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
}
