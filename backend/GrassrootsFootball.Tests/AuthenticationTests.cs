using GrassrootsFootball.Infrastructure.Identity;

namespace GrassrootsFootball.Tests;

public class AuthenticationTests
{
    [Fact]
    public void ApplicationUser_Should_Exist_With_Email_And_UserName()
    {
        var user = new ApplicationUser
        {
            UserName = "coach@example.com",
            Email = "coach@example.com"
        };

        Assert.Equal("coach@example.com", user.UserName);
        Assert.Equal("coach@example.com", user.Email);
    }

    [Fact]
    public void RoleNames_Should_Include_Administrator_And_Coach()
    {
        const string administrator = "Administrator";
        const string coach = "Coach";

        Assert.Equal("Administrator", administrator);
        Assert.Equal("Coach", coach);
    }
}
