using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using GrassrootsFootball.API;
using GrassrootsFootball.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace GrassrootsFootball.Tests;

// Regression coverage for the default administrator: startup created admin@grassroots.local with
// the password Admin123! whenever the database was empty, in every environment. Each test runs the
// API against its own new, empty SQLite file.
public class InitialAdministratorTests : IDisposable
{
    private const string DevelopmentAdminEmail = "admin@grassroots.local";
    private const string DevelopmentAdminPassword = "Admin123!";

    private readonly string _databasePath = Path.Combine(AppContext.BaseDirectory, $"startup-{Guid.NewGuid():N}.db");
    private readonly string _signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Startup_Outside_Development_Fails_Without_A_Configured_Administrator(string environment)
    {
        using var host = CreateHost(environment);

        var exception = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        Assert.Contains("InitialAdministrator:Email", Messages(exception));
        using var db = OpenDatabase();
        Assert.Empty(db.Users);
        Assert.Empty(db.Academies);
    }

    [Fact]
    public async Task Startup_Outside_Development_Creates_Only_The_Configured_Administrator()
    {
        var email = $"first-admin-{Guid.NewGuid():N}@example.com";
        var password = $"Pw{Guid.NewGuid():N}!A1";

        using (var host = CreateHost("Production", email, password))
        {
            using var client = host.CreateClient();

            var developmentLogin = await client.PostAsJsonAsync("/api/auth/login", new { Email = DevelopmentAdminEmail, Password = DevelopmentAdminPassword });
            Assert.Equal(HttpStatusCode.Unauthorized, developmentLogin.StatusCode);

            await AuthorizeAsync(client, email, password);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/secure/admin")).StatusCode);
            Assert.Empty((await client.GetFromJsonAsync<JsonElement>("/api/academies")).EnumerateArray());
        }

        // Once an administrator exists, later starts no longer need the configuration.
        using (var restarted = CreateHost("Production"))
        {
            using var client = restarted.CreateClient();
            await AuthorizeAsync(client, email, password);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/secure/admin")).StatusCode);
        }

        using var db = OpenDatabase();
        Assert.Equal(email, Assert.Single(db.Users).Email);
    }

    [Fact]
    public void Startup_Fails_When_The_Configured_Administrator_Password_Is_Rejected()
    {
        const string weakPassword = "weakpass";
        using var host = CreateHost("Production", $"first-admin-{Guid.NewGuid():N}@example.com", weakPassword);

        var exception = Assert.ThrowsAny<Exception>(() => host.CreateClient());

        var messages = Messages(exception);
        Assert.Contains("could not be created", messages);
        Assert.DoesNotContain(weakPassword, messages);
        using var db = OpenDatabase();
        Assert.Empty(db.Users);
    }

    [Fact]
    public async Task Development_Seeds_Sample_Data_And_The_Development_Administrator()
    {
        using var host = CreateHost("Development");
        using var client = host.CreateClient();

        await AuthorizeAsync(client, DevelopmentAdminEmail, DevelopmentAdminPassword);

        Assert.NotEmpty((await client.GetFromJsonAsync<JsonElement>("/api/academies")).EnumerateArray());
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
    }

    private WebApplicationFactory<Program> CreateHost(string environment, string? adminEmail = null, string? adminPassword = null)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_databasePath}");
            builder.UseSetting("JwtSettings:SecretKey", _signingKey);
            builder.UseSetting("Academy:Id", string.Empty);
            builder.UseSetting("InitialAdministrator:Email", adminEmail ?? string.Empty);
            builder.UseSetting("InitialAdministrator:Password", adminPassword ?? string.Empty);
        });
    }

    private ApplicationDbContext OpenDatabase()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite($"Data Source={_databasePath}")
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task AuthorizeAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("token").GetString());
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
