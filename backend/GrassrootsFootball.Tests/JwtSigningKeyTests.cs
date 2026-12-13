using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GrassrootsFootball.API;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace GrassrootsFootball.Tests;

// Regression coverage for the JWT signing key: appsettings.json shipped a placeholder key that
// became the live key in any non-development deployment, letting anyone with the source sign
// their own tokens, including Administrator tokens. Keys are never written to test output.
public class JwtSigningKeyTests : IDisposable
{
    private const string FormerPlaceholderKey = "replace-this-with-a-strong-secret-in-local-secrets-or-user-secrets";

    private readonly string _databasePath = Path.Combine(AppContext.BaseDirectory, $"jwt-{Guid.NewGuid():N}.db");

    public static TheoryData<string, string> RejectedKeys => new()
    {
        { "blank", "" },
        { "whitespace", "   " },
        { "former appsettings.json placeholder", FormerPlaceholderKey },
        { "appsettings.Development.json key", DevelopmentKey() },
        { "short", "Xy7#kL2!pQ9@" },
        { "single repeated character", new string('a', 64) },
        { "two alternating characters", string.Concat(Enumerable.Repeat("ab", 32)) },
        { "contains a placeholder marker", $"changeme-{RandomKey()}" },
    };

    [Theory]
    [MemberData(nameof(RejectedKeys))]
    public void Key_Rules_Outside_Development_Reject_Missing_Placeholder_And_Weak_Keys(string description, string key)
    {
        var problem = new JwtSettings { SecretKey = key }.GetSecretKeyProblem(isDevelopment: false);

        Assert.True(problem is not null, $"Expected the {description} key to be rejected.");
        Assert.False(key.Trim().Length > 0 && problem!.Contains(key.Trim()), "The reason must not repeat the key.");
    }

    [Fact]
    public void Key_Rules_Accept_A_Generated_Random_Key_In_Every_Environment()
    {
        var settings = new JwtSettings { SecretKey = RandomKey() };

        Assert.Null(settings.GetSecretKeyProblem(isDevelopment: false));
        Assert.Null(settings.GetSecretKeyProblem(isDevelopment: true));
    }

    [Fact]
    public void Key_Rules_In_Development_Accept_The_Development_Key_But_Not_A_Blank_One()
    {
        Assert.Null(new JwtSettings { SecretKey = DevelopmentKey() }.GetSecretKeyProblem(isDevelopment: true));
        Assert.NotNull(new JwtSettings { SecretKey = " " }.GetSecretKeyProblem(isDevelopment: true));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Startup_Outside_Development_Fails_When_No_Key_Is_Supplied(string environment)
    {
        // No override: the shipped appsettings.json must not provide a usable key.
        using var host = CreateHost(environment, signingKey: null);

        var messages = Messages(Assert.ThrowsAny<Exception>(() => host.CreateClient()));

        Assert.Contains("JwtSettings__SecretKey", messages);
        Assert.False(File.Exists(_databasePath), "Startup must stop before the database is touched.");
    }

    [Theory]
    [MemberData(nameof(RejectedKeys))]
    public void Startup_In_Production_Fails_With_A_Placeholder_Or_Weak_Key(string description, string key)
    {
        using var host = CreateHost("Production", key);

        var messages = Messages(Assert.ThrowsAny<Exception>(() => host.CreateClient()));

        Assert.True(messages.Contains("JwtSettings:SecretKey"), $"Expected a signing key error for the {description} key.");
        Assert.False(key.Trim().Length > 0 && messages.Contains(key.Trim()), "The error must not contain the key.");
        Assert.False(File.Exists(_databasePath), "Startup must stop before the database is touched.");
    }

    [Fact]
    public async Task Startup_In_Production_With_A_Supplied_Key_Accepts_Only_Tokens_Signed_With_It()
    {
        var signingKey = RandomKey();
        var adminEmail = $"jwt-admin-{Guid.NewGuid():N}@example.com";
        var adminPassword = $"Pw{Guid.NewGuid():N}!A1";
        using var host = CreateHost("Production", signingKey, adminEmail, adminPassword);
        using var client = host.CreateClient();

        var settings = host.Services.GetRequiredService<JwtSettings>();
        Assert.True(settings.SecretKey == signingKey, "The supplied key must be the key the API uses.");

        var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = adminEmail, Password = adminPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var issued = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

        Assert.Equal(HttpStatusCode.OK, await GetAdminEndpointAsync(client, issued));
        Assert.Equal(HttpStatusCode.OK, await GetAdminEndpointAsync(client, SignAdministratorToken(settings, signingKey)));
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAdminEndpointAsync(client, SignAdministratorToken(settings, RandomKey())));
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAdminEndpointAsync(client, SignAdministratorToken(settings, FormerPlaceholderKey)));
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAdminEndpointAsync(client, SignAdministratorToken(settings, DevelopmentKey())));
    }

    [Fact]
    public async Task Development_Starts_With_The_Development_Key()
    {
        using var host = CreateHost("Development", signingKey: null);
        using var client = host.CreateClient();

        var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = "admin@grassroots.local", Password = "Admin123!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString()!;

        Assert.Equal(HttpStatusCode.OK, await GetAdminEndpointAsync(client, token));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
    }

    private WebApplicationFactory<Program> CreateHost(string environment, string? signingKey, string? adminEmail = null, string? adminPassword = null)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_databasePath}");
            builder.UseSetting("Academy:Id", string.Empty);
            if (signingKey is not null)
            {
                builder.UseSetting("JwtSettings:SecretKey", signingKey);
            }

            builder.UseSetting("InitialAdministrator:Email", adminEmail ?? string.Empty);
            builder.UseSetting("InitialAdministrator:Password", adminPassword ?? string.Empty);
        });
    }

    private static async Task<HttpStatusCode> GetAdminEndpointAsync(HttpClient client, string token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/secure/admin");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private static string SignAdministratorToken(JwtSettings settings, string signingKey)
    {
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: settings.Issuer,
            audience: settings.Audience,
            claims: new[] { new Claim(ClaimTypes.Email, "forged@example.com"), new Claim(ClaimTypes.Role, "Administrator") },
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string RandomKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    private static string DevelopmentKey()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "GrassrootsFootball.sln")))
        {
            directory = directory.Parent;
        }

        var path = Path.Combine(directory!.FullName, "GrassrootsFootball.API", "appsettings.Development.json");
        using var settings = JsonDocument.Parse(File.ReadAllText(path));
        return settings.RootElement.GetProperty("JwtSettings").GetProperty("SecretKey").GetString()!;
    }

    private static string Messages(Exception exception)
    {
        var messages = new List<string>();
        for (var current = exception; current is not null; current = current.InnerException)
        {
            messages.Add(current.Message);
        }

        return string.Join(" | ", messages);
    }
}
