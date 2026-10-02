
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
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

        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("The connection string 'DefaultConnection' was not configured.");
        }

        var jwtSettings = builder.Configuration.GetSection("JwtSettings").Get<JwtSettings>()
            ?? throw new InvalidOperationException("JWT configuration is missing from the app settings.");

        if (string.IsNullOrWhiteSpace(jwtSettings.SecretKey))
        {
            throw new InvalidOperationException("The JWT secret key is not configured.");
        }

        builder.Services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(connectionString, sqlOptions => sqlOptions.EnableRetryOnFailure()));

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
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

            try
            {
                foreach (var roleName in new[] { "Administrator", "Coach" })
                {
                    if (!await roleManager.RoleExistsAsync(roleName))
                    {
                        await roleManager.CreateAsync(new ApplicationRole(roleName));
                    }
                }
            }
            catch (Exception ex)
            {
                app.Logger.LogWarning(ex, "Identity roles could not be initialized because the database is unavailable. Startup will continue until a valid SQL Server connection is configured.");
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
