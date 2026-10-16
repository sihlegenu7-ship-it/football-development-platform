using GrassrootsFootball.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GrassrootsFootball.API;

// Logins are tied to Coach records by email, compared without regard to case as Identity does for
// login emails. When more than one Coach record matches, the login is ambiguous and is treated as
// having no Coach record, so access fails closed instead of picking one academy.
internal static class CoachLookup
{
    public static IQueryable<Coach> MatchingEmail(IQueryable<Coach> coaches, string email)
    {
        var normalizedEmail = email.Trim().ToUpperInvariant();
        return coaches.Where(c => c.Email.ToUpper() == normalizedEmail);
    }

    public static async Task<Coach?> FindForLoginAsync(IQueryable<Coach> coaches, string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        var matches = await MatchingEmail(coaches, email).Take(2).ToListAsync();
        return matches.Count == 1 ? matches[0] : null;
    }
}
