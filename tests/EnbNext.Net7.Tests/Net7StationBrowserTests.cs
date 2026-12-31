namespace EnbNext.Net7.Tests;

public sealed class Net7StationBrowserTests
{

    [Theory]
    [InlineData("https://example.invalid/browser", "https://example.invalid/browser?characterid=1&lkey=")]
    [InlineData("https://example.invalid/browser?page=2#jobs", "https://example.invalid/browser?page=2&characterid=1&lkey=#jobs")]
    [InlineData("https://example.invalid/browser?characterid=1&lkey=", "https://example.invalid/browser?characterid=1&lkey=")]
    public void PortalQueryPreservesNavigationAndDoesNotRepeatItself(string input, string expected)
    {
        var address = Net7StationBrowser.AppendQuery(new Uri(input), "characterid=1&lkey=");
        Assert.Equal(expected, address.AbsoluteUri);
        Assert.Equal(address, Net7StationBrowser.AppendQuery(address, "characterid=1&lkey="));
    }
}
