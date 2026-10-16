using System.Security.Claims;
using GrassrootsFootball.Domain.Entities;
using GrassrootsFootball.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GrassrootsFootball.API;

public static class PlayerManagementEndpoints
{
    public static IEndpointRouteBuilder MapPlayerManagementEndpoints(this IEndpointRouteBuilder app)
    {
        var players = app.MapGroup("/api/players")
            .RequireAuthorization(policy => policy.RequireRole("Administrator", "Coach"));

        players.MapGet("/{playerId:guid}", GetPlayerAsync).WithName("GetPlayer");
        players.MapPost("", CreatePlayerAsync).WithName("CreatePlayer");
        players.MapPut("/{playerId:guid}", UpdatePlayerAsync).WithName("UpdatePlayer");
        players.MapPost("/{playerId:guid}/team", AssignTeamAsync).WithName("AssignPlayerTeam");
        players.MapPost("/{playerId:guid}/deactivate", DeactivatePlayerAsync).WithName("DeactivatePlayer");

        return app;
    }

    private static async Task<IResult> GetPlayerAsync(Guid playerId, ApplicationDbContext db, HttpContext httpContext)
    {
        var player = await LoadPlayerAsync(db, playerId);
        if (player is null)
        {
            return PlayerNotFound();
        }

        var manager = await ResolveManagerAsync(httpContext, db);
        if (manager is null || !manager.CanViewPlayer(player))
        {
            return Results.Forbid();
        }

        return Results.Ok(MapPlayer(player));
    }

    private static async Task<IResult> CreatePlayerAsync(CreatePlayerRequest request, ApplicationDbContext db, HttpContext httpContext)
    {
        var errors = PlayerManagementRules.ValidateDetails(request.FirstName, request.LastName, request.PreferredFoot, request.DateOfBirth, Today());
        if (errors.Count > 0)
        {
            return ValidationFailed(errors);
        }

        var manager = await ResolveManagerAsync(httpContext, db);
        if (manager is null)
        {
            return Results.Forbid();
        }

        Team? team = null;
        if (request.TeamId.HasValue && request.TeamId.Value != Guid.Empty)
        {
            team = await db.Teams.FirstOrDefaultAsync(t => t.Id == request.TeamId.Value);
            if (team is null)
            {
                return Results.NotFound(new { message = "Team was not found." });
            }
        }

        // Players always join this platform's academy; academyId may be omitted.
        if (request.AcademyId is { } requestedAcademyId && requestedAcademyId != Guid.Empty && requestedAcademyId != manager.AcademyId)
        {
            return ValidationFailed("academyId", "Players can only be added to this platform's academy.");
        }

        if (!manager.IsAdministrator && team is null)
        {
            return ValidationFailed("teamId", "Coaches must assign new players to a team they coach.");
        }

        if (team is not null && !manager.CanManageTeam(team))
        {
            return Results.Forbid();
        }

        var academy = await db.Academies.FirstAsync(a => a.Id == manager.AcademyId);

        if (!academy.IsActive)
        {
            return ValidationFailed("academyId", "Players cannot be added to an inactive academy.");
        }

        var player = new Player
        {
            FirstName = request.FirstName!.Trim(),
            LastName = request.LastName!.Trim(),
            PreferredFoot = PlayerManagementRules.NormalizePreferredFoot(request.PreferredFoot),
            DateOfBirth = request.DateOfBirth,
            Academy = academy,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };

        if (team is not null)
        {
            var assignmentError = PlayerManagementRules.ValidateTeamAssignment(player, team);
            if (assignmentError is not null)
            {
                return ValidationFailed("teamId", assignmentError);
            }

            player.AssignToTeam(team);
        }

        db.Players.Add(player);
        await db.SaveChangesAsync();

        return Results.Created($"/api/players/{player.Id}", MapPlayer(player));
    }

    private static async Task<IResult> UpdatePlayerAsync(Guid playerId, UpdatePlayerRequest request, ApplicationDbContext db, HttpContext httpContext)
    {
        var errors = PlayerManagementRules.ValidateDetails(request.FirstName, request.LastName, request.PreferredFoot, request.DateOfBirth, Today());
        if (errors.Count > 0)
        {
            return ValidationFailed(errors);
        }

        var player = await LoadPlayerAsync(db, playerId);
        if (player is null)
        {
            return PlayerNotFound();
        }

        var manager = await ResolveManagerAsync(httpContext, db);
        if (manager is null || !manager.CanManagePlayer(player))
        {
            return Results.Forbid();
        }

        player.FirstName = request.FirstName!.Trim();
        player.LastName = request.LastName!.Trim();
        player.PreferredFoot = PlayerManagementRules.NormalizePreferredFoot(request.PreferredFoot);
        player.DateOfBirth = request.DateOfBirth;

        await db.SaveChangesAsync();

        return Results.Ok(MapPlayer(player));
    }

