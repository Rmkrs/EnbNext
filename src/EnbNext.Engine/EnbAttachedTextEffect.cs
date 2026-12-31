using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A text of the interface that hangs on an object of the world for a while (0xF0 bytes, table 00B001FC, eff_robj.cpp 00B93958): each frame it stands on the screen where
/// the object is, with a shift on the screen and one in the world that grows with the object. Made by the packet 0x64 alone.</summary>
public sealed class EnbAttachedTextEffect : EnbRObjEffect
{
    /// <summary>+0xDC, +0xE0: the shift on the screen, whose half is 1.</summary>
    public readonly Vector2 ScreenShift;
    /// <summary>+0xE4: the shift in the world, in radii of the object.</summary>
    public readonly Vector3 RadiusShift;

    /// <summary>006EF4C0(client, id, start, duration, cycle, robj, shift, radii): 006EEEA0, and the flags 9 to 11 off.</summary>
    public EnbAttachedTextEffect(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime, EnbRenderObjClass? renderObject, Vector2 screenShift,
        Vector3 radiusShift) : base(client, id, startTime, duration, cycleTime, renderObject)
    {
        ScreenShift = screenShift;
        RadiusShift = radiusShift;
        Flags &= ~0xE00u;
    }

    private void ShiftByRadius(EnbClientGameObject source)
    {
        float radius = source.GetDistanceRadius();
        SourceTransform.M14 = radius * RadiusShift.X + SourceTransform.M14;
        SourceTransform.M24 = radius * RadiusShift.Y + SourceTransform.M24;
        SourceTransform.M34 = radius * RadiusShift.Z + SourceTransform.M34;
    }

    /// <summary>vt+0x18 006EF660. It goes into the scene twice, as in retail; the second time changes nothing.</summary>
    protected internal override void Activate()
    {
        base.Activate();                // 006E7850, the materials, the scene: what 006EF200 does
        if (Source is { } source) ShiftByRadius(source);
        RenderObject!.AddToScene(Scene!);
    }

    /// <summary>vt+0x1C 006EF740: behind 006EF250 the place in the picture (00944890). Not in the picture: hidden.</summary>
    protected internal override void Update()
    {
        base.Update();
        if (Camera is not EnbCameraClass camera)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B92E20, 0x00B93958, 0xA1);
            return;
        }
        if (Source is { } source && (Flags >> 7 & 1) != 0) ShiftByRadius(source);
        if (camera.ProjectWorld(out var seen, GetPosition()) != 0)
        {
            RenderObject!.SetHidden(true);
            return;
        }
        RenderObject!.SetTransform(EnbMatrix3D.Identity);
        RenderObject.SetPosition(new Vector3(seen.X + ScreenShift.X, seen.Y + ScreenShift.Y, 0f));
        RenderObject.SetHidden(false);
    }
}
