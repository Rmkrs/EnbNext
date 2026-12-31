using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The cameras of the dock, the gate, an emote and a rescue.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbCameraGateTests
{
    public static IEnumerable<object[]> Scripts => EnbCameraTestWorld.Names(EnbCameraTraceBTests.Trace);

    [Theory]
    [MemberData(nameof(Scripts))]
    public void TheCameraIsWhereRetailHasIt(string script) => EnbCameraTestWorld.Replay(EnbCameraTraceBTests.Trace, script);

    private static readonly string[] Dock =
    [
        "obj 9 1 30 0 0 0", "fixed 9 1000 -2000 300 0 0 0 1 0 0 0", "obj 20 2 500 0 0 0", "fixed 20 4000 1500 -200 0 0 0 1 0 0 0", "pic 9 ship 0 0 0 0 0 0 1",
        "pic 20 Port 4000 1500 -200 0 0 0 1", "ini PORT SX 600", "ini PORT EX 50", "ini PORT Bone bay", "ini PORT SubObject door", "ini PORT Duration 0.5", "ini PORT Speed 1", "run 3 16", "set dock 20",
    ];

    [Fact]
    public void TheShipFoldsItsWingsAndLosesItsGlow()
    {
        using var world = new EnbCameraTestWorld();
        world.Play(Dock);
        var ship = world.Client.GetPlayerObject()!;
        Assert.True(ship.IsUnfolded);
        var picture = (EnbCameraTestWorld.Picture)world.Client.FindClientObjectByObjectId(20)!.RenderObject!;
        picture.Asked.Clear();
        world.Play("ev 10", "run 1 16");
        Assert.Equal((EnbCameraManager.State.Dock, true, false, 3), (world.Camera.Current, world.Client.CameraRunsEngine, ship.IsUnfolded, ship.GlowHiddenFrames));
        Assert.Equal(["bay", "door"], picture.Asked);
        Assert.Equal(0xC, ship.PositionState->Vt->Kind(ship.PositionState));
        Assert.Equal(new Vector3(4650f, 1500f, -200f), ship.GetPosition());
        ship.GlowHiddenFrames = -1;
        world.Play("run 40 16");
        Assert.Equal((EnbCameraManager.State.Wait, false, 3), (world.Camera.Current, world.Client.CameraRunsEngine, ship.GlowHiddenFrames));
        Assert.Equal(["map", "7.14.0"], world.Acts);
        Assert.Equal(1, ship.PositionState->Vt->Kind(ship.PositionState));

        // Out again: the wings come out.
        ship.GlowHiddenFrames = -1;
        world.Play("set dock 20", "ev 12", "run 2 16");
        Assert.Equal((EnbCameraManager.State.Dock, true, -1), (world.Camera.Current, ship.IsUnfolded, ship.GlowHiddenFrames));
        world.Play("run 40 16");
        Assert.Equal(EnbCameraManager.State.Follow, world.Camera.Current);
        // It was told out only once: the next way in is one. Dock.ini is read once.
        int read = world.Opened.Count(n => n == "dock.ini");
        Assert.True(read > 0);
        world.Play("set dock 20", "ev 10", "run 40 16");
        Assert.Equal(EnbCameraManager.State.Wait, world.Camera.Current);
        Assert.Equal(read, world.Opened.Count(n => n == "dock.ini"));
    }

    [Fact]
    public void ThePartOfTheTargetHasTheDock()
    {
        using var world = new EnbCameraTestWorld();
        world.Play(Dock);
        var picture = (EnbCameraTestWorld.Picture)world.Client.FindClientObjectByObjectId(20)!.RenderObject!;
        picture.Part = new EnbCameraTestWorld.Picture("door", new Vector3(100f, 200f, 300f), Quaternion.Identity);
        world.Play("ev 10", "run 1 16");
        Assert.Equal(new Vector3(750f, 200f, 300f), world.Client.GetPlayerObject()!.GetPosition());
        Assert.Equal((1, "bay"), (picture.Part.RefCount, Assert.Single(picture.Part.Asked)));
    }

    /// <summary>Each start asks dock.ini for the bone and the part: their names lie on the stack.</summary>
    [Fact]
    public void AWayInMakesNothing()
    {
        using var world = new EnbCameraTestWorld();
        world.Play(Dock);
        var picture = (EnbCameraTestWorld.Picture)world.Client.FindClientObjectByObjectId(20)!.RenderObject!;
        picture.Part = new EnbCameraTestWorld.Picture("door", new Vector3(100f, 200f, 300f), Quaternion.Identity) { IsQuiet = true };
        picture.IsQuiet = true;
        var dock = new EnbCameraDock(world.Camera);
        void Go()
        {
            dock.Tell(0);
            dock.Start();
            dock.Stop();
        }

        for (int i = 0; i < 3; i++) Go();
        EnbNext.RetailRender.Tests.EnbAllocations.None(100, Go);
        dock.Tell(0);
        dock.Start();
        Assert.Equal(new Vector3(750f, 200f, 300f), world.Client.GetPlayerObject()!.GetPosition());
        dock.Stop();
        Assert.Empty(world.Reports);
    }

    [Fact]
    public void TheInstalledFileHasTheNames()
    {
        if (EnbInstalledAssetLocator.TryLocate() is not { } paths) return;
        string folder = Path.GetDirectoryName(paths.SpaceCameraIniPath)!;
        var ini = new EnbIniClass();
        ini.LoadFile(new EnbRawFileFactory(folder), "dock.ini");
        Assert.True(ini.IsLoaded);
        string[] sections = [.. Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(folder, "dock.ini"))).Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith('[')).Select(l => l[1..l.IndexOf(']')])];
        Assert.NotEmpty(sections);
        // The names of the models are looked up in capitals.
        Assert.Contains(sections, s => s == s.ToUpperInvariant());
        foreach (string key in new[] { "SX", "SY", "SZ", "Angle", "Radius", "Speed", "Duration", "ExitLead" })
            Assert.True(sections.Any(s => ini.GetFloat(Encoding.Latin1.GetBytes(s), Encoding.ASCII.GetBytes(key), -7777f) != -7777f), key);
        Span<byte> bone = stackalloc byte[100];
        int parts = 0;
        foreach (string s in sections)
        {
            Assert.NotEqual(0, ini.GetString(Encoding.Latin1.GetBytes(s), "Bone"u8, default, bone));
            parts += ini.GetString(Encoding.Latin1.GetBytes(s), "SubObject"u8, default, bone) != 0 ? 1 : 0;
        }

        Assert.True(parts > 0);
    }
}
