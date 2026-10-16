using GrassrootsFootball.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GrassrootsFootball.API;

// The platform manages a single academy: the only academy record, or, when a database holds
// several (for example data created before single-academy mode), the record named by the
// Academy:Id setting. Every academy-owned read and write is confined to it.
public sealed class OurAcademy
{
    private readonly ApplicationDbContext _db;
    private readonly Guid? _configuredId;
    private Task<Guid?>? _id;

    public OurAcademy(ApplicationDbContext db, IConfiguration configuration)
    {
        _db = db;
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
                "Academy:Id must be the ID of an existing academy record, or empty when the database holds a single academy. See docs/initial-administrator.md.");
        }

        return id;
    }

    // Our academy's ID, or null when it cannot be determined. Resolved once per request.
    public Task<Guid?> GetIdAsync() => _id ??= ResolveAsync();

    // Why our academy cannot be determined, or null when it can.
    public async Task<string?> GetProblemAsync()
    {
        if (await GetIdAsync() is not null)
        {
            return null;
        }

        if (_configuredId is not null)
        {
            return "Academy:Id does not match an academy record.";
        }

        return await _db.Academies.AnyAsync()
            ? "Several academy records exist. Set Academy:Id (the Academy__Id environment variable) to the ID of this platform's academy."
            : "The academy has not been set up yet. An administrator creates it once with POST /api/academies.";
    }

    private async Task<Guid?> ResolveAsync()
    {
        if (_configuredId is { } configuredId)
        {
            return await _db.Academies.AnyAsync(a => a.Id == configuredId) ? configuredId : null;
        }

        var ids = await _db.Academies.Select(a => a.Id).Take(2).ToListAsync();
        return ids.Count == 1 ? ids[0] : null;
    }
}
