using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The player's ship in the equipment window (0xB0 bytes, vtable 00AEF058, constructor 00541DE0; ship_equip_pip.cpp): the object that flies in space, drawn by a proxy in a scene of its own under one lamp. The eye looks at its middle; the mouse
/// carries the eye round it as on a ball and brings it nearer or further, between half and twice the size every ship has here, 75. <para>Left out, for that size never changes (0079B6B0 gives a constant): the way of the eye from the size of one ship to
/// that of the next (+0x48..+0xAC, in 00542250), and 00543270 and 00543550, which nothing calls.</para> Managed as its base; counted: the lamp, the proxy. Type: base +0x34, +0xB0.</summary>
public sealed class EnbShipEquipPip : EnbPipScene, IEnbShipEquipPip
{
    /// <summary>00B79614: ship_equip_pip.cpp.</summary>
    private const uint File = 0x00B79614, NoCamera = 0x00B78CB0;
    /// <summary>0079B6B0: 00B053D0, the size of every ship; the first distance is 1.1 times that (00AEF070).</summary>
    private const float Size = 75f, FirstPlace = 82.5f;
    /// <summary>00AEF060: the lamp stands 30 degrees beside the eye and above it.</summary>
    private const double LampAngle = 0.5235987901687622;

    /// <summary>+0x34: the lamp; +0x38: what draws the ship.</summary>
    public EnbLightClass? Light34;
    public EnbProxyRenderObj? Proxy38;
    /// <summary>+0x3C: the mouse when the ship was turned last, -1..1 of the screen.</summary>
    public Vector2 Mouse3C;
    /// <summary>+0x44: how far the eye is.</summary>
    public float Distance44;

    /// <summary>00541DE0(client) (RET 4). (No scene is reported in retail, line 0x60; the base always has one.)</summary>
    public EnbShipEquipPip(IEnbInterfaceClient? client) : base(client)
    {
        Proxy38 = new EnbProxyRenderObj(false);
        Proxy38.AddToScene(Scene08!);
        Light34 = new EnbLightClass(0) { Intensity = 4f };
        Light34.SetForceVisible(true);
        (Light34.AttenuationStart, Light34.AttenuationEnd) = (1e6f, 1e6f);
        (Light34.Ambient, Light34.Specular, Light34.Diffuse) = (Vector3.Zero, Vector3.Zero, new Vector3(0.8f));
        Light34.SetTransform(EnbMatrix3D.Identity);
        Light34.AddToScene(Scene08!);
        Scene08!.SetAmbient(new Vector3(0.2f));
    }

    /// <summary>vt+0 00542150 -&gt; 00542180.</summary>
    public override void Destroy()
    {
        Light34!.RemoveFromScene();
        Proxy38!.RemoveFromScene();
        Proxy38.ReleaseRef();
        Proxy38 = null;
        Light34.ReleaseRef();
        Light34 = null;
        base.Destroy();
    }

    /// <summary>Not in the original client: the camera for a picture of that shape in a window of Next's, which has its own place on the screen.</summary>
    internal void Fit(float width, float height)
    {
        if (Camera0C is not { } camera || !(width > 0f) || !(height > 0f)) return;
        camera.ViewportMin = Vector2.Zero;
        camera.ViewportMax = Vector2.One;
        camera.ProjectionValid = false;
        var half = width > height ? new Vector2(0.5f, 0.5f / width * height) : new Vector2(0.5f / height * width, 0.5f);
        camera.SetProjectionBounds(-half, half);
    }

    /// <summary>00542250(object) (RET 4), once a frame: another ship is seen from the same side as the first one, whatever the player did; the same one stays as it is; none: nothing is drawn.</summary>
    public void SetShip(EnbRenderObjClass? ship)
    {
        if (Proxy38!.Wrapped == ship) return;
        Proxy38.SetWrapped(ship);
        Proxy38.SetTransform(EnbMatrix3D.Identity);
        if (ship is null) return;
        Proxy38.SetPosition(Vector3.Zero);
        var eye = new Vector3(FirstPlace);
        SetEye(EnbRingRenderObjClass.ObjLookAt(eye, Vector3.Zero));
        Distance44 = MathF.Sqrt((float)((float)(eye.Z * eye.Z) + (float)(eye.X * eye.X)) + (float)(eye.Y * eye.Y));
    }

