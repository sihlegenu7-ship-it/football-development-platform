using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GrassrootsFootball.API;
using GrassrootsFootball.Domain.Entities;
using GrassrootsFootball.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GrassrootsFootball.Tests;

// Regression coverage for changes across teams inside the same academy: match, assessment and
// development goal writes only checked the academy, so any coach could change another team's records.
public class OwnTeamAuthorizationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Password = "Password123!";

    private readonly WebApplicationFactory<Program> _factory;

    public OwnTeamAuthorizationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
        });
    }

    [Fact]
    public async Task Coach_Cannot_Add_Change_Move_Or_Delete_Another_Teams_Matches()
    {
        var own = await SeedSquadAsync();
        var other = await SeedSquadAsync();
        using var coach = await LoginAsync(own.CoachEmail, "Coach");

        Assert.Equal(HttpStatusCode.Forbidden, (await coach.PostAsJsonAsync("/api/matches", MatchBody(other.TeamId))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coach.PutAsJsonAsync($"/api/matches/{other.MatchId}", MatchBody(other.TeamId))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coach.PutAsJsonAsync($"/api/matches/{other.MatchId}", MatchBody(own.TeamId))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coach.PutAsJsonAsync($"/api/matches/{own.MatchId}", MatchBody(other.TeamId))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coach.DeleteAsync($"/api/matches/{other.MatchId}")).StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var otherMatch = await db.Matches.AsNoTracking().SingleAsync(m => m.Id == other.MatchId);
        Assert.Equal(other.TeamId, otherMatch.TeamId);
        Assert.Equal(OriginalOpponent, otherMatch.Opponent);
        Assert.Equal(own.TeamId, (await db.Matches.AsNoTracking().SingleAsync(m => m.Id == own.MatchId)).TeamId);
        Assert.False(await db.Matches.AnyAsync(m => m.TeamId == other.TeamId && m.Id != other.MatchId));
    }

    [Fact]
    public async Task Coach_Can_Still_Add_Change_And_Delete_Their_Own_Teams_Matches()
    {
        var own = await SeedSquadAsync();
        using var coach = await LoginAsync(own.CoachEmail, "Coach");

        var create = await coach.PostAsJsonAsync("/api/matches", MatchBody(own.TeamId));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var createdId = (await create.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK, (await coach.PutAsJsonAsync($"/api/matches/{own.MatchId}", MatchBody(own.TeamId))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await coach.DeleteAsync($"/api/matches/{createdId}")).StatusCode);
    }

    [Fact]
    public async Task Administrator_Can_Change_Any_Teams_Matches()
    {
        var squad = await SeedSquadAsync();
        var another = await SeedSquadAsync();
        using var admin = await LoginAsync(UniqueEmail(), "Administrator");

        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync("/api/matches", MatchBody(squad.TeamId))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"/api/matches/{squad.MatchId}", MatchBody(another.TeamId))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.DeleteAsync($"/api/matches/{another.MatchId}")).StatusCode);
    }

    [Fact]
    public async Task Coach_Cannot_Add_Or_Change_Another_Teams_Assessments_Or_Goals()
    {
        var own = await SeedSquadAsync();
        var other = await SeedSquadAsync();
        using var coach = await LoginAsync(own.CoachEmail, "Coach");

        Assert.Equal(HttpStatusCode.Forbidden, (await coach.PostAsJsonAsync($"/api/players/{other.PlayerId}/assessments", AssessmentBody())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coach.PutAsJsonAsync($"/api/players/{other.PlayerId}/assessments/{other.AssessmentId}", AssessmentBody())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coach.PostAsJsonAsync($"/api/players/{other.PlayerId}/development-goals", GoalBody())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coach.PutAsJsonAsync($"/api/players/{other.PlayerId}/development-goals/{other.GoalId}", GoalBody())).StatusCode);

        // Reading them stays open to every coach in the academy.
        Assert.Equal(HttpStatusCode.OK, (await coach.GetAsync($"/api/players/{other.PlayerId}/assessments")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await coach.GetAsync($"/api/players/{other.PlayerId}/development-goals")).StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await db.PlayerAssessments.CountAsync(a => a.PlayerId == other.PlayerId));
        Assert.Equal(1, await db.DevelopmentGoals.CountAsync(g => g.PlayerId == other.PlayerId));
        Assert.Equal(OriginalScore, (await db.PlayerAssessments.AsNoTracking().SingleAsync(a => a.Id == other.AssessmentId)).Score);
        Assert.Equal(OriginalGoalTitle, (await db.DevelopmentGoals.AsNoTracking().SingleAsync(g => g.Id == other.GoalId)).Title);
    }

    [Fact]
    public async Task Coach_Can_Still_Add_And_Change_Their_Own_Players_Assessments_And_Goals()
    {
        var own = await SeedSquadAsync();
        using var coach = await LoginAsync(own.CoachEmail, "Coach");

        Assert.True((await coach.PostAsJsonAsync($"/api/players/{own.PlayerId}/assessments", AssessmentBody())).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.OK, (await coach.PutAsJsonAsync($"/api/players/{own.PlayerId}/assessments/{own.AssessmentId}", AssessmentBody())).StatusCode);
        Assert.True((await coach.PostAsJsonAsync($"/api/players/{own.PlayerId}/development-goals", GoalBody())).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.OK, (await coach.PutAsJsonAsync($"/api/players/{own.PlayerId}/development-goals/{own.GoalId}", GoalBody())).StatusCode);
    }

    [Fact]
    public async Task Team_List_Says_Which_Teams_The_User_Can_Manage()
    {
        var own = await SeedSquadAsync();
        var other = await SeedSquadAsync();
        using var coach = await LoginAsync(own.CoachEmail, "Coach");
        using var admin = await LoginAsync(UniqueEmail(), "Administrator");

        var coachTeams = await coach.GetFromJsonAsync<JsonElement[]>("/api/teams");
        Assert.True(coachTeams!.Single(t => t.GetProperty("id").GetGuid() == own.TeamId).GetProperty("canManage").GetBoolean());
        Assert.False(coachTeams!.Single(t => t.GetProperty("id").GetGuid() == other.TeamId).GetProperty("canManage").GetBoolean());

        var adminTeams = await admin.GetFromJsonAsync<JsonElement[]>("/api/teams");
        Assert.All(adminTeams!, t => Assert.True(t.GetProperty("canManage").GetBoolean()));
    }

    private const string OriginalOpponent = "Original opponent";
    private const int OriginalScore = 40;
    private const string OriginalGoalTitle = "Original goal";

    private static object MatchBody(Guid teamId) => new
    {
        teamId,
        opponent = $"Opponent-{Guid.NewGuid():N}",
        matchDate = DateTime.UtcNow.AddDays(7),
        competition = "League",
    };

    private static object AssessmentBody() => new
    {
        assessmentDate = DateTime.UtcNow.AddDays(-1),
        category = "Technical",
        area = "Passing",
        score = 90,
        notes = "Changed",
    };

    private static object GoalBody() => new
    {
        title = $"Goal-{Guid.NewGuid():N}",
        description = "Changed",
        category = "Technical",
        currentValue = 1,
        targetValue = 5,
        deadline = DateTime.UtcNow.AddDays(30),
        status = "Active",
        coachNotes = (string?)null,
    };

    private async Task<Squad> SeedSquadAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var academy = await TestDatabase.OurAcademyAsync(db);
        var coach = new Coach { FirstName = "Coach", LastName = Guid.NewGuid().ToString("N"), Email = UniqueEmail(), Academy = academy };
        var team = new Team { Name = $"Team-{Guid.NewGuid():N}", AgeGroup = "U13", Academy = academy, Coach = coach, IsActive = true };
        var player = new Player { FirstName = "Player", LastName = Guid.NewGuid().ToString("N"), Academy = academy, Team = team, IsActive = true };
        var match = new Match { Team = team, Opponent = OriginalOpponent, Competition = "League", MatchDate = DateTime.UtcNow.AddDays(-7) };
        var assessment = new PlayerAssessment
        {
            Player = player,
            Coach = coach,
            AssessmentDate = DateTime.UtcNow.AddDays(-10),
            Category = "Technical",
            Area = "Dribbling",
            Score = OriginalScore,
        };
        var goal = new DevelopmentGoal
        {
            Player = player,
            Coach = coach,
            Title = OriginalGoalTitle,
            Category = "Technical",
            CurrentValue = 1,
            TargetValue = 3,
            Deadline = DateTime.UtcNow.AddDays(20),
            Status = "Active",
        };

        db.Coaches.Add(coach);
        db.Teams.Add(team);
        db.Players.Add(player);
        db.Matches.Add(match);
        db.PlayerAssessments.Add(assessment);
        db.DevelopmentGoals.Add(goal);
        await db.SaveChangesAsync();

        return new Squad(coach.Email, team.Id, player.Id, match.Id, assessment.Id, goal.Id);
    }

    private async Task<HttpClient> LoginAsync(string email, string role)
    {
        await TestAccounts.CreateUserAsync(_factory, email, Password, role);

        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { Email = email, Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body.GetProperty("token").GetString());
        return client;
    }

    private static string UniqueEmail() => $"own-team-{Guid.NewGuid():N}@example.com";

    private sealed record Squad(string CoachEmail, Guid TeamId, Guid PlayerId, Guid MatchId, Guid AssessmentId, Guid GoalId);
}
