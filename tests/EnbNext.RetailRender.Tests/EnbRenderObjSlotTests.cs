using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The RenderObjClass slots +0x98..+0xC8 (animation and bone), +0x154 / +0x158 / +0x160 (snap points,
/// Scale(x, y, z)) with the base bodies 00462B10..00462C90 / 00462F70 / 00462F90 / 00462FD0, and the overrides of the
/// walled vtables: DistLOD 009A58D0..009A5C40, the composite's scene field 009862B0 / 00986310, the RSL host
/// 00461420..00462430, the mesh's 0093EEB0.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRenderObjSlotTests
{
    /// <summary>A member that records the slot calls and answers with its own values.</summary>
    private sealed class Member(string name, int bones) : EnbRenderObjClass
    {
        public List<string> Calls { get; } = [];
        public override string? GetName() => name;
        public override int GetClassId() => 5;
        public override EnbRenderObjClass Clone() => new Member(name, bones);
        public override void SetAnimation(EnbHAnimClass? a0, float f0, EnbHAnimClass? a1, float f1, float r) => Calls.Add($"Anim5 {f0} {f1} {r}");
        public override void SetAnimation(EnbHAnimClass? a, float f, int mode) => Calls.Add($"Anim3 {f} {mode}");
        public override int GetNumBones() { Calls.Add("GetNumBones"); return bones; }
        public override string? GetBoneName(int i) => $"{name}:{i}";
        public override EnbMatrix3D GetBoneTransform(int i) { Calls.Add($"BoneTransform {i}"); return EnbMatrix3D.Identity; }
        public override EnbMatrix3D GetBoneTransform(ReadOnlySpan<char> n) { Calls.Add($"BoneTransform {n}"); return EnbMatrix3D.Identity; }
        public override void CaptureBone(int i) => Calls.Add($"Capture {i}");
        public override void ReleaseBone(int i) => Calls.Add($"Release {i}");
        public override bool IsBoneCaptured(int i) { Calls.Add($"IsCaptured {i}"); return true; }
        public override void ControlBone(int i, in EnbMatrix3D m, bool world) => Calls.Add($"Control {i} {world}");
        public override int GetNumSnapPoints() => bones * 10;
        public override void GetSnapPoint(int i, ref Vector3 p) => p = new Vector3(i, bones, 0f);
        public override void Scale(float x, float y, float z) => Calls.Add($"Scale {x} {y} {z}");
        public override void SetSceneField(IEnbSceneClass? scene) { Calls.Add("SetSceneField"); base.SetSceneField(scene); }
        public override void ClearSceneField(IEnbSceneClass? scene) { Calls.Add("ClearSceneField"); base.ClearSceneField(scene); }
    }

    private sealed class ModelState(EnbRenderObjClass? obj) : EnbRenderStateClass(null, 99, -1, 0)
    {
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => throw new NotSupportedException();
        public override void Activate(EnbRslRenderObjClass host) { }
        public override void Deactivate(EnbRslRenderObjClass host) { }
        public override void Slot1C(EnbRslRenderObjClass host) { }
        public override EnbRenderObjClass? GetRenderObj() => obj;
    }

    private static (EnbW3DAssetManager Assets, Dictionary<string, Member> Made) Assets(params (string Name, int Bones)[] members)
    {
        var assets = new EnbW3DAssetManager();
        var made = new Dictionary<string, Member>();
        foreach (var (n, b) in members) assets.AddPrototype(new TestPrototypeClass(n, () => made[n] = new Member(n, b)));
        return (assets, made);
    }

    [Fact]
    public void TheBaseBodiesAreEmptyOrZero()
    {
        var obj = new TestRenderObjClass();
        var m = EnbMatrix3D.Identity;
        m.M14 = 3f;
        obj.SetTransform(m);
        Assert.Null(obj.PeekAnimation());
        Assert.Equal(0, obj.GetNumBones());
        Assert.Null(obj.GetBoneName(0));
        Assert.Equal(3f, obj.GetBoneTransform(2).M14);
        Assert.Equal(3f, obj.GetBoneTransform("x").M14);
        Assert.False(obj.IsBoneCaptured(0));
        Assert.Equal(0, obj.GetNumSnapPoints());
        var p = Vector3.One;
        obj.GetSnapPoint(0, ref p);
        Assert.Equal(Vector3.One, p);
        obj.CaptureBone(0);
        obj.ReleaseBone(0);
        obj.ControlBone(0, EnbMatrix3D.Identity, true);
        obj.SetAnimation(null, 1f, 2);
        obj.SetAnimation(null, 1f, null, 2f, 0.5f);
        obj.Scale(1f, 2f, 3f);
    }

    [Fact]
    public void TheCompositeSceneFieldReachesEverySubObjectAndReleasesIt()
    {
        var (assets, made) = Assets(("A", 1), ("B", 1));
        var def = new EnbCollectionDefinition { Name = "SET" };
        foreach (string name in new[] { "A", "B" }) def.ObjectNames.Add(name);
        var c = new EnbCollectionClass(def, assets);
        var scene = new RecordingSceneClass();
        c.SetSceneField(scene);
        Assert.Same(scene, c.Scene);
        Assert.All(made.Values, m => { Assert.Same(scene, m.Scene); Assert.Equal(1, m.RefCount); Assert.Contains("SetSceneField", m.Calls); });
        c.ClearSceneField(scene);
        Assert.Null(c.Scene);
        Assert.All(made.Values, m => { Assert.Null(m.Scene); Assert.Equal(1, m.RefCount); });
    }

    [Fact]
    public void TheRslHostForwardsToItsCurrentModel()
    {
        var model = new Member("M", 4);
        var host = new EnbRslRenderObjClass(0) { CurrentState = new ModelState(model) };
        Assert.Equal(4, host.GetNumBones());
        Assert.Equal("M:1", host.GetBoneName(1));
        host.ControlBone(2, EnbMatrix3D.Identity, true);
        host.SetAnimation(null, 3f, 2);
        host.Scale(1f, 1f, 2f);
        Assert.True(host.IsBoneCaptured(2));
        // Control_Bone passes 0 for the world translation (00462430).
        Assert.Equal(["GetNumBones", "Control 2 False", "Anim3 3 2", "Scale 1 1 2", "IsCaptured 2"], model.Calls);

        var scene = new RecordingSceneClass();
        host.SetSceneField(scene);
        host.ClearSceneField(scene);
        Assert.Equal(["Register 0", "Unregister 0"], scene.Calls);
        Assert.Contains("SetSceneField", model.Calls);
        Assert.Contains("ClearSceneField", model.Calls);

        var empty = new EnbRslRenderObjClass(0);
        Assert.Equal(0, empty.GetNumBones());
        Assert.Null(empty.GetBoneName(0));
        Assert.False(empty.IsBoneCaptured(0));
    }
}
