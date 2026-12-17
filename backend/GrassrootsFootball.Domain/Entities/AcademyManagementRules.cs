using System.Net.Mail;

namespace GrassrootsFootball.Domain.Entities;

public static class AcademyManagementRules
{
    public const int AcademyNameMaxLength = 200;
    public const int DescriptionMaxLength = 1000;
    public const int LocationMaxLength = 200;
    public const int ContactEmailMaxLength = 200;
    public const int ContactPhoneMaxLength = 50;
    public const int LogoUrlMaxLength = 300;
    public const int TeamNameMaxLength = 200;
    public const int AgeGroupMaxLength = 50;

    public static IReadOnlyDictionary<string, string[]> ValidateAcademyDetails(
        string? name,
        string? description,
        string? location,
        string? contactEmail,
        string? contactPhone,
        string? logoUrl = null,
        string? brandColour = null)
    {
        var errors = new Dictionary<string, string[]>();

        AddRequiredError(errors, "name", "Academy name", name, AcademyNameMaxLength);
        AddLengthError(errors, "description", "Description", description, DescriptionMaxLength);
        AddLengthError(errors, "location", "Location", location, LocationMaxLength);
        AddLengthError(errors, "contactPhone", "Contact phone", contactPhone, ContactPhoneMaxLength);

        if (!AddLengthError(errors, "contactEmail", "Contact email", contactEmail, ContactEmailMaxLength)
            && !string.IsNullOrWhiteSpace(contactEmail)
            && !IsValidEmail(contactEmail.Trim()))
        {
            errors["contactEmail"] = new[] { "Contact email must be a valid email address." };
        }

        ValidateAcademyBranding(errors, logoUrl, brandColour);

        return errors;
    }

    // Optional branding. The logo is a path on this website (/images/...) or an https address;
    // the colour is #RRGGBB. Anything else could break the page or load content from elsewhere.
    private static void ValidateAcademyBranding(Dictionary<string, string[]> errors, string? logoUrl, string? brandColour)
    {
        if (!AddLengthError(errors, "logoUrl", "Logo address", logoUrl, LogoUrlMaxLength)
            && !string.IsNullOrWhiteSpace(logoUrl)
            && !IsAllowedLogoUrl(logoUrl.Trim()))
        {
            errors["logoUrl"] = new[] { "Logo address must start with / (a file on this site) or https://." };
        }

        if (!string.IsNullOrWhiteSpace(brandColour) && NormalizeBrandColour(brandColour) is null)
        {
            errors["brandColour"] = new[] { "Brand colour must be a hex colour such as #6CAADD." };
        }
    }

    public static string? NormalizeBrandColour(string? value)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length != 7 || trimmed[0] != '#'
            || !trimmed.Skip(1).All(Uri.IsHexDigit))
        {
            return null;
        }

        return trimmed.ToLowerInvariant();
    }

    private static bool IsAllowedLogoUrl(string value)
    {
        if (value.StartsWith('/'))
        {
            // Site paths only: "//host" would be another site, and backslashes or quotes have no place in a path.
            return !value.StartsWith("//") && value.IndexOfAny(new[] { '\\', '"', '\'', '(', ')', ' ' }) < 0;
        }

        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && value.IndexOfAny(new[] { '"', '\'', '(', ')', ' ' }) < 0;
    }

    // The academy's sections. Every team belongs to exactly one; the website filters by them.
    public static readonly IReadOnlyList<string> AgeGroupOptions = new[] { "U9", "U11", "U13", "U15", "U17", "U19", "First team" };

    public static IReadOnlyDictionary<string, string[]> ValidateTeamDetails(string? name, string? ageGroup)
    {
        var errors = new Dictionary<string, string[]>();

        AddRequiredError(errors, "name", "Team name", name, TeamNameMaxLength);
        AddRequiredError(errors, "ageGroup", "Age group", ageGroup, AgeGroupMaxLength);

        if (!errors.ContainsKey("ageGroup") && NormalizeAgeGroup(ageGroup) is null)
        {
            errors["ageGroup"] = new[] { $"Age group must be one of: {string.Join(", ", AgeGroupOptions)}." };
        }

        return errors;
    }

    // Maps accepted spellings to the stored section name: "u13", "Under 13", "Under-13" and "U-13"
    // become "U13"; "First team", "First" and "Firsts" become "First team". Anything else is null.
    public static string? NormalizeAgeGroup(string? ageGroup)
    {
        if (string.IsNullOrWhiteSpace(ageGroup))
        {
            return null;
        }

        var compact = new string(ageGroup.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
        if (compact is "FIRSTTEAM" or "FIRST" or "FIRSTS")
        {
            return "First team";
        }

        if (compact.StartsWith("UNDER", StringComparison.Ordinal))
        {
            compact = "U" + compact["UNDER".Length..];
        }

        return AgeGroupOptions.FirstOrDefault(option => option == compact);
    }

    public static string? ValidateTeamCreation(Academy academy)
    {
        ArgumentNullException.ThrowIfNull(academy);

        return academy.IsActive ? null : "Teams cannot be added to an inactive academy.";
    }

    public static string? ValidateCoachAssignment(Team team, Coach coach)
    {
        ArgumentNullException.ThrowIfNull(team);
        ArgumentNullException.ThrowIfNull(coach);

        if (!team.IsActive)
        {
            return "Coaches cannot be assigned to an inactive team.";
        }

        if (coach.AcademyId != team.AcademyId)
        {
            return "Coach must belong to the same academy as the team.";
        }

        return null;
    }

    private static void AddRequiredError(Dictionary<string, string[]> errors, string field, string label, string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors[field] = new[] { $"{label} is required." };
            return;
        }

        AddLengthError(errors, field, label, value, maxLength);
    }

    private static bool AddLengthError(Dictionary<string, string[]> errors, string field, string label, string? value, int maxLength)
    {
        if (value is null || value.Trim().Length <= maxLength)
        {
            return false;
        }

        errors[field] = new[] { $"{label} cannot be longer than {maxLength} characters." };
        return true;
    }

    private static bool IsValidEmail(string value)
    {
        return MailAddress.TryCreate(value, out var address) && address.Address == value;
    }
}
