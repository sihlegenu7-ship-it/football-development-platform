using System.Runtime.CompilerServices;
using GrassrootsFootball.API;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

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

        // Every test host sees the same (missing) client address, so the per-address login limit
        // would trip across unrelated tests. LoginSecurityTests sets a low limit on its own host.
        Environment.SetEnvironmentVariable("LoginSecurity__AttemptsPerMinutePerClient", "100000");

        // Start the API once so the schema, roles and development seed exist before test classes
        // start hosts in parallel; concurrent first starts race to create them.
        using var warmUp = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
        using var client = warmUp.CreateClient();
    }
}
