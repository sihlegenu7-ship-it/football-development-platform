using System.Security.Claims;
using GrassrootsFootball.Domain.Entities;
using GrassrootsFootball.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GrassrootsFootball.API;

public static class AcademyTeamManagementEndpoints
{
    public static IEndpointRouteBuilder MapAcademyTeamManagementEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/academy", GetOurAcademyAsync)
            .RequireAuthorization(policy => policy.RequireRole("Administrator", "Coach"))
            .WithName("GetOurAcademy");

        var academyReaders = app.MapGroup("/api/academies")
            .RequireAuthorization(policy => policy.RequireRole("Administrator", "Coach"));
        academyReaders.MapGet("/{academyId:guid}", GetAcademyAsync).WithName("GetAcademy");

        var academyWriters = app.MapGroup("/api/academies")
            .RequireAuthorization("RequireAdministratorRole");
        academyWriters.MapPost("", CreateAcademyAsync).WithName("CreateAcademy");
        academyWriters.MapPut("/{academyId:guid}", UpdateAcademyAsync).WithName("UpdateAcademy");
        academyWriters.MapPost("/{academyId:guid}/deactivate", DeactivateAcademyAsync).WithName("DeactivateAcademy");

        var teamReaders = app.MapGroup("/api/teams")
            .RequireAuthorization(policy => policy.RequireRole("Administrator", "Coach"));
        teamReaders.MapGet("/{teamId:guid}", GetTeamAsync).WithName("GetTeam");

        var teamWriters = app.MapGroup("/api/teams")
            .RequireAuthorization("RequireAdministratorRole");
        teamWriters.MapPost("", CreateTeamAsync).WithName("CreateTeam");
        teamWriters.MapPut("/{teamId:guid}", UpdateTeamAsync).WithName("UpdateTeam");
        teamWriters.MapPost("/{teamId:guid}/deactivate", DeactivateTeamAsync).WithName("DeactivateTeam");

