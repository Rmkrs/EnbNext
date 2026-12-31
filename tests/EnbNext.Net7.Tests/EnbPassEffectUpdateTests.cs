using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The PassEffect's vt+0x1C 006EE260 (006EE9B0 / 006EEA50 / 006EEAF0 ), vt+0x20 006EEB90 and
/// 006EECD0.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbPassEffectUpdateTests : IDisposable
{
    private readonly Action<uint, uint, int>? _savedFail = EnbClientGameObject.ReportFailIfTriggered;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make() };

    public void Dispose() => EnbClientGameObject.ReportFailIfTriggered = _savedFail;

    private sealed class Robj : EnbRenderObjClass
    {
        public int Subs;
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Robj();
        public override int GetNumSubObjects() => Subs;
        public override EnbRenderObjClass? GetSubObject(int index) => null;
    }

    private sealed class Client : IEnbGameObjectClient
    {
        public EnbClientGameObject? FindObject(uint id) => null;
        public void RemoveGameObjectAndNotify(uint id) { }
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
        public uint Id112C => 0;
        public uint Time10BC { get; init; } = 1234;
        public float ZMin10D4 { get; init; } = -1000f;
        public float ZMax10D8 { get; init; } = 1000f;
        public float XMin10DC { get; init; } = -1000f;
        public float YMin10E0 { get; init; } = -1000f;
        public float XMax10E4 { get; init; } = 1000f;
        public float YMax10E8 { get; init; } = 1000f;
    }

    private static readonly EnbMatrix3D S = new()
    {
        M11 = 1f, M12 = 2f, M13 = 3f, M14 = 10f,
        M21 = 4f, M22 = 5f, M23 = 6f, M24 = 20f,
        M31 = 7f, M32 = 8f, M33 = 9f, M34 = 30f,
    };

    [Fact]
    public void StageZeroPermutesTheSourceColumnsWithMinusOne()
    {
        var z = EnbPassEffect.StageZeroBasis(S, 0x1000u);
        Assert.Equal((-2f, 1f, 3f, 10f), (z.M11, z.M12, z.M13, z.M14));
        Assert.Equal((-8f, 7f, 9f, 30f), (z.M31, z.M32, z.M33, z.M34));
        var y = EnbPassEffect.StageZeroBasis(S, 0x800u);
        Assert.Equal((1f, 3f, -2f, 10f), (y.M11, y.M12, y.M13, y.M14));
        Assert.Equal((4f, 6f, -5f, 20f), (y.M21, y.M22, y.M23, y.M24));
        var x = EnbPassEffect.StageZeroBasis(S, 0u);
        Assert.Equal((-2f, 3f, -1f, 10f), (x.M11, x.M12, x.M13, x.M14));
        Assert.Equal((-8f, 9f, -7f, 30f), (x.M31, x.M32, x.M33, x.M34));
    }

    [Fact]
    public void StageOneRotatesTheSourceInPlace()
    {
        // Z: 006EEAF0(-1, 0): column 0 = b * -1 + a * 0, column 1 = b * 0 - a * -1.
        var z = EnbPassEffect.StageOneBasis(S, 0x10000u);
        Assert.Equal((-2f, 1f, 3f), (z.M11, z.M12, z.M13));
        // Y: 006EE9B0(1, 0): column 1 = b * 1 + a * 0, column 2 = b * 0 - a * 1.
        var y = EnbPassEffect.StageOneBasis(S, 0x8000u);
        Assert.Equal((1f, 3f, -2f), (y.M11, y.M12, y.M13));
        // X: 006EE9B0(1, 0) then 006EEA50(-1, 0): column 0 = a * 0 - b * -1, column 2 = a * -1 + b * 0.
        var x = EnbPassEffect.StageOneBasis(S, 0u);
        Assert.Equal((-2f, 3f, -1f, 10f), (x.M11, x.M12, x.M13, x.M14));
        // Row 1 after 006EE9B0: (4, 6, -5); 006EEA50(-1, 0): column 0 = 4 * 0 - -5 * -1 = -5, column 2 = 4 * -1 + -5 * 0.
        Assert.Equal((-5f, 6f, -4f), (x.M21, x.M22, x.M23));
    }

    [Fact]
    public void UpdateProjectsStageZeroThroughTheCameraAndWidth()
    {
        var material = new EnbVertexMaterialClass();
        var pass = new EnbMaterialPassClass();
        pass.SetMaterial(material);
        var texture = new EnbTextureClass(_dx8, "t.tga", 0, 0, true) { Width = 64 };
        pass.SetTexture(texture, 0);
        var e = new EnbPassEffect(null, 1, 0, 100, 0, pass, true, false) { SourceTransform = S };
        e.Flags |= 0x800u;
        e.Projection0 = new Matrix4x4(1f, 0f, 0f, 0.5f, 0f, 2f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f);
        var camera = new Robj();
        var c = EnbMatrix3D.Identity;
        c.M14 = 1f;
        c.M24 = 2f;
        c.M34 = 3f;
        camera.SetTransform(c);
        e.SetCamera(camera);
        e.Update();
        var view = EnbMatrix3D.MultiplyTransform(EnbPassEffect.StageZeroBasis(S, 0x800u).OrthonormalInverse(), c);
        var expected = new EnbMatrixMapperClass(0);
        expected.SetProjection(EnbTexProjectClass.MultiplyProjection(e.Projection0, view), 64f);
        Assert.Equal(expected.ViewToTexture, e.Projector0!.ViewToTexture);
        Assert.Equal(expected.ViewSpaceProjection, e.Projector0.ViewSpaceProjection);
    }

    [Fact]
    public void MissingCameraTextureRobjAndHookReport()
    {
        int line = 0;
        EnbClientGameObject.ReportFailIfTriggered = (x, f, l) => line = l;
        var pass = new EnbMaterialPassClass();
        pass.SetMaterial(new EnbVertexMaterialClass());
        var e = new EnbPassEffect(null, 1, 0, 100, 0, pass, false, true);
        e.Update();
        Assert.Equal(0xC4, line);
        e.SetCamera(new Robj());
        e.Update();
        Assert.Equal(0xEE, line);
        // 006EECD0 on a sub-object that is null: 0x120.
        var holder = new Robj { Subs = 1 };
        EnbPassEffect.SetEmittersInvisible(holder, true);
        Assert.Equal(0x120, line);
        // vt+0x20: the pass leaves the source's hook; a hook-less object reports 0x115.
        var r = new Robj();
        var go = new EnbClientGameObject { Client = new Client() };
        using (EnbTestJets.Make()) go.SetRenderObj(r, -1, 1f);
        var hook = (EnbGameObjectRenderHook)r.Hook!;
        hook.AddPass(pass, true);
        e.Source = go;
        e.Deactivate();
        Assert.Equal(0, hook.Count);
        r.Hook = null;
        e.Deactivate();
        Assert.Equal(0x115, line);
    }
}
