using EnbNext.Assets;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>Which number is which page of the web. Nothing is opened here.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbWebLinksTests
{
    [InstalledRetailFact(windowsOnly: true)]
    public void Each_link_has_the_address_of_Next()
    {
        string client = EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath;
        for (int link = -1; link <= EnbWebLinks.Count; link++)
        {
            bool has = link is 0 or 1 or 2 or 3 or 5 or 6;
            var page = EnbWebLinks.AddressOf(client, link);
            Assert.Equal(has, page is not null);
            if (!has) continue;
            Assert.Equal(link == 3 ? EnbRetailNewsAddress.Load(client) : EnbRetailInformationAddress.Load(client, link), page);
            // No key of the session, no name and no password in any of them.
            Assert.DoesNotContain("lkey", page!.AbsoluteUri, StringComparison.OrdinalIgnoreCase);
            Assert.Equal("", page.UserInfo);
        }
    }
}
