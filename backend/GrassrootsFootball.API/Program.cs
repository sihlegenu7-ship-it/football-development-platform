
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using GrassrootsFootball.Domain.Entities;
using GrassrootsFootball.Infrastructure.Data;
using GrassrootsFootball.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace GrassrootsFootball.API;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
            ?? "Data Source=grassrootsfootball.db";

        var databaseProvider = builder.Configuration["DatabaseProvider"] ?? "Sqlite";

        if (databaseProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase)
            && (!connectionString.Contains("Data Source=", StringComparison.OrdinalIgnoreCase)
                || connectionString.Contains("Server=", StringComparison.OrdinalIgnoreCase)))
        {
            connectionString = "Data Source=grassrootsfootball.db";
        }

        var jwtSettings = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>()
            ?? throw new InvalidOperationException("JWT configuration is missing from the app settings.");

        // Checked before anything else starts. The same validated settings object signs tokens at
        // login and validates them on every request.
        var secretKeyProblem = jwtSettings.GetSecretKeyProblem(builder.Environment.IsDevelopment());
        if (secretKeyProblem is not null)
        {
            throw new InvalidOperationException(
                $"JwtSettings:SecretKey {secretKeyProblem} Supply a strong random key from deployment secrets, " +
                "for example the JwtSettings__SecretKey environment variable. See docs/initial-administrator.md.");
        }

        // Fails on a malformed Academy:Id at startup rather than on the first request.
        OurAcademy.ParseConfiguredId(builder.Configuration);

        builder.Services.AddDbContext<ApplicationDbContext>(options =>
        {
            if (databaseProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase)
                || connectionString.Contains("Data Source=", StringComparison.OrdinalIgnoreCase))
            {
                options.UseSqlite(connectionString);
                return;
            }

            options.UseSqlServer(connectionString, sqlOptions => sqlOptions.EnableRetryOnFailure());
        });

        builder.Services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
            {
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequiredLength = 8;
                options.User.RequireUniqueEmail = true;
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        builder.Services.AddSingleton(jwtSettings);
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<OurAcademy>();

        builder.Services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtSettings.Issuer,
                    ValidAudience = jwtSettings.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),
                    ClockSkew = TimeSpan.Zero,
                };
            });

        builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy("RequireAdministratorRole", policy => policy.RequireRole("Administrator"));
            options.AddPolicy("RequireCoachRole", policy => policy.RequireRole("Coach"));
        });

        builder.Services.AddOpenApi();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        builder.Services.AddHealthChecks();

        builder.Services.AddCors(options =>
        {
            options.AddPolicy("Frontend", policy =>
            {
                policy.WithOrigins("http://localhost:3000");
                policy.AllowAnyHeader();
                policy.AllowAnyMethod();
            });
        });

        var app = builder.Build();

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var databaseReady = false;

            try
            {
                await db.Database.EnsureCreatedAsync();
                await UpgradeSchemaAsync(db);

                foreach (var roleName in new[] { "Administrator", "Coach" })
                {
                    if (!await roleManager.RoleExistsAsync(roleName))
                    {
                        await roleManager.CreateAsync(new ApplicationRole(roleName));
                    }
                }

                await SeedDevelopmentDataAsync(db, userManager, app.Environment);
                databaseReady = true;
            }
            catch (Exception ex)
            {
                app.Logger.LogWarning(ex, "Database initialization could not complete. The API will continue but database-backed features may be unavailable until the database connection is valid.");
            }

            // Outside a try/catch on purpose: a missing first administrator must stop startup.
            if (databaseReady)
            {
                await EnsureInitialAdministratorAsync(userManager, app.Configuration, app.Environment);
            }
        }

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.UseCors("Frontend");
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapGet("/", () => Results.Ok(new
        {
            service = "GrassrootsFootball API",
            status = "running",
            environment = app.Environment.EnvironmentName
        })).WithName("GetRoot").WithOpenApi();

        app.MapGet("/health", () => Results.Ok("Healthy")).WithName("GetHealth").WithOpenApi();

        app.MapGet("/api/overview", async (ApplicationDbContext db, HttpContext httpContext) =>
        {
            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var academyCount = await db.Academies.CountAsync(a => a.Id == scope.AcademyId);
            var teamCount = await db.Teams.CountAsync(t => t.AcademyId == scope.AcademyId);
            var playerCount = await db.Players.CountAsync(p => p.AcademyId == scope.AcademyId);
            var coachCount = await db.Coaches.CountAsync(c => c.AcademyId == scope.AcademyId);

            return Results.Ok(new
            {
                academyCount,
                teamCount,
                playerCount,
                coachCount,
                generatedAt = DateTime.UtcNow
            });
        }).RequireAuthorization();

        app.MapGet("/api/academies", async (ApplicationDbContext db, HttpContext httpContext) =>
        {
            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            // Administrators see every academy on the platform (for the academy switcher);
            // a coach sees only their own.
            var isAdministrator = httpContext.User.IsInRole("Administrator");
            var academies = await db.Academies
                .Where(a => isAdministrator || a.Id == scope.AcademyId)
                .Include(a => a.Teams)
                .Include(a => a.Coaches)
                .Include(a => a.Players)
                .OrderBy(a => a.Name)
                .ToListAsync();

            return Results.Ok(academies.Select(a => new
            {
                id = a.Id,
                name = a.Name,
                description = a.Description,
                location = a.Location,
                contactEmail = a.ContactEmail,
                contactPhone = a.ContactPhone,
                logoUrl = a.LogoUrl,
                brandColour = a.BrandColour,
                isActive = a.IsActive,
                createdAt = a.CreatedAt,
                teamCount = a.Teams.Count,
                coachCount = a.Coaches.Count,
                playerCount = a.Players.Count
            }));
        }).RequireAuthorization();

        app.MapGet("/api/players", async (ApplicationDbContext db, HttpContext httpContext) =>
        {
            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var players = await db.Players
                .Where(p => p.AcademyId == scope.AcademyId)
                .Include(p => p.Academy)
                .Include(p => p.Team)
                .OrderBy(p => p.LastName)
                .ThenBy(p => p.FirstName)
                .ToListAsync();

            return Results.Ok(players.Select(p => new
            {
                id = p.Id,
                firstName = p.FirstName,
                lastName = p.LastName,
                preferredFoot = p.PreferredFoot,
                dateOfBirth = p.DateOfBirth,
                academyName = p.Academy.Name,
                teamId = p.TeamId,
                teamName = p.Team != null ? p.Team.Name : null,
                isActive = p.IsActive,
                createdAt = p.CreatedAt,
                // Only whether consent is recorded; guardian contact details are never listed.
                consentGiven = p.ConsentGiven
            }));
        }).RequireAuthorization();

        app.MapGet("/api/players/{playerId:guid}/profile", async (Guid playerId, ApplicationDbContext db, HttpContext httpContext) =>
        {
            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var player = await db.Players
                .Include(p => p.Academy)
                .Include(p => p.Team)
                .Include(p => p.Assessments)
                .ThenInclude(a => a.Coach)
                .Include(p => p.DevelopmentGoals)
                .ThenInclude(g => g.Coach)
                .Include(p => p.TrainingAttendances)
                .ThenInclude(a => a.TrainingSession)
                .Include(p => p.MatchStatistics)
                .ThenInclude(s => s.Match)
                .FirstOrDefaultAsync(p => p.Id == playerId);

            if (player is null)
            {
                return Results.NotFound(new { message = "Player was not found." });
            }

            if (!scope.CanAccess(player.AcademyId))
            {
                return Results.Forbid();
            }

            var profile = PlayerProfileBuilder.BuildFor(player);
            return Results.Ok(profile);
        }).RequireAuthorization();

        app.MapGet("/api/players/{playerId:guid}/assessments", async (Guid playerId, ApplicationDbContext db, HttpContext httpContext) =>
        {
            var player = await db.Players.FirstOrDefaultAsync(p => p.Id == playerId);
            if (player is null)
            {
                return Results.NotFound(new { message = "Player was not found." });
            }

            if (!await CanAccessPlayerAsync(httpContext, db, playerId))
            {
                return Results.Forbid();
            }

            var assessments = await db.PlayerAssessments
                .Include(a => a.Coach)
                .Where(a => a.PlayerId == playerId)
                .OrderByDescending(a => a.AssessmentDate)
                .ToListAsync();

            return Results.Ok(assessments.Select(MapAssessment));
        }).RequireAuthorization();

        app.MapPost("/api/players/{playerId:guid}/assessments", async (Guid playerId, SavePlayerAssessmentRequest request, ApplicationDbContext db, HttpContext httpContext) =>
        {
            if (string.IsNullOrWhiteSpace(request.Category) || string.IsNullOrWhiteSpace(request.Area))
            {
                return Results.BadRequest(new { message = "Assessment category and area are required." });
            }

            if (request.Score < 0 || request.Score > 100)
            {
                return Results.BadRequest(new { message = "Assessment score must be between 0 and 100." });
            }

            var player = await db.Players.FirstOrDefaultAsync(p => p.Id == playerId);
            if (player is null)
            {
                return Results.NotFound(new { message = "Player was not found." });
            }

            if (!await CanAccessPlayerAsync(httpContext, db, playerId))
            {
                return Results.Forbid();
            }

            var coach = await GetCurrentCoachForPlayerAsync(httpContext, db, player);
            if (coach is null)
            {
                return Results.Forbid();
            }

            // Only an administrator or the coach of the player's team may change their records.
            if (!await CanManagePlayerRecordsAsync(httpContext, db, player))
            {
                return Results.Forbid();
            }

            var assessment = new PlayerAssessment
            {
                Player = player,
                Coach = coach,
                AssessmentDate = request.AssessmentDate,
                Category = request.Category.Trim(),
                Area = request.Area.Trim(),
                Score = request.Score,
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                CreatedAt = DateTime.UtcNow,
            };

            db.PlayerAssessments.Add(assessment);
            await db.SaveChangesAsync();

            return Results.Created($"/api/players/{playerId}/assessments/{assessment.Id}", MapAssessment(assessment));
        }).RequireAuthorization();

        app.MapPut("/api/players/{playerId:guid}/assessments/{assessmentId:guid}", async (Guid playerId, Guid assessmentId, SavePlayerAssessmentRequest request, ApplicationDbContext db, HttpContext httpContext) =>
        {
            if (string.IsNullOrWhiteSpace(request.Category) || string.IsNullOrWhiteSpace(request.Area))
            {
                return Results.BadRequest(new { message = "Assessment category and area are required." });
            }

            if (request.Score < 0 || request.Score > 100)
            {
                return Results.BadRequest(new { message = "Assessment score must be between 0 and 100." });
            }

            var player = await db.Players.FirstOrDefaultAsync(p => p.Id == playerId);
            if (player is null)
            {
                return Results.NotFound(new { message = "Player was not found." });
            }

            if (!await CanAccessPlayerAsync(httpContext, db, playerId))
            {
                return Results.Forbid();
            }

            var assessment = await db.PlayerAssessments
                .Include(a => a.Coach)
                .FirstOrDefaultAsync(a => a.Id == assessmentId && a.PlayerId == playerId);

            if (assessment is null)
            {
                return Results.NotFound(new { message = "Assessment was not found." });
            }

            var coach = await GetCurrentCoachForPlayerAsync(httpContext, db, player);
            if (coach is null)
            {
                return Results.Forbid();
            }

            // Only an administrator or the coach of the player's team may change their records.
            if (!await CanManagePlayerRecordsAsync(httpContext, db, player))
            {
                return Results.Forbid();
            }

            assessment.AssessmentDate = request.AssessmentDate;
            assessment.Category = request.Category.Trim();
            assessment.Area = request.Area.Trim();
            assessment.Score = request.Score;
            assessment.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
            assessment.Coach = coach;

            await db.SaveChangesAsync();

            return Results.Ok(MapAssessment(assessment));
        }).RequireAuthorization();

        app.MapGet("/api/players/{playerId:guid}/development-goals", async (Guid playerId, ApplicationDbContext db, HttpContext httpContext) =>
        {
            var player = await db.Players.FirstOrDefaultAsync(p => p.Id == playerId);
            if (player is null)
            {
                return Results.NotFound(new { message = "Player was not found." });
            }

            if (!await CanAccessPlayerAsync(httpContext, db, playerId))
            {
                return Results.Forbid();
            }

            var goals = await db.DevelopmentGoals
                .Include(g => g.Coach)
                .Where(g => g.PlayerId == playerId)
                .OrderBy(g => g.Deadline)
                .ToListAsync();

            return Results.Ok(goals.Select(MapDevelopmentGoal));
        }).RequireAuthorization();

        app.MapPost("/api/players/{playerId:guid}/development-goals", async (Guid playerId, SaveDevelopmentGoalRequest request, ApplicationDbContext db, HttpContext httpContext) =>
        {
            if (string.IsNullOrWhiteSpace(request.Title))
            {
                return Results.BadRequest(new { message = "Goal title is required." });
            }

            if (string.IsNullOrWhiteSpace(request.Category))
            {
                return Results.BadRequest(new { message = "Goal category is required." });
            }

            if (request.CurrentValue < 0)
            {
                return Results.BadRequest(new { message = "Current value cannot be negative." });
            }

            if (request.TargetValue < 0)
            {
                return Results.BadRequest(new { message = "Target value cannot be negative." });
            }

            if (!IsValidDevelopmentGoalDeadline(request.Deadline))
            {
                return Results.BadRequest(new { message = "Goal deadline must be provided and cannot be in the past." });
            }

            if (!IsValidDevelopmentGoalStatus(request.Status))
            {
                return Results.BadRequest(new { message = "Goal status must be Active, In Progress, Completed, or On Hold." });
            }

            var player = await db.Players.FirstOrDefaultAsync(p => p.Id == playerId);
            if (player is null)
            {
                return Results.NotFound(new { message = "Player was not found." });
            }

            if (!await CanAccessPlayerAsync(httpContext, db, playerId))
            {
                return Results.Forbid();
            }

            var coach = await GetCurrentCoachForPlayerAsync(httpContext, db, player);
            if (coach is null)
            {
                return Results.Forbid();
            }

            // Only an administrator or the coach of the player's team may change their records.
            if (!await CanManagePlayerRecordsAsync(httpContext, db, player))
            {
                return Results.Forbid();
            }

            var goal = new DevelopmentGoal
            {
                Player = player,
                Coach = coach,
                Title = request.Title.Trim(),
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                Category = request.Category.Trim(),
                CurrentValue = request.CurrentValue,
                TargetValue = request.TargetValue,
                Deadline = request.Deadline,
                Status = request.Status.Trim(),
                CoachNotes = string.IsNullOrWhiteSpace(request.CoachNotes) ? null : request.CoachNotes.Trim(),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };

            db.DevelopmentGoals.Add(goal);
            await db.SaveChangesAsync();

            return Results.Created($"/api/players/{playerId}/development-goals/{goal.Id}", MapDevelopmentGoal(goal));
        }).RequireAuthorization();

        app.MapPut("/api/players/{playerId:guid}/development-goals/{goalId:guid}", async (Guid playerId, Guid goalId, SaveDevelopmentGoalRequest request, ApplicationDbContext db, HttpContext httpContext) =>
        {
            if (string.IsNullOrWhiteSpace(request.Title))
            {
                return Results.BadRequest(new { message = "Goal title is required." });
            }

            if (string.IsNullOrWhiteSpace(request.Category))
            {
                return Results.BadRequest(new { message = "Goal category is required." });
            }

            if (request.CurrentValue < 0)
            {
                return Results.BadRequest(new { message = "Current value cannot be negative." });
            }

            if (request.TargetValue < 0)
            {
                return Results.BadRequest(new { message = "Target value cannot be negative." });
            }

            if (!IsValidDevelopmentGoalDeadline(request.Deadline))
            {
                return Results.BadRequest(new { message = "Goal deadline must be provided and cannot be in the past." });
            }

            if (!IsValidDevelopmentGoalStatus(request.Status))
            {
                return Results.BadRequest(new { message = "Goal status must be Active, In Progress, Completed, or On Hold." });
            }

            var player = await db.Players.FirstOrDefaultAsync(p => p.Id == playerId);
            if (player is null)
            {
                return Results.NotFound(new { message = "Player was not found." });
            }

            if (!await CanAccessPlayerAsync(httpContext, db, playerId))
            {
                return Results.Forbid();
            }

            var goal = await db.DevelopmentGoals
                .Include(g => g.Coach)
                .FirstOrDefaultAsync(g => g.Id == goalId && g.PlayerId == playerId);

            if (goal is null)
            {
                return Results.NotFound(new { message = "Development goal was not found." });
            }

            var coach = await GetCurrentCoachForPlayerAsync(httpContext, db, player);
            if (coach is null)
            {
                return Results.Forbid();
            }

            // Only an administrator or the coach of the player's team may change their records.
            if (!await CanManagePlayerRecordsAsync(httpContext, db, player))
            {
                return Results.Forbid();
            }

            goal.Title = request.Title.Trim();
            goal.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            goal.Category = request.Category.Trim();
            goal.CurrentValue = request.CurrentValue;
            goal.TargetValue = request.TargetValue;
            goal.Deadline = request.Deadline;
            goal.Status = request.Status.Trim();
            goal.CoachNotes = string.IsNullOrWhiteSpace(request.CoachNotes) ? null : request.CoachNotes.Trim();
            goal.UpdatedAt = DateTime.UtcNow;
            goal.Coach = coach;

            await db.SaveChangesAsync();

            return Results.Ok(MapDevelopmentGoal(goal));
        }).RequireAuthorization();

        app.MapGet("/api/players/{playerId:guid}/report", async (Guid playerId, ApplicationDbContext db, HttpContext httpContext) =>
        {
            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var player = await db.Players
                .Include(p => p.Academy)
                .Include(p => p.Team)
                .Include(p => p.Assessments)
                .ThenInclude(a => a.Coach)
                .Include(p => p.DevelopmentGoals)
                .ThenInclude(g => g.Coach)
                .Include(p => p.TrainingAttendances)
                .ThenInclude(a => a.TrainingSession)
                .Include(p => p.MatchStatistics)
                .ThenInclude(s => s.Match)
                .FirstOrDefaultAsync(p => p.Id == playerId);

            if (player is null)
            {
                return Results.NotFound(new { message = "Player was not found." });
            }

            if (!scope.CanAccess(player.AcademyId))
            {
                return Results.Forbid();
            }

            var report = PlayerDevelopmentReportBuilder.BuildFor(player, "Current Season");
            return Results.Ok(report);
        }).RequireAuthorization();

        app.MapGet("/api/players/{playerId:guid}/development-report", async (Guid playerId, ApplicationDbContext db, HttpContext httpContext) =>
        {
            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var player = await db.Players
                .Include(p => p.Academy)
                .Include(p => p.Team)
                .Include(p => p.Assessments)
                .ThenInclude(a => a.Coach)
                .Include(p => p.DevelopmentGoals)
                .ThenInclude(g => g.Coach)
                .Include(p => p.TrainingAttendances)
                .ThenInclude(a => a.TrainingSession)
                .Include(p => p.MatchStatistics)
                .ThenInclude(s => s.Match)
                .FirstOrDefaultAsync(p => p.Id == playerId);

            if (player is null)
            {
                return Results.NotFound(new { message = "Player was not found." });
            }

            if (!scope.CanAccess(player.AcademyId))
            {
                return Results.Forbid();
            }

            var report = PlayerDevelopmentReportBuilder.BuildFor(player, "Current Season");
            return Results.Ok(report);
        }).RequireAuthorization();

        app.MapGet("/api/coaches", async (ApplicationDbContext db, OurAcademy ourAcademy) =>
        {
            var ourAcademyId = await ourAcademy.GetIdAsync();
            var coaches = await db.Coaches
                .Where(c => c.AcademyId == ourAcademyId)
                .Include(c => c.Academy)
                .Include(c => c.Teams)
                .OrderBy(c => c.LastName)
                .ThenBy(c => c.FirstName)
                .ToListAsync();

            // A coach's login is a separate account matched by email, so the admin screen can show
            // who still needs one.
            var coachEmails = coaches.Select(c => c.Email.Trim().ToUpperInvariant()).ToList();
            var loginEmails = (await db.Users
                    .Where(u => u.NormalizedEmail != null && coachEmails.Contains(u.NormalizedEmail))
                    .Select(u => u.NormalizedEmail!)
                    .ToListAsync())
                .ToHashSet();

            return Results.Ok(coaches.Select(c => new
            {
                id = c.Id,
                firstName = c.FirstName,
                lastName = c.LastName,
                email = c.Email,
                phone = c.Phone,
                academyId = c.AcademyId,
                academyName = c.Academy.Name,
                teamIds = c.Teams.Select(t => t.Id).ToList(),
                teamNames = c.Teams.Select(t => t.Name).ToList(),
                hasLogin = loginEmails.Contains(c.Email.Trim().ToUpperInvariant()),
            }));
        }).RequireAuthorization("RequireAdministratorRole");

        app.MapGet("/api/coaches/{coachId:guid}", async (Guid coachId, ApplicationDbContext db, OurAcademy ourAcademy) =>
        {
            var coach = await db.Coaches
                .Include(c => c.Academy)
                .Include(c => c.Teams)
                .FirstOrDefaultAsync(c => c.Id == coachId);

            if (coach is null)
            {
                return Results.NotFound(new { message = "Coach was not found." });
            }

            if (coach.AcademyId != await ourAcademy.GetIdAsync())
            {
                return Results.Forbid();
            }

            return Results.Ok(new
            {
                id = coach.Id,
                firstName = coach.FirstName,
                lastName = coach.LastName,
                email = coach.Email,
                phone = coach.Phone,
                academyId = coach.AcademyId,
                academyName = coach.Academy.Name,
                teamIds = coach.Teams.Select(t => t.Id).ToList(),
                teamNames = coach.Teams.Select(t => t.Name).ToList(),
            });
        }).RequireAuthorization("RequireAdministratorRole");

        app.MapPost("/api/coaches", async (CreateCoachRequest request, ApplicationDbContext db, OurAcademy ourAcademy) =>
        {
            if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
            {
                return Results.BadRequest(new { message = "First name and last name are required." });
            }

            if (string.IsNullOrWhiteSpace(request.Email))
            {
                return Results.BadRequest(new { message = "Email is required." });
            }

            // Coaches always join this platform's academy; academyId may be omitted.
            var ourAcademyId = await ourAcademy.GetIdAsync();
            if (ourAcademyId is null)
            {
                return Results.Conflict(new { message = await ourAcademy.GetProblemAsync() });
            }

            if (request.AcademyId is { } requestedAcademyId && requestedAcademyId != Guid.Empty && requestedAcademyId != ourAcademyId)
            {
                return Results.BadRequest(new { message = "Coaches can only be added to this platform's academy." });
            }

            var academy = await db.Academies.FirstAsync(a => a.Id == ourAcademyId.Value);

            var emailExists = await CoachLookup.MatchingEmail(db.Coaches, request.Email).AnyAsync();
            if (emailExists)
            {
                return Results.Conflict(new { message = "A coach with this email already exists." });
            }

            var coach = new Coach
            {
                FirstName = request.FirstName.Trim(),
                LastName = request.LastName.Trim(),
                Email = request.Email.Trim(),
                Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
                Academy = academy,
                CreatedAt = DateTime.UtcNow
            };

            db.Coaches.Add(coach);
            await db.SaveChangesAsync();

            return Results.Created($"/api/coaches/{coach.Id}", new
            {
                id = coach.Id,
                firstName = coach.FirstName,
                lastName = coach.LastName,
                email = coach.Email,
                phone = coach.Phone,
                academyId = coach.AcademyId,
                academyName = academy.Name,
            });
        }).RequireAuthorization("RequireAdministratorRole");

        app.MapPut("/api/coaches/{coachId:guid}", async (Guid coachId, UpdateCoachRequest request, ApplicationDbContext db, OurAcademy ourAcademy) =>
        {
            var coach = await db.Coaches
                .Include(c => c.Academy)
                .Include(c => c.Teams)
                .FirstOrDefaultAsync(c => c.Id == coachId);

            if (coach is null)
            {
                return Results.NotFound(new { message = "Coach was not found." });
            }

            if (coach.AcademyId != await ourAcademy.GetIdAsync())
            {
                return Results.Forbid();
            }

            if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
            {
                return Results.BadRequest(new { message = "First name and last name are required." });
            }

            if (string.IsNullOrWhiteSpace(request.Email))
            {
                return Results.BadRequest(new { message = "Email is required." });
            }

            if (!string.IsNullOrWhiteSpace(request.Email) && request.Email.Trim() != coach.Email)
            {
                var emailExists = await CoachLookup.MatchingEmail(db.Coaches, request.Email).AnyAsync(c => c.Id != coachId);
                if (emailExists)
                {
                    return Results.Conflict(new { message = "A coach with this email already exists." });
                }
            }

            if (request.AcademyId is { } requestedAcademyId && requestedAcademyId != Guid.Empty && requestedAcademyId != coach.AcademyId)
            {
                return Results.BadRequest(new { message = "This platform manages a single academy. Coaches cannot be moved to another academy." });
            }

            coach.FirstName = request.FirstName.Trim();
            coach.LastName = request.LastName.Trim();
            coach.Email = request.Email.Trim();
            coach.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();

            await db.SaveChangesAsync();

            return Results.Ok(new
            {
                id = coach.Id,
                firstName = coach.FirstName,
                lastName = coach.LastName,
                email = coach.Email,
                phone = coach.Phone,
                academyId = coach.AcademyId,
                academyName = coach.Academy.Name,
                teamIds = coach.Teams.Select(t => t.Id).ToList(),
                teamNames = coach.Teams.Select(t => t.Name).ToList(),
            });
        }).RequireAuthorization("RequireAdministratorRole");

        // Kept for existing clients, but only our academy is accepted: it can bring a coach recorded
        // under a legacy academy into ours, never move one elsewhere.
        app.MapPost("/api/coaches/{coachId:guid}/academy", async (Guid coachId, AssignAcademyRequest request, ApplicationDbContext db, OurAcademy ourAcademy) =>
        {
            if (request.AcademyId == Guid.Empty)
            {
                return Results.BadRequest(new { message = "Academy is required." });
            }

            if (request.AcademyId != await ourAcademy.GetIdAsync())
            {
                return Results.BadRequest(new { message = "This platform manages a single academy. Coaches cannot be moved to another academy." });
            }

            var coach = await db.Coaches
                .Include(c => c.Academy)
                .Include(c => c.Teams)
                .FirstOrDefaultAsync(c => c.Id == coachId);

            if (coach is null)
            {
                return Results.NotFound(new { message = "Coach was not found." });
            }

            var academy = await db.Academies.FindAsync(request.AcademyId);
            if (academy is null)
            {
                return Results.NotFound(new { message = "Academy was not found." });
            }

            if (coach.Teams.Any(t => t.AcademyId != academy.Id))
            {
                return Results.BadRequest(new { message = "Coach cannot be assigned to a different academy while still assigned to a team from another academy." });
            }

            coach.Academy = academy;
            await db.SaveChangesAsync();

            return Results.Ok(new
            {
                id = coach.Id,
                academyId = coach.AcademyId,
                academyName = coach.Academy.Name,
            });
        }).RequireAuthorization("RequireAdministratorRole");

        app.MapPost("/api/coaches/{coachId:guid}/team", async (Guid coachId, AssignTeamRequest request, ApplicationDbContext db, OurAcademy ourAcademy) =>
        {
            if (request.TeamId == Guid.Empty)
            {
                return Results.BadRequest(new { message = "Team is required." });
            }

            var coach = await db.Coaches
                .Include(c => c.Academy)
                .Include(c => c.Teams)
                .FirstOrDefaultAsync(c => c.Id == coachId);

            if (coach is null)
            {
                return Results.NotFound(new { message = "Coach was not found." });
            }

            if (coach.AcademyId == Guid.Empty)
            {
                return Results.BadRequest(new { message = "Coach must be assigned to an academy before assigning a team." });
            }

            if (coach.AcademyId != await ourAcademy.GetIdAsync())
            {
                return Results.Forbid();
            }

            var team = await db.Teams
                .Include(t => t.Academy)
                .Include(t => t.Coach)
                .FirstOrDefaultAsync(t => t.Id == request.TeamId);

            if (team is null)
            {
                return Results.NotFound(new { message = "Team was not found." });
            }

            if (team.AcademyId != coach.AcademyId)
            {
                return Results.BadRequest(new { message = "Coach must belong to the same academy as the team." });
            }

            team.Coach = coach;
            if (!coach.Teams.Any(t => t.Id == team.Id))
            {
                coach.Teams.Add(team);
            }

            await db.SaveChangesAsync();

            return Results.Ok(new
            {
                coachId = coach.Id,
                teamId = team.Id,
                teamName = team.Name,
                academyId = coach.AcademyId,
            });
        }).RequireAuthorization("RequireAdministratorRole");

        app.MapGet("/api/attendance/player/{playerId:guid}", async (Guid playerId, ApplicationDbContext db, HttpContext httpContext) =>
        {
            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var player = await db.Players
                .Include(p => p.TrainingAttendances)
                .ThenInclude(a => a.TrainingSession)
                .FirstOrDefaultAsync(p => p.Id == playerId);

            if (player is null)
            {
                return Results.NotFound(new { message = "Player was not found." });
            }

            if (!scope.CanAccess(player.AcademyId))
            {
                return Results.Forbid();
            }

            var summary = AttendanceStatisticsCalculator.CalculateForPlayer(player);

            return Results.Ok(new
            {
                playerId = player.Id,
                playerName = $"{player.FirstName} {player.LastName}",
                totalSessions = summary.TotalSessions,
                totalRecords = summary.TotalRecords,
                presentCount = summary.PresentCount,
                absentCount = summary.AbsentCount,
                excusedCount = summary.ExcusedCount,
                attendancePercentage = summary.AttendancePercentage,
            });
        }).RequireAuthorization();

        app.MapGet("/api/attendance/team/{teamId:guid}", async (Guid teamId, ApplicationDbContext db, HttpContext httpContext) =>
        {
            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var team = await db.Teams
                .Include(t => t.Players)
                .ThenInclude(p => p.TrainingAttendances)
                .ThenInclude(a => a.TrainingSession)
                .Include(t => t.TrainingSessions)
                .ThenInclude(s => s.Attendance)
                .ThenInclude(a => a.Player)
                .FirstOrDefaultAsync(t => t.Id == teamId);

            if (team is null)
            {
                return Results.NotFound(new { message = "Team was not found." });
            }

            if (!scope.CanAccess(team.AcademyId))
            {
                return Results.Forbid();
            }

            var summary = AttendanceStatisticsCalculator.CalculateForTeam(team);

            return Results.Ok(new
            {
                teamId = team.Id,
                teamName = team.Name,
                totalSessions = summary.TotalSessions,
                totalRecords = summary.TotalRecords,
                presentCount = summary.PresentCount,
                absentCount = summary.AbsentCount,
                excusedCount = summary.ExcusedCount,
                attendancePercentage = summary.AttendancePercentage,
            });
        }).RequireAuthorization();

        app.MapGet("/api/teams", async (ApplicationDbContext db, HttpContext httpContext) =>
        {
            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var teams = await db.Teams
                .Where(t => t.AcademyId == scope.AcademyId)
                .Include(t => t.Academy)
                .Include(t => t.Coach)
                .Include(t => t.Players)
                .OrderBy(t => t.Name)
                .ToListAsync();

            // Lets the website show change buttons only where they will work: administrators manage
            // every team, a coach only the teams they coach. The API still checks every change.
            var isAdministrator = httpContext.User.IsInRole("Administrator");
            Guid? currentCoachId = null;
            if (!isAdministrator && httpContext.User.FindFirstValue(ClaimTypes.Email) is { Length: > 0 } email)
            {
                currentCoachId = (await CoachLookup.FindForLoginAsync(db.Coaches.AsNoTracking(), email))?.Id;
            }

            return Results.Ok(teams.Select(t => new
            {
                id = t.Id,
                name = t.Name,
                ageGroup = t.AgeGroup,
                academyId = t.AcademyId,
                academyName = t.Academy.Name,
                coachId = t.CoachId,
                coachName = t.Coach != null ? $"{t.Coach.FirstName} {t.Coach.LastName}".Trim() : null,
                isActive = t.IsActive,
                createdAt = t.CreatedAt,
                playerCount = t.Players.Count,
                canManage = isAdministrator || (currentCoachId.HasValue && t.CoachId == currentCoachId),
            }));
        }).RequireAuthorization();

        app.MapGet("/api/matches", async (ApplicationDbContext db, HttpContext httpContext, Guid? teamId) =>
        {
            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var query = db.Matches
                .Include(m => m.Team)
                .Where(m => m.Team.AcademyId == scope.AcademyId);

            if (teamId.HasValue)
            {
                query = query.Where(m => m.TeamId == teamId.Value);
            }

            var matches = await query
                .OrderByDescending(m => m.MatchDate)
                .ToListAsync();

            return Results.Ok(matches.Select(m => new
            {
                id = m.Id,
                teamId = m.TeamId,
                teamName = m.Team.Name,
                opponent = m.Opponent,
                isHome = m.IsHome,
                matchDate = m.MatchDate,
                competition = m.Competition,
                venue = m.Venue,
                result = m.Result,
                notes = m.Notes,
                createdAt = m.CreatedAt,
            }));
        }).RequireAuthorization();

        app.MapGet("/api/matches/{matchId:guid}", async (Guid matchId, ApplicationDbContext db, HttpContext httpContext) =>
        {
            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var match = await db.Matches
                .Include(m => m.Team)
                .FirstOrDefaultAsync(m => m.Id == matchId);

            if (match is null)
            {
                return Results.NotFound(new { message = "Match was not found." });
            }

            if (!scope.CanAccess(match.Team.AcademyId))
            {
                return Results.Forbid();
            }

            return Results.Ok(new
            {
                id = match.Id,
                teamId = match.TeamId,
                teamName = match.Team.Name,
                opponent = match.Opponent,
                isHome = match.IsHome,
                matchDate = match.MatchDate,
                competition = match.Competition,
                venue = match.Venue,
                result = match.Result,
                notes = match.Notes,
                createdAt = match.CreatedAt,
            });
        }).RequireAuthorization();

        app.MapPost("/api/matches", async (CreateMatchRequest request, ApplicationDbContext db, HttpContext httpContext) =>
        {
            var validationError = ValidateMatchRequest(request);
            if (validationError is not null)
            {
                return Results.BadRequest(new { message = validationError });
            }

            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var team = await db.Teams
                .Include(t => t.Academy)
                .Include(t => t.Coach)
                .FirstOrDefaultAsync(t => t.Id == request.TeamId);

            if (team is null)
            {
                return Results.NotFound(new { message = "Team was not found." });
            }

            if (!scope.CanAccess(team.AcademyId))
            {
                return Results.Forbid();
            }

            if (!await CanManageTeamAsync(httpContext, db, team))
            {
                return Results.Forbid();
            }

            var match = new Match
            {
                Team = team,
                Opponent = request.Opponent.Trim(),
                IsHome = request.IsHome,
                MatchDate = request.MatchDate,
                Competition = request.Competition.Trim(),
                Venue = string.IsNullOrWhiteSpace(request.Venue) ? null : request.Venue.Trim(),
                Result = string.IsNullOrWhiteSpace(request.Result) ? null : request.Result.Trim(),
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                CreatedAt = DateTime.UtcNow,
            };

            db.Matches.Add(match);
            await db.SaveChangesAsync();

            return Results.Created($"/api/matches/{match.Id}", new
            {
                id = match.Id,
                teamId = match.TeamId,
                teamName = team.Name,
                opponent = match.Opponent,
                isHome = match.IsHome,
                matchDate = match.MatchDate,
                competition = match.Competition,
                venue = match.Venue,
                result = match.Result,
                notes = match.Notes,
                createdAt = match.CreatedAt,
            });
        }).RequireAuthorization();

        app.MapPut("/api/matches/{matchId:guid}", async (Guid matchId, CreateMatchRequest request, ApplicationDbContext db, HttpContext httpContext) =>
        {
            var validationError = ValidateMatchRequest(request);
            if (validationError is not null)
            {
                return Results.BadRequest(new { message = validationError });
            }

            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var match = await db.Matches
                .Include(m => m.Team)
                .FirstOrDefaultAsync(m => m.Id == matchId);

            if (match is null)
            {
                return Results.NotFound(new { message = "Match was not found." });
            }

            if (!scope.CanAccess(match.Team.AcademyId))
            {
                return Results.Forbid();
            }

            var team = await db.Teams.FindAsync(request.TeamId);
            if (team is null)
            {
                return Results.NotFound(new { message = "Team was not found." });
            }

            if (!scope.CanAccess(team.AcademyId))
            {
                return Results.Forbid();
            }

            // A coach can only edit their own team's matches, and only move them to a team they coach.
            if (!await CanManageTeamAsync(httpContext, db, match.Team) || !await CanManageTeamAsync(httpContext, db, team))
            {
                return Results.Forbid();
            }

            match.Team = team;
            match.Opponent = request.Opponent.Trim();
            match.IsHome = request.IsHome;
            match.MatchDate = request.MatchDate;
            match.Competition = request.Competition.Trim();
            match.Venue = string.IsNullOrWhiteSpace(request.Venue) ? null : request.Venue.Trim();
            match.Result = string.IsNullOrWhiteSpace(request.Result) ? null : request.Result.Trim();
            match.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();

            await db.SaveChangesAsync();

            return Results.Ok(new
            {
                id = match.Id,
                teamId = match.TeamId,
                teamName = team.Name,
                opponent = match.Opponent,
                isHome = match.IsHome,
                matchDate = match.MatchDate,
                competition = match.Competition,
                venue = match.Venue,
                result = match.Result,
                notes = match.Notes,
                createdAt = match.CreatedAt,
            });
        }).RequireAuthorization();

        app.MapDelete("/api/matches/{matchId:guid}", async (Guid matchId, ApplicationDbContext db, HttpContext httpContext) =>
        {
            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var match = await db.Matches
                .Include(m => m.Team)
                .Include(m => m.PlayerStatistics)
                .FirstOrDefaultAsync(m => m.Id == matchId);

            if (match is null)
            {
                return Results.NotFound(new { message = "Match was not found." });
            }

            if (!scope.CanAccess(match.Team.AcademyId))
            {
                return Results.Forbid();
            }

            if (!await CanManageTeamAsync(httpContext, db, match.Team))
            {
                return Results.Forbid();
            }

            if (match.PlayerStatistics.Any())
            {
                db.PlayerMatchStatistics.RemoveRange(match.PlayerStatistics);
            }

            db.Matches.Remove(match);
            await db.SaveChangesAsync();

            return Results.Ok(new { message = "Match deleted successfully." });
        }).RequireAuthorization();

        app.MapPost("/api/matches/{matchId:guid}/player-statistics", async (Guid matchId, SavePlayerMatchStatisticsRequest request, ApplicationDbContext db, HttpContext httpContext) =>
        {
            if (request.MinutesPlayed < 0)
            {
                return Results.BadRequest(new { message = "Minutes played cannot be negative." });
            }

            if (request.Goals < 0)
            {
                return Results.BadRequest(new { message = "Goals cannot be negative." });
            }

            if (request.Assists < 0)
            {
                return Results.BadRequest(new { message = "Assists cannot be negative." });
            }

            if (request.Substitutions < 0)
            {
                return Results.BadRequest(new { message = "Substitutions cannot be negative." });
            }

            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var match = await db.Matches
                .Include(m => m.Team)
                .FirstOrDefaultAsync(m => m.Id == matchId);

            if (match is null)
            {
                return Results.NotFound(new { message = "Match was not found." });
            }

            if (!scope.CanAccess(match.Team.AcademyId))
            {
                return Results.Forbid();
            }

            // Saving stats is a change: only an administrator or the coach of the match's team.
            if (!await CanManageTeamAsync(httpContext, db, match.Team))
            {
                return Results.Forbid();
            }

            var player = await db.Players
                .Include(p => p.Team)
                .FirstOrDefaultAsync(p => p.Id == request.PlayerId);

            if (player is null)
            {
                return Results.NotFound(new { message = "Player was not found." });
            }

            if (player.TeamId != match.TeamId)
            {
                return Results.BadRequest(new { message = "Player must belong to the same team as the match." });
            }

            var existing = await db.PlayerMatchStatistics
                .FirstOrDefaultAsync(s => s.MatchId == matchId && s.PlayerId == request.PlayerId);

            if (existing is null)
            {
                existing = new PlayerMatchStatistic
                {
                    Match = match,
                    Player = player,
                };

                db.PlayerMatchStatistics.Add(existing);
            }

            existing.Starts = request.Starts;
            existing.MinutesPlayed = request.MinutesPlayed;
            existing.Goals = request.Goals;
            existing.Assists = request.Assists;
            existing.Substitutions = request.Substitutions;

            await db.SaveChangesAsync();

            return Results.Ok(new
            {
                id = existing.Id,
                matchId = existing.MatchId,
                playerId = existing.PlayerId,
                starts = existing.Starts,
                minutesPlayed = existing.MinutesPlayed,
                goals = existing.Goals,
                assists = existing.Assists,
                substitutions = existing.Substitutions,
            });
        }).RequireAuthorization();

        app.MapGet("/api/matches/{matchId:guid}/player-statistics", async (Guid matchId, ApplicationDbContext db, HttpContext httpContext) =>
        {
            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var match = await db.Matches
                .Include(m => m.Team)
                .FirstOrDefaultAsync(m => m.Id == matchId);

            if (match is null)
            {
                return Results.NotFound(new { message = "Match was not found." });
            }

            if (!scope.CanAccess(match.Team.AcademyId))
            {
                return Results.Forbid();
            }

            var statistics = await db.PlayerMatchStatistics
                .Include(s => s.Player)
                .Where(s => s.MatchId == matchId)
                .OrderBy(s => s.Player.LastName)
                .ThenBy(s => s.Player.FirstName)
                .ToListAsync();

            return Results.Ok(statistics.Select(s => new
            {
                id = s.Id,
                matchId = s.MatchId,
                playerId = s.PlayerId,
                playerName = $"{s.Player.FirstName} {s.Player.LastName}",
                starts = s.Starts,
                minutesPlayed = s.MinutesPlayed,
                goals = s.Goals,
                assists = s.Assists,
                substitutions = s.Substitutions,
            }));
        }).RequireAuthorization();

        app.MapGet("/api/players/{playerId:guid}/season-statistics", async (Guid playerId, ApplicationDbContext db, HttpContext httpContext, string? season = null) =>
        {
            var scope = await ResolveAcademyScopeAsync(httpContext, db);
            if (scope is null)
            {
                return Results.Forbid();
            }

            var player = await db.Players
                .FirstOrDefaultAsync(p => p.Id == playerId);

            if (player is null)
            {
                return Results.NotFound(new { message = "Player was not found." });
            }

            if (!scope.CanAccess(player.AcademyId))
            {
                return Results.Forbid();
            }

            var statistics = await db.PlayerMatchStatistics
                .Include(s => s.Match)
                .Where(s => s.PlayerId == playerId)
                .ToListAsync();

            var totalMatches = statistics.Select(s => s.MatchId).Distinct().Count();
            var totalMinutes = statistics.Sum(s => s.MinutesPlayed);
            var totalGoals = statistics.Sum(s => s.Goals);
            var totalAssists = statistics.Sum(s => s.Assists);
            var totalSubstitutions = statistics.Sum(s => s.Substitutions);
            var totalStarts = statistics.Count(s => s.Starts);
            var totalCleanSheets = statistics.Count(s => s.CleanSheet);

            return Results.Ok(new
            {
                playerId = player.Id,
                playerName = $"{player.FirstName} {player.LastName}",
                season = string.IsNullOrWhiteSpace(season) ? "Current Season" : season,
                totalMatches,
                totalMinutes,
                totalGoals,
                totalAssists,
                totalSubstitutions,
                totalStarts,
                totalCleanSheets,
                derivedFromStoredRecords = true,
            });
        }).RequireAuthorization();

        // Public registration is disabled. Logins are tied to Coach records by email and email
        // ownership is not verified, so self-registration would let anyone claim a coach's email
        // before the coach did. Administrators provision every account through /api/auth/users.
        app.MapGroup("/api/auth")
            .MapPost("/register", () => Results.Json(
                new { message = "Public registration is disabled. Ask an administrator to create your account." },
                statusCode: StatusCodes.Status403Forbidden))
            .AllowAnonymous();

        app.MapGroup("/api/auth")
            .MapPost("/users", async (CreateUserAccountRequest request, ApplicationDbContext db, UserManager<ApplicationUser> userManager, RoleManager<ApplicationRole> roleManager) =>
            {
                if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
                {
                    return Results.BadRequest(new { message = "Email and password are required." });
                }

                var email = request.Email.Trim();
                var role = request.Role?.Trim();
                if (string.Equals(role, "Administrator", StringComparison.OrdinalIgnoreCase))
                {
                    role = "Administrator";
                }
                else if (string.Equals(role, "Coach", StringComparison.OrdinalIgnoreCase))
                {
                    role = "Coach";

                    // A Coach login must belong to exactly one existing Coach record, and takes that
                    // record's stored email so the login and record always resolve to each other.
                    var coachEmails = await CoachLookup.MatchingEmail(db.Coaches.AsNoTracking(), email)
                        .Select(c => c.Email)
                        .Take(2)
                        .ToListAsync();

                    if (coachEmails.Count == 0)
                    {
                        return Results.BadRequest(new { message = "Create the coach record before creating the coach's login." });
                    }

                    if (coachEmails.Count > 1)
                    {
                        return Results.Conflict(new { message = "More than one coach record uses this email. Resolve the duplicate before creating a login." });
                    }

                    email = coachEmails[0];
                }
                else
                {
                    return Results.BadRequest(new { message = "Role must be Administrator or Coach." });
                }

                return await CreateUserAccountAsync(email, request.Password, role, userManager, roleManager);
            })
            .RequireAuthorization("RequireAdministratorRole");

        app.MapGroup("/api/auth")
            .MapPost("/login", async (LoginRequest request, UserManager<ApplicationUser> userManager, JwtSettings jwtSettings) =>
            {
                if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
                {
                    return Results.BadRequest(new { message = "Email and password are required." });
                }

                var user = await userManager.FindByEmailAsync(request.Email);
                if (user is null)
                {
                    return Results.Unauthorized();
                }

                var passwordValid = await userManager.CheckPasswordAsync(user, request.Password);
                if (!passwordValid)
                {
                    return Results.Unauthorized();
                }

                var roles = await userManager.GetRolesAsync(user);
                var expiresAt = DateTime.UtcNow.AddMinutes(jwtSettings.ExpiryMinutes);
                var token = CreateJwtToken(user, roles, jwtSettings);

                return Results.Ok(new
                {
                    token,
                    expiresAt,
                    user = new
                    {
                        id = user.Id,
                        email = user.Email,
                        username = user.UserName,
                        roles,
                    },
                });
            })
            .AllowAnonymous();

        app.MapGet("/api/secure/admin", [Authorize(Roles = "Administrator")] () => Results.Ok(new { message = "Administrator access granted." }))
            .WithName("GetAdminSecureEndpoint");

        app.MapGet("/api/secure/coach", [Authorize(Roles = "Coach")] () => Results.Ok(new { message = "Coach access granted." }))
            .WithName("GetCoachSecureEndpoint");

        app.MapPlayerManagementEndpoints();
        app.MapAcademyTeamManagementEndpoints();
        app.MapTrainingManagementEndpoints();

        app.Run();
    }

    private sealed record CreateCoachRequest(
        string FirstName,
        string LastName,
        string Email,
        string? Phone,
        Guid? AcademyId);

    private sealed record UpdateCoachRequest(
        string FirstName,
        string LastName,
        string Email,
        string? Phone,
        Guid? AcademyId);

    private sealed record AssignAcademyRequest(Guid AcademyId);

    private sealed record AssignTeamRequest(Guid TeamId);

    private sealed record CreateMatchRequest(
        Guid TeamId,
        string Opponent,
        DateTime MatchDate,
        string Competition,
        string? Venue,
        string? Result,
        string? Notes,
        bool? IsHome = null);

    // The opponent is an external club typed in by name; it is never looked up as an academy or
    // team. Length limits match the database columns.
    private static string? ValidateMatchRequest(CreateMatchRequest request)
    {
        if (request.TeamId == Guid.Empty)
        {
            return "Team is required.";
        }

        if (string.IsNullOrWhiteSpace(request.Opponent))
        {
            return "Opponent is required.";
        }

        if (request.Opponent.Trim().Length > 200)
        {
            return "Opponent name cannot be longer than 200 characters.";
        }

        if (string.IsNullOrWhiteSpace(request.Competition))
        {
            return "Competition is required.";
        }

        if (request.Competition.Trim().Length > 100)
        {
            return "Competition cannot be longer than 100 characters.";
        }

        if (request.MatchDate == default)
        {
            return "Match date and kick-off time are required.";
        }

        if (request.Venue?.Trim().Length > 200)
        {
            return "Venue cannot be longer than 200 characters.";
        }

        if (request.Result?.Trim().Length > 50)
        {
            return "Result cannot be longer than 50 characters.";
        }

        if (request.Notes?.Trim().Length > 1000)
        {
            return "Notes cannot be longer than 1000 characters.";
        }

        return null;
    }

    // Fixed column definitions (no user input) for the guardian and consent fields on Players.
    private static readonly (string Column, string Type)[] PlayerGuardianColumnsSqlite =
    {
        ("GuardianName", "TEXT NULL"),
        ("GuardianRelationship", "TEXT NULL"),
        ("GuardianPhone", "TEXT NULL"),
        ("GuardianEmail", "TEXT NULL"),
        ("ConsentGiven", "INTEGER NOT NULL DEFAULT 0"),
        ("ConsentDate", "TEXT NULL"),
        ("Position", "TEXT NULL"),
    };

    private static readonly (string Column, string Type)[] PlayerGuardianColumnsSqlServer =
    {
        ("GuardianName", "nvarchar(100) NULL"),
        ("GuardianRelationship", "nvarchar(50) NULL"),
        ("GuardianPhone", "nvarchar(30) NULL"),
        ("GuardianEmail", "nvarchar(200) NULL"),
        ("ConsentGiven", "bit NOT NULL DEFAULT 0"),
        ("ConsentDate", "date NULL"),
        ("Position", "nvarchar(30) NULL"),
    };

    // Databases are built with EnsureCreated, which never changes an existing schema. Columns added
    // to the model later are added here so existing databases keep working. Each step is idempotent.
    private static async Task UpgradeSchemaAsync(ApplicationDbContext db)
    {
        if (db.Database.IsSqlite())
        {
            var hasIsHome = await db.Database
                .SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM pragma_table_info('Matches') WHERE name = 'IsHome'")
                .SingleAsync() > 0;

            if (!hasIsHome)
            {
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Matches\" ADD COLUMN \"IsHome\" INTEGER NULL");
            }

            // Clean sheets on match stats (goalkeepers only).
            var hasCleanSheet = await db.Database
                .SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM pragma_table_info('PlayerMatchStatistics') WHERE name = 'CleanSheet'")
                .SingleAsync() > 0;

            if (!hasCleanSheet)
            {
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"PlayerMatchStatistics\" ADD COLUMN \"CleanSheet\" INTEGER NOT NULL DEFAULT 0");
            }

            // Parent or guardian details, consent and position on players.
            foreach (var (column, type) in PlayerGuardianColumnsSqlite)
            {
                // Column names and types come from the fixed list above, never from input.
                var exists = await db.Database
                    .SqlQuery<int>($"SELECT COUNT(*) AS \"Value\" FROM pragma_table_info('Players') WHERE name = {column}")
                    .SingleAsync() > 0;

                if (!exists)
                {
                    var addColumn = "ALTER TABLE \"Players\" ADD COLUMN \"" + column + "\" " + type;
                    await db.Database.ExecuteSqlRawAsync(addColumn);
                }
            }

            // Academy branding (logo and colour), added with multi-academy support.
            foreach (var column in new[] { "LogoUrl", "BrandColour" })
            {
                var exists = await db.Database
                    .SqlQuery<int>($"SELECT COUNT(*) AS \"Value\" FROM pragma_table_info('Academies') WHERE name = {column}")
                    .SingleAsync() > 0;

                if (!exists)
                {
                    await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Academies\" ADD COLUMN \"" + column + "\" TEXT NULL");
                }
            }
        }
        else if (db.Database.IsSqlServer())
        {
            await db.Database.ExecuteSqlRawAsync("IF COL_LENGTH('Matches', 'IsHome') IS NULL ALTER TABLE [Matches] ADD [IsHome] bit NULL");
            await db.Database.ExecuteSqlRawAsync("IF COL_LENGTH('PlayerMatchStatistics', 'CleanSheet') IS NULL ALTER TABLE [PlayerMatchStatistics] ADD [CleanSheet] bit NOT NULL DEFAULT 0");

            foreach (var (column, type) in PlayerGuardianColumnsSqlServer)
            {
                var addColumn = "IF COL_LENGTH('Players', '" + column + "') IS NULL ALTER TABLE [Players] ADD [" + column + "] " + type;
                await db.Database.ExecuteSqlRawAsync(addColumn);
            }

            await db.Database.ExecuteSqlRawAsync("IF COL_LENGTH('Academies', 'LogoUrl') IS NULL ALTER TABLE [Academies] ADD [LogoUrl] nvarchar(300) NULL");
            await db.Database.ExecuteSqlRawAsync("IF COL_LENGTH('Academies', 'BrandColour') IS NULL ALTER TABLE [Academies] ADD [BrandColour] nvarchar(7) NULL");
        }
    }

    private sealed record SavePlayerMatchStatisticsRequest(
        Guid PlayerId,
        bool Starts,
        int MinutesPlayed,
        int Goals,
        int Assists,
        int Substitutions);

    private sealed record SavePlayerAssessmentRequest(
        DateTime AssessmentDate,
        string Category,
        string Area,
        int Score,
        string? Notes);

    private sealed record SaveDevelopmentGoalRequest(
        string Title,
        string Description,
        string Category,
        int CurrentValue,
        int TargetValue,
        DateTime Deadline,
        string Status,
        string? CoachNotes);

    private static async Task<bool> CanAccessPlayerAsync(HttpContext httpContext, ApplicationDbContext db, Guid playerId)
    {
        var email = httpContext.User.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var ourAcademyId = await httpContext.RequestServices.GetRequiredService<OurAcademy>().GetIdAsync();
        var player = await db.Players.AsNoTracking().FirstOrDefaultAsync(p => p.Id == playerId);
        if (player is null || player.AcademyId != ourAcademyId)
        {
            return false;
        }

        if (httpContext.User.IsInRole("Administrator"))
        {
            return true;
        }

        var coach = await CoachLookup.FindForLoginAsync(db.Coaches.AsNoTracking(), email);
        if (coach is null)
        {
            return false;
        }

        return coach.AcademyId == player.AcademyId;
    }

    // Changes to a team's records: administrators may change any team in this academy; a coach only
    // the teams they coach. Fails closed when the user's coach record cannot be found.
    private static async Task<bool> CanManageTeamAsync(HttpContext httpContext, ApplicationDbContext db, Team team)
    {
        var ourAcademyId = await httpContext.RequestServices.GetRequiredService<OurAcademy>().GetIdAsync();
        if (ourAcademyId is null || team.AcademyId != ourAcademyId)
        {
            return false;
        }

        if (httpContext.User.IsInRole("Administrator"))
        {
            return true;
        }

        var email = httpContext.User.FindFirstValue(ClaimTypes.Email);
        if (!httpContext.User.IsInRole("Coach") || string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var coach = await CoachLookup.FindForLoginAsync(db.Coaches.AsNoTracking(), email);
        return coach is not null && team.CoachId == coach.Id;
    }

    // A player's assessments and development goals follow their team: administrators may change any
    // player's; a coach only those of players in a team they coach. Players with no team: administrators only.
    private static async Task<bool> CanManagePlayerRecordsAsync(HttpContext httpContext, ApplicationDbContext db, Player player)
    {
        if (player.TeamId is null)
        {
            return httpContext.User.IsInRole("Administrator") && await CanAccessPlayerAsync(httpContext, db, player.Id);
        }

        var team = await db.Teams.AsNoTracking().FirstOrDefaultAsync(t => t.Id == player.TeamId);
        return team is not null && await CanManageTeamAsync(httpContext, db, team);
    }

    private static async Task<Coach?> GetCurrentCoachForPlayerAsync(HttpContext httpContext, ApplicationDbContext db, Player player)
    {
        var email = httpContext.User.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        var coach = await CoachLookup.FindForLoginAsync(db.Coaches.Include(c => c.Academy), email);

        if (coach is not null && coach.AcademyId == player.AcademyId)
        {
            return coach;
        }

        return null;
    }

    // Everyone is confined to this platform's academy. Administrators read all of it; a Coach reads
    // it only when the Coach record that matches their authenticated email belongs to it. Anyone
    // else gets no scope, so callers fail closed. Until the academy is set up, administrators see
    // empty results.
    private sealed record AcademyScope(Guid AcademyId)
    {
        public bool CanAccess(Guid academyId) => academyId == AcademyId;
    }

    private static async Task<AcademyScope?> ResolveAcademyScopeAsync(HttpContext httpContext, ApplicationDbContext db)
    {
        var ourAcademyId = await httpContext.RequestServices.GetRequiredService<OurAcademy>().GetIdAsync();

        if (httpContext.User.IsInRole("Administrator"))
        {
            return new AcademyScope(ourAcademyId ?? Guid.Empty);
        }

        var email = httpContext.User.FindFirstValue(ClaimTypes.Email);
        if (ourAcademyId is null || !httpContext.User.IsInRole("Coach") || string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        var coach = await CoachLookup.FindForLoginAsync(db.Coaches.AsNoTracking(), email);

        return coach is not null && coach.AcademyId == ourAcademyId ? new AcademyScope(ourAcademyId.Value) : null;
    }

    private static object MapAssessment(PlayerAssessment assessment)
    {
        return new
        {
            id = assessment.Id,
            playerId = assessment.PlayerId,
            coachId = assessment.CoachId,
            assessmentDate = assessment.AssessmentDate,
            category = assessment.Category,
            area = assessment.Area,
            score = assessment.Score,
            notes = assessment.Notes,
        };
    }

    private static object MapDevelopmentGoal(DevelopmentGoal goal)
    {
        return new
        {
            id = goal.Id,
            playerId = goal.PlayerId,
            coachId = goal.CoachId,
            title = goal.Title,
            description = goal.Description,
            category = goal.Category,
            currentValue = goal.CurrentValue,
            targetValue = goal.TargetValue,
            deadline = goal.Deadline,
            status = goal.Status,
            coachNotes = goal.CoachNotes,
            createdAt = goal.CreatedAt,
            updatedAt = goal.UpdatedAt,
        };
    }

    private static bool IsValidDevelopmentGoalStatus(string status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return false;
        }

        var normalized = status.Trim();
        return normalized.Equals("Active", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("In Progress", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("Completed", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("On Hold", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsValidDevelopmentGoalDeadline(DateTime deadline)
    {
        if (deadline == default)
        {
            return false;
        }

        return deadline >= DateTime.UtcNow.Date;
    }

    // The first administrator comes from protected configuration (deployment secrets), never from
    // code. Outside Development, startup stops when no administrator exists and none is configured,
    // instead of running without one or falling back to a known account. See
    // docs/initial-administrator.md.
    private static async Task EnsureInitialAdministratorAsync(UserManager<ApplicationUser> userManager, IConfiguration configuration, IHostEnvironment environment)
    {
        if ((await userManager.GetUsersInRoleAsync("Administrator")).Count > 0)
        {
            return;
        }

        var email = configuration["InitialAdministrator:Email"]?.Trim();
        var password = configuration["InitialAdministrator:Password"];

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            if (environment.IsDevelopment())
            {
                return;
            }

            throw new InvalidOperationException(
                "No administrator account exists. Provide InitialAdministrator:Email and InitialAdministrator:Password " +
                "from deployment secrets (for example the InitialAdministrator__Email and InitialAdministrator__Password " +
                "environment variables) and restart. See docs/initial-administrator.md.");
        }

        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        var createResult = await userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException(
                "The configured initial administrator could not be created: " +
                string.Join(" ", createResult.Errors.Select(e => e.Description)));
        }

        var roleResult = await userManager.AddToRoleAsync(user, "Administrator");
        if (!roleResult.Succeeded)
        {
            await userManager.DeleteAsync(user);
            throw new InvalidOperationException(
                "The configured initial administrator could not be given the Administrator role: " +
                string.Join(" ", roleResult.Errors.Select(e => e.Description)));
        }
    }

    // Sample data and the well-known development administrator exist only in the Development
    // environment. The check lives here so no caller can create them anywhere else.
    private static async Task SeedDevelopmentDataAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment())
        {
            return;
        }

        if (await db.Academies.AnyAsync())
        {
            return;
        }

        var academy = new Academy
        {
            Name = "Celta Academy Evaton",
            Description = "Regional grassroots football academy focused on player development and coaching progression.",
            Location = "Evaton, Gauteng, South Africa",
            ContactEmail = "academy@grassroots.local",
            ContactPhone = "+27 21 555 0101",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var coach = new Coach
        {
            FirstName = "Themba",
            LastName = "Dlamini",
            Email = "coach@grassroots.local",
            Phone = "+27 83 555 0404",
            Academy = academy,
            CreatedAt = DateTime.UtcNow
        };

        var team = new Team
        {
            Name = "U17 Development Squad",
            AgeGroup = "U17",
            Academy = academy,
            Coach = coach,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var players = new[]
        {
            new Player { FirstName = "Liam", LastName = "van der Merwe", PreferredFoot = "Right", DateOfBirth = new DateOnly(2010, 4, 12), Academy = academy, Team = team, IsActive = true, CreatedAt = DateTime.UtcNow },
            new Player { FirstName = "Sipho", LastName = "Ndlovu", PreferredFoot = "Left", DateOfBirth = new DateOnly(2011, 7, 19), Academy = academy, Team = team, IsActive = true, CreatedAt = DateTime.UtcNow },
            new Player { FirstName = "Mason", LastName = "Botha", PreferredFoot = "Right", DateOfBirth = new DateOnly(2011, 1, 5), Academy = academy, Team = team, IsActive = true, CreatedAt = DateTime.UtcNow },
            new Player { FirstName = "Thabo", LastName = "Khumalo", PreferredFoot = "Both", DateOfBirth = new DateOnly(2010, 10, 28), Academy = academy, Team = team, IsActive = true, CreatedAt = DateTime.UtcNow }
        };

        var match = new Match
        {
            Opponent = "Northside FC",
            IsHome = true,
            MatchDate = DateTime.UtcNow.AddDays(3),
            Competition = "Regional League",
            Venue = "Greenwood Stadium",
            Result = "Pending",
            Notes = "Key developmental fixture for the U17 squad.",
            Team = team,
            CreatedAt = DateTime.UtcNow
        };

        var trainingSession = new TrainingSession
        {
            Team = team,
            Coach = coach,
            SessionDate = DateTime.UtcNow.AddDays(1),
            StartTime = TimeSpan.FromHours(17) + TimeSpan.FromMinutes(30),
            DurationMinutes = 60,
            Focus = "Passing under pressure",
            Notes = "Technical passing and receiving with quick support angles.",
            CreatedAt = DateTime.UtcNow,
        };

        var attendance = new TrainingAttendance
        {
            TrainingSession = trainingSession,
            Player = players[0],
            Status = AttendanceStatus.Present,
            Notes = "Excellent first-touch receive and pass selection.",
            RecordedAt = DateTime.UtcNow,
        };

        var alternativeAttendance = new TrainingAttendance
        {
            TrainingSession = trainingSession,
            Player = players[1],
            Status = AttendanceStatus.Absent,
            Notes = "School commitment prevented attendance.",
            RecordedAt = DateTime.UtcNow,
        };

        trainingSession.Attendance.Add(attendance);
        trainingSession.Attendance.Add(alternativeAttendance);

        db.Academies.Add(academy);
        db.Coaches.Add(coach);
        db.Teams.Add(team);
        db.Players.AddRange(players);
        db.Matches.Add(match);
        db.TrainingSessions.Add(trainingSession);
        await db.SaveChangesAsync();

        var adminEmail = "admin@grassroots.local";
        if (await userManager.FindByEmailAsync(adminEmail) is null)
        {
            var adminUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true
            };

            var createResult = await userManager.CreateAsync(adminUser, "Admin123!");
            if (createResult.Succeeded)
            {
                await userManager.AddToRoleAsync(adminUser, "Administrator");
            }
        }
    }

    private static string CreateJwtToken(ApplicationUser user, IEnumerable<string> roles, JwtSettings jwtSettings)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.UserName ?? user.Email ?? "system"),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
        };

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: jwtSettings.Issuer,
            audience: jwtSettings.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(jwtSettings.ExpiryMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static async Task<IResult> CreateUserAccountAsync(
        string email,
        string password,
        string role,
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return Results.BadRequest(new { message = "Email and password are required." });
        }

        var existingUser = await userManager.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            return Results.Conflict(new { message = "A user with this email already exists." });
        }

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            return Results.BadRequest(new { message = "User registration failed.", errors = result.Errors.Select(x => x.Description) });
        }

        if (!await roleManager.RoleExistsAsync(role))
        {
            await roleManager.CreateAsync(new ApplicationRole(role));
        }

        await userManager.AddToRoleAsync(user, role);

        return Results.Ok(new
        {
            id = user.Id,
            email = user.Email,
            username = user.UserName,
            role,
        });
    }

    private sealed record CreateUserAccountRequest(string Email, string Password, string? Role);

    private sealed record LoginRequest(string Email, string Password);
}
