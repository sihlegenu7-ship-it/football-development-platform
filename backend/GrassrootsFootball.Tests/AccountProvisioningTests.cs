using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GrassrootsFootball.API;
using GrassrootsFootball.Domain.Entities;
using GrassrootsFootball.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GrassrootsFootball.Tests;

// Regression coverage for account claiming: public registration let anyone create a login, and
// logins are tied to Coach records by unverified email, so registering a coach's email first
// inherited that coach's academy access. Only administrators may now create accounts.
public class AccountProvisioningTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Password = "Password123!";

    private readonly WebApplicationFactory<Program> _factory;

    public AccountProvisioningTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Coach")]
    [InlineData("Administrator")]
    public async Task Anonymous_Registration_Is_Disabled_And_Creates_No_Account(string? role)
    {
        using var client = _factory.CreateClient();
        var email = UniqueEmail();

        var register = await client.PostAsJsonAsync("/api/auth/register", new { Email = email, Password, Role = role });

        Assert.Equal(HttpStatusCode.Forbidden, register.StatusCode);
        Assert.Contains("disabled", (await register.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password })).StatusCode);
    }

    [Fact]
    public async Task Anonymous_Caller_Cannot_Claim_An_Existing_Coachs_Email()
    {
        var coach = await SeedCoachRecordAsync(UniqueEmail());
        using var client = _factory.CreateClient();

        var claim = await client.PostAsJsonAsync("/api/auth/register", new { Email = coach.Email, Password, Role = "Coach" });
        Assert.Equal(HttpStatusCode.Forbidden, claim.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { Email = coach.Email, Password })).StatusCode);

        var claimWithDifferentCase = await client.PostAsJsonAsync("/api/auth/register", new { Email = coach.Email.ToUpperInvariant(), Password });
        Assert.Equal(HttpStatusCode.Forbidden, claimWithDifferentCase.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { Email = coach.Email.ToUpperInvariant(), Password })).StatusCode);
    }

    [Fact]
    public async Task Registration_Is_Disabled_For_Administrators_Too()
    {
        using var admin = await AdministratorClientAsync();

        var register = await admin.PostAsJsonAsync("/api/auth/register", new { Email = UniqueEmail(), Password, Role = "Coach" });

        Assert.Equal(HttpStatusCode.Forbidden, register.StatusCode);
    }

    [Fact]
    public async Task Create_User_Rejects_Anonymous_And_Coach_Callers()
    {
        using var anonymous = _factory.CreateClient();
        var anonymousResponse = await anonymous.PostAsJsonAsync("/api/auth/users", new { Email = UniqueEmail(), Password, Role = "Administrator" });
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);

        var coachEmail = UniqueEmail();
        await TestAccounts.CreateUserAsync(_factory, coachEmail, Password, "Coach");
        using var coach = await LoginAsync(coachEmail);

        var targetEmail = UniqueEmail();
        var coachResponse = await coach.PostAsJsonAsync("/api/auth/users", new { Email = targetEmail, Password, Role = "Administrator" });
        Assert.Equal(HttpStatusCode.Forbidden, coachResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/auth/login", new { Email = targetEmail, Password })).StatusCode);
    }

    [Fact]
    public async Task Administrator_Can_Create_An_Administrator()
    {
        using var admin = await AdministratorClientAsync();
        var email = UniqueEmail();

        var create = await admin.PostAsJsonAsync("/api/auth/users", new { Email = email, Password, Role = "administrator" });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        Assert.Equal("Administrator", (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("role").GetString());

        using var newAdmin = await LoginAsync(email);
        Assert.Equal(HttpStatusCode.OK, (await newAdmin.GetAsync("/api/secure/admin")).StatusCode);
    }

    [Fact]
    public async Task Administrator_Creates_Coach_Login_Bound_To_The_Coach_Record()
    {
        var coach = await SeedCoachRecordAsync(UniqueEmail());
        using var admin = await AdministratorClientAsync();

        var create = await admin.PostAsJsonAsync("/api/auth/users", new { Email = $"  {coach.Email.ToUpperInvariant()} ", Password, Role = "Coach" });

        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        Assert.Equal(coach.Email, (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("email").GetString());

        using var coachClient = await LoginAsync(coach.Email);
        var academies = await coachClient.GetFromJsonAsync<JsonElement>("/api/academies");
        Assert.Equal(coach.AcademyId, Assert.Single(academies.EnumerateArray()).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Administrator_Cannot_Create_Coach_Login_Without_A_Coach_Record()
    {
        using var admin = await AdministratorClientAsync();
        var email = UniqueEmail();

        var create = await admin.PostAsJsonAsync("/api/auth/users", new { Email = email, Password, Role = "Coach" });

        Assert.Equal(HttpStatusCode.BadRequest, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await admin.PostAsJsonAsync("/api/auth/login", new { Email = email, Password })).StatusCode);
    }

    [Fact]
    public async Task Administrator_Cannot_Create_Coach_Login_When_Coach_Records_Are_Ambiguous()
    {
        var email = UniqueEmail();
        await SeedCoachRecordAsync(email);
        await SeedCoachRecordAsync(email.ToUpperInvariant());
        using var admin = await AdministratorClientAsync();

        var create = await admin.PostAsJsonAsync("/api/auth/users", new { Email = email, Password, Role = "Coach" });

        Assert.Equal(HttpStatusCode.Conflict, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await admin.PostAsJsonAsync("/api/auth/login", new { Email = email, Password })).StatusCode);
    }

    [Fact]
    public async Task Administrator_Cannot_Create_A_Second_Login_For_The_Same_Email()
    {
        var coach = await SeedCoachRecordAsync(UniqueEmail());
        using var admin = await AdministratorClientAsync();

        var first = await admin.PostAsJsonAsync("/api/auth/users", new { Email = coach.Email, Password, Role = "Coach" });
        var second = await admin.PostAsJsonAsync("/api/auth/users", new { Email = coach.Email, Password, Role = "Administrator" });

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Owner")]
    public async Task Administrator_Create_User_Requires_A_Known_Role(string? role)
    {
        using var admin = await AdministratorClientAsync();

        var response = await admin.PostAsJsonAsync("/api/auth/users", new { Email = UniqueEmail(), Password, Role = role });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Coach_Records_Cannot_Share_An_Email_That_Differs_Only_By_Case()
    {
        var existing = await SeedCoachRecordAsync(UniqueEmail());
        using var admin = await AdministratorClientAsync();

        var create = await admin.PostAsJsonAsync("/api/coaches", new
        {
            firstName = "Second",
            lastName = "Coach",
            email = $" {existing.Email.ToUpperInvariant()} ",
            academyId = existing.AcademyId,
        });

        Assert.Equal(HttpStatusCode.Conflict, create.StatusCode);
    }

    private async Task<HttpClient> AdministratorClientAsync()
    {
        var email = UniqueEmail();
        await TestAccounts.CreateUserAsync(_factory, email, Password, "Administrator");
        return await LoginAsync(email);
    }

    private async Task<HttpClient> LoginAsync(string email)
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("token").GetString());
        return client;
    }

    // Seeds the Coach record directly so tests can also create states the API now refuses, such
    // as two records whose emails differ only by case.
    private async Task<Coach> SeedCoachRecordAsync(string email)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var academy = new Academy { Name = $"Academy-{Guid.NewGuid():N}", IsActive = true };
        var coach = new Coach { FirstName = "Coach", LastName = Guid.NewGuid().ToString("N"), Email = email, Academy = academy };
        db.Academies.Add(academy);
        db.Coaches.Add(coach);
        await db.SaveChangesAsync();
        return coach;
    }

    private static string UniqueEmail() => $"provisioning-{Guid.NewGuid():N}@example.com";
}
