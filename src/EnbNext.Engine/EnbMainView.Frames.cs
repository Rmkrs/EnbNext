using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>MainView's mode frames (the camera field of view 00945970 / 00945990): space 0050E090, gas giant
/// 0050DB20 and planet 0050E6E0, each thiscall(znear, zfar) (RET 8; the clip planes of the game scene pass)
/// returning WW3DBeginRender's result when it is not 0, else 0. The profiler scopes (DAT_00C40488) are not
/// ported.</summary>
public sealed partial class EnbMainView
{
    /// <summary>DAT_00AECEE8: the +0x114 pass's +0xBC / +0xC0 (1.0, 1.0).</summary>
    public static readonly float DepthAECEE8 = Bits(0x3F800000);
    /// <summary>DAT_00AECEF8: the planet fog quad's +0xBC / +0xC0 (0.96).</summary>
    public static readonly float DepthAECEF8 = Bits(0x3F75C28F);
    /// <summary>DAT_00AECF40 / DAT_00AECF3C: scene +0x114's clip planes (50.0, 150.0).</summary>
    public static readonly float ZNearAECF40 = Bits(0x42480000), ZFarAECF3C = Bits(0x43160000);
    /// <summary>DAT_00AED028: the planet frame draws +0x114 only while the fog colour's squared length is below it
    /// (0.3).</summary>
    public static readonly float FogLimitAED028 = Bits(0x3E99999A);

    /// <summary>byte +0x130: the mode frames draw scene +0x114 when it is set (its writer is outside this trace).</summary>
    public bool Byte130;

    /// <summary>The part all three frames share (0050E13F..0050E30C in the space frame, the same code in the other two):
    /// RendererSetActiveScene 0096BF80(+0x124); Clear 0096F060; the clip planes saved; clip (00AECF38, 00AECF34) and
    /// +0x110 vt+0x64 (CheckVisibility) with the camera; clip (00AECF40, 00AECF3C) and +0x114 vt+0x64; the clip planes
    /// restored; +0x1C vt+0x64(+0x20), +0x24 vt+0x64(+0x28); t0 = the total cost 00C0754C, Clear again; the clip planes
    /// saved; the world clip (znear', zfar'); +0x11C vt+0x64; clip (znear, zfar) and the game scene +0x10C vt+0x64; the clip
    /// planes restored. znear' and zfar' in the asm order (0050E249..0050E2B2): th = (float)tan(hfov 00945970 * 0.5
    /// (00AE7930)), tv = tan(vfov 00945990 * 0.5) kept on the stack (FPTAN: Math.Tan as the double stand-in), s = (tv * tv
    /// + th * th) + 1.0 (00AE7240), r = FSQRT(s), znear' = +0x140 +0x50 * (1.0 / r); zfar' = +0x140 +0x54. Retail's two
    /// ReportFailIfTriggered branches before them (lines 0x1BF / 0x1C0) test the addresses of two locals, never null, and
    /// are not ported.</summary>
    private (float ZNear, float ZFar, float T0) FramePrelude(EnbCameraClass camera, float znear, float zfar)
    {
        EnbDazzleLayer.SetActive(DazzleLayer);
        EnbPredictiveLodOptimizer.Clear();
        camera.GetClipPlanes(out float savedNear, out float savedFar);
        camera.SetClipPlanes(ZNearAECF38, ZFarAECF34);
        Scene110!.CheckVisibility(camera);
        camera.SetClipPlanes(ZNearAECF40, ZFarAECF3C);
        Scene114!.CheckVisibility(camera);
        camera.SetClipPlanes(savedNear, savedFar);
        View1C!.Scene.CheckVisibility(Camera20!);
        Scene24!.CheckVisibility(Camera28!);
        float t0 = EnbPredictiveLodOptimizer.TotalCost;
        EnbPredictiveLodOptimizer.Clear();
        camera.GetClipPlanes(out savedNear, out savedFar);
        var orbitals = OrbitalManager!;
        float th = (float)Math.Tan(camera.GetHorizontalFieldOfView() * Bits(0x3F000000));
        double tv = Math.Tan(camera.GetVerticalFieldOfView() * Bits(0x3F000000));
        float tv2 = (float)(tv * tv);
        float s = tv2 + th * th;
        s += YAE7240;
        float r = MathF.Sqrt(s);
        float inv = YAE7240 / r;
        float worldNear = orbitals.MinDistance * inv;
        float worldFar = orbitals.MaxDistance;
        camera.SetClipPlanes(worldNear, worldFar);
        Scene11C!.CheckVisibility(camera);
        camera.SetClipPlanes(znear, zfar);
        GameScene!.CheckVisibility(camera);
        camera.SetClipPlanes(savedNear, savedFar);
        return (worldNear, worldFar, t0);
    }

