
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

        if (string.IsNullOrWhiteSpace(jwtSettings.SecretKey))
        {
            throw new InvalidOperationException("The JWT secret key is not configured.");
        }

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

        var app = builder.Build();

        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

            try
            {
                await db.Database.EnsureCreatedAsync();

                foreach (var roleName in new[] { "Administrator", "Coach" })
                {
                    if (!await roleManager.RoleExistsAsync(roleName))
                    {
                        await roleManager.CreateAsync(new ApplicationRole(roleName));
                    }
                }

                await SeedDevelopmentDataAsync(db, userManager);
            }
            catch (Exception ex)
            {
                app.Logger.LogWarning(ex, "Database initialization could not complete. The API will continue but database-backed features may be unavailable until the database connection is valid.");
            }
        }

        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.UseSwagger();
            app.UseSwaggerUI();
        }

        app.MapGet("/", () => Results.Ok(new
        {
            service = "GrassrootsFootball API",
            status = "running",
            environment = app.Environment.EnvironmentName
        })).WithName("GetRoot").WithOpenApi();

        app.MapGet("/health", () => Results.Ok("Healthy")).WithName("GetHealth").WithOpenApi();

        app.MapGet("/api/overview", async (ApplicationDbContext db) =>
        {
            var academyCount = await db.Academies.CountAsync();
            var teamCount = await db.Teams.CountAsync();
            var playerCount = await db.Players.CountAsync();
            var coachCount = await db.Coaches.CountAsync();

            return Results.Ok(new
            {
                academyCount,
                teamCount,
                playerCount,
                coachCount,
                generatedAt = DateTime.UtcNow
            });
        }).AllowAnonymous();

        app.MapGet("/api/academies", async (ApplicationDbContext db) =>
        {
            var academies = await db.Academies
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
                isActive = a.IsActive,
                createdAt = a.CreatedAt,
                teamCount = a.Teams.Count,
                coachCount = a.Coaches.Count,
                playerCount = a.Players.Count
            }));
        }).AllowAnonymous();

        app.MapGet("/api/players", async (ApplicationDbContext db) =>
        {
            var players = await db.Players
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
                teamName = p.Team != null ? p.Team.Name : null,
                isActive = p.IsActive,
                createdAt = p.CreatedAt
            }));
        }).AllowAnonymous();

        app.MapGroup("/api/auth")
            .MapPost("/register", async (RegisterRequest request, UserManager<ApplicationUser> userManager, RoleManager<ApplicationRole> roleManager) =>
            {
                if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
                {
                    return Results.BadRequest(new { message = "Email and password are required." });
                }

                var normalizedRole = request.Role.Trim();
                if (!string.Equals(normalizedRole, "Administrator", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(normalizedRole, "Coach", StringComparison.OrdinalIgnoreCase))
                {
                    return Results.BadRequest(new { message = "Role must be Administrator or Coach." });
                }

                var existingUser = await userManager.FindByEmailAsync(request.Email);
                if (existingUser is not null)
                {
                    return Results.Conflict(new { message = "A user with this email already exists." });
                }

                var user = new ApplicationUser
                {
                    UserName = request.Email,
                    Email = request.Email,
                    EmailConfirmed = true,
                };

                var result = await userManager.CreateAsync(user, request.Password);
                if (!result.Succeeded)
                {
                    return Results.BadRequest(new { message = "User registration failed.", errors = result.Errors.Select(x => x.Description) });
                }

                if (!await roleManager.RoleExistsAsync(normalizedRole))
                {
                    await roleManager.CreateAsync(new ApplicationRole(normalizedRole));
                }

                await userManager.AddToRoleAsync(user, normalizedRole);

                return Results.Ok(new
                {
                    id = user.Id,
                    email = user.Email,
                    username = user.UserName,
                    role = normalizedRole,
                });
            })
            .AllowAnonymous();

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

        app.Run();
    }

    private static async Task SeedDevelopmentDataAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        if (await db.Academies.AnyAsync())
        {
            return;
        }

        var academy = new Academy
        {
            Name = "Cape Town Youth Academy",
            Description = "Regional grassroots football academy focused on player development and coaching progression.",
            Location = "Cape Town, South Africa",
            ContactEmail = "academy@grassroots.local",
            ContactPhone = "+27 21 555 0101",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var coach = new Coach
        {
            FirstName = "Aiden",
            LastName = "Mokoena",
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
            MatchDate = DateTime.UtcNow.AddDays(3),
            Competition = "Regional League",
            Venue = "Greenwood Stadium",
            Result = "Pending",
            Notes = "Key developmental fixture for the U17 squad.",
            Team = team,
            CreatedAt = DateTime.UtcNow
        };

        db.Academies.Add(academy);
        db.Coaches.Add(coach);
        db.Teams.Add(team);
        db.Players.AddRange(players);
        db.Matches.Add(match);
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

    private sealed record RegisterRequest(string Email, string Password, string Role = "Coach");

    private sealed record LoginRequest(string Email, string Password);
}
