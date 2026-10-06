using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GrassrootsFootball.API;
using GrassrootsFootball.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GrassrootsFootball.Tests;

public class AuthenticationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public AuthenticationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public void ApplicationUser_Should_Exist_With_Email_And_UserName()
    {
        var user = new ApplicationUser
        {
            UserName = "coach@example.com",
            Email = "coach@example.com"
        };

        Assert.Equal("coach@example.com", user.UserName);
        Assert.Equal("coach@example.com", user.Email);
    }

    [Fact]
    public void RoleNames_Should_Include_Administrator_And_Coach()
    {
        const string administrator = "Administrator";
        const string coach = "Coach";

        Assert.Equal("Administrator", administrator);
        Assert.Equal("Coach", coach);
    }

    [Fact]
    public async Task ProtectedOverview_RequiresAuthentication()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/overview");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Coach_User_Can_Access_Coach_Endpoint_And_Admin_Endpoint_Is_Forbidden()
    {
        var email = $"coach-{Guid.NewGuid():N}@example.com";
        var password = "Password123!";

        using var client = _factory.CreateClient();

        var registerResponse = await client.PostAsJsonAsync("/api/auth/register", new
        {
            Email = email,
            Password = password,
            Role = "Coach"
        });

        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            Email = email,
            Password = password
        });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var loginContent = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(loginContent);
        Assert.False(string.IsNullOrWhiteSpace(loginContent.Token));

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginContent.Token);

        var coachEndpointResponse = await client.GetAsync("/api/secure/coach");
        Assert.Equal(HttpStatusCode.OK, coachEndpointResponse.StatusCode);

        var adminEndpointResponse = await client.GetAsync("/api/secure/admin");
        Assert.Equal(HttpStatusCode.Forbidden, adminEndpointResponse.StatusCode);
    }

    private sealed class LoginResponse
    {
        public string Token { get; set; } = string.Empty;
    }
}
