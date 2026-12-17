namespace GrassrootsFootball.Domain.Entities;

public class Academy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Location { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }

    // Optional branding, shown only in this academy's own areas of the platform:
    // a logo (site path such as /images/club/crest.png, or an https address) and a #RRGGBB colour.
    public string? LogoUrl { get; set; }
    public string? BrandColour { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Deactivation is a soft state change: teams, coaches and players stay linked
    // so the academy's historical records remain intact.
    public void Deactivate()
    {
        IsActive = false;
    }

    public ICollection<Team> Teams { get; set; } = new List<Team>();
    public ICollection<Coach> Coaches { get; set; } = new List<Coach>();
    public ICollection<Player> Players { get; set; } = new List<Player>();
}
