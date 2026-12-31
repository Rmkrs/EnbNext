using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The cameras of landing, landing on a planet and taking off.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbCameraLandTests
{
    public static IEnumerable<object[]> Scripts => EnbCameraTestWorld.Names(EnbCameraTraceCTests.Trace);

    [Theory]
    [MemberData(nameof(Scripts))]
    public void TheCameraIsWhereRetailHasIt(string script) => EnbCameraTestWorld.Replay(EnbCameraTraceCTests.Trace, script);

    private static readonly string[] Ship = ["obj 9 1 30 0 0 0", "fixed 9 1000 -2000 300 0 0 0 1 0 0 0", "pic 9 ship 0 0 0 0 0 0 1", "obj 40 2 3000 0 0 0", "fixed 40 9000 4000 -1000 0 0 0 1 0 0 0", "set height 5", "run 3 16", "set land 40"];

    [Theory]
    [InlineData(8, EnbCameraManager.State.Land, 0x16A, 4000)]
    [InlineData(13, EnbCameraManager.State.PlanetLand, 0x16A, 4000)]
    [InlineData(17, EnbCameraManager.State.TakeOff, 0x170, 5000)]
    public void TheShipHasAnEffectForTheTime(int cameraEvent, EnbCameraManager.State state, int effect, int time)
    {
        using var world = new EnbCameraTestWorld();
        var basset = new EnbReadFiles();
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-13]\nNULLOBJECT=1\n");
        try
        {
            world.EffectText = $"[EFFECT-{effect}]\r\nEffectClass=RObjEffect\r\nBaseAssetID=13\r\n";
            world.View.GameScene = new EnbGameScene(false);
            world.Play(Ship);
            world.Play($"ev {cameraEvent}", "run 1 16");
            Assert.Equal(state, world.Camera.Current);
            Assert.Equal((state != EnbCameraManager.State.TakeOff, 1), (world.Client.CameraRunsEngine, world.Client.Effects.Count));
            var made = (EnbEffectSourceObjectBase)world.Client.FindLiveEffectById(unchecked((uint)-1))!;
            Assert.Equal((9u, (uint)time), (made.Source!.ObjectId, made.Duration));
            world.Client.ProcessEffects();
            Assert.Equal(1, world.Client.Effects.Count);
            world.Play("run 200 16");
            Assert.Equal((state, true, 1), (world.Camera.Current, world.Client.CameraRunsEngine, world.Client.Effects.Count));
            Assert.Empty(world.Reports);
            world.Play("ev 1", "run 1 16");
            world.Client.ProcessEffects();
            Assert.Equal((EnbCameraManager.State.Wait, 0), (world.Camera.Current, world.Client.Effects.Count));

            // One of a kind without a source is reported and shown all the same.
            world.EffectText = $"[EFFECT-{effect}]\r\nEffectClass=RObjLookAtEffect\r\nBaseAssetID=13\r\n";
            EnbEffectFactory.EffectDefinitionIni.Dispose();
            EnbEffectFactory.EffectDefinitionIni = default;
            world.Reports.Clear();
            world.Play("ev 22", "run 1 16", "set land 40", $"ev {cameraEvent}");
            world.Reports.Clear();
            world.Play("run 1 16");
            Assert.Equal([state switch { EnbCameraManager.State.Land => "4a", EnbCameraManager.State.PlanetLand => "4d", _ => "70" }], world.Reports);
            Assert.Equal(1, world.Client.Effects.Count);
            world.Client.DeleteEffects();
        }
        finally
        {
            basset.Dispose();
        }
    }

    [Fact]
    public void OnTheWayOutTheBoxOfTheShipGoesToTheEnd()
    {
        using var world = new EnbCameraTestWorld();
        world.Play(Ship);
        world.Play("hits 0.5 1");
        // Something that is only up there, where the way ends.
        world.Wall!.Own = new() { Center = new Vector3(0f, 0f, 1002500f), Extent = new Vector3(1e7f, 1e7f, 1e6f) };
        world.Play("ev 17", "run 1 16");
        Assert.Equal(EnbCameraManager.State.TakeOff, world.Camera.Current);
        Assert.Equal((2, new Vector3(4f, 5f, 6f)), (world.Wall.Casts, world.Wall.Swept.Extent));
    }

    [Fact]
    public void TheInstalledFileHasTheNames()
    {
        if (EnbInstalledAssetLocator.TryLocate() is not { } paths) return;
        var ini = new EnbIniClass();
        ini.LoadFile(new EnbRawFileFactory(Path.GetDirectoryName(paths.SpaceCameraIniPath)!), "landingpattern.ini");
        Assert.NotNull(ini.FindSection("Default"u8));
        foreach (string key in new[] { "SX", "SY", "SZ", "UX", "UY", "UZ", "SpeedForward", "SpeedDown" })
            Assert.True(ini.GetFloat("Default"u8, Encoding.ASCII.GetBytes(key), -7777f) != -7777f, key);
    }
}
