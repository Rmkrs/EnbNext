using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The sounds of a sector by the height of the player (0043C4A0, 0043C560, 0043C780, 0043CB70, 0043C660, 00750A70). Expected values by hand.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbSectorAmbientTests : IDisposable
{
    private readonly EnbAmbientSoundRig _rig = new();
    public void Dispose() => _rig.Dispose();

    private static EnbSectorAmbient Make()
    {
        EnbAmbientSoundRig.File("""
            [General]
            FadeOut=2
            [High]
            MaxElevation=1000
            LoopingAmbient1=wind
            [Low]
            MaxElevation=100
            LoopingAmbient1=birds
            LoopingAmbient16=water
            LoopingAmbient17=never
            NonLoopingAmbient1=frog
            MinDelay1=1
            MaxDelay1=1
            FixedPosition1=1
            [Remark]
            LoopingAmbient1=never
            [Middle]
            MaxElevation=500
            LoopingAmbient1=trees
            [Deep]
            MaxElevation=50
            LoopingAmbient1=deep
            """.ReplaceLineEndings("\r\n") + "\r\n");
        return new EnbSectorAmbient(77);
    }

    [Fact]
    public void EverySectionWithAHeightIsALayerDownToTheNext()
    {
        var s = Make();
        Assert.Equal((77, 4, -1, 2000), (s.Sector, s.ChannelCount20, s.Layer, s.FadeOut));
        Assert.Equal([(0, 1000f, 500f), (1, 100f, 50f), (2, 500f, 100f), (3, 50f, -9999.999f)], s.Layers.ToArray().Select(l => (l.Channel, l.MaxElevation, l.MinElevation)));
        Assert.Equal(["birds", "water"], s.Looping10![1].AsSpan().ToArray());
        Assert.Equal(0, s.Random14![1][0]!.Byte24);       // the sector knows no fixed place
        s.Destroy();
        s.Destroy();
        s.Update(0, 50f);
        Assert.Empty(_rig.Take());
        Assert.Empty(_rig.Lines);
    }

    [Fact]
    public void TheHeightChoosesTheLayer()
    {
        var s = Make();
        s.Update(0, 1000.5f);                 // above all
        Assert.Equal(-1, s.Layer);
        Assert.Empty(_rig.Take());
        s.Update(0, float.NaN);
        Assert.Equal(-1, s.Layer);
        s.Update(0, 1000f);
        Assert.Equal(["wind flat 1"], _rig.Take());
        s.Update(0, 500f);                    // still the high one: both ends belong to it
        Assert.Empty(_rig.Take());
        s.Update(0, 499f);
        Assert.Equal((2, 2), (s.Layer, s.Channel24));
        Assert.Equal(["wind fade 2000", "trees flat 1"], _rig.Take());
        s.Update(0, 500f);
        Assert.Empty(_rig.Take());
        s.Update(0, 99f);
        Assert.Equal(["trees fade 2000", "birds flat 1", "water flat 1"], _rig.Take());
        s.Update(1000, 2000f);                // above all: the last layer goes on
        Assert.Equal(["frog flat 1"], _rig.Take());
        s.Update(1000, -20000f);
        Assert.Equal(1, s.Layer);
    }

    [Fact]
    public void ANewSectorEndsTheOldSounds()
    {
        var s = Make();
        s.Update(0, 50f);
        _rig.Take();
        var next = EnbSectorAmbient.Enter(null, s, 78);
        Assert.Equal(["birds stop 1", "water stop 1"], _rig.Take());
        Assert.Equal((78, -1), (next.Sector, next.Layer));
        Assert.All(_rig.Made, m => Assert.Equal(0, m.Count));
        EnbAmbientSoundRig.File("");
        next = EnbSectorAmbient.Enter(null, null, 1);
        next.Update(0, 5f);
        next.Destroy();
        Assert.Empty(_rig.Take());
    }

    [InstalledRetailFact]
    public void AnInstalledSectorHasItsLayers()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        EnbMixResourceCatalog catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        EnbGameFiles.StartOver();
        EnbGameFiles.Start(new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog)));
        var s = new EnbSectorAmbient(1493);
        Assert.Equal((3, 3), (s.ChannelCount20, s.Layers.Length));
        foreach (EnbSectorAmbientLayer l in s.Layers) Assert.True(l.MinElevation < l.MaxElevation);
        Assert.Equal(1, s.Layers.ToArray().Count(l => l.MinElevation == -9999.999f));
        s.Destroy();
        Assert.Empty(_rig.Lines);
    }
}
