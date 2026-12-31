using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>PIPScene (0x34 bytes, vtable 00B0665C with the destructor alone; pip_scene.cpp 007BA9C0..007BB140): a scene of its own with its own camera in a part of a window. <see
/// cref="Configure"/> says where on the screen, <see cref="Show"/> gives it to the window's view, which draws it in the layer of the window that is the sort list's then (<see
/// cref="EnbLocalInterfaceSort"/>). The galaxy map, the star map, the ship's equipment and the avatar's picture stand on it. 007BB000 is reached by nothing. <para>Managed: made with its
/// window; counted: the scene and the camera. Type: +0x34.</para></summary>
public class EnbPipScene : IEnbPipScene
{
    /// <summary>00B9F038: pip_scene.cpp.</summary>
    private const uint File = 0x00B9F038;
    /// <summary>00AF1560 and 00AF155C.</summary>
    private const float PartOfWidth = 1f / 640f, PartOfHeight = 1f / 480f;

    private EnbPipPlace _place14;

    /// <summary>+4: the client.</summary>
    public IEnbInterfaceClient? Client04 { get; }
    /// <summary>+8: the scene, counted.</summary>
    public EnbSimpleSceneClass? Scene08;
    /// <summary>+0xC: its camera, counted.</summary>
    public EnbCameraClass? Camera0C;
    /// <summary>+0x10: the view that draws it now, not counted.</summary>
    public EnbUiView? View10;
    /// <summary>+0x14..+0x28: where it is on the 640 x 480 screen.</summary>
    public ref readonly EnbPipPlace Place14 => ref _place14;
    /// <summary>+0x2C: its middle.</summary>
    public Vector2 Middle2C;

    /// <summary>ConstructStarMapSceneViewBase 007BA9C0(client) (RET 4; raw): a scene without fog and without a light of its own, and a camera.</summary>
    public EnbPipScene(IEnbInterfaceClient? client)
    {
        Client04 = client;
        Scene08 = new EnbSimpleSceneClass();
        Scene08.SetFogEnable(false);
        Scene08.SetAmbient(Vector3.Zero);
        Camera0C = new EnbCameraClass();
    }

    /// <summary>vt+0 007BABE0 -&gt; 007BAC10, the destructor: out of its view, then the camera and the scene. A derived class frees its own parts first.</summary>
    public virtual void Destroy()
    {
        Hide();
        Camera0C?.ReleaseRef();
        Camera0C = null;
        Scene08?.ReleaseRef();
        Scene08 = null;
    }

    /// <summary>StarMapSceneViewConfigureViewport 007BACD0(object, by its bones) (thunk, RET 8; raw): it lies where the object is: from its bone "tl" (00B8000C) to "br" (00B8001C), or its
    /// box. The camera gets that part of the screen, and a picture that is 1 wide on the longer side. No object ("!vp" 00B7D8BC, line 0x71), no width (00B9F024, lines 0x80 and 0x8E) and no
    /// height (00B9F010, lines 0x83 and 0x91) are reported, false.</summary>
    public bool Configure(EnbRenderObjClass? place, bool byBones)
    {
        if (place is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7D8BC, File, 0x71);
            return false;
        }
        ref var at = ref _place14;
        if (byBones)
        {
            var topLeft = place.GetBoneTransform("tl");
            var bottomRight = place.GetBoneTransform("br");
            (at.Left14, at.Bottom18, at.Right1C, at.Top20) = (topLeft.M14, bottomRight.M24, bottomRight.M14, topLeft.M24);
            at.Width24 = at.Right1C - at.Left14;
            if (IsNone(at.Width24)) return Refuse(0x00B9F024, 0x80);
            at.Height28 = at.Top20 - at.Bottom18;
            if (IsNone(at.Height28)) return Refuse(0x00B9F010, 0x83);
            Middle2C = new Vector2((float)(at.Width24 * 0.5f) + at.Left14, (float)(at.Height28 * 0.5f) + at.Bottom18);
        }
        else
        {
            var box = place.GetBoundingBox();
            at.Width24 = box.Extent.X + box.Extent.X;
            if (IsNone(at.Width24)) return Refuse(0x00B9F024, 0x8E);
            at.Height28 = box.Extent.Y + box.Extent.Y;
            if (IsNone(at.Height28)) return Refuse(0x00B9F010, 0x91);
            Middle2C = new Vector2(box.Center.X, box.Center.Y);
            (at.Left14, at.Bottom18) = (Middle2C.X - box.Extent.X, Middle2C.Y - box.Extent.Y);
            (at.Right1C, at.Top20) = (box.Extent.X + Middle2C.X, box.Extent.Y + Middle2C.Y);
        }
        return ShowPlace();
    }

    /// <summary>Not in the original client: the same for a place that is known: its edges.</summary>
    protected bool ConfigureTo(in EnbPipPlace place)
    {
        ref var at = ref _place14;
        at = place;
        (at.Width24, at.Height28) = (at.Right1C - at.Left14, at.Top20 - at.Bottom18);
        if (!(at.Width24 > 0f) || !(at.Height28 > 0f)) return false;
        Middle2C = new Vector2(at.Width24 * 0.5f + at.Left14, at.Height28 * 0.5f + at.Bottom18);
        return ShowPlace();
    }

    // The end of 007BACD0: the part of the screen and what is seen there.
    private bool ShowPlace()
    {
        ref var at = ref _place14;
        if (Camera0C is not { } camera) return false;
        float left = (float)(at.Left14 + 320f) * PartOfWidth, top = (float)(240f - at.Top20) * PartOfHeight;
        camera.ViewportMin = new Vector2(left, top);
        camera.ViewportMax = new Vector2((float)(at.Width24 * PartOfWidth) + left, (float)(at.Height28 * PartOfHeight) + top);
        camera.ProjectionValid = false;
        var half = at.Width24 > at.Height28 ? new Vector2(0.5f, (float)(0.5f / at.Width24) * at.Height28) : new Vector2((float)(0.5f / at.Height28) * at.Width24, 0.5f);
        camera.SetProjectionBounds(-half, half);
        return true;
    }

    // FCOMP 0, TEST AH,0x40: no number counts as none.
    private static bool IsNone(float size) => size == 0f || float.IsNaN(size);

    private static bool Refuse(uint message, int line)
    {
        EnbRetailReport.ReportFailIfTriggered(message, File, line);
        return false;
    }

    /// <summary>007BB080(view, polygons, level) (thunk, RET 0xC; raw): this view draws it from now on, with so many polygons, behind the objects of the window on lower levels. No view: reported
    /// ("!view" 00B8A79C, line 0xC3), false; else true, also when the view's list refuses it (there is no window then).</summary>
    public bool Show(EnbUiView? view, int polygons, uint level)
    {
        Hide();
        if (view is null) return Refuse(0x00B8A79C, 0xC3);
        View10 = view;
        view.AddPipScene(Scene08, Camera0C, polygons, level);
        return true;
    }

    /// <summary>007BB110 (thunk; raw): its view draws it no more; false when none did.</summary>
    public bool Hide()
    {
        if (View10 is not { } view) return false;
        view.RemovePipScene(Scene08);
        View10 = null;
        return true;
    }
}
