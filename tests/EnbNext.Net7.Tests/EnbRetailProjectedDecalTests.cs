using EnbNext.Assets;

namespace EnbNext.Net7.Tests;

public sealed class EnbRetailProjectedDecalTests
{
    private static readonly EnbProjectedDecalDefinition Definition = new(2,"bullet01.tga",true);

    [Fact]
    public void AuthoredCatalogStopsAtFirstGapAndKeepsLightingAndDefaults()
    {
        var catalog = new EnbProjectedDecalCatalog(EnbRetailIniDocument.Parse("[Decal000]\nBaseSize=3.5\nTexture=x.tga\nLighting=TRUE\n[Decal001]\n[Decal003]\nBaseSize=9"));
        Assert.Equal(2,catalog.Entries.Count); Assert.Equal(new(3.5f,"x.tga",true),catalog.Entries[0]);
        Assert.Equal(new(0,"",false),catalog.Entries[1]);
    }
}
