using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The game's textured quad factories on the walled UI element 00976320: 0051A190 and 0051E3D0 are the
/// same code compiled into two source files (only the report's file string 00B76BA0 / 00B76E1C and line 0x53 / 0x7C
/// differ; every call target is the same). They make a quad of the texture's size, centred on the origin, with the
/// texture on pass 0 and the preset shader 00C01180.</summary>
public static class EnbTexturedQuadFactory
{
    /// <summary>The report text "texture" (00B76BE0).</summary>
    public const uint ReportTextTexture = 0x00B76BE0;
    /// <summary>0051A190's report file string.</summary>
    public const uint ReportFile0051A190 = 0x00B76BA0;
    /// <summary>0051E3D0's report file string.</summary>
    public const uint ReportFile0051E3D0 = 0x00B76E1C;
    /// <summary>DAT_00C01180 as its static initializer 0093B2B0 sets it.</summary>
    public const uint PresetShaderC01180 = 0x94037;

    /// <summary>0051A190(texture holder, size): <see cref="Create"/> with its report line 0x53.</summary>
    public static EnbInterfaceElementRenderObj? Create0051A190(EnbTextureClass? texture, in Vector2 size)
        => Create(texture, size, ReportFile0051A190, 0x53);

    /// <summary>0051E3D0(texture holder, size): <see cref="Create"/> with its report line 0x7C.</summary>
    public static EnbInterfaceElementRenderObj? Create0051E3D0(EnbTextureClass? texture, in Vector2 size)
        => Create(texture, size, ReportFile0051E3D0, 0x7C);

    /// <summary>The shared body, in the asm order (__cdecl, the result through the hidden smart-pointer slot). No
    /// texture: ReportFailIfTriggered("texture", file, line) and a null result. Otherwise: a texture not loaded (+0x0C
    /// clear) loads (00949550); a new element 00976320(2, 4) held in the size argument's slot (0051A720 through thunk
    /// 00416CB1: stored without a reference); its pass 0 texture slot 00976D40(texture, 0, 0); the model's pass 0 shader
    /// a copy (00497330 through 00402E05) of 00C01180 (0051A650 through 00410AA0). w = __ftol(size.X * 0.5f) and
    /// h = __ftol(size.Y * 0.5f) (FMUL by the float 00AE7930, __ftol 00A264EC truncates, the low dword kept); +0xE4 and
    /// +0xEC 0; the corners, each through FILD of the negated / plain integer and FSTP dword, vt+0x1D4(x, y, 0), the UV
    /// set 0 entry of the next vertex (0051A4F0 through 0040B5E6, made when missing) and the append 00976010:
    /// (-w, -h) uv (0, 1), (w, -h) uv (1, 1), (-w, h) uv (0, 0), (w, h) uv (1, 0); +0xE4 0. The element goes to the
    /// result with a reference (+4 + 1), and the slot's own is released (+4 - 1, vt+0 at 0): the caller holds the
    /// creator's single reference.</summary>
    public static EnbInterfaceElementRenderObj? Create(EnbTextureClass? texture, in Vector2 size, uint reportFile, int reportLine)
    {
        if (texture is null)
        {
            EnbRetailReport.ReportFailIfTriggered(ReportTextTexture, reportFile, reportLine);
            return null;
        }
        if (!texture.Loaded) texture.LoadForeground();
        var element = new EnbInterfaceElementRenderObj(2, 4);
        element.SetTextureSlot(texture, false, 0);
        EnbInterfaceElementGameHelpers.SetModelShader(element.Model!, PresetShaderC01180, 0);
        int wi = unchecked((int)EnbX87.Ftol(size.X * 0.5f));
        int hi = unchecked((int)EnbX87.Ftol(size.Y * 0.5f));
        element.FieldE4 = 0;
        float negH = unchecked(-hi);
        element.FieldEC = 0;
        float negW = unchecked(-wi);
        element.SetNextVertexPosition(negW, negH, 0f);
        AppendWithUV(element, 0f, 1f);
        float w = wi;
        element.SetNextVertexPosition(w, negH, 0f);
        AppendWithUV(element, 1f, 1f);
        float h = hi;
        element.SetNextVertexPosition(negW, h, 0f);
        AppendWithUV(element, 0f, 0f);
        element.SetNextVertexPosition(w, h, 0f);
        AppendWithUV(element, 1f, 0f);
        element.FieldE4 = 0;
        element.AddRef();
        element.ReleaseRef();
        return element;
    }

    /// <summary>The UV set 0 entry of the next vertex (0051A4F0 with create, the two dwords stored), then 00976010.</summary>
    private static void AppendWithUV(EnbInterfaceElementRenderObj element, float u, float v)
    {
        var uv = EnbInterfaceElementGameHelpers.GetUVArray(element.Model!.Material!, 0, true)!;
        uv[element.FieldE0].X = u;
        uv[element.FieldE0].Y = v;
        element.AppendVertex();
    }
}
