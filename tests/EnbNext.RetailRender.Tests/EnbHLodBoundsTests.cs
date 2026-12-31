using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>The HLOD's object-space bounds belong to its model: Update_Obj_Space_Bounding_Volumes 0098F1D0 over the
/// members' spheres (vt+0xF8) and boxes (vt+0xFC), rerun by Add_Sub_Object_To_Bone 0098E4B0 and by Remove_Sub_Object
/// 0098E0F0 (an effect child taken off rewrites the HLOD's own tables and bounds), the world getters vt+0xF0 0098D110 /
/// vt+0xF4 0098D1D0 without a bounding-box member, and the copy 0098BE70.</summary>
public sealed class EnbHLodBoundsTests
{
    private sealed class BoundsMember(Vector3 center, float radius, Vector3 extent) : EnbRenderObjClass
    {
        public override int GetClassId() => -4;
        public override EnbRenderObjClass Clone() => new BoundsMember(center, radius, extent);
        public override void GetObjectSphere(ref EnbSphereClass sphere) => sphere = new EnbSphereClass { Center = center, Radius = radius };
        public override void GetObjectBox(ref EnbAABoxClass box) => box = new EnbAABoxClass { Center = center, Extent = extent };
    }

    private static EnbHLodClass Hlod()
    {
        var levels = new[] { new EnbHLodDefinitionLevel { SubObjectCount = 0, SubObjectNames = [], SubObjectPivots = [] } };
        var def = new EnbHLodDefinition { Name = "SHIP", HTreeName = "", LodCount = 1, Levels = levels };
        return new EnbHLodClass(def, new EnbW3DAssetManager());
    }

    [Fact]
    public void AddingMembersMergesTheirSpheresAndBoxes()
    {
        var hlod = Hlod();
        hlod.AddSubObjectToBone(new BoundsMember(new Vector3(1f, 0f, 0f), 1f, Vector3.One), 0);
        Assert.Equal(new Vector3(1f, 0f, 0f), hlod.ObjSphere.Center);
        Assert.Equal(1f, hlod.ObjSphere.Radius);
        hlod.AddSubObjectToBone(new BoundsMember(new Vector3(-3f, 0f, 0f), 1f, Vector3.One), 0);
        // d = 4, t = (1 + 1 + 4) * 0.5 = 3, f = (3 - 1) / 4: the centre moves half of -4 from 1.
        Assert.Equal(new Vector3(-1f, 0f, 0f), hlod.ObjSphere.Center);
        Assert.Equal(3f, hlod.ObjSphere.Radius);
        Assert.Equal(new Vector3(-1f, 0f, 0f), hlod.ObjBox.Center);
        Assert.Equal(new Vector3(3f, 1f, 1f), hlod.ObjBox.Extent);
    }

    [Fact]
    public void RemovingAnEffectChildRewritesTheBoundsFromTheRest()
    {
        var hlod = Hlod();
        var hull = new BoundsMember(new Vector3(1f, 0f, 0f), 1f, Vector3.One);
        var effect = new BoundsMember(new Vector3(-3f, 2f, 0f), 2f, new Vector3(2f, 2f, 2f));
        hlod.AddSubObjectToBone(hull, 0);
        hlod.AddSubObjectToBone(effect, 0);
        Assert.Equal(2, hlod.GetNumSubObjects());
        Assert.Equal(1, hlod.RemoveSubObject(effect));
        Assert.Equal(1, hlod.GetNumSubObjects());
        Assert.Null(effect.Container);
        Assert.Equal(new Vector3(1f, 0f, 0f), hlod.ObjSphere.Center);
        Assert.Equal(1f, hlod.ObjSphere.Radius);
        Assert.Equal(new Vector3(1f, 0f, 0f), hlod.ObjBox.Center);
        Assert.Equal(Vector3.One, hlod.ObjBox.Extent);

        Assert.Equal(1, hlod.RemoveSubObject(hull));
        Assert.Equal(default, hlod.ObjSphere);
        Assert.Equal(default, hlod.ObjBox);
    }

    [Fact]
    public void WithoutABoundingBoxMemberTheWorldBoundsComeFromTheObjectBoundsAndTheTransform()
    {
        var hlod = Hlod();
        hlod.AddSubObjectToBone(new BoundsMember(new Vector3(1f, 0f, 0f), 1f, Vector3.One), 0);
        Assert.Equal(-1, hlod.BoundingBoxIndex);
        var m = EnbMatrix3D.Identity;
        m.M14 = 10f;
        hlod.SetTransform(m);
        ref readonly var sphere = ref hlod.GetBoundingSphere();
        // vt+0xF8 0098D0B0: the radius from the object box's extent, sqrt((1 + 1) + 1).
        Assert.Equal(new Vector3(11f, 0f, 0f), sphere.Center);
        Assert.Equal(MathF.Sqrt(3f), sphere.Radius);
        ref readonly var box = ref hlod.GetBoundingBox();
        Assert.Equal(new Vector3(11f, 0f, 0f), box.Center);
        Assert.Equal(Vector3.One, box.Extent);
    }

    [Fact]
    public void ACopyKeepsItsSourcesMembersAndBoundingBoxIndex()
    {
        var hlod = Hlod();
        hlod.AddSubObjectToBone(new BoundsMember(new Vector3(1f, 0f, 0f), 1f, Vector3.One), 0);
        var copy = (EnbHLodClass)hlod.Clone();
        Assert.Equal(hlod.BoundingBoxIndex, copy.BoundingBoxIndex);
        Assert.Equal(1, copy.GetNumSubObjects());
        Assert.NotSame(hlod.AdditionalModels.SubObjects[0].RenderObj, copy.AdditionalModels.SubObjects[0].RenderObj);
        Assert.Same(copy, copy.AdditionalModels.SubObjects[0].RenderObj.Container);
        Assert.Equal(hlod.ObjSphere, copy.ObjSphere);
        Assert.Equal(hlod.ObjBox, copy.ObjBox);
    }
}
