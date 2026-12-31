using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the galaxy map looks at, and from how far (galaxy_map_focal_point.cpp, 0x3C bytes): three of them lie in its scene, at +0x58 where it is, at +0xD0 and +0x94 from
/// where and to where it moves. 007A5F90 is reached by nothing.</summary>
public struct EnbGalaxyMapFocalPoint
{
    /// <summary>00AFDF14: a degree.</summary>
    private const float Degree = 0.01745329238474369f;

    /// <summary>+0..+0x2C: the place and the direction; the third column points back to the camera.</summary>
    public EnbMatrix3D Place00;
    /// <summary>+0x30: how far the camera is.</summary>
    public float Distance30;
    /// <summary>+0x34 and +0x38: how near and how far it may be.</summary>
    public float Nearest34, Farthest38;

    /// <summary>007A5730 (thunk 004156EF; raw): no distance; from 2 to 500.</summary>
    public static readonly EnbGalaxyMapFocalPoint Start = new() { Place00 = EnbMatrix3D.Identity, Nearest34 = 2f, Farthest38 = 500f };

    /// <summary>007A57A0(place, distance) (thunk 0040154B, RET 8; raw): how near and how far it may be stay.</summary>
    public void Set(in EnbMatrix3D place, float distance) => (Place00, Distance30) = (place, distance);

    /// <summary>007A5890(camera) (thunk, RET 4; raw): the camera that far back along the third column (vt+0x50). No camera is reported ("!camera" 00B78CB0, galaxy_map_focal_point.cpp
    /// 00B9E8F4, line 0x55).</summary>
    public readonly void Apply(EnbCameraClass? camera)
    {
        if (camera is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B78CB0, 0x00B9E8F4, 0x55);
            return;
        }
        var m = Place00;
        m.M14 = m.M13 * Distance30 + m.M14;
        m.M24 = m.M23 * Distance30 + m.M24;
        m.M34 = m.M33 * Distance30 + m.M34;
        camera.SetTransform(m);
    }

    /// <summary>007A5980(moved, least, most) (thunk, RET 0xC; raw): the place goes with the mouse, faster from far, along its first two columns, and onto the plane z = 0. No number becomes the
    /// least. Both x and y are held against the most of y, as in retail (it reads +4 twice; the map is as wide as it is high).</summary>
    public void Move(Vector2 moved, Vector2 least, Vector2 most)
    {
        ref var m = ref Place00;
        float back = -(float)(moved.Y * Distance30), along = moved.X * Distance30;
        m.M14 = (float)(back * m.M12 + along * m.M11) + m.M14;
        m.M24 = (float)(along * m.M21 + back * m.M22) + m.M24;
        m.M14 = Hold(m.M14, least.X, most.Y);
        m.M24 = Hold(m.M24, least.Y, most.Y);
        m.M34 = 0f;
    }

    // FCOM, TEST AH,1 (no number too), then TEST AH,0x41
    private static float Hold(float value, float least, float most) => !(value >= least) ? least : value > most ? most : value;

    /// <summary>007A5AA0(turned) (thunk, RET 4; raw): 50 degrees for each 1 of the mouse: around the world's z by x, the place's own first column by y. Then it is brought back: the tilt
    /// (008C2690) to 0..1 by the same turn, the lean (008C26A0) to -1..1 around y (thunk 004163B0 -> 00551270), the heading (008C26B0) to -1..1 around z (thunk 0041886D -> 00577940). The sine and cosine that a turn stores first are rounded, the other of the two is not.</summary>
    public void Turn(Vector2 turned)
    {
        ref var m = ref Place00;
        double angle = (float)((float)(turned.X * 50f) * Degree);
        float cos = (float)Math.Cos(angle);
        double sin = Math.Sin(angle);
        Around(ref m.M11, ref m.M21, cos, sin);
        Around(ref m.M12, ref m.M22, cos, sin);
        Around(ref m.M13, ref m.M23, cos, sin);
        Tilt(ref m, (float)((float)(turned.Y * 50f) * Degree));

        double tilt = Math.Atan2(m.M32, m.M22);
        if (!(tilt >= 0.0)) Tilt(ref m, -tilt);
        else if (tilt > 1.0) Tilt(ref m, (float)(1.0 - tilt));
        double lean = Math.Atan2(m.M13, m.M33);
        if (!(lean >= -1.0)) EnbMatrix3D.ApplyRotationC(ref m, (float)(-lean - 1.0));
        else if (lean > 1.0) EnbMatrix3D.ApplyRotationC(ref m, (float)(1.0 - lean));
        double heading = Math.Atan2(m.M21, m.M11);
        if (!(heading >= -1.0)) EnbMatrix3D.ApplyRotationB(ref m, (float)(-heading - 1.0));
        else if (heading > 1.0) EnbMatrix3D.ApplyRotationB(ref m, (float)(1.0 - heading));
    }

    // 007A5ABF..007A5B29: one column of the first two rows; the cosine is rounded.
    private static void Around(ref float a, ref float b, float cos, double sin)
    {
        float x = a, y = b;
        a = (float)(x * cos) - EnbX87.MulToFloat(y, sin);
        b = EnbX87.MulToFloat(x, sin) + (float)(y * cos);
    }

    // 007A5B3A..007A5BA7 and twice more: the second and third column of each row; the sine is rounded.
    private static void Tilt(ref EnbMatrix3D m, double angle)
    {
        float sin = (float)Math.Sin(angle);
        double cos = Math.Cos(angle);
        TiltRow(ref m.M12, ref m.M13, cos, sin);
        TiltRow(ref m.M22, ref m.M23, cos, sin);
        TiltRow(ref m.M32, ref m.M33, cos, sin);
    }

    private static void TiltRow(ref float a, ref float b, double cos, float sin)
    {
        float y = a, z = b;
        a = EnbX87.MulToFloat(y, cos) + (float)(z * sin);
        b = EnbX87.MulToFloat(z, cos) - (float)(y * sin);
    }

    /// <summary>007A5E10(nearer) (thunk, RET 4; raw): nearer by that part of the distance, at 1 or nearer twice as fast; held between the nearest and the farthest, no number becomes the
    /// nearest.</summary>
    public void Zoom(float nearer)
    {
        float distance = Distance30, slow = distance >= 1f ? distance : 1f;
        float step = (float)((float)((float)(1f / slow) + 1f) * nearer) * distance;
        Distance30 = Hold(distance - step, Nearest34, Farthest38);
    }

    /// <summary>007A5ED0(from, to, part) (thunk, RET 0xC; raw): between the two (<see cref="EnbMatrix3D.Interpolate"/>); how near and how far it may be stay.</summary>
    public void Between(in EnbGalaxyMapFocalPoint from, in EnbGalaxyMapFocalPoint to, float part)
    {
        Place00 = EnbMatrix3D.Interpolate(from.Place00, to.Place00, part);
        Distance30 = (float)((float)(to.Distance30 - from.Distance30) * part) + from.Distance30;
    }
}
