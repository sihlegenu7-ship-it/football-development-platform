using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GrassrootsFootball.API;
using GrassrootsFootball.Domain.Entities;
using GrassrootsFootball.Infrastructure.Data;
using GrassrootsFootball.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GrassrootsFootball.Tests;

public class CoachManagementTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public CoachManagementTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public async Task CoachManagement_RequiresAuthentication()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/coaches");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task CoachManagement_RequiresAdministratorRole()
    {
        var coachUser = await RegisterAndLoginAsync("Coach");
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", coachUser.Token);

        var response = await client.GetAsync("/api/coaches");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Administrator_Can_List_And_Create_Coaches()
    {
        var adminUser = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminUser.Token);

        var listBefore = await client.GetAsync("/api/coaches");
        Assert.Equal(HttpStatusCode.OK, listBefore.StatusCode);

        var createResponse = await client.PostAsJsonAsync("/api/coaches", new
        {
            FirstName = "Nandi",
            LastName = "Mokoena",
            Email = $"nandi-{Guid.NewGuid():N}@example.com",
            Phone = "+27123456789",
            AcademyId = academy.Id
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<CoachResponse>();
        Assert.NotNull(created);
        Assert.Equal(academy.Id, created!.AcademyId);

        var listAfter = await client.GetAsync("/api/coaches");
        Assert.Equal(HttpStatusCode.OK, listAfter.StatusCode);

        var coaches = await listAfter.Content.ReadFromJsonAsync<List<CoachResponse>>();
        Assert.NotNull(coaches);
        Assert.Contains(coaches!, c => c.Id == created.Id);
    }

    [Fact]
    public async Task Administrator_Can_Update_Coach_Details_But_Not_Move_Them_To_Another_Academy()
    {
        var adminUser = await RegisterAndLoginAsync("Administrator");
        var academyA = await SeedAcademyAsync();
        var academyB = await SeedForeignAcademyAsync();

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminUser.Token);

        var createResponse = await client.PostAsJsonAsync("/api/coaches", new
        {
            FirstName = "Lerato",
            LastName = "Botha",
            Email = $"lerato-{Guid.NewGuid():N}@example.com",
            Phone = "+27881234567",
            AcademyId = academyA.Id
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<CoachResponse>();
        Assert.NotNull(created);

        var updateResponse = await client.PutAsJsonAsync($"/api/coaches/{created!.Id}", new
        {
            FirstName = "Lerato",
            LastName = "Mokoena",
            Email = created.Email,
            Phone = "+27889999999"
        });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var academyAssignResponse = await client.PostAsJsonAsync($"/api/coaches/{created.Id}/academy", new
        {
            AcademyId = academyB.Id
        });

        Assert.Equal(HttpStatusCode.BadRequest, academyAssignResponse.StatusCode);

        var updatedCoach = await client.GetAsync($"/api/coaches/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, updatedCoach.StatusCode);

        var coach = await updatedCoach.Content.ReadFromJsonAsync<CoachResponse>();
        Assert.NotNull(coach);
        Assert.Equal("Mokoena", coach!.LastName);
        Assert.Equal(academyA.Id, coach.AcademyId);
    }

    [Fact]
    public async Task Administrator_Can_Assign_Coach_To_Team_Within_Same_Academy()
    {
        var adminUser = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var team = await SeedTeamAsync(academy.Id, "U15 Development");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminUser.Token);

        var createResponse = await client.PostAsJsonAsync("/api/coaches", new
        {
            FirstName = "Kagiso",
            LastName = "Ndlovu",
            Email = $"kagiso-{Guid.NewGuid():N}@example.com",
            Phone = "+27112223333",
            AcademyId = academy.Id
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var coach = await createResponse.Content.ReadFromJsonAsync<CoachResponse>();
        Assert.NotNull(coach);

        var assignResponse = await client.PostAsJsonAsync($"/api/coaches/{coach!.Id}/team", new
        {
            TeamId = team.Id
        });

        Assert.Equal(HttpStatusCode.OK, assignResponse.StatusCode);

        var coachDetailResponse = await client.GetAsync($"/api/coaches/{coach.Id}");
        Assert.Equal(HttpStatusCode.OK, coachDetailResponse.StatusCode);

        var coachDetail = await coachDetailResponse.Content.ReadFromJsonAsync<CoachDetailResponse>();
        Assert.NotNull(coachDetail);
        Assert.Contains(coachDetail!.TeamIds, id => id == team.Id);
        Assert.Contains(coachDetail.TeamNames, name => name == team.Name);
    }

    [Fact]
    public async Task Administrator_Cannot_Assign_Coach_To_Team_From_Different_Academy()
    {
        var adminUser = await RegisterAndLoginAsync("Administrator");
        var academyA = await SeedAcademyAsync();
        var academyB = await SeedForeignAcademyAsync();
        var teamInAcademyB = await SeedTeamAsync(academyB.Id, "U13 Academy B");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminUser.Token);

        var createResponse = await client.PostAsJsonAsync("/api/coaches", new
        {
            FirstName = "Aphiwe",
            LastName = "Mokoena",
            Email = $"aphiwe-{Guid.NewGuid():N}@example.com",
            Phone = "+27112224444",
            AcademyId = academyA.Id
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var coach = await createResponse.Content.ReadFromJsonAsync<CoachResponse>();
        Assert.NotNull(coach);

        var assignResponse = await client.PostAsJsonAsync($"/api/coaches/{coach!.Id}/team", new
        {
            TeamId = teamInAcademyB.Id
        });

        Assert.Equal(HttpStatusCode.BadRequest, assignResponse.StatusCode);
    }

    [Fact]
    public async Task Administrator_Cannot_Create_Duplicate_Coach_Email()
    {
        var adminUser = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();
        var email = $"duplicate-{Guid.NewGuid():N}@example.com";

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminUser.Token);

        var firstResponse = await client.PostAsJsonAsync("/api/coaches", new
        {
            FirstName = "First",
            LastName = "Coach",
            Email = email,
            Phone = "+27110000001",
            AcademyId = academy.Id
        });

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);

        var duplicateResponse = await client.PostAsJsonAsync("/api/coaches", new
        {
            FirstName = "Second",
            LastName = "Coach",
            Email = email,
            Phone = "+27110000002",
            AcademyId = academy.Id
        });

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
    }

    [Fact]
    public async Task Invalid_Coach_Assignment_Data_Returns_Validation_Errors()
    {
        var adminUser = await RegisterAndLoginAsync("Administrator");
        var academy = await SeedAcademyAsync();

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminUser.Token);

        var createResponse = await client.PostAsJsonAsync("/api/coaches", new
        {
            FirstName = "Invalid",
            LastName = "Coach",
            Email = $"invalid-{Guid.NewGuid():N}@example.com",
            AcademyId = (await SeedForeignAcademyAsync()).Id
        });

        Assert.Equal(HttpStatusCode.BadRequest, createResponse.StatusCode);

        var coach = await CreateCoachAsync(academy.Id, adminUser.Token);
        var badAcademyResponse = await client.PostAsJsonAsync($"/api/coaches/{coach.Id}/academy", new
        {
            AcademyId = Guid.Empty
        });

        Assert.Equal(HttpStatusCode.BadRequest, badAcademyResponse.StatusCode);

        var badTeamResponse = await client.PostAsJsonAsync($"/api/coaches/{coach.Id}/team", new
        {
            TeamId = Guid.Empty
        });

        Assert.Equal(HttpStatusCode.BadRequest, badTeamResponse.StatusCode);
    }

    private async Task<(string Token, string Email)> RegisterAndLoginAsync(string role)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new ApplicationRole(role));
        }

        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@example.com";
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        var result = await userManager.CreateAsync(user, "Password123!");
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));
        }

        await userManager.AddToRoleAsync(user, role);

        using var client = _factory.CreateClient();
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            Email = email,
            Password = "Password123!"
        });

        var payload = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        if (payload == null || string.IsNullOrWhiteSpace(payload.Token))
        {
            throw new InvalidOperationException("Login failed for test user.");
        }

        return (payload.Token, email);
    }

    // This platform's academy. Tests seed their teams and coaches into it.
    private async Task<Academy> SeedAcademyAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await TestDatabase.OurAcademyAsync(db);
    }

    // Another academy row, standing for data outside this platform's academy.
    private async Task<Academy> SeedForeignAcademyAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await TestDatabase.AddForeignAcademyAsync(db);
    }

    private async Task<Team> SeedTeamAsync(Guid academyId, string name)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var academy = await db.Academies.FirstAsync(a => a.Id == academyId);
        var team = new Team
        {
            Name = name,
            AgeGroup = "U15",
            Academy = academy,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        db.Teams.Add(team);
        await db.SaveChangesAsync();
        return team;
    }

    private async Task<CoachResponse> CreateCoachAsync(Guid academyId, string token)
    {
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.PostAsJsonAsync("/api/coaches", new
        {
            FirstName = "Coach",
            LastName = "Test",
            Email = $"coach-{Guid.NewGuid():N}@example.com",
            Phone = "+27110000000",
            AcademyId = academyId
        });

        if (response.StatusCode != HttpStatusCode.Created)
        {
            throw new InvalidOperationException($"Coach creation failed: {(int)response.StatusCode} {response.StatusCode}");
        }

        var coach = await response.Content.ReadFromJsonAsync<CoachResponse>();
        return coach!;
    }

    private sealed class LoginResponse
    {
        public string Token { get; set; } = string.Empty;
    }

    private sealed class CoachResponse
    {
        public Guid Id { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public Guid AcademyId { get; set; }
    }

    private sealed class CoachDetailResponse
    {
        public Guid Id { get; set; }
        public List<Guid> TeamIds { get; set; } = new();
        public List<string> TeamNames { get; set; } = new();
    }
}
