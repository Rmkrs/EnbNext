using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The collection prototype's Create 00992070: CollectionClass 00990450, its copy 00990680 / 00990740, its
/// destructor 009902E0, its slots, the bounds 009912B0 and the placeholder copy 00991880 / 00990650. It swaps the asset
/// manager global (DAT_00BFAEE0), as the other loader tests do.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbCollectionClassTests
{
    private static bool Cast(EnbRenderObjClass obj, EnbRayCollisionTest test) => obj.CastRay(ref test);

    /// <summary>A member with a set object sphere / box that records its calls.</summary>
    private sealed class Member(string name, EnbSphereClass sphere, EnbAABoxClass box) : EnbRenderObjClass
    {
        public List<string> Calls { get; } = [];
        public int Polys;
        public override string? GetName() => name;
        public override int GetClassId() => 0;
        public override EnbRenderObjClass Clone() { Calls.Add("Clone"); return new Member(name, sphere, box); }
        public override void GetObjectSphere(ref EnbSphereClass s) => s = sphere;
        public override void GetObjectBox(ref EnbAABoxClass b) => b = box;
        public override int GetNumPolys() => Polys;
        public override void SetContainer(EnbRenderObjClass? container) { Calls.Add(container is null ? "SetContainer null" : "SetContainer"); base.SetContainer(container); }
        public override void SetSceneField(IEnbSceneClass? scene) { Calls.Add("SetSceneField"); base.SetSceneField(scene); }
        public override void ClearSceneField(IEnbSceneClass? scene) { Calls.Add("ClearSceneField"); base.ClearSceneField(scene); }
        public override void Scale(float s) => Calls.Add($"Scale {s}");
        public override void Scale(float x, float y, float z) => Calls.Add($"Scale {x} {y} {z}");
        public override bool CastRay(ref EnbRayCollisionTest test) { Calls.Add("CastRay"); return name == "B"; }
    }

    private static EnbSphereClass S(float x, float y, float z, float r) => new() { Center = new Vector3(x, y, z), Radius = r };
    private static EnbAABoxClass B(float x, float y, float z, float e) => new() { Center = new Vector3(x, y, z), Extent = new Vector3(e, e, e) };

    private static EnbMatrix3D Translation(float x, float y, float z)
    {
        var m = EnbMatrix3D.Identity;
        m.M14 = x; m.M24 = y; m.M34 = z;
        return m;
    }

    private static (EnbW3DAssetManager Assets, Dictionary<string, Member> Made) Assets()
    {
        var assets = new EnbW3DAssetManager();
        var made = new Dictionary<string, Member>();
        assets.AddPrototype(new TestPrototypeClass("A", () => made["A"] = new Member("A", S(0f, 0f, 0f, 1f), B(0f, 0f, 0f, 1f))));
        assets.AddPrototype(new TestPrototypeClass("B", () => made["B"] = new Member("B", S(4f, 0f, 0f, 1f), B(4f, 0f, 0f, 1f))));
        assets.AddPrototype(new TestPrototypeClass("C", () => made["C"] = new Member("C", S(0f, 0f, 0f, 0f), B(0f, 0f, 0f, 0f))));
        return (assets, made);
    }

    private static EnbCollectionDefinition Def(params string[] names)
    {
        var snaps = new EnbSnapPointsClass();
        snaps.Points.Add(new Vector3(1f, 2f, 3f));
        snaps.Points.Add(new Vector3(-1f, 0f, 0.5f));
        var def = new EnbCollectionDefinition { Name = "STATION", SnapPoints = snaps };
        foreach (string name in names) def.ObjectNames.Add(name);
        def.Placeholders.Add(new EnbCollectionPlaceholder { Name = "LIGHT01", Transform = Translation(7f, 8f, 9f) });
        return def;
    }

    [Fact]
    public void CreateMakesACollectionOverTheDefinitionsObjects()
    {
        var (assets, made) = Assets();
        var def = Def("A", "B");
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = assets;
        try
        {
            var c = Assert.IsType<EnbCollectionClass>(new EnbCollectionPrototype(def).Create());
            Assert.Equal("STATION", c.GetName());
            Assert.Equal(0x17, c.GetClassId());
            Assert.Equal(2, c.GetNumSubObjects());
            Assert.Same(made["A"], c.SubObjects[0]);
            Assert.Same(made["B"], c.SubObjects[1]);
            // No reference is added for the vector: each made object keeps the 1 of its constructor.
            Assert.All(made.Values, m => { Assert.Same(c, m.Container); Assert.Equal(1, m.RefCount); });
            // The placeholders are copied (00991880), not shared.
            var ph = Assert.Single(c.Placeholders.Items());
            Assert.NotSame(def.Placeholders.Vector, c.Placeholders.Vector);
            Assert.Equal("LIGHT01", ph.Name);
            Assert.Equal(7f, ph.Transform.M14);
            Assert.Equal(1, c.GetPlaceholderCount());
            // The snap points are shared with one more reference.
            Assert.Same(def.SnapPoints, c.SnapPoints);
            Assert.Equal(2, def.SnapPoints!.RefCount);
            Assert.Equal(2, c.GetSnapPointCount());
            var p = Vector3.One;
            c.GetSnapPoint(1, ref p);
            Assert.Equal(new Vector3(-1f, 0f, 0.5f), p);
        }
        finally
        {
            EnbW3DAssetManager.Instance = saved;
        }
    }

    [Fact]
    public void AMissingObjectIsLeftOut()
    {
        // Retail does not test the created object and ends there (refused).
        var (assets, _) = Assets();
        var c = new EnbCollectionClass(Def("NOPE", "A", "NOPE", "B"), assets);
        Assert.Equal(2, c.GetNumSubObjects());
        for (int i = 0; i < 2; i++)
        {
            var part = c.GetSubObject(i)!;
            Assert.Equal(i == 0 ? "A" : "B", part.GetName());
            Assert.Same(c, part.Container);
            Assert.Equal(2, part.RefCount); // the collection's and the one just taken
            part.ReleaseRef();
        }
    }

    [Fact]
    public void TheBoundsMergeTheSpheresAndBoxesInObjectSpace()
    {
        var (assets, made) = Assets();
        var c = new EnbCollectionClass(Def("A", "B", "C"), assets);
        // A (0,0,0) r1 and B (4,0,0) r1: d = 4, t = (1 + 1 + 4) * 0.5 = 3, k = (3 - 1) / 4 = 0.5: centre (2,0,0), r 3.
        // C has radius 0 and a zero box: skipped by both loops.
        Assert.Equal(new Vector3(2f, 0f, 0f), c.BoundSphere.Center);
        Assert.Equal(3f, c.BoundSphere.Radius);
        Assert.Equal(new Vector3(2f, 0f, 0f), c.BoundBox.Center);
        Assert.Equal(new Vector3(3f, 1f, 1f), c.BoundBox.Extent);
        var s = default(EnbSphereClass);
        c.GetObjectSphere(ref s);
        Assert.Equal(3f, s.Radius);

        // In object space: a moved collection gives the same bounds and keeps its transform; its vt+0x50 sets 0x20000.
        c.SetTransform(Translation(10f, 0f, 0f));
        c.UpdateObjSpaceBoundingVolumes();
        Assert.Equal(new Vector3(2f, 0f, 0f), c.BoundSphere.Center);
        Assert.Equal(new Vector3(3f, 1f, 1f), c.BoundBox.Extent);
        Assert.Equal(10f, c.Transform.M14);
        Assert.NotEqual(0, (int)(c.Bits & EnbRenderObjBits.SubObjectTransformsDirty));
        Assert.Equal(0, (int)(c.Bits & EnbRenderObjBits.BoundsValid));
    }

    [Fact]
    public void NoSubObjectsGivesZeroBounds()
    {
        var (assets, _) = Assets();
        var c = new EnbCollectionClass(Def(), assets);
        Assert.Equal(default, c.BoundSphere);
        Assert.Equal(default, c.BoundBox);
        Assert.False(Cast(c, default));
    }

    [Fact]
    public void AddAndRemoveTakeAndDropAReference()
    {
        var (assets, made) = Assets();
        var c = new EnbCollectionClass(Def("A"), assets);
        c.SetTransform(Translation(5f, 0f, 0f));
        var b = new Member("B", S(4f, 0f, 0f, 1f), B(4f, 0f, 0f, 1f));
        Assert.Equal(1, c.AddSubObject(b));
        Assert.Equal(2, b.RefCount);
        Assert.Same(c, b.Container);
        // Add sets the collection transform (5), but the bounds update 009912B0 then runs with the identity set and the
        // sub-object takes it through Validate_Transform; the collection gets its own back, the sub-object keeps identity.
        Assert.Equal(0f, b.Transform.M14);
        Assert.Equal(3f, c.BoundSphere.Radius);
        // Not in a scene: no scene field.
        Assert.DoesNotContain("SetSceneField", b.Calls);

        var got = c.GetSubObject(1)!;
        Assert.Same(b, got);
        Assert.Equal(3, b.RefCount);
        got.ReleaseRef();

        Assert.Equal(0, c.RemoveSubObject(new Member("X", default, default)));
        Assert.Equal(1, c.RemoveSubObject(b));
        Assert.Equal(1, b.RefCount);
        Assert.Null(b.Container);
        Assert.Equal(5f, b.Transform.M14);
        Assert.Equal(1, c.GetNumSubObjects());
        Assert.Equal(1f, c.BoundSphere.Radius);
    }

    [Fact]
    public void TheSlotsForwardToEverySubObject()
    {
        var (assets, made) = Assets();
        var c = new EnbCollectionClass(Def("A", "B"), assets);
        made["A"].Polys = 3;
        made["B"].Polys = 4;
        Assert.Equal(7, c.GetNumPolys());
        // Cast_Ray ors every sub-object's result without an early out.
        Assert.True(Cast(c, default));
        Assert.Contains("CastRay", made["A"].Calls);
        Assert.Contains("CastRay", made["B"].Calls);
        c.Scale(2f);
        c.Scale(1f, 2f, 3f);
        Assert.All(made.Values, m => Assert.Equal(["Scale 2", "Scale 1 2 3"], m.Calls.Where(x => x.StartsWith("Scale", StringComparison.Ordinal))));

        var into = new EnbCollectionPlaceholder();
        Assert.False(c.GetPlaceholder(1, ref into));
        Assert.False(c.GetPlaceholder(-1, ref into));
        Assert.Equal("", into.Name);
        Assert.True(c.GetPlaceholder(0, ref into));
        Assert.Equal("LIGHT01", into.Name);
        Assert.Equal(9f, into.Transform.M34);

        c.SetTransform(Translation(1f, 2f, 3f));
        c.UpdateSubObjectTransforms();
        Assert.All(made.Values, m => Assert.Equal(2f, m.Transform.M24));
        Assert.Equal(0, (int)(c.Bits & EnbRenderObjBits.SubObjectTransformsDirty));
    }

    [Fact]
    public void CloneClonesTheSubObjectsAndSharesTheSnapPoints()
    {
        var (assets, made) = Assets();
        var def = Def("A", "B");
        var c = new EnbCollectionClass(def, assets);
        var k = Assert.IsType<EnbCollectionClass>(c.Clone());
        Assert.Equal("STATION", k.GetName());
        Assert.Equal(2, k.GetNumSubObjects());
        Assert.All(made.Values, m => Assert.Contains("Clone", m.Calls));
        Assert.NotSame(made["A"], k.SubObjects[0]);
        Assert.Same(k, k.SubObjects[0]!.Container);
        Assert.Equal(3, def.SnapPoints!.RefCount);
        Assert.NotSame(c.Placeholders.Vector, k.Placeholders.Vector);
        Assert.Equal(3f, k.BoundSphere.Radius);
    }

    [Fact]
    public void TheDestructorReleasesTheSubObjectsAndTheSnapPoints()
    {
        var (assets, made) = Assets();
        var def = Def("A", "B");
        var c = new EnbCollectionClass(def, assets);
        made["A"].AddRef();
        c.ReleaseRef();
        Assert.True(c.Freed);
        Assert.Equal(1, made["A"].RefCount);
        Assert.Null(made["A"].Container);
        Assert.True(made["B"].Freed);
        Assert.Equal(1, def.SnapPoints!.RefCount);
        Assert.Null(c.SnapPoints);
    }
}
