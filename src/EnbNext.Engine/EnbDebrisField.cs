using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>DebrisFieldClass (debris.cpp; 0x108 bytes, vtables 00AFE714, 00AFE6FC at +8, 00AFE6F8 at +0x10; 006B8F20..006BBAC0): the specks that pass the ship. Nothing in it moves by itself. For each picture it lays a grid of <see cref="Spacing8C"/>
/// over the room the camera sees, puts one speck into each cell, always at the same place of the same cell, and gives them to a <see cref="EnbPointGroupClass"/> or an <see cref="EnbLineGroupClass"/>, which draws them. <para>Left out, for nothing
/// reaches it: the blending +0xBC, which only the keys of its window change (0053D9F0, that no key leads to) and which therefore stays 2, and with it the way of 006B9BF0 that fades the alpha instead of the colour (006BA88A..006BAB8D) and the shaders
/// 00C01174 and 00C0117C; the assignment 006B9850 (no caller); the scope of the profiler (00C40488).</para> Managed as every render object; its arrays lie on the retail heap.</summary>
public sealed class EnbDebrisField : EnbRenderObjClass
{
    /// <summary>00B921B4: debris.cpp.</summary>
    private const uint File = 0x00B921B4;
    /// <summary>+0xB4: the most specks there are.</summary>
    public const int Capacity = 10000;
    /// <summary>00C010F8 (0093B2D0) and 00C01184 (0093B350): added to the picture, and laid over it.</summary>
    private const uint Added = EnbPointGroupClass.PresetShaderC010F8, Laid = 0xD80BB;
    private const int FadeSteps = 0x200;

    /// <summary>+0x8C the side of a cell, +0x90 the size of a speck, +0x94 and +0x98 the distances between which they are seen; the nearest grows with the camera's near plane, and the farthest then with it.</summary>
    public readonly float Spacing8C, Size90;
    public float Nearest94 { get; private set; }
    public float Farthest98 { get; private set; }
    /// <summary>+0x9C: the colour; +0xAC and +0xB0: how much of the way at the far and at the near end they take to come and go; +0xB8: added to the picture.</summary>
    public readonly Vector4 Colour9C;
    public readonly float FadeInAC, FadeOutB0;
    public readonly bool AdditiveB8;
    /// <summary>+0xC8: how bright they are, 1 from the constructor (0053E030).</summary>
    public float BrightnessC8 = 1f;
    /// <summary>+0xF4: how far a line is drawn behind the place where the wind has blown it.</summary>
    public readonly float BlurTimeF4;
    /// <summary>+0x104: 0 triangles, 1 squares, 2 lines, 3 lines with three sides; another one is reported and draws nothing.</summary>
    public readonly int Primitive104;

    /// <summary>+0xC0 or +0xC4: what draws them.</summary>
    public EnbPointGroupClass? PointsC0 { get; private set; }
    public EnbLineGroupClass? LinesC4 { get; private set; }
    private EnbShareBuffer<Vector3> _placesCC, _tailsDC;
    private EnbShareBuffer<Vector4> _coloursD0, _tailColoursE0;
    private EnbShareBuffer<byte> _picturesD8;
    private EnbShareBuffer<float> _picturesE4;
    /// <summary>+0xD4: how many there are in the last picture.</summary>
    public int CountD4 { get; private set; }
    /// <summary>+0xE8: the last step of the wind; +0xF8: how far it has blown them.</summary>
    public Vector3 StepE8 { get; private set; }
    public Vector3 WindF8 { get; private set; }

    /// <summary>What the last picture was made of, for the tests: +0xCC, +0xD0, +0xD8, +0xDC, +0xE0, +0xE4.</summary>
    internal ReadOnlySpan<Vector3> Places => _placesCC.Span[..CountD4];
    internal ReadOnlySpan<Vector4> Colours => _coloursD0.Span[..CountD4];
    internal ReadOnlySpan<byte> Pictures => _picturesD8.IsNull ? default : _picturesD8.Span[..CountD4];
    internal ReadOnlySpan<Vector3> Tails => _tailsDC.IsNull ? default : _tailsDC.Span[..CountD4];
    internal ReadOnlySpan<Vector4> TailColours => _tailColoursE0.IsNull ? default : _tailColoursE0.Span[..CountD4];
    internal ReadOnlySpan<float> LinePictures => _picturesE4.IsNull ? default : _picturesE4.Span[..CountD4];

