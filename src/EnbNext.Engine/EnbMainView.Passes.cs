using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>MainView's four scene passes (the camera calls 00945930 / 00945950): each saves the camera clip planes
/// (00945950) and its +0xBC / +0xC0 depth range, sets them, renders one scene and puts them back.</summary>
public sealed partial class EnbMainView
{
    private static float Bits(uint value) => BitConverter.UInt32BitsToSingle(value);

    /// <summary>The depth-range dwords at 00AECEEC..00AECF28 (client.exe values).</summary>
    public static readonly float DepthAECEEC = Bits(0x3F800000), DepthAECEF0 = Bits(0x3F800000), DepthAECEF4 = Bits(0x3F75C28F),
        DepthAECEFC = Bits(0x3F75C28F), DepthAECF00 = Bits(0x3F733333), DepthAECF04 = Bits(0x3F800000),
        DepthAECF08 = Bits(0x3F800000), DepthAECF0C = Bits(0x3F800000), DepthAECF10 = Bits(0x3F733333),
        DepthAECF14 = Bits(0x3F800000), DepthAECF18 = Bits(0x3F79999A), DepthAECF1C = Bits(0x3F79999A),
        DepthAECF20 = Bits(0x3F733333), DepthAECF24 = Bits(0x3F733333), DepthAECF28 = Bits(0x00000000);
    /// <summary>DAT_00AECF38 / DAT_00AECF34: the +0x110 clip planes (20.0, 100000.0).</summary>
    public static readonly float ZNearAECF38 = Bits(0x41A00000), ZFarAECF34 = Bits(0x47C35000);

    // MainView +0x4C is read and called through without a test (retail's client is always the sclient).
    private IEnbMainViewFrameClient FrameClient => (IEnbMainViewFrameClient)Client!;

    /// <summary>The frame of every pass: the clip planes and +0xBC / +0xC0 saved, the depth range (when given) and the clip
    /// planes set; behind the draw <see cref="PassFrame.End"/> restores the clip planes and the range in that order.</summary>
    private static PassFrame BeginPass(EnbCameraClass camera, (float Min, float Max)? range, float znear, float zfar)
    {
        camera.GetClipPlanes(out float near, out float far);
        var saved = new PassFrame(camera, near, far, camera.DepthMin, camera.DepthMax);
        if (range is { } r)
        {
            camera.DepthMin = r.Min;
            camera.DepthMax = r.Max;
        }
        camera.SetClipPlanes(znear, zfar);
        return saved;
    }

    private readonly ref struct PassFrame(EnbCameraClass camera, float near, float far, float min, float max)
    {
        public void End()
        {
            camera.SetClipPlanes(near, far);
            camera.DepthMin = min;
            camera.DepthMax = max;
        }
    }

    /// <summary>MainViewRenderSharedScenePass 0050D060: by the client mode (+0x136C) +0xBC / +0xC0 = mode 0, or mode 1
    /// with +0x10FA: (00AECF08, 00AECF04); mode 1: (00AECF00, 00AECEFC); mode 5: (00AECF20, 00AECF1C); any other mode
    /// keeps them. Clip (00AECF38, 00AECF34); WW3DRenderScene(+0x110, camera +0x12C, no clears, (0, 0, 0)).</summary>
    public void RenderSharedScenePass()
    {
        var camera = Camera!;
        var client = FrameClient;
        int mode = client.Mode;
        (float, float)? range = mode == 0 || (mode == 1 && client.Byte10FA) ? (DepthAECF08, DepthAECF04)
            : mode == 1 ? (DepthAECF00, DepthAECEFC)
            : mode == 5 ? (DepthAECF20, DepthAECF1C)
            : null;
        var pass = BeginPass(camera, range, ZNearAECF38, ZFarAECF34);
        EnbWW3D.RenderScene(Scene110!, camera, false, false, Vector3.Zero);
        pass.End();
    }

    /// <summary>MainViewRenderSharedWorldPass 0050CE00(znear, zfar): by the client mode +0xBC / +0xC0 = 0: (00AECF10,
    /// 00AECF0C); 1: (00AECEF4, 00AECEF0); 5: (00AECF18, 00AECF14); others keep them. Clip (znear, zfar);
    /// WW3DRenderScene(+0x11C, camera +0x12C, no clears).</summary>
    public void RenderSharedWorldPass(float znear, float zfar)
    {
        var camera = Camera!;
        int mode = FrameClient.Mode;
        (float, float)? range = mode switch
        {
            0 => (DepthAECF10, DepthAECF0C),
            1 => (DepthAECEF4, DepthAECEF0),
            5 => (DepthAECF18, DepthAECF14),
            _ => null,
        };
        var pass = BeginPass(camera, range, znear, zfar);
        EnbWW3D.RenderScene(Scene11C!, camera, false, false, Vector3.Zero);
        pass.End();
    }

    /// <summary>0050D310(znear, zfar) (thunk 00416C0C): +0xBC / +0xC0 = (00AECF28, 00AECF24) = (0.0, 0.95); clip (znear,
    /// zfar); WW3DRenderScene(the game scene +0x10C, camera +0x12C, no clears).</summary>
    public void RenderGameScenePass(float znear, float zfar)
    {
        var camera = Camera!;
        var pass = BeginPass(camera, (DepthAECF28, DepthAECF24), znear, zfar);
        EnbWW3D.RenderScene(GameScene!, camera, false, false, Vector3.Zero);
        pass.End();
    }

    /// <summary>0050D430(znear, zfar) (thunk 0040B811): +0xBC / +0xC0 = (00AECEEC, 00AECEEC) = (1.0, 1.0); clip (znear,
    /// zfar); the dazzle layer +0x124 drawn by 0096EB60 with camera +0x12C.</summary>
    public void RenderDazzlePass(float znear, float zfar)
    {
        var camera = Camera!;
        var pass = BeginPass(camera, (DepthAECEEC, DepthAECEEC), znear, zfar);
        EnbDazzleRender.RenderLayer(DazzleLayer!, camera);
        pass.End();
    }
}
