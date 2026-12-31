using EnbNext.Assets;

namespace EnbNext.Net7.Tests;

public sealed class EnbRetailRenderStateCatalogTests
{

    [Fact]
    public void RetailIniReaderAcceptsSectionHeadersWithTrailingRetailComments()
    {
        EnbRetailIniDocument document = EnbRetailIniDocument.Parse(
            "[33\\STATE0] ; KenRentryentryentry\nID=0\nTYPE=sound\nSOUND=null.wav\n");

        Assert.True(document.TryGetSection("33\\STATE0", out IReadOnlyDictionary<string, string> values));
        Assert.Equal("sound", values["TYPE"]);
        Assert.False(document.TryGetSection("33\\STATE0] ; KenRentryentryentry", out _));
    }
}