        return app;
    }

    private static async Task<IResult> GetAcademyAsync(Guid academyId, ApplicationDbContext db, HttpContext httpContext)
    {
        var academy = await db.Academies.FirstOrDefaultAsync(a => a.Id == academyId);
        if (academy is null)
        {
            return AcademyNotFound();
        }

        if (!httpContext.User.IsInRole("Administrator") && !await CanViewAcademyAsync(httpContext, db, academy.Id))
        {
            return Results.Forbid();
        }

        return Results.Ok(await MapAcademyAsync(db, academy));
    }

    // The academy this request works in (see OurAcademy), for the website header and dashboard.
    private static async Task<IResult> GetOurAcademyAsync(ApplicationDbContext db, HttpContext httpContext, OurAcademy ourAcademy)
    {
        var ourAcademyId = await ourAcademy.GetIdAsync();
        if (ourAcademyId is null)
        {
            var problem = await ourAcademy.GetProblemAsync();
            return await db.Academies.AnyAsync()
                ? Results.Conflict(new { message = problem })
                : Results.NotFound(new { message = problem });
        }

        if (!await CanViewAcademyAsync(httpContext, db, ourAcademyId.Value))
        {
            return Results.Forbid();
        }

        var academy = await db.Academies.FirstAsync(a => a.Id == ourAcademyId.Value);
        return Results.Ok(await MapAcademyAsync(db, academy));
    }

    // The platform hosts several academies. Only administrators create them.
    private static async Task<IResult> CreateAcademyAsync(SaveAcademyRequest request, ApplicationDbContext db)
    {
        var errors = AcademyManagementRules.ValidateAcademyDetails(request.Name, request.Description, request.Location, request.ContactEmail, request.ContactPhone, request.LogoUrl, request.BrandColour);
        if (errors.Count > 0)
        {
            return ValidationFailed(errors);
        }

        var name = request.Name!.Trim();
        if (await AcademyNameExistsAsync(db, name, excludeAcademyId: null))
        {
            return Results.Conflict(new { message = "An academy with this name already exists." });
        }

        var academy = new Academy
        {
            Name = name,
            Description = TrimToNull(request.Description),
            Location = TrimToNull(request.Location),
            ContactEmail = TrimToNull(request.ContactEmail),
            ContactPhone = TrimToNull(request.ContactPhone),
            LogoUrl = TrimToNull(request.LogoUrl),
            BrandColour = AcademyManagementRules.NormalizeBrandColour(request.BrandColour),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };

        db.Academies.Add(academy);
        await db.SaveChangesAsync();

        return Results.Created($"/api/academies/{academy.Id}", await MapAcademyAsync(db, academy));
    }

    // Administrators manage every academy on the platform.
    private static async Task<IResult> UpdateAcademyAsync(Guid academyId, SaveAcademyRequest request, ApplicationDbContext db)
    {
        var errors = AcademyManagementRules.ValidateAcademyDetails(request.Name, request.Description, request.Location, request.ContactEmail, request.ContactPhone, request.LogoUrl, request.BrandColour);
        if (errors.Count > 0)
        {
            return ValidationFailed(errors);
        }

        var academy = await db.Academies.FirstOrDefaultAsync(a => a.Id == academyId);
        if (academy is null)
        {
            return AcademyNotFound();
        }

        var name = request.Name!.Trim();
        if (await AcademyNameExistsAsync(db, name, academy.Id))
        {
            return Results.Conflict(new { message = "An academy with this name already exists." });
        }

        academy.Name = name;
        academy.Description = TrimToNull(request.Description);
        academy.Location = TrimToNull(request.Location);
        academy.ContactEmail = TrimToNull(request.ContactEmail);
        academy.ContactPhone = TrimToNull(request.ContactPhone);
        academy.LogoUrl = TrimToNull(request.LogoUrl);
        academy.BrandColour = AcademyManagementRules.NormalizeBrandColour(request.BrandColour);

        await db.SaveChangesAsync();

        return Results.Ok(await MapAcademyAsync(db, academy));
    }

    private static async Task<IResult> DeactivateAcademyAsync(Guid academyId, ApplicationDbContext db)
    {
        var academy = await db.Academies.FirstOrDefaultAsync(a => a.Id == academyId);
        if (academy is null)
        {
            return AcademyNotFound();
        }

        if (academy.IsActive)
        {
            academy.Deactivate();
            await db.SaveChangesAsync();
        }

        return Results.Ok(await MapAcademyAsync(db, academy));
    }

    private static async Task<IResult> GetTeamAsync(Guid teamId, ApplicationDbContext db, HttpContext httpContext)
    {
        var team = await LoadTeamAsync(db, teamId);
        if (team is null)
        {
            return TeamNotFound();
        }

        if (!await CanViewAcademyAsync(httpContext, db, team.AcademyId))
        {
            return Results.Forbid();
        }

        return Results.Ok(await MapTeamAsync(db, team));
    }

    // Teams always belong to this platform's academy; academyId may be omitted.
    private static async Task<IResult> CreateTeamAsync(CreateTeamRequest request, ApplicationDbContext db, OurAcademy ourAcademy)
    {
        var errors = AcademyManagementRules.ValidateTeamDetails(request.Name, request.AgeGroup);
        if (errors.Count > 0)
        {
            return ValidationFailed(errors);
        }

        var ourAcademyId = await ourAcademy.GetIdAsync();
        if (ourAcademyId is null)
        {
            return Results.Conflict(new { message = await ourAcademy.GetProblemAsync() });
        }

        if (request.AcademyId is { } requestedAcademyId && requestedAcademyId != Guid.Empty && requestedAcademyId != ourAcademyId)
        {
            return ValidationFailed("academyId", "Teams can only be created in this platform's academy.");
        }

        var academy = await db.Academies.FirstAsync(a => a.Id == ourAcademyId.Value);

        var creationError = AcademyManagementRules.ValidateTeamCreation(academy);
        if (creationError is not null)
        {
            return ValidationFailed("academyId", creationError);
        }

        var name = request.Name!.Trim();
        if (await TeamNameExistsAsync(db, academy.Id, name, excludeTeamId: null))
        {
            return Results.Conflict(new { message = "A team with this name already exists in the academy." });
        }

        var team = new Team
        {
            Name = name,
            AgeGroup = AcademyManagementRules.NormalizeAgeGroup(request.AgeGroup)!,
            Academy = academy,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };

        if (request.CoachId.HasValue && request.CoachId.Value != Guid.Empty)
        {
            var coach = await db.Coaches.FirstOrDefaultAsync(c => c.Id == request.CoachId.Value);
            if (coach is null)
            {
                return Results.NotFound(new { message = "Coach was not found." });
            }

            var assignmentError = AcademyManagementRules.ValidateCoachAssignment(team, coach);
            if (assignmentError is not null)
            {
                return ValidationFailed("coachId", assignmentError);
            }

            team.AssignCoach(coach);
        }

        db.Teams.Add(team);
        await db.SaveChangesAsync();

        return Results.Created($"/api/teams/{team.Id}", await MapTeamAsync(db, team));
    }

    private static async Task<IResult> UpdateTeamAsync(Guid teamId, UpdateTeamRequest request, ApplicationDbContext db, OurAcademy ourAcademy)
    {
        var errors = AcademyManagementRules.ValidateTeamDetails(request.Name, request.AgeGroup);
        if (errors.Count > 0)
        {
            return ValidationFailed(errors);
        }

        var team = await LoadTeamAsync(db, teamId);
        if (team is null)
        {
            return TeamNotFound();
        }

        if (team.AcademyId != await ourAcademy.GetIdAsync())
        {
            return Results.Forbid();
        }

        var name = request.Name!.Trim();
        if (await TeamNameExistsAsync(db, team.AcademyId, name, team.Id))
        {
            return Results.Conflict(new { message = "A team with this name already exists in the academy." });
        }

        team.Name = name;
        team.AgeGroup = AcademyManagementRules.NormalizeAgeGroup(request.AgeGroup)!;

        await db.SaveChangesAsync();

        return Results.Ok(await MapTeamAsync(db, team));
    }

    private static async Task<IResult> DeactivateTeamAsync(Guid teamId, ApplicationDbContext db, OurAcademy ourAcademy)
    {
        var team = await LoadTeamAsync(db, teamId);
        if (team is null)
        {
            return TeamNotFound();
        }

        if (team.AcademyId != await ourAcademy.GetIdAsync())
        {
            return Results.Forbid();
        }

        if (team.IsActive)
        {
            team.Deactivate();
            await db.SaveChangesAsync();
        }

        return Results.Ok(await MapTeamAsync(db, team));
    }

    private static Task<Team?> LoadTeamAsync(ApplicationDbContext db, Guid teamId)
    {
        return db.Teams
            .Include(t => t.Academy)
            .Include(t => t.Coach)
            .FirstOrDefaultAsync(t => t.Id == teamId);
    }

    // Teams (and the academy record) are visible within the academy this request works in.
    // Administrators view all of it; coaches view it when their Coach record belongs to it.
    private static async Task<bool> CanViewAcademyAsync(HttpContext httpContext, ApplicationDbContext db, Guid academyId)
    {
        if (academyId != await httpContext.RequestServices.GetRequiredService<OurAcademy>().GetIdAsync())
        {
            return false;
        }

        if (httpContext.User.IsInRole("Administrator"))
        {
            return true;
        }

        var email = httpContext.User.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var coach = await CoachLookup.FindForLoginAsync(db.Coaches.AsNoTracking(), email);
        return coach is not null && coach.AcademyId == academyId;
    }

    private static Task<bool> AcademyNameExistsAsync(ApplicationDbContext db, string name, Guid? excludeAcademyId)
    {
        var normalized = name.ToLower();
        return db.Academies.AnyAsync(a => a.Id != excludeAcademyId && a.Name.ToLower() == normalized);
    }

    private static Task<bool> TeamNameExistsAsync(ApplicationDbContext db, Guid academyId, string name, Guid? excludeTeamId)
    {
        var normalized = name.ToLower();
        return db.Teams.AnyAsync(t => t.AcademyId == academyId && t.Id != excludeTeamId && t.Name.ToLower() == normalized);
    }

    private static string? TrimToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static IResult AcademyNotFound() => Results.NotFound(new { message = "Academy was not found." });

    private static IResult TeamNotFound() => Results.NotFound(new { message = "Team was not found." });

    private static IResult ValidationFailed(string field, string error)
    {
        return ValidationFailed(new Dictionary<string, string[]> { [field] = new[] { error } });
    }

    private static IResult ValidationFailed(IReadOnlyDictionary<string, string[]> errors)
    {
        return Results.BadRequest(new { message = "Request is invalid.", errors });
    }

    private static async Task<object> MapAcademyAsync(ApplicationDbContext db, Academy academy)
    {
        return new
        {
            id = academy.Id,
            name = academy.Name,
            description = academy.Description,
            location = academy.Location,
            contactEmail = academy.ContactEmail,
            contactPhone = academy.ContactPhone,
            logoUrl = academy.LogoUrl,
            brandColour = academy.BrandColour,
            isActive = academy.IsActive,
            createdAt = academy.CreatedAt,
            teamCount = await db.Teams.CountAsync(t => t.AcademyId == academy.Id),
            coachCount = await db.Coaches.CountAsync(c => c.AcademyId == academy.Id),
            playerCount = await db.Players.CountAsync(p => p.AcademyId == academy.Id),
        };
    }

    private static async Task<object> MapTeamAsync(ApplicationDbContext db, Team team)
    {
        return new
        {
            id = team.Id,
            name = team.Name,
            ageGroup = team.AgeGroup,
            academyId = team.AcademyId,
            academyName = team.Academy.Name,
            coachId = team.CoachId,
            coachName = team.Coach != null ? $"{team.Coach.FirstName} {team.Coach.LastName}".Trim() : null,
            isActive = team.IsActive,
            createdAt = team.CreatedAt,
            playerCount = await db.Players.CountAsync(p => p.TeamId == team.Id),
        };
    }

    private sealed record SaveAcademyRequest(
        string? Name,
        string? Description,
        string? Location,
        string? ContactEmail,
        string? ContactPhone,
        string? LogoUrl = null,
        string? BrandColour = null);

    private sealed record CreateTeamRequest(
        string? Name,
        string? AgeGroup,
        Guid? AcademyId,
        Guid? CoachId);

    private sealed record UpdateTeamRequest(
        string? Name,
        string? AgeGroup);
}
