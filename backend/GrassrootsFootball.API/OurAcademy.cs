using System.Security.Claims;
using GrassrootsFootball.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GrassrootsFootball.API;

// The academy the current request works in. The platform hosts several academies, and every
// academy-owned read and write is confined to this one:
//   - a coach always works in the academy their Coach record belongs to;
//   - an administrator works in the academy named by the X-Academy-Id header (the website sends
//     the one picked in its academy switcher). Without the header: the Academy:Id setting if it
//     names an academy, otherwise the first academy by name (active ones first).
// (The class keeps its earlier name, from when the platform ran a single academy.)
public sealed class OurAcademy
{
    public const string HeaderName = "X-Academy-Id";

    private readonly ApplicationDbContext _db;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly Guid? _configuredId;
    private Task<Guid?>? _id;

    public OurAcademy(ApplicationDbContext db, IConfiguration configuration, IHttpContextAccessor httpContextAccessor)
    {
        _db = db;
        _httpContextAccessor = httpContextAccessor;
        _configuredId = ParseConfiguredId(configuration);
    }

    public static Guid? ParseConfiguredId(IConfiguration configuration)
    {
        var value = configuration["Academy:Id"];
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!Guid.TryParse(value, out var id) || id == Guid.Empty)
        {
            throw new InvalidOperationException(
                "Academy:Id must be the ID of an existing academy record, or empty. See docs/initial-administrator.md.");
        }

        return id;
    }

    // The current academy's ID, or null when there is none. Resolved once per request.
    public Task<Guid?> GetIdAsync() => _id ??= ResolveAsync();

    // Why there is no current academy, or null when there is one.
    public async Task<string?> GetProblemAsync()
    {
        if (await GetIdAsync() is not null)
        {
            return null;
        }

        var user = _httpContextAccessor.HttpContext?.User;
        if (user is not null && !user.IsInRole("Administrator") && user.IsInRole("Coach"))
        {
            return "Your coach account is not linked to an academy. Ask an administrator.";
        }

        if (RequestedId() is not null)
        {
            return "The selected academy does not exist.";
        }

        return "No academy has been set up yet. An administrator creates one with POST /api/academies.";
    }

    private async Task<Guid?> ResolveAsync()
    {
        var user = _httpContextAccessor.HttpContext?.User;

        if (user is not null && !user.IsInRole("Administrator"))
        {
            // Coaches (and anyone else) never choose: they are bound to their own academy.
            var email = user.FindFirstValue(ClaimTypes.Email);
            var coach = await CoachLookup.FindForLoginAsync(_db.Coaches.AsNoTracking(), email);
            return coach?.AcademyId;
        }

        if (RequestedId() is { } requestedId)
        {
            // An unknown ID is an error, not a silent fallback to another academy.
            return await _db.Academies.AnyAsync(a => a.Id == requestedId) ? requestedId : null;
        }

        if (_configuredId is { } configuredId && await _db.Academies.AnyAsync(a => a.Id == configuredId))
        {
            return configuredId;
        }

        // Active academies first; a deactivated one still counts, so its records stay readable and
        // writes get the "academy is deactivated" answer rather than "no academy".
        return await _db.Academies
            .OrderByDescending(a => a.IsActive)
            .ThenBy(a => a.Name)
            .Select(a => (Guid?)a.Id)
            .FirstOrDefaultAsync();
    }

    private Guid? RequestedId()
    {
        var value = _httpContextAccessor.HttpContext?.Request.Headers[HeaderName].ToString();
        return Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;
    }
}
