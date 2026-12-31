using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbTextureProjectorTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;

    public EnbTextureProjectorTests()
        => EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    [Fact]
    public void Constructor_00491DD0()
    {
        var m = new EnbTextureProjectorManager();
        Assert.Equal(0.75f, m.Float14);
        Assert.Equal(1f, m.Float40);
        Assert.NotNull(m.StaticSystem);
        Assert.NotNull(m.DynamicSystem);
        Assert.Empty(m.StaticProjectors.Items());
        Assert.Empty(m.DynamicProjectors.Items());
    }

    [Fact]
    public void StaticRegistration_004926C0_00492780_CountsAndCulls()
    {
        var m = new EnbTextureProjectorManager();
        var tp = new EnbTexProjectClass();
        m.AddStaticProjector(tp);
        Assert.True(tp.RefCount >= 2);
        Assert.Same(m.StaticSystem, tp.CullLink!.System);
        Assert.Contains(tp, m.StaticProjectors.Items());
        m.RemoveStaticProjector(tp);
        Assert.Equal(1, tp.RefCount);
        Assert.Empty(m.StaticProjectors.Items());
    }

    /// <summary>The report lines of the projector manager's file 00B721EC (ReportAssertionFailure, "G_ASSERT").</summary>
    private static List<(int Line, uint Text)> Reports(Action run)
    {
        var seen = new List<(int, uint)>();
        EnbRetailReport.DiagnosticManager = (channel, tag, file, line, format, text) =>
        {
            if (file == 0x00B721EC && tag == 0x00B750AC) lock (seen) seen.Add((line, text));
        };
        try { run(); }
        finally { EnbRetailReport.DiagnosticManager = null; }
        return seen;
    }

    [Fact]
    public void RemoveStatic_00492780_ASystemMismatchReports0x14CAndGoesOn()
    {
        var m = new EnbTextureProjectorManager();
        var tp = new EnbTexProjectClass();
        m.AddStaticProjector(tp);
        Assert.Empty(Reports(() => { }));
        tp.CullLink!.System = m.DynamicSystem; // 008C8E60 now gives another system
        var seen = Reports(() => m.RemoveStaticProjector(tp));
        Assert.Equal([(0x14C, 0x00B72294u)], seen);
        Assert.Equal(1, tp.RefCount);
        Assert.Null(tp.CullLink);
        Assert.Empty(m.StaticProjectors.Items());
    }

    [Fact]
    public void RemoveStatic_00492780_ANullProjectorReports0x14BThenFaultsInTheLinkRead()
    {
        var m = new EnbTextureProjectorManager();
        var seen = Reports(() => Assert.Throws<NullReferenceException>(() => m.RemoveStaticProjector(null!)));
        Assert.Equal([(0x14B, 0x00B722E0u)], seen);
    }

    [Fact]
    public void RemoveDynamic_00492900_ASystemMismatchReports0x15EAndGoesOn()
    {
        var m = new EnbTextureProjectorManager();
        var tp = new EnbTexProjectClass();
        m.AddDynamicProjector(tp);
        tp.CullLink!.System = m.StaticSystem;
        var seen = Reports(() => m.RemoveDynamicProjector(tp));
        Assert.Equal([(0x15E, 0x00B72324u)], seen);
        Assert.Equal(1, tp.RefCount);
        Assert.Empty(m.DynamicProjectors.Items());
        seen = Reports(() => Assert.Throws<NullReferenceException>(() => m.RemoveDynamicProjector(null!)));
        Assert.Equal([(0x15D, 0x00B722E0u)], seen);
    }

    [Fact]
    public void DynamicRegistration_00492840_00492900_CountsAndCulls()
    {
        var m = new EnbTextureProjectorManager();
        var tp = new EnbTexProjectClass();
        m.AddDynamicProjector(tp);
        Assert.True(tp.RefCount >= 2);
        Assert.Same(m.DynamicSystem, tp.CullLink!.System);
        m.RemoveDynamicProjector(tp);
        Assert.Equal(1, tp.RefCount);
        Assert.Empty(m.DynamicProjectors.Items());
    }

    [Fact]
    public void Hook_00462530_NeedsTheCullObject()
    {
        var obj = new EnbRslRenderObjClass(0);
        // 0x506 and 0xCF report and go on; 0045DC80 then writes through the null cullable, as retail faults.
        Assert.Throws<NullReferenceException>(() => obj.CreateProjectionTarget(null));
        var cull = new EnbRenderObjCullable(obj);
        obj.CullObject = cull;
        obj.CreateProjectionTarget(null);
        var first = obj.ProjectionTarget!;
        Assert.Same(first, cull.ProjectionTarget);
        obj.CreateProjectionTarget(null);
        Assert.True(first.Freed);
        Assert.NotSame(first, obj.ProjectionTarget);
    }

    [Fact]
    public void Hook_00462470_ReplacesTheShadowSource()
    {
        var obj = new EnbRslRenderObjClass(0);
        obj.CreateShadowSource(null, null);
        var first = obj.ShadowSource!;
        obj.CreateShadowSource(null, null);
        Assert.True(first.Freed);
        Assert.Same(obj, obj.ShadowSource!.Owner);
    }

    [Fact]
    public void PushPop_0045DFC0_0045E030_PushesPassesThenReleasesProjectors()
    {
        var obj = new EnbRslRenderObjClass(0);
        var target = new EnbProjectionTarget(obj, new EnbRenderObjCullable(obj), null);
        var a = new EnbTexProjectClass();
        var b = new EnbTexProjectClass();
        target.AddProjector(a);
        target.AddProjector(b);
        var rinfo = new EnbRenderInfoClass(new EnbCameraClass());
        target.PushProjectors(ref rinfo);
        Assert.Equal(2, rinfo.PassCount);
        target.PopProjectors(ref rinfo);
        Assert.Equal(0, rinfo.PassCount);
        Assert.Empty(target.Projectors.Items());
        Assert.Equal(1, a.RefCount);
        Assert.Equal(1, b.RefCount);
    }

    [Fact]
    public void ApplyProjectors_00492C70_NothingWithoutSystemsOrProjectors()
    {
        var m = new EnbTextureProjectorManager { StaticProjectorsEnabled = true, DynamicProjectorsEnabled = true };
        var camera = new EnbCameraClass();
        m.ApplyProjectors(camera, null, null, null, null);
        m.ApplyProjectors(camera, new(), new(), new EnbAABTreeCullSystem(), new EnbGridCullSystem());
        Assert.Null(m.StaticSystem!.GetFirstCollectedObject());
    }

    [Fact]
    public void ShadowTexProject_VtSlot1C_00494410_IsTheSourcesObject()
    {
        var obj = new EnbRslRenderObjClass(0);
        var source = new EnbShadowSource(obj, null, null);
        Assert.Same(obj, new EnbShadowTexProjectClass(source).GetOwnerObject());
        Assert.Null(new EnbTexProjectClass().GetOwnerObject());
    }
}
