using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The line from one system to another (galaxy_map_robj.cpp, 0xFC bytes, vtable 00B05CAC with 00B05C94 at +8 and 00B05C90 at +0x10): the segmented line of W3D, set
/// up from a section of galaxy_map_c.ini, that comes up in a second and can fade again. The loading view and the galaxy map draw it. Type: base +0xE8, +0xFC.</summary>
public sealed class EnbGalaxyLineRenderObj : EnbSegmentedLineClass
{
    /// <summary>00B9EB80: galaxy_map_robj.cpp.</summary>
    private const uint File = 0x00B9EB80;
    /// <summary>Not retail's: more pieces than any map has.</summary>
    private const int MostPieces = 0x1000;

    /// <summary>00BE8720: the most the texture is repeated in one piece, asked of the first line that is made (256 asked for); 0 before.</summary>
    private static float s_mostTile;

    /// <summary>+0xE8..+0xF0: the colour when it is all there.</summary>
    public Vector3 ColourE8;
    /// <summary>+0xF4: it goes instead of coming.</summary>
    public bool FadesOutF4;
    /// <summary>+0xF8: how much of it is there, 0 to 1.</summary>
    public float PartF8;

    /// <summary>007B3F00(ini, section, colour, from, to) (RET 0x14; raw): the section's line (004983A0, scale 1), black at first, from one object to the other. None of the two (00B9EBD8, line
    /// 0x171; 00B80764, line 0x172) and no texture (00B76BE0, line 0x179) are reported: false. The texture goes on along the whole line, so where one piece would repeat it more
    /// often than the renderer does, the line gets twice as many pieces until it fits. (Retail takes a count of both objects and gives it back.)</summary>
    public bool Initialize(EnbRetailIniDocument ini, string section, Vector3 colour, EnbRenderObjClass? from, EnbRenderObjClass? to)
    {
        if (from is null || to is null)
        {
            EnbRetailReport.ReportFailIfTriggered(from is null ? 0x00B9EBD8u : 0x00B80764u, File, from is null ? 0x171 : 0x172);
            return false;
        }
        LoadInto(this, ini, section, 1f, [0f, 0f, 0f]);
        if (LineRenderer.Texture is not { } texture)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76BE0, File, 0x179);
            return false;
        }
        texture.SetMipFilter(0);
        ColourE8 = colour;
        FadesOutF4 = false;
        PartF8 = 0f;
        SetColor(Vector3.Zero);
        float tile = GetTextureTileFactor();
        if (!(s_mostTile < 0f || s_mostTile > 0f))
        {
            SetTextureTileFactor(256f);
            s_mostTile = GetTextureTileFactor();
        }
        Vector3 at = PlaceOf(from), end = PlaceOf(to);
        float z = end.Z - at.Z, y = end.Y - at.Y, x = end.X - at.X;
        float length = MathF.Sqrt((float)((float)((float)(x * x) + (float)(y * y)) + (float)(z * z)));
        int pieces = 1;
        for (tile = length * tile; tile > s_mostTile; tile *= 0.5f)
        {
            pieces += pieces;
            if (pieces <= MostPieces) continue;
            // Not as in retail, which adds points until its memory ends: two places that are no places have no line.
            EnbRetailReport.ReportFailIfTriggered(0x00B80764, File, 0x172);
            return false;
        }
        float part = 1f / pieces;
        var step = new Vector3(part * x, part * y, part * z);
        while (PointLocations.Count != 0) DeletePoint((uint)PointLocations.Count - 1);
        for (; pieces != 0; pieces--)
        {
            AddPoint(at);
            at = new Vector3(step.X + at.X, step.Y + at.Y, step.Z + at.Z);
        }
        AddPoint(end);
        SetTextureTileFactor(tile);
        return true;
    }

    /// <summary>00941E60: the place in the world.</summary>
    internal static Vector3 PlaceOf(EnbRenderObjClass obj)
    {
        obj.ValidateTransform();
        return new Vector3(obj.Transform.M14, obj.Transform.M24, obj.Transform.M34);
    }

    /// <summary>vt+0x24 = 007B43F0(rinfo) (RET 4; raw): a thousandth more or less of it for each millisecond of the frame, from 0 to 1, then the line. One that has gone is not
    /// drawn; one that is all there keeps its colour.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float time = EnbX87.MulToFloat((double)(uint)(dx8.TextureClock - dx8.PreviousTextureClock), 0.001);
        if (FadesOutF4)
        {
            if (!(PartF8 > 0f)) return;
            SetPart(PartF8 - time);
        }
        else if (!(PartF8 >= 1f)) SetPart(time + PartF8);
        base.Render(ref rinfo);
    }

    private void SetPart(float part)
    {
        if (!(part >= 0f)) part = 0f;
        else if (part > 1f) part = 1f;
        PartF8 = part;
        SetColor(new Vector3(ColourE8.X * part, ColourE8.Y * part, ColourE8.Z * part));
    }
}