    /// <summary>00543270, and written out in the others: the camera and, turned about its own two axes, the lamp. No camera: reported (line 0x154).</summary>
    private void SetEye(in EnbMatrix3D eye)
    {
        if (Camera0C is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoCamera, File, 0x154);
            return;
        }
        Camera0C.SetTransform(in eye);
        float c = (float)Math.Cos(LampAngle), s = (float)Math.Sin(LampAngle);
        var lamp = eye;
        Vector4 first = new(eye.M11, eye.M12, eye.M13, eye.M14), second = new(eye.M21, eye.M22, eye.M23, eye.M24), third = new(eye.M31, eye.M32, eye.M33, eye.M34);
        var between = third * c + second * s;
        second = second * c - third * s;
        third = between * c - first * s;
        first = between * s + first * c;
        (lamp.M11, lamp.M12, lamp.M13, lamp.M14) = (first.X, first.Y, first.Z, first.W);
        (lamp.M21, lamp.M22, lamp.M23, lamp.M24) = (second.X, second.Y, second.Z, second.W);
        (lamp.M31, lamp.M32, lamp.M33, lamp.M34) = (third.X, third.Y, third.Z, third.W);
        Light34!.SetTransform(in lamp);
    }

    /// <summary>00542A10(mouse, first) (RET 8), with 00543200: the eye goes round the middle as the mouse does on a ball. No camera: reported (line 0xEA).</summary>
    public void Turn(in Vector2 mouse, bool first)
    {
        var from = Mouse3C;
        float up = 1f - mouse.Y;
        Mouse3C = new Vector2((float)(mouse.X + mouse.X) - 1f, (float)(up + up) - 1f);
        if (first) return;
        if (Camera0C is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoCamera, File, 0xEA);
            return;
        }
        Camera0C.ValidateTransform();
        var eye = Camera0C.Transform;
        var by = EnbShipPip.Trackball(from.X, from.Y, Mouse3C.X, Mouse3C.Y, 0.8f);
        var inverse = eye.OrthonormalInverse();
        var middle = new Vector3(inverse.M14, inverse.M24, inverse.M34);
        Translate(ref eye, middle);
        eye = EnbMatrix3D.MultiplyTransform(in eye, EnbMatrix3D.FromQuaternion(by));
        Translate(ref eye, -middle);
        SetEye(in eye);
    }

    private static void Translate(ref EnbMatrix3D m, Vector3 by)
    {
        m.M14 = (float)((float)((float)(by.X * m.M11) + (float)(m.M13 * by.Z)) + (float)(m.M12 * by.Y)) + m.M14;
        m.M24 = (float)((float)((float)(m.M21 * by.X) + (float)(m.M23 * by.Z)) + (float)(m.M22 * by.Y)) + m.M24;
        m.M34 = (float)((float)((float)(m.M31 * by.X) + (float)(m.M33 * by.Z)) + (float)(m.M32 * by.Y)) + m.M34;
    }

    /// <summary>00542EE0(way) (RET 4): further by that part of the size, but not nearer than half of it and not further than twice. No camera: reported (line 0x11A).</summary>
    public void Zoom(float way)
    {
        if (Camera0C is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoCamera, File, 0x11A);
            return;
        }
        Camera0C.ValidateTransform();
        var eye = Camera0C.Transform;
        float to = (float)(Size * way) + Distance44;
        if (!(to >= Size * 0.5f)) to = Size * 0.5f;
        else if (to > Size + Size) to = Size + Size;
        float by = to - Distance44;
        eye.M14 = (float)(eye.M13 * by) + eye.M14;
        eye.M24 = (float)(eye.M23 * by) + eye.M24;
        eye.M34 = (float)(eye.M33 * by) + eye.M34;
        Distance44 = to;
        SetEye(in eye);
    }
}