    /// <summary>The budget each frame gives Optimize_LODs 0096F180: FILD the polygon budget, FSUB t0 (24-bit; the budgets
    /// are 8000 .. 40000, exact in float), and 0 unless above 0.0 (00AE7244; TEST AH,0x41, unordered included).</summary>
    private static void OptimizeLods(int polygonBudget, float t0)
    {
        float budget = polygonBudget - t0;
        if (!(budget > 0f)) budget = 0f;
        EnbPredictiveLodOptimizer.Optimize(budget);
    }

    /// <summary>The +0x114 pass the frames draw inline with +0x130 set: clip planes and +0xBC / +0xC0 saved (planet: the
    /// range through 0050E6A0), +0xBC / +0xC0 = (00AECEE8, 00AECEE8), clip (00AECF40, 00AECF3C), WW3DRenderScene(+0x114,
    /// camera, no clears, (0, 0, 0)), the clip planes then the range restored.</summary>
    private void RenderScene114Pass(EnbCameraClass camera)
    {
        var pass = BeginPass(camera, (DepthAECEE8, DepthAECEE8), ZNearAECF40, ZFarAECF3C);
        EnbWW3D.RenderScene(Scene114!, camera, false, false, Vector3.Zero);
        pass.End();
    }

    private EnbCameraClass FrameCamera(string frame)
        => Camera!;

    /// <summary>The space frame 0050E090(znear, zfar): Update 0050F1B0(camera, 0); WW3DBeginRender(client +0x10FA, clear z,
    /// (0, 0, 0), no callback), a non-zero result returned; the prelude; Optimize_LODs(+0x78 - t0). With +0x10FA: the +0x114
    /// pass (with +0x130), SharedWorldPass 0050CE00(znear', zfar'), SharedScenePass 0050D060; without: 0050D060, the
    /// +0x114 pass (with +0x130; the range read through 0050E6A0), 0050CE00. Then 0050D310(znear, zfar), 0050D430(znear',
    /// zfar'), BoundSceneObjects 0050D520 and WW3DEndRender(1).</summary>
    public int RenderSpaceFrame(float znear, float zfar)
    {
        var camera = FrameCamera("0050E090");
        Update(camera, false);
        int result = EnbWW3D.BeginRender(FrameClient.Byte10FA, true, Vector3.Zero, null);
        if (result != 0) return result;
        var (worldNear, worldFar, t0) = FramePrelude(camera, znear, zfar);
        OptimizeLods(AppliedSpacePoly, t0);
        if (FrameClient.Byte10FA)
        {
            if (Byte130) RenderScene114Pass(camera);
            RenderSharedWorldPass(worldNear, worldFar);
            RenderSharedScenePass();
        }
        else
        {
            RenderSharedScenePass();
            if (Byte130) RenderScene114Pass(camera);
            RenderSharedWorldPass(worldNear, worldFar);
        }
        RenderGameScenePass(znear, zfar);
        RenderDazzlePass(worldNear, worldFar);
        RenderBoundSceneObjects();
        EnbWW3D.EndRender(true);
        return 0;
    }

