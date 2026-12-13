namespace GrassrootsFootball.API;

// Limits on password guessing, read from the "LoginSecurity" configuration section.
public sealed class LoginSecuritySettings
{
    // Wrong passwords allowed for one account before its sign-in is paused.
    public int MaxFailedAccessAttempts { get; set; } = 5;

    // How long a paused account stays paused.
    public int LockoutMinutes { get; set; } = 15;

    // Login requests allowed from one client address per minute, across all accounts.
    public int AttemptsPerMinutePerClient { get; set; } = 10;

    // Returns why the settings are unusable, or null when they are valid.
    public string? GetProblem()
    {
        if (MaxFailedAccessAttempts < 1)
        {
            return "MaxFailedAccessAttempts must be at least 1.";
        }

        if (LockoutMinutes < 1)
        {
            return "LockoutMinutes must be at least 1.";
        }

        if (AttemptsPerMinutePerClient < 1)
        {
            return "AttemptsPerMinutePerClient must be at least 1.";
        }

        return null;
    }
}
