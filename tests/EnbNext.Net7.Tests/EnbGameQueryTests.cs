using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

// The game's dazzle visibility 0075DEE0, its sorts 0075EA60 / 0075EC20 and the camera's 00944890. The handler
// 0075DEE0 runs in counts its instances and owns the sample table BE82C0 (ctor / Destruct): every test destructs
// the one it built, as retail pairs them, so the table and the count never outlive the test.
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbGameQueryTests : IDisposable
{
    private EnbClientDazzleVisibility? _handler;

    public void Dispose() => _handler?.Destruct();

    private sealed class SClient(EnbMainView view) : IEnbMainViewSClient
    {
        public IEnbPresentedView? ActiveView1350 => null;
        public IEnbCockpitView? CockpitView135C => null;
        public IEnbMainViewBoundTarget? Target128C => null;
        public int DebugPage14EC => 0;
        public IEnbMainViewDebugOverlay DebugOverlay => EnbMainViewDebugOverlayUnwired.Instance;
        public uint Id112C => 0;
        public byte LandFlag => 0;
        public EnbMainView? MainView1354 => view;
    }

    private sealed class OClient : IEnbOrbitalClient
    {
        public bool FindColour(string name, ref EnbSplineCurve? red, ref EnbSplineCurve? green, ref EnbSplineCurve? blue) => false;
        public EnbRenderStateListStore? Definitions => null;
        public bool OverbrightOnCreate => false;
    }

    private sealed class OView : IEnbOrbitalViewInterface
    {
        public IEnbSceneClass? GetScene() => null;
        public int GetSectorNumber() => 1060;
    }

    private static EnbAABoxRenderObjClass Box(Vector3 at, Vector3 extent)
    {
        var bytes = new byte[0x44];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 0x10u);
        void V(int o, Vector3 v)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(o), v.X);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(o + 4), v.Y);
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(o + 8), v.Z);
        }
        V(0x2C, Vector3.Zero);
        V(0x38, extent);
        var box = new EnbAABoxRenderObjClass(new EnbNext.RetailRender.EnbW3dBox(bytes));
        var m = EnbMatrix3D.Identity;
        m.M14 = at.X; m.M24 = at.Y; m.M34 = at.Z;
        box.SetTransform(m);
        box.SetCollisionType(0x10);
        box.SetVisible(true);
        return box;
    }

    private (EnbClientDazzleVisibility handler, EnbRenderInfoClass rinfo, EnbGameScene scene) Setup()
    {
        var scene = new EnbGameScene(false);
        var view = new EnbMainView
        {
            GameScene = scene,
            OrbitalManager = new EnbOrbitalManager(new OClient(), new OView(), EnbRetailIniDocument.Parse("")),
        };
        var handler = new EnbClientDazzleVisibility(new SClient(view));
        _handler = handler;
        return (handler, new EnbRenderInfoClass(new EnbCameraClass()), scene);
    }

    private static EnbDazzleRenderObjClass Dazzle(Vector3 at)
    {
        var d = new EnbDazzleRenderObjClass(0);
        var m = EnbMatrix3D.Identity;
        m.M14 = at.X; m.M24 = at.Y; m.M34 = at.Z;
        d.SetTransform(m);
        return d;
    }

    [Fact]
    public void NoCandidates_GivesTheOrbitalGate()
    {
        var (handler, rinfo, _) = Setup();
        var p = new Vector3(0f, 0f, -20f);
        Assert.Equal(1f, handler.ComputeDazzleVisibility(ref rinfo, Dazzle(p), p));
    }

    [Fact]
    public void AnOccluderInFront_HidesEverySample()
    {
        var (handler, rinfo, scene) = Setup();
        scene.AddRenderObject(Box(new Vector3(0f, 0f, -10f), new Vector3(5f, 5f, 1f)));
        var p = new Vector3(0f, 0f, -20f);
        Assert.Equal(0f, handler.ComputeDazzleVisibility(ref rinfo, Dazzle(p), p));
        Assert.Equal(1, EnbClientDazzleVisibility.Candidates.Count);
    }

    [Fact]
    public void AnOccluderBehindTheCamera_IsNotACandidate()
    {
        var (handler, rinfo, scene) = Setup();
        scene.AddRenderObject(Box(new Vector3(0f, 0f, 10f), new Vector3(1f, 1f, 1f)));
        var p = new Vector3(0f, 0f, -20f);
        Assert.Equal(1f, handler.ComputeDazzleVisibility(ref rinfo, Dazzle(p), p));
        Assert.Equal(0, EnbClientDazzleVisibility.Candidates.Count);
    }

    [Fact]
    public void TheCandidateVector_GrowsAsRetail0075E700AndKeepsItsStorage()
    {
        var v = new EnbStdVector<EnbClientDazzleVisibility.Candidate>();
        var caps = new int[5];
        for (int i = 0; i < 5; i++)
        {
            v.PushBack(new EnbClientDazzleVisibility.Candidate { Distance = i });
            caps[i] = v.Capacity;
        }
        Assert.Equal(new[] { 1, 2, 4, 4, 8 }, caps);
        v.Erase(0, v.Count);
        Assert.Equal(0, v.Count);
        Assert.Equal(8, v.Capacity);
        v.PushBack(new EnbClientDazzleVisibility.Candidate { Distance = 7f });
        Assert.Equal(8, v.Capacity);
        Assert.Equal(7f, v[0].Distance);
    }

    [Fact]
    public void AHiddenObject_IsNotACandidate()
    {
        var (handler, rinfo, scene) = Setup();
        var box = Box(new Vector3(0f, 0f, -10f), new Vector3(5f, 5f, 1f));
        box.SetVisible(false);
        scene.AddRenderObject(box);
        var p = new Vector3(0f, 0f, -20f);
        Assert.Equal(1f, handler.ComputeDazzleVisibility(ref rinfo, Dazzle(p), p));
    }

    [Fact]
    public void Sorts_OrderByTheKey()
    {
        var rng = new Random(7);
        foreach (int n in new[] { 5, 16, 17, 40, 200 })
        {
            var a = new EnbClientDazzleVisibility.Candidate[n];
            for (int i = 0; i < n; i++) a[i].Distance = (float)rng.Next(0, 50);
            var span = a.AsSpan();
            if (n <= 16) EnbClientDazzleVisibility.InsertionSort(span, 0, n);
            else
            {
                EnbClientDazzleVisibility.QuickSort(span, 0, n);
                EnbClientDazzleVisibility.InsertionSort(span, 0, 16);
                for (int i = 16; i < n; i++)
                {
                    var v = span[i];
                    int j = i;
                    while (!(v.Distance >= span[j - 1].Distance)) { span[j] = span[j - 1]; j--; }
                    span[j] = v;
                }
            }
            for (int i = 1; i < n; i++) Assert.True(a[i - 1].Distance <= a[i].Distance);
        }
    }

    [Fact]
    public void ProjectWorld_MatchesViewThenProject_AndRejectsBehind()
    {
        var camera = new EnbCameraClass();
        var p = new Vector3(1f, 2f, -20f);
        int a = camera.ProjectWorld(out var dest, p);
        int b = camera.Project(out var expected, camera.TransformToViewSpace(p));
        Assert.Equal(b, a);
        Assert.Equal(expected, dest);
        Assert.Equal(0, a);
        Assert.Equal(2, camera.ProjectWorld(out var behind, new Vector3(0f, 0f, 5f)));
        Assert.Equal(Vector3.Zero, behind);
    }
}
