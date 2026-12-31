using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>The static shadow path 00493620 of the texture projector manager, its StaticShadowTexMgr (00491860, vtable
/// 00AEA68C) with the cache vector (004949D0, 00494B40, 00494AF0 / 004946B0, 00494430) and the cache test 004919B0
/// against 00BE34D4, and the TexProject's ortho fit 0093DB90 / 0093DBF0 and 0093D6B0.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbStaticShadowTexMgrTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbMeshRenderer? _savedRenderer = EnbWW3D.MeshRenderer;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make() };

    public EnbStaticShadowTexMgrTests()
    {
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbWW3D.MeshRenderer = new EnbMeshRenderer(_dx8);
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _saved;
        EnbWW3D.MeshRenderer = _savedRenderer;
    }

    private sealed class BoxObj : EnbRenderObjClass
    {
        public EnbAABoxClass ObjBox;
        public override void GetObjectBox(ref EnbAABoxClass box) => box = ObjBox;
        public override EnbRenderObjClass Clone() => new BoxObj();
        public override int GetClassId() => 0;
    }

    private sealed class NoBoxObj : EnbRenderObjClass
    {
        public override EnbRenderObjClass Clone() => new NoBoxObj();
        public override int GetClassId() => 0;
    }

    [Fact]
    public void MatchCosine_00BE34D4_IsTheFloatCosineOfFiveDegrees()
        => Assert.Equal(0x3F7F069Eu, BitConverter.SingleToUInt32Bits(EnbStaticShadowTexMgr.MatchCosine));

    [Fact]
    public void Vector_Add_GrowsByTheStepAndCountsTheTextures()
    {
        var mgr = new EnbStaticShadowTexMgr();
        var v = mgr.Shadows;
        Assert.Equal((0, 0, 10, true, false), (v.Capacity, v.ActiveCount, v.GrowthStep, v.IsValid, v.IsAllocated));
        var texture = new EnbTextureClass(_dx8, "shadow.tga", 0, 0, false);
        var obj = new NoBoxObj();
        var slot = new EnbStaticShadowTexEntry { TypeId = obj, Orientation = Quaternion.Identity, Texture = texture };
        Assert.True(v.Add(slot));
        Assert.Equal((10, 1, true), (v.Capacity, v.ActiveCount, v.IsAllocated));
        Assert.Equal(2, texture.RefCount);
        Assert.Equal(new Quaternion(0f, 0f, 0f, 1f), v.Data![5].Orientation);
        for (int i = 1; i < 11; i++) Assert.True(v.Add(slot));
        Assert.Equal((20, 11), (v.Capacity, v.ActiveCount));
        Assert.Equal(12, texture.RefCount);
        Assert.True(v.Resize(4));
        Assert.Equal((4, 4), (v.Capacity, v.ActiveCount));
        Assert.Equal(5, texture.RefCount);
        v.Clear();
        Assert.Equal((0, 0, false), (v.Capacity, v.ActiveCount, v.IsAllocated));
        Assert.Null(v.Data);
        Assert.Equal(1, texture.RefCount);
    }

    [Fact]
    public void Peek_004919B0_MatchesTheTypeIdAndAnOrientationWithinFiveDegrees()
    {
        var mgr = new EnbStaticShadowTexMgr();
        var texture = new EnbTextureClass(_dx8, "shadow.tga", 0, 0, false);
        var obj = new NoBoxObj();
        var q = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.5f);
        mgr.Shadows.Add(new EnbStaticShadowTexEntry { TypeId = obj, Orientation = q, Texture = texture });
        Assert.Same(texture, mgr.PeekShadowTexture(obj, q));
        Assert.Same(texture, mgr.PeekShadowTexture(obj, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.55f)));
        Assert.Null(mgr.PeekShadowTexture(obj, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.8f)));
        Assert.Null(mgr.PeekShadowTexture(new NoBoxObj(), q));
        mgr.ReleaseRef();
        Assert.Equal(1, texture.RefCount);
    }

    [Fact]
    public void OrthoFit_0093DB90_NullObjectIsFalseAndAnUnwrittenBoxIsZero()
    {
        var tp = new EnbTexProjectClass();
        Assert.False(tp.ComputeOrthoProjection(null, Vector3.UnitZ, -1f, -1f));
        var expected = new EnbTexProjectClass().ComputeOrthoProjection(default(EnbAABoxClass), EnbMatrix3D.Identity, Vector3.UnitZ, -1f, -1f);
        Assert.Equal(expected, tp.ComputeOrthoProjection(new NoBoxObj { Transform = EnbMatrix3D.Identity }, Vector3.UnitZ, -1f, -1f));
    }

    [Fact]
    public void OrthoFit_0093DBF0_LooksAlongTheDirectionAndFitsTheBox()
    {
        var box = new EnbAABoxClass { Center = Vector3.Zero, Extent = new Vector3(1f, -2f, 3f) };
        var obj = new BoxObj { ObjBox = box, Transform = EnbMatrix3D.Identity };
        var tp = new EnbTexProjectClass();
        var dir = new Vector3(0f, 0f, -1f);
        Assert.True(tp.ComputeOrthoProjection(obj, dir, -1f, -1f));
        float s = MathF.Sqrt(3f * 3f + 2f * 2f + 1f * 1f);
        var look = EnbRingRenderObjClass.ObjLookAt(new Vector3(0f, 0f, s + s), Vector3.Zero);
        Assert.Equal(look, tp.Transform);
        var view = EnbAABoxClass.TransformBoundingBox(EnbMatrix3D.MultiplyTransform(look.OrthonormalInverse(), EnbMatrix3D.Identity), box);
        Assert.Equal(-view.Center.Z, tp.ZNear);
        Assert.Equal((view.Center.Z - ((2f * 0.25f + 2f * 0.34375f) + 3f)) * -2f, tp.ZFar);
        Assert.Equal((view.Center.X - view.Extent.X, view.Extent.X + view.Center.X), (tp.XMin, tp.XMax));
        Assert.Equal((view.Center.Y - view.Extent.Y, view.Extent.Y + view.Center.Y), (tp.YMin, tp.YMax));
        Assert.True(tp.ComputeOrthoProjection(obj, dir, 5f, 7f));
        Assert.Equal((5f - view.Center.Z, 7f - view.Center.Z), (tp.ZNear, tp.ZFar));
    }

    private static EnbShadowSource Source(EnbTextureProjectorManager manager, EnbMatrix3D transform, bool byte09 = false)
    {
        var owner = new EnbRslRenderObjClass(0) { Transform = transform };
        var definition = new EnbShadowDefinition { Byte09 = byte09, Intensity = 0.75f, Float10 = -1f, Float14 = -1f };
        var source = new EnbShadowSource(owner, null, manager) { Definition = definition };
        return source;
    }

    [Fact]
    public void RenderStaticShadow_00493620_ACachedSlotGivesItsTexture()
    {
        var manager = new EnbTextureProjectorManager();
        var texture = new EnbTextureClass(_dx8, "shadow.tga", 0, 0, false);
        var source = Source(manager, EnbMatrix3D.Identity);
        var texmgr = manager.GetStaticShadowTexMgr();
        texmgr.Shadows.Add(new EnbStaticShadowTexEntry { TypeId = source.Owner, Orientation = Quaternion.Identity, Texture = texture });
        texmgr.ReleaseRef();
        _dx8.SetShader(0);
        manager.RenderStaticShadow(source, new Vector3(0f, 0f, -1f));
        Assert.Equal(1, texmgr.RefCount);
        Assert.Equal(1, texmgr.Shadows.ActiveCount);
        Assert.Equal(0u, _dx8.Shader);
        Assert.Null(manager.Object20);
        var project = source.TexProject!;
        Assert.IsNotType<EnbShadowTexProjectClass>(project);
        Assert.Equal(1, project.RefCount);
        Assert.Same(texture, project.MaterialPass!.Textures[0]);
        Assert.Equal((1, 1), (texture.AddressU, texture.AddressV));
        Assert.Equal(0x80u, project.Flags >> 20);
        Assert.Equal(0x90u, project.Flags & 0x90);
        Assert.Equal((0.75f, 0.75f), (project.Intensity, project.DesiredIntensity));

        manager.RenderStaticShadow(source, new Vector3(0f, 0f, -1f));
        Assert.True(project.Freed);
        Assert.Same(texture, source.TexProject!.MaterialPass!.Textures[0]);
        Assert.Equal(1, texmgr.Shadows.ActiveCount);

        source.Owner.Transform = EnbMatrix3D.FromQuaternion(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1f));
        var flat = new EnbShadowSource(source.Owner, null, manager) { Definition = new EnbShadowDefinition { Byte09 = true, Float10 = -1f, Float14 = -1f } };
        manager.RenderStaticShadow(flat, new Vector3(0f, 0f, -1f));
        Assert.Same(texture, flat.TexProject!.MaterialPass!.Textures[0]);
        Assert.Equal(1, texmgr.Shadows.ActiveCount);
    }

    /// <summary>With a render target (00926790) and, without one, with the blob, which the projector manager and the texture table hold.</summary>
    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 2)]
    public void RenderStaticShadow_00493620_AMissReachesTheRenderTargetBoundary(bool offered, int holders)
    {
        _dx8.Caps!.RenderTargetFormats[8] = offered;
        var manager = new EnbTextureProjectorManager();
        var texture = new EnbTextureClass(_dx8, "shadow.tga", 0, 0, false);
        var source = Source(manager, EnbMatrix3D.FromQuaternion(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 1f)));
        var texmgr = manager.GetStaticShadowTexMgr();
        texmgr.Shadows.Add(new EnbStaticShadowTexEntry { TypeId = source.Owner, Orientation = Quaternion.Identity, Texture = texture });
        // the miss goes on to the render target 00926790, which is made
        Assert.Null(Record.Exception(() => manager.RenderStaticShadow(source, new Vector3(0f, 0f, -1f))));
        // The cache and the projector hold it: with them goes all that the miss took.
        var target = texmgr.Shadows.Data![1].Texture!;
        Assert.True(target.RefCount > 1);
        source.ReleaseRef();
        texmgr.Shadows.Clear();
        Assert.Equal(holders, target.RefCount);
        Assert.Equal(offered, manager.ShadowBlobTexture is null);
    }

    [Fact]
    public void RenderStaticShadow_WithoutDefinitionDoesNothing()
    {
        var manager = new EnbTextureProjectorManager();
        var source = new EnbShadowSource(new EnbRslRenderObjClass(0), null, manager);
        manager.RenderStaticShadow(source, Vector3.UnitZ);
        Assert.Null(manager.Object1C);
        Assert.Null(source.TexProject);
    }
}
