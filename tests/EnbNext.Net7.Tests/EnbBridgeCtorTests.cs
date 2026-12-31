using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The bridge constructor 0053B040 (thunk 00408F58) and destructor 0053B380, the interface mesh 005B8120 /
/// 005B8640 with its observer list 0049E890 / 0049E950, the bridge's observer slots 0053B500 / 0053B310 and the
/// 00BE5AA8 chair transform.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbBridgeCtorTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbBridgeCtorTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
    }

    private sealed class Options : IEnbMainViewOptions
    {
        public bool GetBoolean(string name) => false;
        public float GetFloat(string name) => 0f;
    }

    private static EnbClientBridge Make() => new(new EnbTestClient(), new Options(), new EnbIniTestDocs.TextFiles(""));

    [Fact]
    public void TheConstructorBuildsTheFieldsTheMeshAndRegistersAsItsObserver()
    {
        var b = Make();
        Assert.Equal((0, 0, (byte)0, 0), (b.CameraIndex18, b.CameraIndex1C, b.Byte20, b.CameraBone24));
        Assert.Equal(EnbMatrix3D.Identity, b.Transform28);
        Assert.Equal(0x60000, b.Field7C);
        Assert.Equal((3, -1, 500), (b.Ambient80.ChannelCount20, b.Ambient80.Channel24, b.Ambient80.FadeOut));
        var mesh = b.Mesh8!;
        var observers = mesh.Observers04;
        Assert.Equal((2, 2, true, 1), (observers.VectorMax, observers.GrowthStep, observers.IsAllocated, observers.ActiveCount));
        Assert.Same(b, observers[0]);
        Assert.Null(mesh.Model1C);
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheChairTransformIsTheX87RotationOfTheTwoHalfPiAngles()
    {
        // Every construction writes the same values, so the static stays stable for parallel readers.
        Make();
        var m = EnbClientBridge.ChairTransform;
        float c = (float)Math.Cos(BitConverter.UInt64BitsToDouble(0x3FF921FB60000000));
        Assert.Equal(c, m.M11);
        Assert.Equal(-1f, m.M12);
        Assert.Equal(0f, m.M13);
        Assert.Equal(0f, m.M14);
        Assert.Equal(c, m.M21);
        Assert.Equal((float)((double)c * c), m.M22);
        Assert.Equal(1f, m.M23);
        Assert.Equal(-1f, m.M31);
        Assert.Equal(-c, m.M32);
        Assert.Equal(c, m.M33);
        Assert.Equal((0f, 0f), (m.M24, m.M34));
    }

    [Fact]
    public void AThirdObserverGrowsTheListByTheStep()
    {
        var b = Make();
        var c = Make();
        var mesh = b.Mesh8!;
        mesh.Observers04.Add(c);
        mesh.Observers04.Add(c);
        Assert.Equal((4, 3), (mesh.Observers04.VectorMax, mesh.Observers04.ActiveCount));
    }

    [Fact]
    public void TheNotificationOfAnotherSubjectIsIgnoredAndAnUnknownEventClearsTheMeshBit()
    {
        var b = Make();
        b.Mesh8!.Field70 = 3;
        b.Notify(null, 1, -1);
        Assert.Equal((byte)0, b.Byte20);
        b.Notify(b.Mesh8.Observers04, 2, -1);
        Assert.Equal(2, b.Mesh8.Field70);
        // Events 1 / 3 without a model: +0x20 set / cleared, then the "!bridge" report.
        b.CameraIndex18 = 2;
        b.Notify(b.Mesh8.Observers04, 1, -1);
        Assert.Equal((byte)1, b.Byte20);
        b.Notify(b.Mesh8.Observers04, 3, -1);
        Assert.Equal(((byte)0, 2), (b.Byte20, b.CameraIndex1C));
        Assert.Equal([0x1CE, 0x1CE], _lines);
    }

    [Fact]
    public void TheDestructorDetachesDestroysTheMeshAndTheAmbientPlayer()
    {
        var b = Make();
        var mesh = b.Mesh8!;
        var other = Make();
        mesh.Observers04.Add(other);
        b.Destroy();
        Assert.Null(b.Mesh8);
        Assert.Null(b.Ambient80.Looping10);
        Assert.Equal((0, -1), (b.Ambient80.ChannelCount20, b.Ambient80.Channel24));
        // 0053B380 deleted the bridge; 005B8640's 0049E950 made the other observer detach itself (vt+4 0053B310).
        Assert.Equal(0, mesh.Observers04.ActiveCount);
        Assert.Equal(0, mesh.Observers04.VectorMax);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ASizeZeroResizeClearsTheMeshVector()
    {
        var mesh = new EnbBridgeInterfaceMesh(null, 0);
        mesh.Entries4C.Resize(3, null);
        Assert.True(mesh.Entries4C.Resize(0, null));
        Assert.Equal((0, (byte)0), (mesh.Entries4C.VectorMax, mesh.Entries4C.IsAllocated));
        Assert.Null(mesh.Entries4C.Vector);
    }
}
