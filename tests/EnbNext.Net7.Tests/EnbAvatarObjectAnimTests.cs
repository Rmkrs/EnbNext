using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>0077DA20's HSKEL / HANIM loop: the three poses through Get_HAnim, the 0x70 morph animation 00986F10 into
/// +0xBC and 00987B90(+0xBC, 3, poses).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarObjectAnimTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly bool _savedFix = EnbMeshModelClass.PriGradientFix;
    private readonly List<int> _lines = [];

    public EnbAvatarObjectAnimTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbMeshModelClass.PriGradientFix = _savedFix;
    }

    private sealed class Model(string name) : EnbRenderObjClass
    {
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Model(name + ".clone");
        public override int GetNumBones() => 0;
        public override string? GetName() => name;
        public override int GetBoneIndex(ReadOnlySpan<char> bone) => 1;
        public override EnbMatrix3D GetBoneTransform(ReadOnlySpan<char> bone) => new();
        public override bool AddSubObjectToBone(EnbRenderObjClass obj, int bone) => true;
        public override int RemoveSubObject(EnbRenderObjClass obj) => 1;
        public override void ReleaseBone(int index) { }
        public override int GetLodCount() => 1;
        public override void SetLodLevel(int level) { }
    }

    /// <summary>A pose: its rate, its pivot count and the pivots it moves.</summary>
    private sealed class Pose(string name, float rate, int pivots, params int[] moved) : EnbHAnimClass
    {
        public override string GetName() => name;
        public override int Load(EnbChunkLoadClass loader) => 0;
        public override int GetNumFrames() => 1;
        public override float GetFrameRate() => rate;
        public override System.Numerics.Vector3 GetTranslation(int pivot, float frame) => default;
        public override System.Numerics.Quaternion GetOrientation(int pivot, float frame) => default;
        public override EnbMatrix3D GetTransform(int pivot, float frame) => new();
        public override bool GetVisibility(int pivot, float frame) => true;
        public override int GetNumPivots() => pivots;
        public override bool IsNodeMotionPresent(int pivot) => moved.Contains(pivot);
    }

    private sealed class Assets(params EnbHAnimClass[] poses) : EnbW3DAssetManager
    {
        public readonly List<string> AnimNames = [];
        public override EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> name)
            => name is "AFTBODY0000" or "AMTBODY0000" ? new Model(name.ToString()) : null;
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> nameText)
        {
            string name = nameText.ToString();
            AnimNames.Add(name);
            return poses.FirstOrDefault(p => p.GetName() == name);
        }
    }

    private static EnbClientAvatarObject Make(byte gender)
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        data.Bytes[0x18] = gender;
        return new EnbClientAvatarObject(data, 0, 0, null);
    }

    [Fact]
    public void TheThreePosesBuildTheMorphAnimation()
    {
        var p0 = new Pose("AFHSKEL.AFHANIM00", 15f, 4, 0, 1);
        var p1 = new Pose("AFHSKEL.AFHANIM01", 30f, 9, 1);
        var p2 = new Pose("AFHSKEL.AFHANIM02", 60f, 9, 1, 2);
        var assets = new Assets(p0, p1, p2);
        EnbW3DAssetManager.Instance = assets;
        var obj = Make(gender: 1);
        // No head: the parts after the weapons fault on +0x2B0 as retail does.
        Assert.Throws<NullReferenceException>(obj.BuildModel);
        Assert.Equal(["AFHSKEL.AFHANIM00", "AFHSKEL.AFHANIM01", "AFHSKEL.AFHANIM02"], assets.AnimNames);
        var morph = obj.FBC!;
        Assert.Equal(1, morph.RefCount);
        Assert.Equal(3, morph.ChannelCount);
        Assert.Equal(0, morph.FrameCount);
        Assert.Equal(15f, morph.GetFrameRate());
        Assert.Equal(4, morph.PivotCount);
        Assert.Equal([p0, p1, p2], morph.PoseAnims!);
        Assert.Equal(3, morph.Keys!.Length);
        Assert.All(morph.Keys, k => Assert.Equal(0, k.Count));
        // pivot 0: only pose 0; pivot 1: the last pose moving it (2); pivots 2: pose 2; 3: none -> 0.
        unsafe { Assert.Equal([0u, 2u, 2u, 0u], new Span<uint>(morph.PivotChannel, 4).ToArray()); }
        Assert.Equal("", morph.GetName());
        Assert.Equal([0x39C, 0x3DD], _lines); // no head model; 0077F960's HeadSource report
    }

    [Fact]
    public void AMissingPoseLogsAndLeavesTheMorphUnset()
    {
        var assets = new Assets(new Pose("AMHSKEL.AMHANIM00", 15f, 1), new Pose("AMHSKEL.AMHANIM02", 15f, 1));
        EnbW3DAssetManager.Instance = assets;
        var obj = Make(gender: 0);
        Assert.Throws<NullReferenceException>(obj.BuildModel);
        Assert.Equal(3, assets.AnimNames.Count);
        Assert.Equal([0x39C, 0x243, 0x3DD], _lines);
        Assert.Null(obj.FBC);
    }

    [Fact]
    public void ARebuildReleasesTheOldMorphAndItsPoses()
    {
        var p0 = new Pose("AMHSKEL.AMHANIM00", 15f, 2, 0);
        var p1 = new Pose("AMHSKEL.AMHANIM01", 15f, 2);
        var p2 = new Pose("AMHSKEL.AMHANIM02", 15f, 2, 1);
        EnbW3DAssetManager.Instance = new Assets(p0, p1, p2);
        var obj = Make(gender: 0);
        Assert.Throws<NullReferenceException>(obj.BuildModel);
        var first = obj.FBC!;
        p0.AddRef(); p1.AddRef(); p2.AddRef(); // the second Get_HAnim round's references
        Assert.Throws<NullReferenceException>(obj.BuildModel);
        Assert.NotSame(first, obj.FBC);
        Assert.True(first.Freed);
        Assert.Null(first.PoseAnims);
        Assert.Equal(1, p0.RefCount);
        unsafe { Assert.Equal([0u, 2u], new Span<uint>(obj.FBC!.PivotChannel, 2).ToArray()); }
    }

    [Fact]
    public void CreateFromPosesWithNoPosesReturnsOneAfterFreeing()
    {
        var morph = new EnbHMorphAnimClass();
        var pose = new Pose("x", 1f, 1, 0);
        Assert.Equal(0, morph.CreateFromPoses(1, [pose]));
        Assert.Equal(1, morph.CreateFromPoses(5, null));
        Assert.Equal(5, morph.ChannelCount);
        Assert.Null(morph.PoseAnims);
        Assert.Null(morph.Keys);
        unsafe { Assert.True(morph.PivotChannel == null); }
        Assert.True(pose.Freed);
    }
}
