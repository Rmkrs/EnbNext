using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>InitializeShipVisualEffects 006FCB70 with 006F58B0, 006F5880, 006FD290, 00705450.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbShipVisualEffectsInitTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbReadFiles _read = new();
    private readonly Action<uint, uint, int>? _savedAssert = EnbClientGameObject.ReportAssertionFailure;

    public EnbShipVisualEffectsInitTests()
    {
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager();
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        _read.Dispose();
        EnbClientGameObject.ReportAssertionFailure = _savedAssert;
    }

    private sealed class Model(string[] bones) : EnbRenderObjClass
    {
        public readonly List<(EnbRenderObjClass Obj, int Bone)> OnBones = [];
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Model(bones);
        public override int GetNumBones() => bones.Length;
        public override string? GetBoneName(int index) => bones[index];
        public override int GetBoneIndex(ReadOnlySpan<char> name) => Math.Max(0, Array.IndexOf(bones, name.ToString()));
        public override bool AddSubObjectToBone(EnbRenderObjClass obj, int bone)
        {
            obj.AddRef();
            OnBones.Add((obj, bone));
            return true;
        }
        public override void GetObjectSphere(ref EnbSphereClass sphere) => sphere = new EnbSphereClass { Center = new Vector3(1, 2, 3), Radius = 7f };
    }

    private sealed class Cockpit : IEnbCockpitView, IEnbCockpitObject174
    {
        public bool Byte18C { get; set; }
        public IEnbCockpitObject174? Object174 => this;
        public int Render(bool flag) => 0;
        public void SetPresented(bool presented) { }
        public IEnbClientViewBase? GetClientViewBase() => null;
        public object? GetBoundSceneObject() => null;
        public void UpdateView() { }
    }

    private sealed class SClient(uint id) : IEnbMainViewSClient
    {
        public EnbMainView? MainView1354 => null;
        public IEnbMainViewBoundTarget? Target128C => null;
        public int DebugPage14EC => 0;
        public IEnbMainViewDebugOverlay DebugOverlay => EnbMainViewDebugOverlayUnwired.Instance;
        public readonly Cockpit View = new();
        public byte LandFlag => 0;
        public uint Id112C => id;
        public IEnbPresentedView? ActiveView1350 => View;
        public IEnbCockpitView? CockpitView135C => View;
    }

    private sealed class Client(SClient? sclient) : IEnbGameObjectClient, IEnbBaseAssetClient
    {
        public EnbClientGameObject? FindObject(uint id) => null;
        public void RemoveGameObjectAndNotify(uint id) { }
        public uint Id112C => 0;
        public readonly List<uint> Lookups = [];
        public uint Time10BC => 0;
        public float ZMin10D4 => 0f;
        public float ZMax10D8 => 0f;
        public float XMin10DC => 0f;
        public float YMin10E0 => 0f;
        public float XMax10E4 => 0f;
        public float YMax10E8 => 0f;
        public IEnbMainViewSClient? GetSClient() => sclient;
        public EnbEffectBase? FindLiveEffectById(uint id) { Lookups.Add(id); return null; }
        public EnbRenderStateListStore? Definitions => null;
        public bool OverbrightOnCreate => false;
    }

    private static void JetAssets() => EnbReadFiles.Basset =
        EnbRetailIniDocument.Parse("[BASE-1560]\nNULLOBJECT=1\n[BASE-1559]\nNULLOBJECT=1\n[BASE-1855]\nNULLOBJECT=1\n");

    [Fact]
    public void AShipGetsItsEffectsBoundsJetsAndTheCockpitFlag()
    {
        JetAssets();
        var sclient = new SClient(42);
        var client = new Client(sclient);
        var obj = new EnbClientGameObject { ObjectId = 42, ObjectType = 0 };
        obj.Client = client;
        var model = new Model(["root", "~FL", "~FR", "~BL", "~BR"]);
        obj.DamageEffectId = 9;
        obj.Byte0FC = true;
        obj.SetRenderObj(model, -1, 1f);
        Assert.Equal([9u], client.Lookups);
        Assert.Equal(0, obj.DamageEffectId);
        Assert.False(obj.Byte0FC);
        Assert.Equal([1, 1, 1, 1], ((ReadOnlySpan<int>)obj.DamageLevels).ToArray());
        Assert.Equal(1, obj.TractorLevel);
        Assert.Equal(new Vector3(1, 2, 3), obj.BoundingSphere.Center);
        Assert.Equal(7f, obj.BoundingSphere.Radius);
        Assert.True(sclient.View.Byte18C);
        Assert.True(obj.ThrustJetsReady);
        var set = ((ReadOnlySpan<EnbRenderObjClass?>)obj.ThrustJets).ToArray();
        Assert.All(set, j => Assert.True(j!.IsHidden()));
        Assert.All(set, j => Assert.Equal(2, j!.RefCount));
        Assert.Equal([1, 2, 3, 4, 1, 2], model.OnBones.Select(e => e.Bone).ToArray());
        Assert.Equal(set.Select(j => (EnbRenderObjClass)j!).ToArray(), model.OnBones.Select(e => e.Obj).ToArray());
    }

    [Fact]
    public void MissingJetsAssertEachAndNothingIsAttached()
    {
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("");
        var asserts = new List<(uint, uint, int)>();
        EnbClientGameObject.ReportAssertionFailure = (a, b, c) => asserts.Add((a, b, c));
        var obj = new EnbClientGameObject { ObjectId = 3, ObjectType = 1 };
        obj.Client = new Client(new SClient(4));
        var model = new Model(["~FL"]);
        obj.SetRenderObj(model, -1, 1f);
        Assert.False(obj.ThrustJetsReady);
        Assert.Equal(Enumerable.Repeat((0x00B6E944u, 0x00B93B80u, 0x6E7), 6), asserts);
        Assert.Empty(model.OnBones);
    }

    [Fact]
    public void OrganicShipsAndOtherTypesSkipTheJets()
    {
        JetAssets();
        var organic = new EnbClientGameObject { ObjectId = 1, ObjectType = 0 };
        organic.Client = new Client(null);
        EnbTestShipTree.Organic(organic, 1, 1);
        Assert.False(organic.IsInorganicShipType());
        Assert.True(organic.IsShipType());
        organic.InitializeShipVisuals();
        Assert.False(organic.ThrustJetsReady);
        Assert.All(((ReadOnlySpan<EnbRenderObjClass?>)organic.ThrustJets).ToArray(), Assert.Null);

        var unset = new EnbClientGameObject { ObjectId = 1, ObjectType = 0 };
        EnbTestShipTree.Organic(unset, 0, 1);
        Assert.True(unset.IsInorganicShipType());

        var station = new EnbClientGameObject { ObjectId = 1, ObjectType = 0x19, Radius = 12f };
        station.Client = new Client(null);
        Assert.True(station.IsShipType());
        station.InitializeShipVisuals();
        Assert.Equal(Vector3.Zero, station.BoundingSphere.Center);
        Assert.Equal(12f, station.BoundingSphere.Radius);
        Assert.False(station.ThrustJetsReady);
        Assert.False(new EnbClientGameObject { ObjectType = 0x80 }.IsShipType());
    }
}
