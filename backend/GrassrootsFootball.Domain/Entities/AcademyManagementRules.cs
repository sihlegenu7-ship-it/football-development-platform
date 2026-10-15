using System.Net.Mail;

namespace GrassrootsFootball.Domain.Entities;

public static class AcademyManagementRules
{
    public const int AcademyNameMaxLength = 200;
    public const int DescriptionMaxLength = 1000;
    public const int LocationMaxLength = 200;
    public const int ContactEmailMaxLength = 200;
    public const int ContactPhoneMaxLength = 50;
    public const int TeamNameMaxLength = 200;
    public const int AgeGroupMaxLength = 50;

    public static IReadOnlyDictionary<string, string[]> ValidateAcademyDetails(
        string? name,
        string? description,
        string? location,
        string? contactEmail,
        string? contactPhone)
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

        return errors;
    }

    public static IReadOnlyDictionary<string, string[]> ValidateTeamDetails(string? name, string? ageGroup)
    {
        var errors = new Dictionary<string, string[]>();

        AddRequiredError(errors, "name", "Team name", name, TeamNameMaxLength);
        AddRequiredError(errors, "ageGroup", "Age group", ageGroup, AgeGroupMaxLength);

        return errors;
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
