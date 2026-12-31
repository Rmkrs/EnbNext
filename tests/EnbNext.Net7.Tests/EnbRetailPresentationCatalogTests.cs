using EnbNext.Assets;

namespace EnbNext.Net7.Tests;

public sealed class EnbRetailPresentationCatalogTests
{
    [Fact]
    public void RetailIniReaderIsCaseInsensitiveLastValueWinsAndPreservesBareKeys()
    {
        EnbRetailIniDocument document = EnbRetailIniDocument.Parse("""
            global-value=ignored

            [BASE-10]
            FILE=first.w3d
            file=second.w3d
            NULLOBJECT

            [base-10]
            Name=HULL_A
            """);

        Assert.Single(document.SectionNames);
        Assert.True(document.TryGetSection("BASE-10", out IReadOnlyDictionary<string, string> values));
        Assert.Equal("second.w3d", values["FILE"]);
        Assert.Equal("HULL_A", values["name"]);
        Assert.Equal(string.Empty, values["nullobject"]);
    }
}
