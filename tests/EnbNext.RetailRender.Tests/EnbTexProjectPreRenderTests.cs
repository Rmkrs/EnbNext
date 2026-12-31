using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbTexProjectPreRenderTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make() };

    public EnbTexProjectPreRenderTests() => EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    private static EnbMatrix3D Rigid(float angle, Vector3 t)
    {
        float c = MathF.Cos(angle), s = MathF.Sin(angle);
        return new EnbMatrix3D { M11 = c, M12 = -s, M14 = t.X, M21 = s, M22 = c, M24 = t.Y, M33 = 1f, M34 = t.Z };
    }

    [Fact]
    public void OrthonormalInverse_008C2BD0_RotatesTheTranslationIn008C26C0Order()
    {
        var m = Rigid(0.7f, new Vector3(3.3f, -7.1f, 11.9f));
        m.M31 = 0.01f; m.M32 = 0.02f;
        var inv = m.OrthonormalInverse();
        Assert.Equal(m.M21, inv.M12);
        Assert.Equal(m.M13, inv.M31);
        Assert.Equal(-((m.M31 * m.M34 + m.M21 * m.M24) + m.M14 * m.M11), inv.M14);
        Assert.Equal(-((m.M32 * m.M34 + m.M12 * m.M14) + m.M22 * m.M24), inv.M24);
        Assert.Equal(-((m.M33 * m.M34 + m.M13 * m.M14) + m.M23 * m.M24), inv.M34);
    }

    [Fact]
    public void MultiplyProjection_008DECC0_MatchesTheProductWithAnAffineFourthRow()
    {
        var a = new Matrix4x4(1.5f, 0.25f, -2f, 3f, 0.5f, 2f, 0.125f, -1f, -0.75f, 1f, 1.25f, 4f, 0.1f, 0.2f, 0.3f, 1f);
        var b = Rigid(0.3f, new Vector3(1f, 2f, 3f));
        var r = EnbTexProjectClass.MultiplyProjection(a, b);
        var bb = new Matrix4x4(b.M11, b.M12, b.M13, b.M14, b.M21, b.M22, b.M23, b.M24, b.M31, b.M32, b.M33, b.M34, 0, 0, 0, 1);
        // System.Numerics multiplies row vectors: (a * b) in retail's row-major layout is Transpose(Transpose(b) * Transpose(a)).
        var expected = Matrix4x4.Transpose(Matrix4x4.Transpose(bb) * Matrix4x4.Transpose(a));
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 4; j++)
                Assert.Equal(expected[i, j], r[i, j], 5);
        Assert.Equal((a.M11 * b.M11 + a.M12 * b.M21) + a.M13 * b.M31, r.M11);
        Assert.Equal(((b.M34 * a.M43 + b.M24 * a.M42) + b.M14 * a.M41) + a.M44, r.M44);
    }

    [Fact]
    public void PreRender_0093E1E0_EasesTheIntensityAndSetsTheEmissive()
    {
        var tp = new EnbTexProjectClass();
        tp.SetTextureSize(64);
        tp.SetIntensity(0.5f, false);
        _dx8.SetSyncTime(1000);
        _dx8.SetSyncTime(1100);
        tp.PreRender(EnbMatrix3D.Identity);
        float step = (float)100u * 0.001f;
        Assert.Equal(1f - step, tp.DesiredIntensity);
        float v = 1f * tp.DesiredIntensity;
        Assert.Equal(new Vector3(1f - v), tp.MaterialPass!.Material!.GetEmissive());
        tp.SetIntensity(0.95f, false);
        tp.PreRender(EnbMatrix3D.Identity);
        Assert.Equal(0.95f, tp.DesiredIntensity);
        tp.SetIntensity(2f, false);
        tp.PreRender(EnbMatrix3D.Identity);
        Assert.Equal(step + 0.95f, tp.DesiredIntensity);
    }

    [Fact]
    public void PreRender_0093E1E0_AdditiveKeepsTheIntensityAndFlagBit0SetsTheMapperType()
    {
        var tp = new EnbTexProjectClass();
        tp.SetTextureSize(32);
        tp.ConfigureAdditive();
        tp.Flags |= 1;
        tp.SetIntensity(0.25f, true);
        tp.PreRender(EnbMatrix3D.Identity);
        Assert.Equal(new Vector3(0.25f), tp.MaterialPass!.Material!.GetEmissive());
        Assert.Equal(1, tp.Mapper!.Type);
        Assert.Equal(3, tp.GradientMapper!.Type);
        Assert.Equal(tp.Mapper.ViewToTexture, tp.GradientMapper.ViewToTexture);
        tp.Flags &= ~1u;
        tp.PreRender(EnbMatrix3D.Identity);
        Assert.Equal(0, tp.Mapper.Type);
    }

    [Fact]
    public void PreRender_0093E1E0_TakesTheSizeFromTheStage0TextureWidth()
    {
        var tp = new EnbTexProjectClass();
        var texture = new EnbTextureClass(_dx8, "a.tga", 0, 0, false) { Width = 128 };
        tp.SetTexture(texture);
        Assert.Equal(0u, tp.Flags >> 20);
        tp.PreRender(EnbMatrix3D.Identity);
        Assert.Equal(128u, tp.Flags >> 20);
        Assert.Equal(0x70u, tp.Flags & 0xFFFFF);
    }

    [Fact]
    public void PreRender_0093E1E0_ProjectsThroughTheInverseTransform()
    {
        var tp = new EnbTexProjectClass();
        tp.SetTextureSize(64);
        tp.Transform = Rigid(0.4f, new Vector3(5f, 6f, 7f));
        tp.Projection = new Matrix4x4(2f, 0, 0, 0, 0, 2f, 0, 0, 0, 0, 1f, -1f, 0, 0, 1f, 0);
        var camera = Rigid(-0.2f, new Vector3(1f, -2f, 3f));
        tp.PreRender(camera);
        var view = EnbMatrix3D.MultiplyTransform(tp.Transform.OrthonormalInverse(), camera);
        Assert.Equal(EnbTexProjectClass.MultiplyProjection(tp.Projection, view), tp.Mapper!.ViewToTexture);
    }

    [Fact]
    public void SetProjection_0097F7A0_0097F810_BuildsTheViewSpaceRows()
    {
        var m = new EnbMatrixMapperClass(0);
        m.SetProjection(Matrix4x4.Identity, 64f);
        float f = (64f - 2f) * 0.5f / 64f;
        var p = m.ViewSpaceProjection;
        Assert.Equal(new Vector4(f, 0, 0, f), new Vector4(p.M11, p.M12, p.M13, p.M14));
        Assert.Equal(new Vector4(0, -f, 0, f), new Vector4(p.M21, p.M22, p.M23, p.M24));
        Assert.Equal(new Vector4(0, 0, 0.5f, 0.5f), new Vector4(p.M31, p.M32, p.M33, p.M34));
        Assert.Equal(new Vector4(0, 0, 0, 1f), new Vector4(p.M41, p.M42, p.M43, p.M44));
        float s = EnbCollisionMath.InvSqrt(1f);
        Assert.Equal(new Vector3(0, 0, s * -1f), m.ViewSpaceDirection);
        m.MapperFlags = 1;
        m.UpdateViewSpace(64f);
        Assert.Equal(new Vector4(0, 0, -0.5f, 0.5f), new Vector4(m.ViewSpaceProjection.M31, m.ViewSpaceProjection.M32,
            m.ViewSpaceProjection.M33, m.ViewSpaceProjection.M34));
    }

    [Fact]
    public void ShadowPreRender_004941A0_TheBlobIsCountedOnceByTheMaterialPass()
    {
        var obj = new EnbRslRenderObjClass(0) { SceneFlags = 0x80 };
        var manager = new EnbTextureProjectorManager();
        var blob = new EnbTextureClass(_dx8, "shadow.tga", 0, 0, false) { Width = 16 };
        manager.ShadowBlobTexture = blob;
        var source = new EnbShadowSource(obj, null, manager);
        var tp = new EnbShadowTexProjectClass(source);
        int before = blob.RefCount;
        tp.PreRender(EnbMatrix3D.Identity);
        Assert.Same(blob, tp.MaterialPass!.Textures[0]);
        Assert.Equal(before + 1, blob.RefCount);
        for (int i = 0; i < 3; i++) tp.PreRender(EnbMatrix3D.Identity);
        Assert.Equal(before + 1, blob.RefCount);
        Assert.Equal(16u, tp.Flags >> 20);
    }

    [Fact]
    public void ShadowPreRender_004941A0_Byte140SkipsToTheBase()
    {
        var obj = new EnbRslRenderObjClass(0);
        var source = new EnbShadowSource(obj, null, new EnbTextureProjectorManager());
        var tp = new EnbShadowTexProjectClass(source);
        tp.SetTextureSize(64);
        tp.Byte140 = true;
        tp.PreRender(EnbMatrix3D.Identity);
        Assert.Null(tp.MaterialPass!.Textures[0]);
    }

    [Fact]
    public void ManagerDestroy_00492020_RemovesAndReleasesEveryProjector()
    {
        var m = new EnbTextureProjectorManager();
        var s = new EnbTexProjectClass();
        var d = new EnbTexProjectClass();
        m.AddStaticProjector(s);
        m.AddDynamicProjector(d);
        var camera = new EnbCameraClass();
        m.Object20 = camera;
        var blob = new EnbTextureClass(_dx8, "shadow.tga", 0, 0, false);
        m.ShadowBlobTexture = blob;
        m.Destroy();
        Assert.Null(m.ShadowBlobTexture);
        Assert.Equal(0, blob.RefCount);
        Assert.Equal(1, s.RefCount);
        Assert.Equal(1, d.RefCount);
        Assert.Null(s.CullLink);
        Assert.Null(d.CullLink);
        Assert.Empty(m.StaticProjectors.Items());
        Assert.Empty(m.DynamicProjectors.Items());
        Assert.Null(m.Object20);
        Assert.Equal(0, camera.RefCount);
        Assert.Empty(m.DynamicSystem!.Cells);
    }
}
