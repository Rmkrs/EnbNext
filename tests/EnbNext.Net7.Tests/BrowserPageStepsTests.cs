using EnbNext.App;

namespace EnbNext.Net7.Tests;

/// <summary>Where a page is in its history, out of the lines its script writes.</summary>
public sealed class BrowserPageStepsTests
{
    private const string A = "0f8fad5b-d9cb-469f-a165-70867728950e", B = "7c9e6679-7425-40de-944b-e07fc1f90ae7", C = "550e8400-e29b-41d4-a716-446655440000";

    private static int After(params string[] lines)
    {
        var steps = new BrowserPageSteps();
        foreach (string line in lines)
            if (BrowserPageSteps.Read("enbnext-step " + line) is { } one) steps.Hear(one.Key, one.Others);
        return steps.Now;
    }

    [Fact]
    public void TheFirstPageHasNoneBeforeIt()
    {
        Assert.Equal(0, After());
        Assert.Equal(0, After("0 " + A));
        Assert.Equal(1, After("0 " + A, "1 " + B));
        Assert.Equal(0, After("0 " + A, "1 " + B, "1 " + A)); // back
        Assert.Equal(1, After("0 " + A, "1 " + B, "1 " + A, "1 " + B)); // and there again
        Assert.Equal(2, After("0 " + A, "1 " + B, "1 " + A, "1 " + C)); // another way from there
        Assert.Equal(0, After("0 " + A, "0 " + B)); // it took the place of the first
    }

    /// <summary>What else a page writes is not read: it can be what the player typed.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("secret")]
    [InlineData("enbnext-step ")]
    [InlineData("enbnext-step 1 secret")]
    [InlineData("enbnext-step 2 " + A)]
    [InlineData("enbnext-step 1 " + A + " ")]
    [InlineData(" enbnext-step 1 " + A)]
    public void AnotherLineIsNotRead(string line) => Assert.Null(BrowserPageSteps.Read(line));
}
