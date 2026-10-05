namespace GrassrootsFootball.Tests;

public class DatabaseConfigurationTests
{
    [Fact]
    public void DevelopmentSettings_Should_Use_Sqlite_Instead_Of_LocalDb()
    {
        var solutionRoot = FindSolutionRoot();
        var appSettingsPath = Path.Combine(solutionRoot, "GrassrootsFootball.API", "appsettings.Development.json");

        Assert.True(File.Exists(appSettingsPath), $"Expected development app settings at {appSettingsPath}");

        var content = File.ReadAllText(appSettingsPath);

        Assert.Contains("Data Source=", content, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Server=", content, StringComparison.OrdinalIgnoreCase);
    }

    private static string FindSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "GrassrootsFootball.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate the backend solution root.");
    }
}
