using System.Runtime.CompilerServices;
using GrassrootsFootball.API;
using GrassrootsFootball.Domain.Entities;
using GrassrootsFootball.Infrastructure.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace GrassrootsFootball.Tests;

// Points every test host at a dedicated SQLite file in the test output folder, recreated on each
// run, so tests never read or write a developer's database. Environment variables override the
// connection string in appsettings*.json, and this runs before any test host starts.
internal static class TestDatabase
{
    private static readonly string DatabasePath = Path.Combine(AppContext.BaseDirectory, "grassrootsfootball.tests.db");

    [ModuleInitializer]
    internal static void UseIsolatedDatabase()
    {
        File.Delete(DatabasePath);
        Environment.SetEnvironmentVariable("DatabaseProvider", "Sqlite");
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", $"Data Source={DatabasePath}");

        // Start the API once so the schema, roles and development seed exist before test classes
        // start hosts in parallel; concurrent first starts race to create them.
        using (var warmUp = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.UseEnvironment("Development")))
        using (warmUp.CreateClient())
        {
        }

        // The seeded development academy is this platform's academy for the whole run. Tests add
        // other academy rows directly to stand for legacy or foreign data, so it is pinned by ID.
        using var db = Open();
        OurAcademyId = db.Academies.Select(a => a.Id).Single();
        Environment.SetEnvironmentVariable("Academy__Id", OurAcademyId.ToString());
    }

    public static Guid OurAcademyId { get; private set; }

    public static ApplicationDbContext Open()
    {
        return new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite($"Data Source={DatabasePath}").Options);
    }

    // This platform's academy, as tests seed teams, coaches and players into it.
    public static async Task<Academy> OurAcademyAsync(ApplicationDbContext db)
    {
        return await db.Academies.FirstAsync(a => a.Id == OurAcademyId);
    }

    // An academy row other than ours, standing for legacy or foreign data that must stay out of reach.
    public static async Task<Academy> AddForeignAcademyAsync(ApplicationDbContext db)
    {
        var academy = new Academy { Name = $"Foreign-{Guid.NewGuid():N}", IsActive = true };
        db.Academies.Add(academy);
        await db.SaveChangesAsync();
        return academy;
    }
}