    /// <summary>The gas giant frame 0050DB20(znear, zfar): Update 0050F1B0(camera, 0); WW3DBeginRender(no target clear,
    /// clear z, (0, 0, 0), no callback), a non-zero result returned; the prelude; Optimize_LODs(+0x78 - t0);
    /// SharedWorldPass 0050CE00(znear', zfar'), SharedScenePass 0050D060; then inline the code of 0050D310(znear, zfar)
    /// (the game scene at (00AECF28, 00AECF24)) and of 0050D430(znear', zfar') (the dazzle layer 0096EB60 at (00AECEEC,
    /// 00AECEEC)), each in the same save / set / restore order; BoundSceneObjects 0050D520 and WW3DEndRender(1).</summary>
    public int RenderGasGiantFrame(float znear, float zfar)
    {
        var camera = FrameCamera("0050DB20");
        Update(camera, false);
        int result = EnbWW3D.BeginRender(false, true, Vector3.Zero, null);
        if (result != 0) return result;
        var (worldNear, worldFar, t0) = FramePrelude(camera, znear, zfar);
        OptimizeLods(AppliedSpacePoly, t0);
        RenderSharedWorldPass(worldNear, worldFar);
        RenderSharedScenePass();
        RenderGameScenePass(znear, zfar);
        RenderDazzlePass(worldNear, worldFar);
        RenderBoundSceneObjects();
        EnbWW3D.EndRender(true);
        return 0;
    }

    /// <summary>The planet frame 0050E6E0(znear, zfar): the camera translation (00941E60); with a land +0x13C: under sea =
    /// land +0xE8 (HASSEA) and SEA_LEVEL +0x160 above the camera z (FCOMP, TEST AH,0x41), then Update 0050F1B0(camera,
    /// under sea); without a land no Update. WW3DBeginRender(client +0x10FA == 0, clear z, (0, 0, 0), no callback), a
    /// non-zero result returned; the prelude; Optimize_LODs(+0x70 - t0). With +0x10FA and not under sea:
    /// SharedScenePass 0050D060, the +0x114 pass (with +0x130), SharedWorldPass 0050CE00(znear', zfar'). Without +0x10FA:
    /// the +0x114 pass when the fog colour +0x16C's squared length ((x * x + y * y) + z * z) is not at least 0.3
    /// (00AED028; TEST AH,1, unordered included), not under sea and +0x130; 0050CE00(znear', zfar'); not under sea: the
    /// clip planes and the range (0050E6A0) saved, +0xBC / +0xC0 = (00AECEF8, 00AECEF8), clip (0, 1.0), the tinted quad
    /// 00510D40(+0x16C), restored, then 0050D060. Then 0050D310(znear, zfar), 0050D430(znear', zfar'), BoundSceneObjects
    /// 0050D520 and WW3DEndRender(1).</summary>
    public int RenderPlanetFrame(float znear, float zfar)
    {
        var camera = FrameCamera("0050E6E0");
        Vector3 eye = Translation(camera);
        bool underSea = false;
        if (Land is { } land)
        {
            underSea = land.HasSea && land.SeaLevel > eye.Z;
            Update(camera, underSea);
        }
        bool byte10FA = FrameClient.Byte10FA;
        int result = EnbWW3D.BeginRender(!byte10FA, true, Vector3.Zero, null);
        if (result != 0) return result;
        var (worldNear, worldFar, t0) = FramePrelude(camera, znear, zfar);
        OptimizeLods(AppliedLandPoly, t0);
        if (FrameClient.Byte10FA)
        {
            if (!underSea)
            {
                RenderSharedScenePass();
                if (Byte130) RenderScene114Pass(camera);
                RenderSharedWorldPass(worldNear, worldFar);
            }
        }
        else
        {
            Vector3 fog = FogColor16C;
            float fog2 = (fog.X * fog.X + fog.Y * fog.Y) + fog.Z * fog.Z;
            if (!(fog2 >= FogLimitAED028) && !underSea && Byte130) RenderScene114Pass(camera);
            RenderSharedWorldPass(worldNear, worldFar);
            if (!underSea)
            {
                var pass = BeginPass(camera, (DepthAECEF8, DepthAECEF8), 0f, YAE7240);
                RenderTintQuad(fog);
                pass.End();
                RenderSharedScenePass();
            }
        }
        RenderGameScenePass(znear, zfar);
        RenderDazzlePass(worldNear, worldFar);
        RenderBoundSceneObjects();
        EnbWW3D.EndRender(true);
        return 0;
    }
}
