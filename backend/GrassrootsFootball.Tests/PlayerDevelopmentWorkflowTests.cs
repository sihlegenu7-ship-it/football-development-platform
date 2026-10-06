using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using GrassrootsFootball.API;
using GrassrootsFootball.Domain.Entities;
using GrassrootsFootball.Infrastructure.Data;
using GrassrootsFootball.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GrassrootsFootball.Tests;

public class PlayerDevelopmentWorkflowTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public PlayerDevelopmentWorkflowTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public async Task Coach_Can_Create_And_List_Assessments_For_Authorized_Player()
    {
        var coachUser = await RegisterAndLoginAsync("Coach", "coach.assessment@example.com");
        var academy = await SeedAcademyAsync("Authorized Academy");
        var coach = await SeedCoachAsync(academy.Id, "Coach", "Assessment", coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id, "U15 Blue");
        var player = await SeedPlayerAsync(academy.Id, team.Id, "Liam", "Smith");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", coachUser.Token);

        var createResponse = await client.PostAsJsonAsync($"/api/players/{player.Id}/assessments", new
        {
            assessmentDate = DateTime.UtcNow,
            category = "Technical",
            area = "Passing",
            score = 78,
            notes = "Passing tempo improved."
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<PlayerAssessmentResponse>();
        Assert.NotNull(created);
        Assert.Equal("Passing", created!.Area);
        Assert.Equal(78, created.Score);

        var listResponse = await client.GetAsync($"/api/players/{player.Id}/assessments");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        var list = await listResponse.Content.ReadFromJsonAsync<List<PlayerAssessmentResponse>>();
        Assert.NotNull(list);
        Assert.Contains(list!, item => item.PlayerId == player.Id && item.Score == 78);
    }

    [Fact]
    public async Task Assessment_History_Preserves_Multiple_Assessments()
    {
        var coachUser = await RegisterAndLoginAsync("Coach", "coach.history@example.com");
        var academy = await SeedAcademyAsync("History Academy");
        var coach = await SeedCoachAsync(academy.Id, "Coach", "History", coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id, "U17 Gold");
        var player = await SeedPlayerAsync(academy.Id, team.Id, "Aiden", "Morel");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", coachUser.Token);

        await client.PostAsJsonAsync($"/api/players/{player.Id}/assessments", new
        {
            assessmentDate = new DateTime(2026, 2, 15, 0, 0, 0, DateTimeKind.Utc),
            category = "Technical",
            area = "Passing",
            score = 70,
            notes = "First assessment"
        });

        await client.PostAsJsonAsync($"/api/players/{player.Id}/assessments", new
        {
            assessmentDate = new DateTime(2026, 5, 20, 0, 0, 0, DateTimeKind.Utc),
            category = "Technical",
            area = "Passing",
            score = 82,
            notes = "Second assessment"
        });

        var listResponse = await client.GetAsync($"/api/players/{player.Id}/assessments");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        var list = await listResponse.Content.ReadFromJsonAsync<List<PlayerAssessmentResponse>>();
        Assert.NotNull(list);
        Assert.Equal(2, list!.Count);
        Assert.Contains(list, item => item.Score == 70);
        Assert.Contains(list, item => item.Score == 82);
    }

    [Fact]
    public async Task Coach_Can_Update_Existing_Assessment_Without_Losing_History()
    {
        var coachUser = await RegisterAndLoginAsync("Coach", "coach.update@example.com");
        var academy = await SeedAcademyAsync("Update Academy");
        var coach = await SeedCoachAsync(academy.Id, "Coach", "Update", coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id, "U13 Red");
        var player = await SeedPlayerAsync(academy.Id, team.Id, "Neo", "Khumalo");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", coachUser.Token);

        var firstAssessmentResponse = await client.PostAsJsonAsync($"/api/players/{player.Id}/assessments", new
        {
            assessmentDate = new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc),
            category = "Tactical",
            area = "Positioning",
            score = 74,
            notes = "Original notes"
        });

        var firstAssessment = await firstAssessmentResponse.Content.ReadFromJsonAsync<PlayerAssessmentResponse>();
        Assert.NotNull(firstAssessment);

        var secondAssessmentResponse = await client.PostAsJsonAsync($"/api/players/{player.Id}/assessments", new
        {
            assessmentDate = new DateTime(2026, 4, 15, 0, 0, 0, DateTimeKind.Utc),
            category = "Tactical",
            area = "Positioning",
            score = 82,
            notes = "Second assessment"
        });

        var secondAssessment = await secondAssessmentResponse.Content.ReadFromJsonAsync<PlayerAssessmentResponse>();
        Assert.NotNull(secondAssessment);

        var updateResponse = await client.PutAsJsonAsync($"/api/players/{player.Id}/assessments/{firstAssessment!.Id}", new
        {
            assessmentDate = new DateTime(2026, 1, 15, 0, 0, 0, DateTimeKind.Utc),
            category = "Tactical",
            area = "Positioning",
            score = 86,
            notes = "Updated notes"
        });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var updated = await updateResponse.Content.ReadFromJsonAsync<PlayerAssessmentResponse>();
        Assert.NotNull(updated);
        Assert.Equal(86, updated!.Score);
        Assert.Equal("Updated notes", updated.Notes);

        var listResponse = await client.GetAsync($"/api/players/{player.Id}/assessments");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        var history = await listResponse.Content.ReadFromJsonAsync<List<PlayerAssessmentResponse>>();
        Assert.NotNull(history);
        Assert.Equal(2, history!.Count);
        Assert.Contains(history, item => item.Id == firstAssessment.Id && item.Score == 86);
        Assert.Contains(history, item => item.Id == secondAssessment.Id && item.Score == 82);
    }

    [Fact]
    public async Task Invalid_Assessment_Data_Is_Rejected()
    {
        var coachUser = await RegisterAndLoginAsync("Coach", "coach.invalid@example.com");
        var academy = await SeedAcademyAsync("Invalid Academy");
        var coach = await SeedCoachAsync(academy.Id, "Coach", "Invalid", coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id, "U15 Development");
        var player = await SeedPlayerAsync(academy.Id, team.Id, "Sipho", "Ndlovu");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", coachUser.Token);

        var invalidScore = await client.PostAsJsonAsync($"/api/players/{player.Id}/assessments", new
        {
            assessmentDate = DateTime.UtcNow,
            category = "Technical",
            area = "Passing",
            score = 150,
            notes = "Too high"
        });

        Assert.Equal(HttpStatusCode.BadRequest, invalidScore.StatusCode);

        var missingArea = await client.PostAsJsonAsync($"/api/players/{player.Id}/assessments", new
        {
            assessmentDate = DateTime.UtcNow,
            category = "Technical",
            area = "",
            score = 60,
            notes = "Missing area"
        });

        Assert.Equal(HttpStatusCode.BadRequest, missingArea.StatusCode);
    }

    [Fact]
    public async Task Unauthorized_Coach_Cannot_Manage_Other_Academy_Player()
    {
        var authorizedUser = await RegisterAndLoginAsync("Coach", "coach.authorized.other@example.com");
        var academy = await SeedAcademyAsync("Authorized Academy B");
        var coach = await SeedCoachAsync(academy.Id, "Coach", "Other", authorizedUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id, "U16 Blue");
        var player = await SeedPlayerAsync(academy.Id, team.Id, "Mpho", "Dlamini");

        var outsiderUser = await RegisterAndLoginAsync("Coach", "coach.outsider@example.com");
        var outsiderAcademy = await SeedAcademyAsync("Outsider Academy");
        var outsiderCoach = await SeedCoachAsync(outsiderAcademy.Id, "Coach", "Outsider", outsiderUser.Email);
        var outsiderTeam = await SeedTeamAsync(outsiderAcademy.Id, outsiderCoach.Id, "U16 Red");
        var outsiderPlayer = await SeedPlayerAsync(outsiderAcademy.Id, outsiderTeam.Id, "Thabo", "Mokoena");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", outsiderUser.Token);

        var response = await client.PostAsJsonAsync($"/api/players/{player.Id}/assessments", new
        {
            assessmentDate = DateTime.UtcNow,
            category = "Technical",
            area = "Dribbling",
            score = 65,
            notes = "Unauthorized"
        });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var unauthorizedPlayerResponse = await client.GetAsync($"/api/players/{outsiderPlayer.Id}/assessments");
        Assert.Equal(HttpStatusCode.OK, unauthorizedPlayerResponse.StatusCode);
    }

    [Fact]
    public async Task Administrator_Without_Coach_Record_Cannot_Assign_Arbitrary_Academy_Coach()
    {
        var adminUser = await RegisterAndLoginAsync("Administrator", "admin.nocoach@example.com");
        var academy = await SeedAcademyAsync("Admin Coach Safety Academy");
        var academyCoach = await SeedCoachAsync(academy.Id, "Coach", "Academy", "academy.coach@example.com");
        var team = await SeedTeamAsync(academy.Id, academyCoach.Id, "U16 Black");
        var player = await SeedPlayerAsync(academy.Id, team.Id, "Lethabo", "Mokoena");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminUser.Token);

        var assessmentResponse = await client.PostAsJsonAsync($"/api/players/{player.Id}/assessments", new
        {
            assessmentDate = DateTime.UtcNow,
            category = "Technical",
            area = "Passing",
            score = 74,
            notes = "Should be rejected for no coach identity"
        });

        Assert.Equal(HttpStatusCode.Forbidden, assessmentResponse.StatusCode);

        var goalResponse = await client.PostAsJsonAsync($"/api/players/{player.Id}/development-goals", new
        {
            title = "Passing accuracy",
            description = "Improve passing under pressure.",
            category = "Technical",
            currentValue = 52,
            targetValue = 80,
            deadline = DateTime.UtcNow.AddMonths(2),
            status = "Active",
            coachNotes = "Should be rejected for no coach identity"
        });

        Assert.Equal(HttpStatusCode.Forbidden, goalResponse.StatusCode);

        var listAssessments = await client.GetAsync($"/api/players/{player.Id}/assessments");
        Assert.Equal(HttpStatusCode.OK, listAssessments.StatusCode);
        var assessments = await listAssessments.Content.ReadFromJsonAsync<List<PlayerAssessmentResponse>>();
        Assert.NotNull(assessments);
        Assert.Empty(assessments!);

        var listGoals = await client.GetAsync($"/api/players/{player.Id}/development-goals");
        Assert.Equal(HttpStatusCode.OK, listGoals.StatusCode);
        var goals = await listGoals.Content.ReadFromJsonAsync<List<PlayerDevelopmentGoalResponse>>();
        Assert.NotNull(goals);
        Assert.Empty(goals!);
    }

    [Fact]
    public async Task Authorized_Coach_Can_Create_And_Update_Development_Goal()
    {
        var coachUser = await RegisterAndLoginAsync("Coach", "coach.goal@example.com");
        var academy = await SeedAcademyAsync("Goal Academy");
        var coach = await SeedCoachAsync(academy.Id, "Coach", "Goal", coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id, "U15 Gold");
        var player = await SeedPlayerAsync(academy.Id, team.Id, "Kagiso", "Ndlovu");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", coachUser.Token);

        var createResponse = await client.PostAsJsonAsync($"/api/players/{player.Id}/development-goals", new
        {
            title = "Passing accuracy",
            description = "Improve passing under pressure.",
            category = "Technical",
            currentValue = 60,
            targetValue = 80,
            deadline = DateTime.UtcNow.AddMonths(2),
            status = "Active",
            coachNotes = "Focus on receiving under pressure."
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        var created = await createResponse.Content.ReadFromJsonAsync<PlayerDevelopmentGoalResponse>();
        Assert.NotNull(created);
        Assert.Equal("Passing accuracy", created!.Title);

        var listResponse = await client.GetAsync($"/api/players/{player.Id}/development-goals");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        var list = await listResponse.Content.ReadFromJsonAsync<List<PlayerDevelopmentGoalResponse>>();
        Assert.NotNull(list);
        Assert.Contains(list!, item => item.Title == "Passing accuracy");

        var updateResponse = await client.PutAsJsonAsync($"/api/players/{player.Id}/development-goals/{created.Id}", new
        {
            title = "Passing accuracy",
            description = "Improve passing under pressure.",
            category = "Technical",
            currentValue = 78,
            targetValue = 80,
            deadline = DateTime.UtcNow.AddMonths(2),
            status = "In Progress",
            coachNotes = "Progress improving."
        });

        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        var updated = await updateResponse.Content.ReadFromJsonAsync<PlayerDevelopmentGoalResponse>();
        Assert.NotNull(updated);
        Assert.Equal("In Progress", updated!.Status);
        Assert.Equal(78, updated.CurrentValue);
    }

    [Fact]
    public async Task Invalid_Goal_Data_Is_Rejected()
    {
        var coachUser = await RegisterAndLoginAsync("Coach", "coach.goal.invalid@example.com");
        var academy = await SeedAcademyAsync("Goal Invalid Academy");
        var coach = await SeedCoachAsync(academy.Id, "Coach", "GoalInvalid", coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id, "U13 Blue");
        var player = await SeedPlayerAsync(academy.Id, team.Id, "Nkosinathi", "Mokoena");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", coachUser.Token);

        var invalidStatus = await client.PostAsJsonAsync($"/api/players/{player.Id}/development-goals", new
        {
            title = "Dribbling",
            description = "Improve close control.",
            category = "Technical",
            currentValue = 55,
            targetValue = 80,
            deadline = DateTime.UtcNow.AddMonths(1),
            status = "Not a valid status",
            coachNotes = "Invalid status"
        });

        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);

        var invalidDeadline = await client.PostAsJsonAsync($"/api/players/{player.Id}/development-goals", new
        {
            title = "Dribbling",
            description = "Improve close control.",
            category = "Technical",
            currentValue = 55,
            targetValue = 80,
            deadline = DateTime.UtcNow.AddDays(-1),
            status = "Active",
            coachNotes = "Past deadline"
        });

        Assert.Equal(HttpStatusCode.BadRequest, invalidDeadline.StatusCode);

        var negativeCurrentValue = await client.PostAsJsonAsync($"/api/players/{player.Id}/development-goals", new
        {
            title = "Dribbling",
            description = "Improve close control.",
            category = "Technical",
            currentValue = -1,
            targetValue = 80,
            deadline = DateTime.UtcNow.AddMonths(1),
            status = "Active",
            coachNotes = "Negative current value"
        });

        Assert.Equal(HttpStatusCode.BadRequest, negativeCurrentValue.StatusCode);
    }

    [Fact]
    public async Task Player_Profile_Reflects_Stored_Assessment_And_Goal_Data()
    {
        var coachUser = await RegisterAndLoginAsync("Coach", "coach.profile.data@example.com");
        var academy = await SeedAcademyAsync("Profile Academy");
        var coach = await SeedCoachAsync(academy.Id, "Coach", "Profile", coachUser.Email);
        var team = await SeedTeamAsync(academy.Id, coach.Id, "U17 Blue");
        var player = await SeedPlayerAsync(academy.Id, team.Id, "Musa", "Molefe");

        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", coachUser.Token);

        await client.PostAsJsonAsync($"/api/players/{player.Id}/assessments", new
        {
            assessmentDate = DateTime.UtcNow,
            category = "Technical",
            area = "Passing",
            score = 82,
            notes = "Good technique"
        });

        await client.PostAsJsonAsync($"/api/players/{player.Id}/development-goals", new
        {
            title = "Passing accuracy",
            description = "Improve passing tempo.",
            category = "Technical",
            currentValue = 68,
            targetValue = 80,
            deadline = DateTime.UtcNow.AddMonths(2),
            status = "Active",
            coachNotes = "Steady improvement."
        });

        var profileResponse = await client.GetAsync($"/api/players/{player.Id}/profile");
        Assert.Equal(HttpStatusCode.OK, profileResponse.StatusCode);

        var profile = await profileResponse.Content.ReadFromJsonAsync<PlayerProfileApiResponse>();
        Assert.NotNull(profile);
        Assert.Contains(profile!.Assessments, item => item.Area == "Passing" && item.Score == 82);
        Assert.Contains(profile.DevelopmentGoals, item => item.Title == "Passing accuracy" && item.CurrentValue == 68);
    }

    private async Task<LoginResponse> RegisterAndLoginAsync(string role, string email)
    {
        using var client = _factory.CreateClient();
        var password = "Password123!";
        var uniqueEmail = email.Contains('@')
            ? email.Replace("@", $"+{Guid.NewGuid():N}@")
            : $"{email}+{Guid.NewGuid():N}@example.com";

        var registerResponse = await client.PostAsJsonAsync("/api/auth/register", new
        {
            Email = uniqueEmail,
            Password = password,
            Role = role
        });

        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            Email = uniqueEmail,
            Password = password
        });

        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        var loginContent = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(loginContent);
        Assert.False(string.IsNullOrWhiteSpace(loginContent!.Token));

        loginContent.Email = uniqueEmail;
        return loginContent;
    }

    private async Task<Academy> SeedAcademyAsync(string name)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var academy = new Academy
        {
            Name = name,
            Description = "Testing academy",
            Location = "Cape Town",
            ContactEmail = $"{Guid.NewGuid():N}@example.com",
            IsActive = true,
        };

        db.Academies.Add(academy);
        await db.SaveChangesAsync();

        return academy;
    }

    private async Task<Coach> SeedCoachAsync(Guid academyId, string firstName, string lastName, string email)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var academy = await db.Academies.FirstAsync(a => a.Id == academyId);
        var coach = new Coach
        {
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            Phone = "+27123456789",
            Academy = academy,
        };

        db.Coaches.Add(coach);
        await db.SaveChangesAsync();

        return coach;
    }

    private async Task<Team> SeedTeamAsync(Guid academyId, Guid coachId, string name)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var academy = await db.Academies.FirstAsync(a => a.Id == academyId);
        var coach = await db.Coaches.FirstAsync(c => c.Id == coachId);

        var team = new Team
        {
            Name = name,
            AgeGroup = "U15",
            Academy = academy,
            Coach = coach,
            IsActive = true,
        };

        db.Teams.Add(team);
        await db.SaveChangesAsync();

        return team;
    }

    private async Task<Player> SeedPlayerAsync(Guid academyId, Guid teamId, string firstName, string lastName)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var academy = await db.Academies.FirstAsync(a => a.Id == academyId);
        var team = await db.Teams.FirstAsync(t => t.Id == teamId);

        var player = new Player
        {
            FirstName = firstName,
            LastName = lastName,
            PreferredFoot = "Right",
            DateOfBirth = new DateOnly(2012, 4, 12),
            Academy = academy,
            Team = team,
            IsActive = true,
        };

        db.Players.Add(player);
        await db.SaveChangesAsync();

        return player;
    }

    private sealed class LoginResponse
    {
        public string Token { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
    }

    private sealed class PlayerAssessmentResponse
    {
        public Guid Id { get; set; }
        public Guid PlayerId { get; set; }
        public Guid CoachId { get; set; }
        public DateTime AssessmentDate { get; set; }
        public string Category { get; set; } = string.Empty;
        public string Area { get; set; } = string.Empty;
        public int Score { get; set; }
        public string? Notes { get; set; }
    }

    private sealed class PlayerDevelopmentGoalResponse
    {
        public Guid Id { get; set; }
        public Guid PlayerId { get; set; }
        public Guid CoachId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public int CurrentValue { get; set; }
        public int TargetValue { get; set; }
        public DateTime Deadline { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? CoachNotes { get; set; }
    }

    private sealed class PlayerProfileApiResponse
    {
        public List<PlayerAssessmentResponse> Assessments { get; set; } = new();
        public List<PlayerDevelopmentGoalResponse> DevelopmentGoals { get; set; } = new();
    }
}
