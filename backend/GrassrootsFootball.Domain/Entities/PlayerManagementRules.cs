namespace GrassrootsFootball.Domain.Entities;

public static class PlayerManagementRules
{
    public const int NameMaxLength = 100;

    public static readonly IReadOnlyList<string> PreferredFootOptions = new[] { "Left", "Right", "Both" };

    public static IReadOnlyDictionary<string, string[]> ValidateDetails(
        string? firstName,
        string? lastName,
        string? preferredFoot,
        DateOnly? dateOfBirth,
        DateOnly today)
    {
        var errors = new Dictionary<string, string[]>();

        AddNameErrors(errors, "firstName", "First name", firstName);
        AddNameErrors(errors, "lastName", "Last name", lastName);

        if (!string.IsNullOrWhiteSpace(preferredFoot) && NormalizePreferredFoot(preferredFoot) is null)
        {
            errors["preferredFoot"] = new[] { $"Preferred foot must be one of: {string.Join(", ", PreferredFootOptions)}." };
        }

        if (dateOfBirth.HasValue && dateOfBirth.Value > today)
        {
            errors["dateOfBirth"] = new[] { "Date of birth cannot be in the future." };
        }

        return errors;
    }

    public static string? NormalizePreferredFoot(string? preferredFoot)
    {
        if (string.IsNullOrWhiteSpace(preferredFoot))
        {
            return null;
        }

        var trimmed = preferredFoot.Trim();
        return PreferredFootOptions.FirstOrDefault(option => option.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
    }

    public static string? ValidateTeamAssignment(Player player, Team team)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(team);

        if (!player.IsActive)
        {
            return "Inactive players cannot be assigned to a team.";
        }

        if (!team.IsActive)
        {
            return "Players cannot be assigned to an inactive team.";
        }

        if (team.AcademyId != player.AcademyId)
        {
            return "Player and team must belong to the same academy.";
        }

        return null;
    }

    private static void AddNameErrors(Dictionary<string, string[]> errors, string field, string label, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors[field] = new[] { $"{label} is required." };
        }
        else if (value.Trim().Length > NameMaxLength)
        {
            errors[field] = new[] { $"{label} cannot be longer than {NameMaxLength} characters." };
        }
    }
}
