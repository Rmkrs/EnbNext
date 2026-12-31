using EnbNext.Assets;

namespace EnbNext.Net7.Tests;

public sealed class EnbR10MusicTests
{
    [Fact]
    public void CombatUsesItsOwnAuthoredPlaylistAndGlobalFades()
    {
        var catalog=EnbRetailMusicCatalog.Parse(EnbRetailIniDocument.Parse("""
            [Global]
            CombatFadeIn=3.5
            CombatFadeOut=0
            WanderFadeOut=1.25
            [MusicTheme-001]
            Race=Progen
            Type=Combat
            ComponentCount=1
            Component-00=combat.mp3
            [MusicTheme-002]
            Race=Progen
            Type=Wander
            ComponentCount=1
            Component-00=wander.mp3
            """));
        Assert.Equal(3.5,catalog.CombatFadeInSeconds);
        Assert.Equal(0,catalog.CombatFadeOutSeconds);
        Assert.Equal(1.25,catalog.WanderFadeOutSeconds);
        Assert.Equal(6,catalog.WanderFadeInSeconds);
        Assert.Equal(1,Assert.Single(catalog.Playlist("Combat",2,0,null,new Random(1))).Id);
        Assert.Equal(2,Assert.Single(catalog.WanderPlaylist(2,0,null,new Random(1))).Id);
        Assert.Empty(catalog.Playlist("Combat",1,0,null,new Random(1)));
    }
    [Fact]
    public void AuthoredThemesPreserveComponentOrderAndIndependentFades()
    {
        var catalog = EnbRetailMusicCatalog.Parse(EnbRetailIniDocument.Parse("""
            [Global]
            SilenceMin=20
            SilenceMax=60
            [MusicTheme-012]
            Race=Jenquai
            ComponentCount=2
            Component-01=second.mp3
            Component-00=first.mp3
            FadeIn-00=10
            FadeOut-01=3
            """));
        var theme = Assert.Single(catalog.Themes);
        Assert.Equal(12,theme.Id); Assert.Equal(1,theme.Race);
        Assert.Equal("Wander",theme.Type); Assert.Equal(-1,theme.Sector);
        Assert.Equal(0,theme.LoopCount);
        Assert.Equal(new("first.mp3",10,0),theme.Components[0]);
        Assert.Equal(new("second.mp3",0,3),theme.Components[1]);
        Assert.Equal(20,catalog.SilenceMinSeconds); Assert.Equal(60,catalog.SilenceMaxSeconds);
    }

    [Fact]
    public void PlaylistFiltersRaceLevelSectorAndCategoryWithoutRepeatingPriorTheme()
    {
        EnbRetailMusicTheme Theme(int id,int race=1,int level=0,int sector=-1,string type="Wander")
            => new(id,race,type,level,sector,0,[new("fixture.mp3",0,0)]);
        var catalog = new EnbRetailMusicCatalog([Theme(1),Theme(2),Theme(3,8),Theme(4,0),
            Theme(5,level:100),Theme(6,sector:42),Theme(7,type:"Combat")],0,0);
        Assert.Equal(new[] {2,3},catalog.WanderPlaylist(1,50,1,new Random(1)).Select(t=>t.Id).Order().ToArray());
        Assert.Equal(1,Assert.Single(new EnbRetailMusicCatalog([Theme(1)],0,0)
            .WanderPlaylist(1,50,1,new Random(1))).Id);
    }

    [Theory]
    [InlineData("[Global]\nSilenceMin=10\nSilenceMax=2")]
    [InlineData("[Global]\nSilenceMax=NaN")]
    [InlineData("[MusicTheme-001]\nComponentCount=1")]
    [InlineData("[MusicTheme-001]\nComponentCount=-1")]
    public void InvalidLocalDefinitionsFailWithDiagnostic(string text)
        => Assert.Throws<InvalidDataException>(()=>EnbRetailMusicCatalog.Parse(EnbRetailIniDocument.Parse(text)));

}
