namespace GrassrootsFootball.API;

public sealed class JwtSettings
{
    // A random key of at least 32 bytes (256 bits, the HMAC-SHA256 key size) is 44 characters
    // when base64-encoded, which is how docs/initial-administrator.md says to generate one.
    public const int MinimumSecretKeyLength = 44;

    private const int MinimumDistinctCharacters = 16;

    // Keys that have been committed to the repository. Anyone with the source knows them.
    private static readonly string[] CommittedKeys =
    {
        "replace-this-with-a-strong-secret-in-local-secrets-or-user-secrets",
        "replace-me-with-a-strong-local-secret-key-for-development",
    };

    private static readonly string[] PlaceholderMarkers = { "replace", "placeholder", "changeme", "change-me", "development" };

    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public int ExpiryMinutes { get; set; } = 60;

    // Anyone who knows the signing key can sign their own tokens, including Administrator tokens.
    // Development may use the committed development key; every other environment must supply a
    // strong random key from deployment secrets. Returns why the key is unacceptable, or null.
    // The reason never contains the key.
    public string? GetSecretKeyProblem(bool isDevelopment)
    {
        if (string.IsNullOrWhiteSpace(SecretKey))
        {
            return "is not configured.";
        }

        if (isDevelopment)
        {
            return null;
        }

        if (CommittedKeys.Contains(SecretKey.Trim(), StringComparer.Ordinal)
            || PlaceholderMarkers.Any(marker => SecretKey.Contains(marker, StringComparison.OrdinalIgnoreCase)))
        {
            return "is a placeholder or development value, which is not secret.";
        }

        if (SecretKey.Length < MinimumSecretKeyLength)
        {
            return $"is too short. Outside Development it must be at least {MinimumSecretKeyLength} characters.";
        }

        if (SecretKey.Distinct().Count() < MinimumDistinctCharacters)
        {
            return "is too repetitive to be a randomly generated key.";
        }

        return null;
    }
}
