using System.Buffers.Binary;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>0053B7A0 on the bridge object with 005B8850 and 0077E610, up to its 0053BBC0 signal map and avatar vt+0x1C4 placeholders, and
/// CreateAndCacheAvatar 0074C3B0 reaching it for the client's own key.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbBridgeAvatarTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly List<(uint Tag, int Line)> _reports = [];

    public EnbBridgeAvatarTests()
    {
        EnbRetailReport.DiagnosticManager = (_, tag, _, line, _, _) => _reports.Add((tag, line));
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbW3DAssetManager.Instance = _savedAssets;
    }

    private const uint Assert = 0x00B750AC;
    private const uint FailIf = 0x00B750D4;

    private sealed class Options(bool cameraBridge) : IEnbMainViewOptions
    {
        public bool GetBoolean(string name) => name == "Camera_Bridge" && cameraBridge;
        public float GetFloat(string name) => 0f;
    }


    internal sealed class Assets(Func<string, EnbRenderObjClass?> make) : EnbW3DAssetManager
    {
        public readonly List<string> Names = [];
        public override EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> nameText)
        {
            string name = nameText.ToString();
            Names.Add(name);
            return make(name);
        }
    }

    internal static EnbClientBridge Bridge(bool cameraBridge = false)
        => new(new EnbTestClient(), new Options(cameraBridge), new EnbIniTestDocs.TextFiles(""));

    /// <summary>Runs the action with an asset manager that has no models (005B8850 finds none).</summary>
    internal static void WithNoModels(Action action)
    {
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new Assets(_ => null);
        try { action(); }
        finally { EnbW3DAssetManager.Instance = saved; }
    }

    private static EnbClientAvatarData Race(int race)
    {
        var data = new EnbClientAvatarData();
        BinaryPrimitives.WriteInt32LittleEndian(data.Bytes.AsSpan(0x10), race);
        return data;
    }

    [Theory]
    [InlineData(0, "t_i_bridge")]
    [InlineData(1, "j_i_bridge")]
    [InlineData(2, "p_i_bridge")]
    public void WithoutAModelTheBridgeAssertsReleasesItsAvatarAndReportsTheCamera(int race, string name)
    {
        var assets = new Assets(_ => null);
        EnbW3DAssetManager.Instance = assets;
        var bridge = Bridge();
        var old = new EnbClientAvatarObject(Race(0), 0, 0, null);
        old.AddRef();
        bridge.Avatar10 = old;
        _reports.Clear();
        bridge.SetAvatar(Race(race));
        Xunit.Assert.Equal(name, bridge.Name0C);
        Xunit.Assert.Equal([name], assets.Names);
        Xunit.Assert.Equal([(FailIf, 0x65), (Assert, 0xFA), (FailIf, 0x1CE)], _reports);
        Xunit.Assert.Null(bridge.Avatar10);
        Xunit.Assert.Equal(1, old.RefCount);
        Xunit.Assert.Equal(0, bridge.CameraBone24);
    }

    [Fact]
    public void AnotherRaceAssertsAt0xDDAndTakesTheTerranBridge()
    {
        EnbW3DAssetManager.Instance = new Assets(_ => null);
        var bridge = Bridge();
        bridge.SetAvatar(Race(3));
        Xunit.Assert.Equal("t_i_bridge", bridge.Name0C);
        Xunit.Assert.Equal([(Assert, 0xDD), (FailIf, 0x65), (Assert, 0xFA), (FailIf, 0x1CE)], _reports);
    }

    [Fact]
    public void AHeldObjectIsSwitchedOffAndComesBack()
    {
        EnbW3DAssetManager.Instance = new Assets(_ => null);
        var bridge = Bridge();
        var held = new EnbSimpleSceneClass();
        bridge.Held14 = held;
        bridge.CameraIndex18 = 2;
        bridge.Byte20 = 1;
        bridge.SetAvatar(Race(0));
        // The switch off and on again: the same object, its camera index and byte set by 0053BBC0, no reference left over.
        Xunit.Assert.Same(held, bridge.Held14);
        Xunit.Assert.Equal(1, held.RefCount);
        Xunit.Assert.Equal((2, 0), (bridge.CameraIndex1C, bridge.Byte20));
        Xunit.Assert.Equal("t_i_bridge", bridge.Name0C);
    }

    [Fact]
    public void TheClientsOwnKeyReachesTheBridge()
    {
        EnbW3DAssetManager.Instance = new Assets(_ => null);
        var map = new EnbClientAvatarMap();
        var bridge = Bridge();
        map.CreateAndCacheAvatar(4, 4, Race(1), bridge);
        Xunit.Assert.Equal("j_i_bridge", bridge.Name0C);
        Xunit.Assert.NotNull(map.Find(4)!.Avatar);
        // Another key does not reach it.
        map.CreateAndCacheAvatar(4, 5, Race(2), bridge);
        Xunit.Assert.Equal("j_i_bridge", bridge.Name0C);
    }

    [Fact]
    public void ACopyIntoKeepsTheBytesTheCopyConstructorLeaves()
    {
        var target = new EnbClientAvatarData();
        target.Bytes[0xE] = 0x5A;
        target.Bytes[0x2E] = 0x6B;
        var source = Race(2);
        source.Bytes[0xE] = 1;
        source.Bytes[0x2E] = 1;
        source.Bytes[0x20] = 4;
        EnbClientAvatarData.CopyInto(source, target);
        Xunit.Assert.Equal(0x5A, target.Bytes[0xE]);
        Xunit.Assert.Equal(0x6B, target.Bytes[0x2E]);
        Xunit.Assert.Equal(4, target.Bytes[0x20]);
        Xunit.Assert.Equal(2, target.ReadInt32(0x10));
    }

    [Fact]
    public void Avatar0077E3D0StoresF204()
    {
        var avatar = new EnbClientAvatarObject(Race(0), 0, 0, null);
        avatar.SetF204(1);
        Xunit.Assert.Equal(1, avatar.F204);
    }

    [Fact]
    public void Avatar0077E610DoesNothingOnceBuilt()
    {
        var avatar = new EnbClientAvatarObject(Race(0), 0, 0, null);
        avatar.F221 = 1;
        Xunit.Assert.Same(avatar, avatar.Initialize());
        Xunit.Assert.Null(avatar.Nlp);
    }
}
