using System.Net;
using System.Net.Http.Json;
using GrassrootsFootball.API;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace GrassrootsFootball.Tests;

public class LoginSecurityTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Password = "Password123!";
    private const string WrongPassword = "WrongPassword123!";

    private readonly WebApplicationFactory<Program> _factory;

    public LoginSecurityTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
    }

    [Fact]
    public async Task Account_Is_Locked_After_Five_Wrong_Passwords_Even_With_The_Right_Password()
    {
        var email = await CreateCoachAsync();
        using var client = _factory.CreateClient();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var wrong = await LoginAsync(client, email, WrongPassword);
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        }

        var right = await LoginAsync(client, email, Password);

        Assert.Equal(HttpStatusCode.Unauthorized, right.StatusCode);
    }

    [Fact]
    public async Task Successful_Login_Resets_The_Failed_Attempt_Count()
    {
        var email = await CreateCoachAsync();
        using var client = _factory.CreateClient();

        for (var attempt = 0; attempt < 4; attempt++)
        {
            await LoginAsync(client, email, WrongPassword);
        }

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, email, Password)).StatusCode);

        for (var attempt = 0; attempt < 4; attempt++)
        {
            await LoginAsync(client, email, WrongPassword);
        }

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, email, Password)).StatusCode);
    }

    [Fact]
    public async Task Unknown_Email_Wrong_Password_And_Locked_Account_Give_The_Same_Response()
    {
        var email = await CreateCoachAsync();
        using var client = _factory.CreateClient();

        var unknown = await LoginAsync(client, $"nobody-{Guid.NewGuid():N}@example.com", WrongPassword);
        var wrong = await LoginAsync(client, email, WrongPassword);
        for (var attempt = 0; attempt < 4; attempt++)
        {
            await LoginAsync(client, email, WrongPassword);
        }

        var locked = await LoginAsync(client, email, Password);

        var unknownBody = await unknown.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        Assert.Contains("Invalid email or password", unknownBody);
        Assert.Equal(unknownBody, await wrong.Content.ReadAsStringAsync());
        Assert.Equal(unknownBody, await locked.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_Requests_Over_The_Per_Client_Limit_Are_Rejected_With_429()
    {
        using var limitedFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["LoginSecurity:AttemptsPerMinutePerClient"] = "3",
                })));
        using var client = limitedFactory.CreateClient();
        var email = $"nobody-{Guid.NewGuid():N}@example.com";

        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, email, WrongPassword)).StatusCode);
        }

        var rejected = await LoginAsync(client, email, WrongPassword);

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Contains("Too many sign-in attempts", await rejected.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Rate_Limit_Applies_Only_To_Login()
    {
        using var limitedFactory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["LoginSecurity:AttemptsPerMinutePerClient"] = "1",
                })));
        using var client = limitedFactory.CreateClient();

        for (var request = 0; request < 5; request++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        }
    }

    [Theory]
    [InlineData(0, 15, 10)]
    [InlineData(5, 0, 10)]
    [InlineData(5, 15, 0)]
    public void Invalid_Settings_Are_Reported(int maxFailedAccessAttempts, int lockoutMinutes, int attemptsPerMinute)
    {
        var settings = new LoginSecuritySettings
        {
            MaxFailedAccessAttempts = maxFailedAccessAttempts,
            LockoutMinutes = lockoutMinutes,
            AttemptsPerMinutePerClient = attemptsPerMinute,
        };

        Assert.NotNull(settings.GetProblem());
    }

    [Fact]
    public void Invalid_Configuration_Stops_Startup()
    {
        using var misconfigured = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["LoginSecurity:LockoutMinutes"] = "0",
                })));

        var exception = Assert.ThrowsAny<Exception>(() => misconfigured.CreateClient());

        Assert.Contains("LoginSecurity", exception.ToString());
    }

    [Fact]
    public void Default_Settings_Are_Valid()
    {
        Assert.Null(new LoginSecuritySettings().GetProblem());
    }

    private async Task<string> CreateCoachAsync()
    {
        var email = $"lockout-{Guid.NewGuid():N}@example.com";
        await TestAccounts.CreateUserAsync(_factory, email, Password, "Coach");
        return email;
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password = password });
}
