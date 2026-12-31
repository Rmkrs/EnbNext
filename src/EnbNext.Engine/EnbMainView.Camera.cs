using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>MainView's camera slot +0x12C (the boot step of SClientInitializeGameplayPresentationSystems
/// 00741180).</summary>
public sealed partial class EnbMainView
{
    /// <summary>MainViewSetCamera 005123C0(camera) (thiscall, RET 4): the old +0x12C, when not null, released (+4 - 1,
    /// vt+0 at zero); +0x12C = camera; a camera that is not null gains a reference (+4 + 1).</summary>
    public void SetCamera(EnbCameraClass? camera)
    {
        Camera?.ReleaseRef();
        Camera = camera;
        camera?.AddRef();
    }

    /// <summary>The camera step of 00741180: a new CameraClass, its clip planes (6.0, 600000.0) (CameraSetClipPlanes
    /// 00945930), MainViewSetCamera 005123C0 on the MainView, then 00741180's own reference released, which leaves the
    /// view's one.</summary>
    public static EnbCameraClass CreateBootCamera(EnbMainView view)
    {
        var camera = new EnbCameraClass();
        camera.SetClipPlanes(6f, 600000f);
        view.SetCamera(camera);
        camera.ReleaseRef();
        return camera;
    }
}
