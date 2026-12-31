using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.RetailRender.Tests;

/// <summary>One row of each class of section 1e, and the retail report globals ReportAssertionFailure 0040AA51 /
/// ReportFailIfTriggered 00402C3E.</summary>
[Collection("RetailRenderStatics")] // shares the report global with EnbTextureProjectorTests
public sealed class EnbRetailFaithfulSceneTests
{
    private static List<(uint Tag, uint File, int Line, uint Format, uint Text)> Capture(uint file, Action run)
    {
        var seen = new List<(uint, uint, int, uint, uint)>();
        EnbRetailReport.DiagnosticManager = (channel, tag, f, line, format, text) =>
        {
            if (f == file && channel == 0x00BDA908) lock (seen) seen.Add((tag, f, line, format, text));
        };
        try { run(); }
        finally { EnbRetailReport.DiagnosticManager = null; }
        return seen;
    }

    private sealed class Probe(int classId) : EnbRenderObjClass
    {
        public override int GetNumPolys() => 0;
        public override EnbRenderObjClass Clone() => new Probe(classId);
        public override int GetClassId() => classId;
    }

    [Fact]
    public void TheReportGlobalsLogAndReturn()
    {
        var seen = Capture(0x00ABCDEF, () =>
        {
            EnbRetailReport.ReportAssertionFailure(0x00B6E944, 0x00ABCDEF, 7);
            EnbRetailReport.ReportFailIfTriggered(0x00B7200C, 0x00ABCDEF, 8);
        });
        Assert.Equal([(0x00B750ACu, 0x00ABCDEFu, 7, 0x00B750B8u, 0x00B6E944u), (0x00B750D4u, 0x00ABCDEFu, 8, 0x00B750E0u, 0x00B7200Cu)], seen);
        EnbRetailReport.ReportAssertionFailure(0x00B6E944, 0x00ABCDEF, 9); // no manager: nothing, and on
    }

    [Fact]
    public void IReport_0075F440_TheLandAssertReportsAndGoesOn()
    {
        var scene = new EnbGameScene(true);
        var stranger = new Probe(0x23);
        var seen = Capture(0x00B9B108, () => scene.RemoveRenderObject(stranger));
        Assert.Contains(seen, s => s.Line == 0x6A && s.Text == 0x00B9B0E0 && s.Tag == 0x00B750AC);
        Assert.Null(scene.Land);
    }

    [Fact]
    public void III_004061A4_ASubObjectlessNebulaFaultsAsRetail()
        => Assert.Throws<NullReferenceException>(() => EnbInfluenceRoom.ApplyNebulaMaterial(new TestRenderObjClass(), Vector3.One));

    [Fact]
    public void IUnset_00985840_NoChannelEqualsTheMaximumReadsZero()
    {
        // A NaN channel makes every equality test false; the hue slot local_4c is 0 then and the call goes on.
        var env = new EnbLightEnvironmentClass();
        env.FillIntensity = 1f;
        env.Reset(Vector3.Zero, Vector3.Zero);
        var light = new EnbLightClass(1) { Diffuse = new Vector3(float.NaN, 0.5f, 0.25f), Intensity = 1f };
        light.Transform = EnbMatrix3D.Identity;
        env.AddLight(light);
        Assert.Equal(1, env.Count);
    }

    [Fact]
    public void IFall_008CCBE0_AnAxisPastTheTableGivesAZeroNormal()
    {
        var s = new EnbOBBoxTriSweep { HitAxis = 14, Fraction = 0.5f, HitSide = 1 };
        var result = new EnbCastResultStruct { Fraction = 1f, Normal = Vector3.UnitX };
        Assert.True(EnbCollisionMath.OBBoxTriFinish(ref s, ref result));
        Assert.Equal(0.5f, result.Fraction);
        Assert.Equal(Vector3.Zero, result.Normal);
    }

    [Fact]
    public void IFrame_00493340_TheDepthReturnsToZero()
    {
        var manager = new EnbTextureProjectorManager();
        manager.RebuildStaticShadows(new EnbMultiListClass<EnbShadowSource>());
        manager.RebuildStaticShadows(new EnbMultiListClass<EnbShadowSource>());
        Assert.Equal(0, EnbTextureProjectorManager.RebuildStaticShadowsDepth);
        Assert.False(EnbTextureProjectorManager.RebuildStaticShadowsFrameLive);
    }
}
