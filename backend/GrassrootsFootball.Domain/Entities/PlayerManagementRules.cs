namespace GrassrootsFootball.Domain.Entities;

public static class PlayerManagementRules
{
    public const int NameMaxLength = 100;
    public const int RelationshipMaxLength = 50;
    public const int PhoneMaxLength = 30;
    public const int EmailMaxLength = 200;

    public static readonly IReadOnlyList<string> PreferredFootOptions = new[] { "Left", "Right", "Both" };

    public const string Goalkeeper = "Goalkeeper";
    public static readonly IReadOnlyList<string> PositionOptions = new[] { Goalkeeper, "Defender", "Midfielder", "Forward" };
    public const int PositionMaxLength = 30;

    // A sensible ceiling for one player in one youth match; stops typing mistakes such as 50 goals.
    public const int MaxGoalsOrAssistsPerMatch = 20;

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

    // Parent or guardian details are optional, but permission (consent) can only be recorded with
    // the guardian's name, a way to reach them, and the date it was given (not in the future).
    // Unticking consent records that it was withdrawn.
    public static IReadOnlyDictionary<string, string[]> ValidateGuardian(
        string? guardianName,
        string? relationship,
        string? phone,
        string? email,
        bool consentGiven,
        DateOnly? consentDate,
        DateOnly today)
    {
        var errors = new Dictionary<string, string[]>();

        AddLengthError(errors, "guardianName", "Guardian name", guardianName, NameMaxLength);
        AddLengthError(errors, "guardianRelationship", "Relationship", relationship, RelationshipMaxLength);

        if (!string.IsNullOrWhiteSpace(phone))
        {
            var trimmed = phone.Trim();
            var digits = trimmed.Count(char.IsDigit);
            if (trimmed.Length > PhoneMaxLength || digits < 9 || digits > 15 || trimmed.Any(c => !char.IsDigit(c) && c is not (' ' or '+' or '-' or '(' or ')')))
            {
                errors["guardianPhone"] = new[] { "Enter a valid phone number, for example 073 123 4567." };
            }
        }

        if (!string.IsNullOrWhiteSpace(email))
        {
            var trimmed = email.Trim();
            var at = trimmed.IndexOf('@');
            if (trimmed.Length > EmailMaxLength || at < 1 || at != trimmed.LastIndexOf('@') || !trimmed[(at + 1)..].Contains('.') || trimmed.Any(char.IsWhiteSpace))
            {
                errors["guardianEmail"] = new[] { "Enter a valid email address." };
            }
        }

        if (consentGiven)
        {
            if (string.IsNullOrWhiteSpace(guardianName))
            {
                errors.TryAdd("guardianName", new[] { "Enter the guardian's name to record their permission." });
            }

            if (string.IsNullOrWhiteSpace(phone) && string.IsNullOrWhiteSpace(email))
            {
                errors.TryAdd("guardianPhone", new[] { "Enter a phone number or email for the guardian to record their permission." });
            }

            if (!consentDate.HasValue)
            {
                errors["consentDate"] = new[] { "Enter the date permission was given." };
            }
            else if (consentDate.Value > today)
            {
                errors["consentDate"] = new[] { "The permission date cannot be in the future." };
            }
        }

        return errors;
    }

    private static void AddLengthError(Dictionary<string, string[]> errors, string field, string label, string? value, int max)
    {
        if (!string.IsNullOrWhiteSpace(value) && value.Trim().Length > max)
        {
            errors[field] = new[] { $"{label} cannot be longer than {max} characters." };
        }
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

    public static string? NormalizePosition(string? position)
    {
        if (string.IsNullOrWhiteSpace(position))
        {
            return null;
        }

        var trimmed = position.Trim();
        return PositionOptions.FirstOrDefault(option => option.Equals(trimmed, StringComparison.OrdinalIgnoreCase));
    }

    // Blank is allowed (position not recorded yet); anything else must be one of the options.
    public static string? ValidatePosition(string? position)
    {
        return !string.IsNullOrWhiteSpace(position) && NormalizePosition(position) is null
            ? $"Position must be one of: {string.Join(", ", PositionOptions)}."
            : null;
    }

    public static bool IsGoalkeeper(Player player) => string.Equals(player.Position, Goalkeeper, StringComparison.Ordinal);

    // Rules for one player's goals, assists and clean sheet in one match.
    public static IReadOnlyDictionary<string, string[]> ValidateMatchStats(
        int goals,
        int assists,
        bool cleanSheet,
        bool isGoalkeeper,
        DateTime matchDate,
        DateOnly today)
    {
        var errors = new Dictionary<string, string[]>();

        if (goals < 0 || goals > MaxGoalsOrAssistsPerMatch)
        {
            errors["goals"] = new[] { $"Goals must be between 0 and {MaxGoalsOrAssistsPerMatch}." };
        }

        if (assists < 0 || assists > MaxGoalsOrAssistsPerMatch)
        {
            errors["assists"] = new[] { $"Assists must be between 0 and {MaxGoalsOrAssistsPerMatch}." };
        }

        if (cleanSheet && !isGoalkeeper)
        {
            errors["cleanSheet"] = new[] { "Only goalkeepers can be credited with a clean sheet." };
        }

        if (DateOnly.FromDateTime(matchDate) > today)
        {
            errors["matchId"] = new[] { "Stats can only be recorded for a match that has been played." };
        }

        return errors;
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