    private static async Task<IResult> AssignTeamAsync(Guid playerId, AssignPlayerTeamRequest request, ApplicationDbContext db, HttpContext httpContext)
    {
        if (request.TeamId == Guid.Empty)
        {
            return ValidationFailed("teamId", "Team is required.");
        }

        var player = await LoadPlayerAsync(db, playerId);
        if (player is null)
        {
            return PlayerNotFound();
        }

        var manager = await ResolveManagerAsync(httpContext, db);
        if (manager is null || !manager.CanManagePlayer(player))
        {
            return Results.Forbid();
        }

        var team = await db.Teams.FirstOrDefaultAsync(t => t.Id == request.TeamId);
        if (team is null)
        {
            return Results.NotFound(new { message = "Team was not found." });
        }

        if (!manager.CanManageTeam(team))
        {
            return Results.Forbid();
        }

        var assignmentError = PlayerManagementRules.ValidateTeamAssignment(player, team);
        if (assignmentError is not null)
        {
            return ValidationFailed("teamId", assignmentError);
        }

        player.AssignToTeam(team);
        await db.SaveChangesAsync();

        return Results.Ok(MapPlayer(player));
    }

    private static async Task<IResult> DeactivatePlayerAsync(Guid playerId, ApplicationDbContext db, HttpContext httpContext)
    {
        var player = await LoadPlayerAsync(db, playerId);
        if (player is null)
        {
            return PlayerNotFound();
        }

        var manager = await ResolveManagerAsync(httpContext, db);
        if (manager is null || !manager.CanManagePlayer(player))
        {
            return Results.Forbid();
        }

        if (player.IsActive)
        {
            player.Deactivate();
            await db.SaveChangesAsync();
        }

        return Results.Ok(MapPlayer(player));
    }

    private static Task<Player?> LoadPlayerAsync(ApplicationDbContext db, Guid playerId)
    {
        return db.Players
            .Include(p => p.Academy)
            .Include(p => p.Team)
            .FirstOrDefaultAsync(p => p.Id == playerId);
    }

    private static async Task<PlayerManager?> ResolveManagerAsync(HttpContext httpContext, ApplicationDbContext db)
    {
        var ourAcademyId = await httpContext.RequestServices.GetRequiredService<OurAcademy>().GetIdAsync();
        if (ourAcademyId is null)
        {
            return null;
        }

        if (httpContext.User.IsInRole("Administrator"))
        {
            return new PlayerManager(true, null, ourAcademyId.Value);
        }

        var email = httpContext.User.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        var coach = await CoachLookup.FindForLoginAsync(db.Coaches.AsNoTracking(), email);
        return coach is null || coach.AcademyId != ourAcademyId ? null : new PlayerManager(false, coach, ourAcademyId.Value);
    }

    private static DateOnly Today() => DateOnly.FromDateTime(DateTime.UtcNow);

    private static IResult PlayerNotFound() => Results.NotFound(new { message = "Player was not found." });

    private static IResult ValidationFailed(string field, string error)
    {
        return ValidationFailed(new Dictionary<string, string[]> { [field] = new[] { error } });
    }

    private static IResult ValidationFailed(IReadOnlyDictionary<string, string[]> errors)
    {
        return Results.BadRequest(new { message = "Player request is invalid.", errors });
    }

    private static object MapPlayer(Player player)
    {
        return new
        {
            id = player.Id,
            firstName = player.FirstName,
            lastName = player.LastName,
            preferredFoot = player.PreferredFoot,
            dateOfBirth = player.DateOfBirth,
            academyId = player.AcademyId,
            academyName = player.Academy.Name,
            teamId = player.TeamId,
            teamName = player.Team?.Name,
            isActive = player.IsActive,
            createdAt = player.CreatedAt,
        };
    }

    // Everything is confined to this platform's academy. Administrators manage every player in it.
    // Coaches manage players in the teams they coach and may view every player in the academy.
    private sealed record PlayerManager(bool IsAdministrator, Coach? Coach, Guid AcademyId)
    {
        public bool CanManageTeam(Team team) =>
            team.AcademyId == AcademyId && (IsAdministrator || (Coach is not null && team.CoachId == Coach.Id));

        public bool CanManagePlayer(Player player) =>
            player.AcademyId == AcademyId && (IsAdministrator || (player.Team is not null && CanManageTeam(player.Team)));

        public bool CanViewPlayer(Player player) => player.AcademyId == AcademyId;
    }

    private sealed record CreatePlayerRequest(
        string? FirstName,
        string? LastName,
        string? PreferredFoot,
        DateOnly? DateOfBirth,
        Guid? AcademyId,
        Guid? TeamId);

    private sealed record UpdatePlayerRequest(
        string? FirstName,
        string? LastName,
        string? PreferredFoot,
        DateOnly? DateOfBirth);

    private sealed record AssignPlayerTeamRequest(Guid TeamId);
}
