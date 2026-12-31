using EnbNext.App;

namespace EnbNext.Net7.Tests;

public sealed class StartupLoginTests
{
    [Fact] public void NoArgumentsUsesInteractiveStartup()=>Assert.Null(StartupLogin.Parse([]));
    [Theory]
    [InlineData("--username", "user")]
    [InlineData("--password")]
    [InlineData("--unknown", "secret")]
    public void IncompleteOrUnknownArgumentsFailWithoutEchoingValues(params string[] args)
    {
        var value=StartupLogin.Parse(args)!;
        Assert.NotNull(value.Error);
        Assert.DoesNotContain("secret",value.Error);

    }
    [Fact] public void UsesSavedCredentialsAndRefusesAPassword()
    {
        var value=StartupLogin.Parse(["--character"," FIRST LAST ","--username"," user "])!;
        Assert.Null(value.Error); Assert.Equal("user",value.Username);
        Assert.NotNull(StartupLogin.Parse(["--username","u","--password","secret","--character","c"])!.Error);
    }
    [Fact] public void DuplicateAndEmptyParametersAreRejected()
    {
        Assert.NotNull(StartupLogin.Parse(["--username","u","--password","p","--character","c","--username","u"])!.Error);
        Assert.NotNull(StartupLogin.Parse(["--username","u","--password","","--character","c"])!.Error);
    }
}