    /// <summary>006B8F20 (RET 0x3C). The texture is counted.</summary>
    public EnbDebrisField(float spacing, float size, float nearest, float farthest, Vector4 colour, bool additive, EnbTextureClass? texture, float fadeIn, float fadeOut, int primitive, byte rowsLog2, float blurTime)
    {
        (Spacing8C, Size90, Nearest94, Farthest98, Colour9C) = (spacing, size, nearest, farthest, colour);
        (FadeInAC, FadeOutB0, AdditiveB8, BlurTimeF4, Primitive104) = (fadeIn, fadeOut, additive, blurTime, primitive);
        switch (primitive)
        {
            case 0:
            case 1:
                PointsC0 = new EnbPointGroupClass();
                if (texture is not null) PointsC0.SetTexture(texture);
                PointsC0.SetFrameLog2Width(rowsLog2);
                PointsC0.SetPointMode(primitive);
                _picturesD8 = EnbShareBuffer<byte>.Make(Capacity);
                break;
            case 2:
            case 3:
                LinesC4 = new EnbLineGroupClass();
                if (texture is not null) LinesC4.SetTexture(texture);
                LinesC4.SetMode(primitive - 2);
                _tailsDC = EnbShareBuffer<Vector3>.Make(Capacity);
                _picturesE4 = EnbShareBuffer<float>.Make(Capacity);
                break;
            default:
                EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, 0x73);
                break;
        }
        // 006BB470: how they are blended. What is laid over the picture and drawn as a line has an end that is not seen.
        uint shader = AdditiveB8 ? Added : Laid;
        if (!AdditiveB8 && LinesC4 is not null) _tailColoursE0 = EnbShareBuffer<Vector4>.Make(Capacity);
        if (PointsC0 is not null) PointsC0.SetShader(shader);
        else LinesC4?.SetShader(shader);
        _placesCC = EnbShareBuffer<Vector3>.Make(Capacity);
        _coloursD0 = EnbShareBuffer<Vector4>.Make(Capacity);
        Bits |= EnbRenderObjBits.ForceVisible;
    }

    // 006B96A0: the numbers alone, and then it is reported that nobody has written the rest.
    private EnbDebrisField(EnbDebrisField source)
    {
        (Spacing8C, Size90, Nearest94, Farthest98, Colour9C) = (source.Spacing8C, source.Size90, source.Nearest94, source.Farthest98, source.Colour9C);
        (FadeInAC, FadeOutB0, AdditiveB8, Primitive104) = (source.FadeInAC, source.FadeOutB0, source.AdditiveB8, source.Primitive104);
        (BrightnessC8, WindF8) = (source.BrightnessC8, source.WindF8);
        EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, 0xA1);
    }

    /// <summary>vt+8 006B9B70.</summary>
    public override EnbRenderObjClass Clone() => new EnbDebrisField(this);

    /// <summary>vt+0xC 006B9620.</summary>
    public override int GetClassId() => 0x10006;

    /// <summary>vt+4 006B9670, the destructor 006B9990.</summary>
    protected override void Destruct()
    {
        PointsC0?.ScalarDeletingDestructor(1);
        PointsC0 = null;
        LinesC4?.ScalarDeletingDestructor(1);
        LinesC4 = null;
        EnbShareBuffer.Release(ref _placesCC);
        EnbShareBuffer.Release(ref _coloursD0);
        EnbShareBuffer.Release(ref _picturesD8);
        EnbShareBuffer.Release(ref _tailsDC);
        EnbShareBuffer.Release(ref _tailColoursE0);
        EnbShareBuffer.Release(ref _picturesE4);
        CountD4 = 0;
        base.Destruct();
    }

    /// <summary>vt+0x20 006B9640: the triangles of the last picture (009548D0, 0097C1B0).</summary>
    public override int GetNumPolys() => PointsC0 is { } points ? points.GetNumPolys() : LinesC4!.GetNumPolys();

    /// <summary>006BB640(wind) (RET 4; raw): how far the wind has blown them by now; the step from the last time, unless that was no wind at all.</summary>
    public void Move(Vector3 wind)
    {
        var was = WindF8;
        double x = was.X, y = was.Y, z = was.Z; // the unit has room for a square that is too small for a float
        if (z * z + y * y + x * x > 0.0) StepE8 = new Vector3(was.X - wind.X, was.Y - wind.Y, was.Z - wind.Z);
        WindF8 = wind;
    }

    /// <summary>vt+0x24 DebrisFieldClass::Render 006B9BF0(rinfo) (RET 4). With the list of the static sort it goes there. <para>Retail makes a copy of the camera (0x384 bytes), moves it by the wind and lets it go at the end. Of that copy
    /// only its transform and the box of a view volume count, so they are worked out here, on the stack.</para></summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        int level = 0;
        if (!(EnbWW3D.MeshRenderer?.TriangleSorting ?? false))
        {
            if (PointsC0 is { } p) level = EnbSphereRenderObjClass.StaticSortLevel(p.Shader);
            else if (LinesC4 is { } l) level = EnbSphereRenderObjClass.StaticSortLevel(l.Shader);
        }
        if (EnbWW3D.StaticSortAdmissionEnabled && level != 0)
        {
            EnbWW3D.StaticSortList!.Add(this, (uint)level);
            return;
        }

        var camera = rinfo.Camera;
        var transform = camera.Transform;
        (transform.M14, transform.M24, transform.M34) = (transform.M14 + WindF8.X, transform.M24 + WindF8.Y, transform.M34 + WindF8.Z);

        // None nearer than the corner of the near plane.
        camera.GetClipPlanes(out float near, out _);
        float corner = (float)(near / Math.Cos(camera.GetHorizontalFieldOfView() * 0.5f)) + Size90; // 00AE7930
        if (!(Nearest94 >= corner))
        {
            Nearest94 = corner;
            if (!(Farthest98 > corner)) Farthest98 = corner * 1.1f; // 00AEEB50
        }
        CountD4 = 0;
        PointsC0?.SetDefaultSize(Size90);
        if (PointsC0 is null) LinesC4?.SetDefaultSize(Size90);

        // The cells round what is seen between the two distances.
        camera.GetProjectionBounds(out var planeMin, out var planeMax);
        EnbFrustumClass.BoxOf(in transform, planeMin, planeMax, Nearest94, Farthest98, out var least, out var most);
        float cells = (float)(1.0 / Spacing8C); // 00AE9AA0
        float endX = most.X + Size90, endY = most.Y + Size90, endZ = most.Z + Size90;
        double beginX = Math.Floor(cells * (least.X - Size90)), beginY = Math.Floor(cells * (least.Y - Size90)), beginZ = Math.Floor(cells * (least.Z - Size90));
        int x0 = (int)EnbX87.Ftol(beginX), y0 = (int)EnbX87.Ftol(beginY), z0 = (int)EnbX87.Ftol(beginZ);
        var first = new Vector3((float)beginX * Spacing8C, (float)beginY * Spacing8C, (float)beginZ * Spacing8C);
        int x1 = (int)EnbX87.Ftol(Math.Ceiling(cells * endX)), y1 = (int)EnbX87.Ftol(Math.Ceiling(cells * endY)), z1 = (int)EnbX87.Ftol(Math.Ceiling(cells * endZ));

        // Their places are those before the camera.
        var view = transform.OrthonormalInverse();
        float atX = view.M13 * first.Z + view.M12 * first.Y + view.M11 * first.X + view.M14;
        float atY = view.M23 * first.Z + view.M22 * first.Y + view.M21 * first.X + view.M24;
        float atZ = view.M33 * first.Z + view.M32 * first.Y + view.M31 * first.X + view.M34;
        var alongX = view.RotateVector(new Vector3(Spacing8C, 0f, 0f));
        var alongY = view.RotateVector(new Vector3(0f, Spacing8C, 0f));
        var alongZ = view.RotateVector(new Vector3(0f, 0f, Spacing8C));
        Span<Vector3> inCell = stackalloc Vector3[8];
        for (int i = 0; i < 8; i++) inCell[i] = view.RotateVector(new Vector3(Spacing8C * s_inCell[i * 3], Spacing8C * s_inCell[i * 3 + 1], Spacing8C * s_inCell[i * 3 + 2]));

        Span<float> fade = stackalloc float[FadeSteps];
        float perFarthest = 1f / Farthest98, scale = perFarthest * perFarthest;
        MakeFade(fade, perFarthest * Nearest94);

        float rows = y1 - y0, columns = z1 - z0;
        var backY = alongY * rows;
        var backZ = alongZ * columns;
        var places = _placesCC.Span;
        var colours = _coloursD0.Span;
        int count = 0;
        for (int x = x0; x < x1; x++)
        {
            for (int y = y0; y < y1; y++)
            {
                int xy = y ^ x;
                for (int z = z0; z < z1; z++)
                {
                    int cell = z ^ xy;
                    ref var from = ref inCell[((((cell >> 3) & 0x38) ^ (cell & 0x38)) >> 3) ^ (cell & 7)];
                    var at = new Vector3(atX + from.X, atY + from.Y, atZ + from.Z);
                    places[count] = at;
                    float distance = (at.X * at.X + at.Y * at.Y + at.Z * at.Z) * scale;
                    if (distance < 1f)
                    {
                        float bright = fade[(int)EnbX87.Ftol(Math.Floor(distance * 512f))]; // 00AFE938
                        colours[count] = new Vector4(bright * Colour9C.X, bright * Colour9C.Y, bright * Colour9C.Z, Colour9C.W);
                        byte picture = Pictures00B92080[(((((cell >> 16) & 0xFF) << 8) ^ (cell & 0xFF00)) >> 8) ^ (cell & 0xFF)];
                        if (!_picturesD8.IsNull) _picturesD8[count] = picture;
                        if (!_picturesE4.IsNull) _picturesE4[count] = picture * s_perByte;
                        if (++count >= Capacity) (x, y, z) = (x1, y1, z1);
                    }
                    (atX, atY, atZ) = (alongZ.X + atX, alongZ.Y + atY, alongZ.Z + atZ);
                }
                (atX, atY, atZ) = (alongY.X + (atX - backZ.X), alongY.Y + (atY - backZ.Y), alongY.Z + (atZ - backZ.Z));
            }
            (atX, atY, atZ) = (alongX.X + (atX - backY.X), alongX.Y + (atY - backY.Y), alongX.Z + (atZ - backY.Z));
        }
        CountD4 = count;
        if (LinesC4 is not null) MakeTails(in view);

        var identity = EnbMatrix3D.Identity; // 00BE6758
        if (PointsC0 is { } points)
        {
            points.SetArrays(_placesCC, _coloursD0, default, default, _picturesD8, _picturesD8, CountD4, 0, 0, 0, 0);
            points.Render(ref rinfo, in identity);
        }
        else if (LinesC4 is { } lines)
        {
            lines.SetArrays(_placesCC, _tailsDC, _coloursD0, _tailColoursE0, default, default, _picturesE4, CountD4);
            lines.Render(ref rinfo, in identity);
        }
    }

    // 006BA38B..006BA477 (raw): how bright a speck is, by the square of its distance in 512 steps: nothing before the nearest, then coming, and going at the far end.
    private void MakeFade(Span<float> fade, float nearest)
    {
        float seen = 1f - nearest;
        float comes = seen * FadeOutB0, goes = (1f - FadeInAC) * seen;
        float whole = comes + nearest, going = 1f - goes;
        float perComes = 1f / comes, perGoes = 1f / goes;
        float square = 0f;
        for (int i = 0; i < fade.Length; i++)
        {
            float distance = MathF.Sqrt(square);
            if (!(distance >= nearest)) fade[i] = 0f;
            else if (!(distance >= whole)) fade[i] = (distance - nearest) * BrightnessC8 * perComes;
            else if (!(distance >= going)) fade[i] = BrightnessC8;
            else fade[i] = (1f - (distance - going) * perGoes) * BrightnessC8;
            square += 0.001953125f; // 00AFE93C
        }
    }

    // 006BAB92..006BADA0 (raw): the other end of each line, the way of the wind's last step.
    private void MakeTails(in EnbMatrix3D view)
    {
        if (_tailColoursE0.IsNull) LinesC4!.SetField48([0, 0, 0, 0]);
        var step = StepE8;
        float x = view.M11 * step.X + view.M13 * step.Z + view.M12 * step.Y;
        float y = view.M23 * step.Z + view.M22 * step.Y + view.M21 * step.X;
        float z = view.M33 * step.Z + view.M32 * step.Y + view.M31 * step.X;
        float square = x * x + z * z + y * y;
        if (square is < 0f or > 0f)
        {
            float length = EnbCollisionMath.InvSqrt(square);
            (x, y, z) = (length * x, y * length, length * z);
        }
        (x, y, z) = (BlurTimeF4 * x, y * BlurTimeF4, z * BlurTimeF4);
        var places = _placesCC.Span;
        var tails = _tailsDC.Span;
        for (int i = 0; i < CountD4; i++) tails[i] = new Vector3(x + places[i].X, y + places[i].Y, z + places[i].Z);
        if (_tailColoursE0.IsNull) return;
        var colours = _coloursD0.Span;
        var ends = _tailColoursE0.Span;
        for (int i = 0; i < CountD4; i++) ends[i] = colours[i] with { W = 0f };
    }

    /// <summary>00AFE934 (3B808081).</summary>
    private static readonly float s_perByte = BitConverter.UInt32BitsToSingle(0x3B808081);

    // 00BE66F8 (006BA216..006BA305): where the speck stands in its cell, for eight kinds of cells.
    private static readonly float[] s_inCell = [.. new uint[]
    {
        0x3ECCCCCD, 0x3F11EB85, 0x3F0F5C29, 0x3F147AE1, 0x3F11EB85, 0x3ED1EB85,
        0x3E8F5C29, 0x3E800000, 0x3E8A3D71, 0x3E851EB8, 0x3E800000, 0x3F3AE148,
        0x3E8F5C29, 0x3F333333, 0x3E851EB8, 0x3F35C28F, 0x3F3851EC, 0x3F400000,
        0x3F400000, 0x3E99999A, 0x3E851EB8, 0x3F333333, 0x3E800000, 0x3F3AE148,
    }.Select(BitConverter.UInt32BitsToSingle)];

    // 00B92080: which picture of the texture a cell has, each number once.
    private static ReadOnlySpan<byte> Pictures00B92080 =>
    [
        0x18, 0xBB, 0x5D, 0xD6, 0x1D, 0x9C, 0xD0, 0xAF, 0xDD, 0x76, 0x0C, 0x17, 0xC7, 0x9F, 0x0E, 0x7C, 0xEE, 0x66, 0x08, 0x54, 0xBC, 0xA3, 0x9A, 0xEF, 0x84, 0x06, 0xC1, 0x95, 0x39, 0x4C, 0xB9, 0xB4,
        0x99, 0xB5, 0xC8, 0xC9, 0x62, 0x93, 0x97, 0x81, 0x25, 0xBD, 0x40, 0xF2, 0x6B, 0xF0, 0x1A, 0x1C, 0x15, 0xE8, 0xF5, 0x4E, 0x80, 0x7A, 0x9D, 0xDE, 0xD2, 0x0D, 0x4A, 0xBE, 0x85, 0x09, 0xFE, 0xEC,
        0xB3, 0x37, 0x07, 0xAB, 0x27, 0x12, 0x04, 0xD7, 0x65, 0x3D, 0x55, 0x64, 0x88, 0x56, 0x00, 0xF7, 0x8F, 0x2B, 0x44, 0xE4, 0x77, 0xEB, 0xED, 0x78, 0x6A, 0xF1, 0x3B, 0xCC, 0x79, 0x87, 0x8D, 0x74,
        0x47, 0x8E, 0x53, 0xD1, 0xBA, 0xE5, 0x19, 0x57, 0xB7, 0xC0, 0xB6, 0x14, 0x46, 0x63, 0xFA, 0x6E, 0x49, 0x0F, 0xE1, 0x24, 0xB8, 0x73, 0x83, 0xC4, 0x5E, 0x94, 0x31, 0x50, 0x1E, 0x71, 0x3E, 0x1F,
        0xCD, 0xA1, 0x4F, 0x82, 0x61, 0x70, 0x20, 0xCA, 0x6C, 0x48, 0xFC, 0x68, 0xDC, 0x60, 0xA8, 0x72, 0x7F, 0x9B, 0x3F, 0x2E, 0x45, 0xA4, 0xD5, 0xD8, 0x41, 0xFF, 0x6D, 0xDF, 0x36, 0x75, 0xD9, 0xAC,
        0x3A, 0x8A, 0x67, 0x91, 0x5C, 0x59, 0xFB, 0x10, 0xA7, 0x4D, 0xA0, 0xE3, 0x2F, 0x2A, 0x2D, 0xC6, 0xF4, 0xE6, 0x51, 0x01, 0xE2, 0xD4, 0x0A, 0xE0, 0x96, 0x30, 0x89, 0x5A, 0x21, 0x2C, 0xE9, 0x5B,
        0x11, 0xA5, 0x98, 0x38, 0x03, 0x35, 0xCB, 0xAD, 0x23, 0x7E, 0xDB, 0x52, 0x6F, 0x4B, 0x42, 0x92, 0xDA, 0x0B, 0x58, 0xF8, 0xB1, 0xB0, 0xAE, 0xB2, 0x32, 0x90, 0xA6, 0xC2, 0x69, 0xF6, 0x29, 0x1B,
        0xAA, 0xC5, 0x02, 0x7D, 0x33, 0xBF, 0xA2, 0x26, 0x28, 0x05, 0x5F, 0x34, 0xF9, 0x86, 0x43, 0xE7, 0x3C, 0xCF, 0xFD, 0x7B, 0xD3, 0xEA, 0x9E, 0x16, 0xA9, 0x22, 0xCE, 0x13, 0xC3, 0xF3, 0x8C, 0x8B,
    ];
}
