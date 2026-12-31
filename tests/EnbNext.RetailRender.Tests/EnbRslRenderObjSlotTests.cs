using System.Numerics;
using EnbNext.Assets;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>The virtual functions the RSL render object (vtable 00AE8294), the composite (00B12F70) and the HLOD (00B1327C) have in
/// place of the base's.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRslRenderObjSlotTests
{
    private static readonly EnbMatrix3D Placed = new() { M12 = -1, M14 = 10, M21 = 1, M24 = 20, M33 = 1, M34 = 30 };

    /// <summary>A model that writes down what reaches it.</summary>
    private sealed class Model : EnbRenderObjClass
    {
        public readonly List<string> Calls = [];
        public int ClassId = 0x55, Parts;
        private T Say<T>(string call, T result) { Calls.Add(call); return result; }
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => ClassId;
        public override void SetTransform(in EnbMatrix3D m) { Calls.Add("SetTransform"); base.SetTransform(m); }
        public override void UpdateSubObjectTransforms() => Calls.Add("UpdateSubObjectTransforms");
        public override string? GetName() => Say("GetName", "MODEL");
        public override int GetNumPolys() => Say("GetNumPolys", 7);
        public override int GetNumSubObjects() => Say("GetNumSubObjects", Parts);
        public override EnbRenderObjClass? GetSubObject(int index) => Say($"GetSubObject {index}", this);
        public override int AddSubObject(EnbRenderObjClass obj) => Say("AddSubObject", 1);
        public override int RemoveSubObject(EnbRenderObjClass obj) => Say("RemoveSubObject", 1);
        public override int GetNumSubObjectsOnBone(int bone) => Say($"GetNumSubObjectsOnBone {bone}", 2);
        public override EnbRenderObjClass? GetSubObjectOnBone(int index, int bone) => Say($"GetSubObjectOnBone {index} {bone}", this);
        public override int GetSubObjectBoneIndex(EnbRenderObjClass obj) => Say("GetSubObjectBoneIndex", 4);
        public override int GetBoneIndex(ReadOnlySpan<char> name) => Say($"GetBoneIndex {name.ToString()}", 5);
        public override bool CastAABox(ref EnbAABoxCollisionTest test) => Say("CastAABox", true);
        public override bool IntersectAABox(in EnbAABoxIntersectionTest test) => Say("IntersectAABox", true);
        public override bool IntersectOBBox(in EnbOBBoxIntersectionTest test) => Say("IntersectOBBox", true);
        public override void PrepareLod(EnbCameraClass camera) => Calls.Add("PrepareLod");
        public override void RecalculateStaticLodFactors() => Calls.Add("RecalculateStaticLodFactors");
        public override void IncrementLod() => Calls.Add("IncrementLod");
        public override void DecrementLod() => Calls.Add("DecrementLod");
        public override float GetCost() => Say("GetCost", 8f);
        public override float GetValue() => Say("GetValue", 9f);
        public override float GetPostIncrementValue() => Say("GetPostIncrementValue", 10f);
        public override void SetLodLevel(int level) => Calls.Add($"SetLodLevel {level}");
        public override int GetLodLevel() => Say("GetLodLevel", 11);
        public override int GetLodCount() => Say("GetLodCount", 12);
        public override void SetLodBias(float bias) => Calls.Add($"SetLodBias {bias}");
        public override int CalculateCostValueArrays(float screenSize, Span<float> values, Span<float> costs) => Say("CalculateCostValueArrays", 13);
        public override void CreateDecal(EnbDecalGeneratorClass generator, EnbMeshRenderer renderer) => Calls.Add("CreateDecal");
        public override void DeleteDecal(uint decalId) => Calls.Add($"DeleteDecal {decalId}");
        public override void Restart() => Calls.Add("Restart");
        public override void SetUserData(object? value, bool recursive) { Calls.Add($"SetUserData {value} {recursive}"); base.SetUserData(value, recursive); }
        public override void SetHidden(bool hidden) { Calls.Add($"SetHidden {hidden}"); base.SetHidden(hidden); }
        public override void GetObjectSphere(ref EnbSphereClass sphere) => sphere = new EnbSphereClass { Center = new Vector3(1, 0, 0), Radius = 2 };
        public override void GetObjectBox(ref EnbAABoxClass box) => box = new EnbAABoxClass { Center = new Vector3(1, 0, 0), Extent = new Vector3(1, 2, 3) };
    }

    private sealed class ModelState : EnbRenderStateClass
    {
        private readonly EnbRenderObjClass? _model;
        public ModelState(EnbRenderObjClass? model, uint flags = 0) : base(null, 99, -1, 0) { _model = model; Flags |= flags; }
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => throw new NotSupportedException();
        public override void Activate(EnbRslRenderObjClass host) { }
        public override EnbRenderObjClass? GetRenderObj() => _model;
    }

    [Fact]
    public void The_transform_goes_to_the_model_each_time_it_is_set_and_with_it_the_cull_box()
    {
        var model = new Model();
        var obj = new EnbRslRenderObjClass(0) { CurrentState = new ModelState(model) };
        obj.UpdateObjSpaceBoundingVolumes();
        obj.CreateCullObject();
        Assert.Equal(new Vector3(1, 0, 0), obj.CullObject!.CullBox.Center);
        model.Calls.Clear();
        obj.SetTransform(Placed);
        Assert.Equal(["SetTransform"], model.Calls);
        Assert.Equal(Placed, model.Transform);
        // (1, 0, 0) turned a quarter about z and moved; the extents turned with it.
        Assert.Equal(new Vector3(10, 21, 30), obj.CullObject.CullBox.Center);
        Assert.Equal(new Vector3(2, 1, 3), obj.CullObject.CullBox.Extent);
        obj.SetPosition(new Vector3(-5, -6, -7));
        Assert.Equal((-5f, -6f, -7f), (model.Transform.M14, model.Transform.M24, model.Transform.M34));
        Assert.Equal(new Vector3(-5, -5, -7), obj.CullObject.CullBox.Center);
        // Nothing changed: the model is left alone.
        model.Calls.Clear();
        obj.ValidateTransform();
        Assert.Empty(model.Calls);
        // A state with RS_INSTANCE_DATA hands it over every time.
        var instance = new EnbRslRenderObjClass(0) { CurrentState = new ModelState(model, EnbRenderStateClass.RsInstanceData) };
        instance.SetTransform(Placed);
        model.Calls.Clear();
        instance.ValidateTransform();
        Assert.Equal(["SetTransform"], model.Calls);
        Assert.Equal(Placed, model.Transform);
    }

    [Fact]
    public void The_shadow_source_gets_its_projection_from_the_new_place()
    {
        EnbW3DAssetManager.Instance ??= new EnbW3DAssetManager { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };
        var manager = new EnbTextureProjectorManager();
        manager.SetLightDirection(new Vector3(0, 0, -1));
        var obj = new EnbRslRenderObjClass(0) { CurrentState = new ModelState(new Model()) };
        obj.UpdateObjSpaceBoundingVolumes();
        obj.ShadowSource = new EnbShadowSource(obj, null, manager) { Definition = new EnbShadowDefinition(), TexProject = new EnbTexProjectClass() };
        foreach (var place in new[] { new Vector3(100, 200, 300), new Vector3(-40, 50, 60) })
        {
            obj.SetPosition(place);
            var expected = new EnbTexProjectClass();
            Assert.True(expected.ComputeOrthoProjection(obj, new Vector3(0, 0, -1), -1f, -1f));
            Assert.Equal(expected.Transform, obj.ShadowSource.TexProject!.Transform);
            Assert.Equal(expected.Projection, obj.ShadowSource.TexProject.Projection);
            // The box's centre (1, 0, 0) lies on the projector's axis.
            Assert.Equal((place.X + 1, place.Y), (expected.Transform.M14, expected.Transform.M24));
        }
    }

    [Fact]
    public void The_model_answers_for_the_object()
    {
        var model = new Model { Parts = 3 };
        var obj = new EnbRslRenderObjClass(0) { CurrentState = new ModelState(model) };
        obj.SetTransform(Placed);
        model.Calls.Clear();
        var aabox = default(EnbAABoxCollisionTest);
        Assert.Equal("MODEL", obj.GetName());
        Assert.Equal((7, 3, 1, 1, 2, 4, 5), (obj.GetNumPolys(), obj.GetNumSubObjects(), obj.AddSubObject(model), obj.RemoveSubObject(model),
            obj.GetNumSubObjectsOnBone(6), obj.GetSubObjectBoneIndex(model), obj.GetBoneIndex("B")));
        Assert.Same(model, obj.GetSubObject(1));
        Assert.Same(model, obj.GetSubObjectOnBone(1, 2));
        Assert.True(obj.CastAABox(ref aabox));
        Assert.True(obj.IntersectAABox(default));
        Assert.True(obj.IntersectOBBox(default));
        obj.PrepareLod(new EnbCameraClass());
        obj.RecalculateStaticLodFactors();
        obj.IncrementLod();
        obj.DecrementLod();
        Assert.Equal((8f, 9f, 10f, 11, 12, 13), (obj.GetCost(), obj.GetValue(), obj.GetPostIncrementValue(), obj.GetLodLevel(), obj.GetLodCount(),
            obj.CalculateCostValueArrays(1f, [], [])));
        obj.SetLodLevel(3);
        obj.SetLodBias(2f);
        obj.CreateDecal(null!, null!);
        obj.DeleteDecal(17);
        obj.UpdateSubObjectTransforms();
        Assert.Equal(["GetName", "GetNumPolys", "GetNumSubObjects", "AddSubObject", "RemoveSubObject", "GetNumSubObjectsOnBone 6", "GetSubObjectBoneIndex",
            "GetBoneIndex B", "GetSubObject 1", "GetSubObjectOnBone 1 2", "CastAABox", "IntersectAABox", "IntersectOBBox", "PrepareLod",
            "RecalculateStaticLodFactors", "IncrementLod", "DecrementLod", "GetCost", "GetValue", "GetPostIncrementValue", "GetLodLevel", "GetLodCount",
            "CalculateCostValueArrays", "SetLodLevel 3", "SetLodBias 2", "CreateDecal", "DeleteDecal 17", "SetTransform", "UpdateSubObjectTransforms"], model.Calls);
        // The sphere is the model's own, in the world.
        model.SetTransform(Placed);
        Assert.Equal(new Vector3(10, 21, 30), obj.GetBoundingSphere().Center);
        // A hidden model prepares no level.
        model.SetHidden(true);
        model.Calls.Clear();
        obj.PrepareLod(new EnbCameraClass());
        Assert.Empty(model.Calls);
    }

    [Fact]
    public void Without_a_model_the_object_answers_retails_defaults()
    {
        var obj = new EnbRslRenderObjClass(0) { ObjectSphere = new EnbSphereClass { Radius = 4 }, ObjectBox = new EnbAABoxClass { Extent = Vector3.One } };
        var aabox = default(EnbAABoxCollisionTest);
        Assert.Equal("UNNAMED", obj.GetName());
        Assert.Equal((0, 0, 0, 0, 0, 0, 0, 0, 0), (obj.GetNumPolys(), obj.GetNumSubObjects(), obj.AddSubObject(obj), obj.RemoveSubObject(obj), obj.GetNumSubObjectsOnBone(0),
            obj.GetSubObjectBoneIndex(obj), obj.GetBoneIndex(""), obj.GetLodLevel(), obj.GetLodCount()));
        Assert.Null(obj.GetSubObject(0));
        Assert.Null(obj.GetSubObjectOnBone(0, 0));
        Assert.False(obj.CastAABox(ref aabox) || obj.IntersectAABox(default) || obj.IntersectOBBox(default));
        Assert.Equal((1.0e-7f, 0f, 0f), (obj.GetCost(), obj.GetValue(), obj.GetPostIncrementValue()));
        Assert.Equal(default, obj.GetBoundingSphere());
        obj.SetTransform(Placed); // no model: nothing to hand over, the flag stays
        Assert.True(obj.ModelChanged);
        obj.UpdateObjSpaceBoundingVolumes();
        Assert.Equal((default(EnbSphereClass), default(EnbAABoxClass)), (obj.ObjectSphere, obj.ObjectBox));
    }

    private sealed class Holder : EnbRenderObjClass
    {
        public int Updates;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0x56;
        public override void UpdateObjSpaceBoundingVolumes() => Updates++;
    }

    [Fact]
    public void New_bounds_are_passed_on_to_the_container()
    {
        var holder = new Holder();
        var obj = new EnbRslRenderObjClass(0);
        obj.UpdateObjSpaceBoundingVolumes(); // none: nothing
        obj.SetContainer(holder);
        obj.UpdateObjSpaceBoundingVolumes();
        Assert.Equal(1, holder.Updates);
    }

    private sealed class Composite(params Model[] parts) : EnbCompositeRenderObjClass
    {
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0x56;
        public override int GetNumSubObjects() => parts.Length;
        public override EnbRenderObjClass? GetSubObject(int index) { parts[index].AddRef(); return parts[index]; }
    }

    [Fact]
    public void A_composite_asks_all_its_parts()
    {
        var a = new Model();
        var b = new Model();
        var composite = new Composite(a, b);
        var aabox = default(EnbAABoxCollisionTest);
        Assert.True(composite.CastAABox(ref aabox));
        Assert.True(composite.IntersectAABox(default));
        Assert.True(composite.IntersectOBBox(default));
        Assert.Equal(14, composite.GetNumPolys());
        composite.DeleteDecal(3);
        composite.Restart();
        composite.SetUserData("one", false);
        composite.SetUserData("all", true);
        foreach (var part in new[] { a, b })
        {
            Assert.Equal(["CastAABox", "IntersectAABox", "IntersectOBBox", "GetNumPolys", "DeleteDecal 3", "Restart", "SetUserData all True"], part.Calls);
            Assert.Equal(1, part.RefCount);
        }
        Assert.Equal("all", composite.GetUserData());
        composite.UpdateObjSpaceBoundingVolumes();
        var sphere = default(EnbSphereClass);
        var box = default(EnbAABoxClass);
        composite.GetObjectSphere(ref sphere);
        composite.GetObjectBox(ref box);
        Assert.Equal((2f, new Vector3(1, 2, 3)), (sphere.Radius, box.Extent));
        var empty = new Composite();
        Assert.False(empty.CastAABox(ref aabox) || empty.IntersectAABox(default) || empty.IntersectOBBox(default));
        Assert.Equal(0, empty.GetNumPolys());
    }

    [Fact]
    public void An_hlod_places_hides_and_casts_with_all_its_members()
    {
        var member = new Model();
        var hlod = new EnbHLodClass("H", [member], 1);
        var dazzleLike = new Model { ClassId = 0xF };
        var other = new Model();
        hlod.AddSubObject(dazzleLike);
        hlod.AddSubObject(other);
        hlod.UpdateSubObjectTransforms();
        hlod.SetPosition(new Vector3(4, 5, 6));
        Assert.NotEqual((EnbRenderObjBits)0, hlod.Bits & EnbRenderObjBits.SubObjectTransformsDirty);
        var aabox = default(EnbAABoxCollisionTest);
        foreach (var m in new[] { member, dazzleLike, other }) m.Calls.Clear();
        Assert.True(hlod.CastAABox(ref aabox) && hlod.IntersectAABox(default) && hlod.IntersectOBBox(default));
        hlod.DeleteDecal(8);
        hlod.SetHidden(true);
        Assert.True(hlod.IsHidden());
        foreach (var m in new[] { member, dazzleLike, other })
        {
            Assert.Equal((4f, 5f, 6f), (m.Transform.M14, m.Transform.M24, m.Transform.M34));
            Assert.Equal(["CastAABox", "IntersectAABox", "IntersectOBBox", "DeleteDecal 8"], m.Calls.Where(c => c.Contains("AABox") || c.Contains("OBBox") || c.Contains("Decal")));
        }
        Assert.Contains("SetHidden True", dazzleLike.Calls);
        Assert.DoesNotContain("SetHidden True", member.Calls.Concat(other.Calls));
    }

    /// <summary>With a cullable and RS_INSTANCE_DATA together 00460BF0 would call itself through the bounding box without end; the
    /// installed rs.ini has no such object.</summary>
    [InstalledRetailFact]
    public void No_installed_object_has_instance_data_and_culling()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var files = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!));
        var ini = EnbRenderStateListStore.ReadIni(files, "rs.ini")!;
        int instances = 0, culled = 0;
        var both = new List<int>();
        for (int id = 0; ini.TryGetSection($"{id}\\STATE0", out _); id++)
        {
            bool instance = false;
            for (int k = 0; ini.TryGetSection($"{id}\\STATE{k}", out _); k++) instance |= EnbRetailIni.GetBool(ini, $"{id}\\STATE{k}", "RS_INSTANCE_DATA", false);
            bool cull = new[] { "RST_USE_CULLING", "RST_SHADOW_SOURCE", "RST_PROJECTION_TARGET", "RST_SIMPLE_SHADOW" }.Any(key => EnbRetailIni.GetBool(ini, id.ToString(), key, false));
            if (instance) instances++;
            if (cull) culled++;
            if (instance && cull) both.Add(id);
        }
        Assert.True(culled > 0, $"{instances} instance, {culled} culled");
        Assert.Empty(both);
    }

    [Fact]
    public void Small_objects_have_retails_bounds()
    {
        var sphere = default(EnbSphereClass);
        var box = default(EnbAABoxClass);
        var none = new EnbNullRenderObjClass("NULL");
        none.GetObjectSphere(ref sphere);
        none.GetObjectBox(ref box);
        Assert.Equal((0.1f, new Vector3(0.1f)), (sphere.Radius, box.Extent));
        var camera = new EnbCameraClass { ZFar = 250f };
        camera.GetObjectSphere(ref sphere);
        camera.GetObjectBox(ref box);
        Assert.Equal((250f, new Vector3(250f)), (sphere.Radius, box.Extent));
    }
}
