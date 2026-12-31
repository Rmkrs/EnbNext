using System.Globalization;
using EnbNext.Assets;

namespace EnbNext.RetailRender;

/// <summary>The sclient's environment map manager, sclient +0x1338 (0x24 bytes, made by the sclient constructor 007405E0
/// line 175): +0x00 the vector's allocator byte, +0x04 / +0x08 / +0x0C the grid entries (begin, end, capacity; 0x14 bytes
/// each: a string +0x00..+0x0C, its text at +0x04, and a SurfaceClass +0x10), +0x10 the reflection axis (2 from the
/// constructor), +0x14 the ini document (IniDocumentCtor: empty). EnvironmentMapLoadConfig 00760360 fills it from
/// "envmaps.ini" (00741180); EnvironmentMapBuildReflectionTextures 0041390D (body 00760770) builds the grid textures of a
/// sector's environment (00745000); 00741BB0 destroys it.</summary>
public sealed class EnbEnvironmentMap
{
    /// <summary>One 0x14-byte grid entry: the BaseTexture name (+0x00) and its level-0 surface (+0x10, one reference).</summary>
    public sealed class GridEntry
    {
        public string Name = "";
        public EnbSurfaceClass Surface;
    }

    /// <summary>+0x00..+0x0C: the std::vector of the grid entries (one put at the end by 00761540). The entries are objects
    /// here, so a new block takes them over where retail copies each and destroys the old one.</summary>
    public readonly EnbStdVector<GridEntry> Entries = new();
    /// <summary>+0x10: the axis of the last built environment: 0 X, 1 Y, 2 any other (the constructor's 2).</summary>
    public int Axis = 2;
    /// <summary>+0x14: the ini document (the empty one IniDocumentCtor makes until the file is loaded).</summary>
    public EnbRetailIniDocument Ini = EnbRetailIniDocument.Parse("");
    /// <summary>IsIniDocumentLoaded 009C7B10 of +0x14: a file was read into it.</summary>
    public bool IniLoaded;
    /// <summary>ReportFailIfTriggered 00402C3E(text, the file 00B9B1D4, line): the text's address and the line, as the
    /// port reports them (retail goes on after it, as here).</summary>
    public Action<uint, int>? ReportFailIfTriggered = static (text, line) => EnbRetailReport.ReportFailIfTriggered(text, 0x00B9B1D4, line);

    private void Fail(uint text, int line) => ReportFailIfTriggered?.Invoke(text, line);

    /// <summary>The entry's +0x10 assignment as 00760360 makes it: the new value's count + 1, the old value's count - 1,
    /// the new value stored, then the attaching local (00761510 / 006BCF40: no AddRef) released.</summary>
    private static void AssignSurface(GridEntry entry, EnbSurfaceClass surface)
    {
        if (!surface.IsNull) surface.AddRef();
        if (!entry.Surface.IsNull) entry.Surface.ReleaseRef();
        entry.Surface = surface;
        if (!surface.IsNull) surface.ReleaseRef();
    }

    /// <summary>EnvironmentMapLoadConfig 00760360(name) (thiscall, RET 4): no name or an empty one -&gt;
    /// ReportFailIfTriggered(00B9B198, line 9) and nothing more; a loaded document (009C7B10) -&gt; nothing; else
    /// IniDocumentLoadFile 009C82E0(name), then for i = 0, 1, ... while the section "PROCTEX-%02d" (00B9B188) exists
    /// (FindIniSectionByName 009C8DD0): an empty entry put at the end (00761540, its local string released); its name =
    /// IniGetString(section, "BaseTexture", "missing_texture.tga", 0xFF); a new TextureClass 0094B3D0(name, no full path,
    /// mip 0, format 0, compression 1); not loaded (+0x0C) -&gt; 00949550; the entry's surface = its level 0 (0094BB50);
    /// none -&gt; ReportFailIfTriggered(00B9B138, line 0x2A) and the entry's surface = a 32 x 32 SurfaceClass (0094D590) of
    /// 009689A0(1, 1); then the texture released.</summary>
    public void LoadConfig(IEnbFileFactory files, EnbDX8Wrapper dx8, string? name)
    {
        if (string.IsNullOrEmpty(name))
        {
            Fail(0x00B9B198, 9);
            return;
        }
        if (IniLoaded) return;
        if (EnbRenderStateListStore.ReadIni(files, name) is { } document)
        {
            Ini = document;
            IniLoaded = true;
        }
        for (int i = 0; Ini.TryGetSection(Section(i), out _); i++)
        {
            string section = Section(i);
            var entry = new GridEntry();
            Entries.PushBack(entry);
            entry.Name = EnbRetailIni.GetString(Ini, section, "BaseTexture", "missing_texture.tga", 0xFF);
            var texture = new EnbTextureClass(dx8, entry.Name, 0, 0, true);
            if (!texture.Loaded) texture.LoadForeground();
            AssignSurface(entry, texture.GetSurfaceLevel(0));
            if (entry.Surface.IsNull)
            {
                Fail(0x00B9B138, 0x2A);
                AssignSurface(entry, EnbSurfaceClass.Create(dx8, 0x20, 0x20, dx8.ChooseTextureFormat(1, true)));
            }
            texture.ReleaseRef();
        }
    }

    private static string Section(int i) => "PROCTEX-" + i.ToString("D2", CultureInfo.InvariantCulture);

    /// <summary>EnvironmentMapBuildReflectionTextures 0041390D (body 00760770; thiscall, RET 8)(id, flag): the texture
    /// name = IniGetString("BACK-%i" of id, "Texture", "", 0xFE), else that of "BACK-DEFAULT"; neither -&gt;
    /// ReportFailIfTriggered(00B9B404, 0x38) and nothing more. The axis letter IniGetString("BACK-%i", "Axis", "Z", 2): X
    /// / x -&gt; +0x10 = 0, Y / y -&gt; 1, any other 2. The reflection texture = Get_Texture (DAT_00BFAEE0 vt+0x30)(name,
    /// 0, 0, 1) (not loaded -&gt; 00949550), its level 0 surface (0094BB50; none -&gt; ReportFailIfTriggered(00B9B3E4,
    /// 0x5C), both released, nothing more); its description (0094D720: width, height); a width x height format-1
    /// SurfaceClass (0094D590) copied from it (0094DD30(0, 0, 0, 0, width, height)), and a width / 2 x height / 2 one
    /// (SHR) loaded from it (0094DEC0(0, 0, w / 2, h / 2, 0, 0, w, h)); the first's pixels (0094DBB0, no flip) must be
    /// width x height x 3 (else 00B9B378, 0x6C), the second's width / 2 x height / 2 x 3 (signed halves; else 00B9B300,
    /// 0x6F), each failure freeing the buffers and releasing the surfaces and textures. Then per grid entry <see
    /// cref="BuildGridTexture"/>; then the two buffers freed and the half surface, the full surface, the reflection
    /// surface and the reflection texture released.</summary>
    public void BuildReflectionTextures(EnbDX8Wrapper dx8, EnbW3DAssetManager assets, int id, byte flag)
    {
        string section = "BACK-" + id.ToString(CultureInfo.InvariantCulture);
        string name = EnbRetailIni.GetString(Ini, section, "Texture", "", 0xFE);
        if (name.Length == 0)
        {
            name = EnbRetailIni.GetString(Ini, "BACK-DEFAULT", "Texture", "", 0xFE);
            if (name.Length == 0)
            {
                Fail(0x00B9B404, 0x38);
                return;
            }
        }
        string axis = EnbRetailIni.GetString(Ini, section, "Axis", "Z", 2);
        Axis = axis.Length == 0 ? 2 : axis[0] switch
        {
            'X' or 'x' => 0,
            'Y' or 'y' => 1,
            _ => 2,
        };
        var reflection = assets.GetTexture(name, 0, 0, true);
        if (!reflection!.Loaded) reflection.LoadForeground();
        var reflectionSurface = reflection.GetSurfaceLevel(0);
        if (reflectionSurface.IsNull)
        {
            Fail(0x00B9B3E4, 0x5C);
            reflection.ReleaseRef();
            return;
        }
        var (_, width, height) = reflectionSurface.GetDescription();
        var full = EnbSurfaceClass.Create(dx8, width, height, 1);
        full.Copy(dx8, 0, 0, 0, 0, width, height, reflectionSurface);
        int halfWidth = (int)((uint)width >> 1), halfHeight = (int)((uint)height >> 1);
        var half = EnbSurfaceClass.Create(dx8, halfWidth, halfHeight, 1);
        half.LoadStretched(0, 0, halfWidth, halfHeight, 0, 0, width, height, reflectionSurface);
        var fullPixels = full.ReadPixels(out int w, out int h, out int n, false);
        if (w != width || h != height || n != 3)
        {
            Fail(0x00B9B378, 0x6C);
            fullPixels?.Free();
            Release(half, full, reflectionSurface, reflection);
            return;
        }
        var halfPixels = half.ReadPixels(out w, out h, out n, false);
        if (w != width / 2 || h != height / 2 || n != 3)
        {
            Fail(0x00B9B300, 0x6F);
            halfPixels?.Free();
            fullPixels?.Free();
            Release(half, full, reflectionSurface, reflection);
            return;
        }
        foreach (var entry in Entries.AsSpan()) BuildGridTexture(dx8, assets, entry, width, height, flag,
            fullPixels is null ? default : fullPixels.GetSpan(), halfPixels is null ? default : halfPixels.GetSpan());
        halfPixels?.Free();
        fullPixels?.Free();
        Release(half, full, reflectionSurface, reflection);
    }

    private static void Release(EnbSurfaceClass half, EnbSurfaceClass full, EnbSurfaceClass reflectionSurface, EnbTextureClass reflection)
    {
        half.ReleaseRef();
        full.ReleaseRef();
        reflectionSurface.ReleaseRef();
        reflection.ReleaseRef();
    }

    /// <summary>0041390D's grid step for one entry (00760C83..00761130): the grid texture = Get_Texture(the entry's name, "" for none, 0, 0, 0) (none -&gt;
    /// ReportFailIfTriggered(00B9B2F0, 0x7B)); the entry's surface description (0094D720: gw, gh) must be width * 2 x height * 2 (else 00B9B27C, 0x81, the texture released); a gw
    /// x gh format-1 SurfaceClass (0094D590) copied from the entry's surface (0094DD30(0, 0, 0, 0, gw, gh)), its pixels (0094DBB0, no flip) gw x gh x 3 (else 00B9B20C, 0x89: the
    /// buffer freed, the surface and texture released); the reflections blended in (<see cref="BlendReflection"/>, factor flag ? 2: 1); the pixels written back (0094D910); a D3D
    /// texture of all levels from the surface (00925CC0(+0x08, 0)) set on the grid texture (vt+0xC 0094C090(t, 1, 1)), the grid texture's byte +0x0F = 1, the D3D texture released
    /// (vt+8); the buffer freed, the surface and the grid texture released. A null new surface (line 0x84) needs a failed allocation, which .NET does not have.</summary>
    private void BuildGridTexture(EnbDX8Wrapper dx8, EnbW3DAssetManager assets, GridEntry entry, int width, int height, byte flag,
        ReadOnlySpan<byte> fullPixels, ReadOnlySpan<byte> halfPixels)
    {
        var grid = assets.GetTexture(entry.Name, 0, 0, false);
        if (grid is null)
        {
            Fail(0x00B9B2F0, 0x7B);
            return;
        }
        var source = entry.Surface;
        var (_, gw, gh) = source.GetDescription();
        if (unchecked(width * 2) != gw || unchecked(height * 2) != gh)
        {
            Fail(0x00B9B27C, 0x81);
            grid.ReleaseRef();
            return;
        }
        var surface = EnbSurfaceClass.Create(dx8, gw, gh, 1);
        surface.Copy(dx8, 0, 0, 0, 0, gw, gh, source);
        var pixels = surface.ReadPixels(out int w, out int h, out int n, false);
        if (w != gw || h != gh || n != 3)
        {
            Fail(0x00B9B20C, 0x89);
            pixels?.Free();
            surface.ReleaseRef();
            grid.ReleaseRef();
            return;
        }
        var bytes = pixels is null ? default : pixels.GetSpan();
        BlendReflection(bytes, gw, gh, fullPixels, halfPixels, flag != 0 ? 2 : 1);
        surface.WritePixels(bytes);
        pixels?.Free();
        var texture = dx8.CreateTextureFromSurface(surface.D3DSurface!, 0);
        grid.SetD3DTexture(texture, true, true);
        grid.Byte0F = true;
        texture.Release();
        surface.ReleaseRef();
        grid.ReleaseRef();
    }

    /// <summary>0041390D's blend (00760EDA..00761078) over the grid's gw x gh x 3 pixels, each byte min(0xFF, source * factor +
    /// byte) (IMUL, ADD, a signed compare with 0xFF). First the full reflection (rows of (gw &gt;&gt; 1) * 3 bytes) into the
    /// quadrant from row gh &gt;&gt; 1, byte (gw &gt;&gt; 1) * 3, for gh &gt;&gt; 1 rows. Then, for each block row r = 0, gh
    /// &gt;&gt; 2, ... while r &lt; gh (signed) and each column c = 0, (gw &gt;&gt; 2) * 3, ... while c &lt; gw * 3: when c &lt;
    /// (gw &gt;&gt; 1) * 3 or r &lt; gh &gt;&gt; 1 (signed), and gh &gt;&gt; 2 is not 0, the half reflection (rows of (gw
    /// &gt;&gt; 2) * 3 bytes) into gh &gt;&gt; 2 rows from row r, byte c. With gh &gt; 0 and a zero gh &gt;&gt; 2, or gw * 3 &gt;
    /// 0 and a zero (gw &gt;&gt; 2) * 3, retail's loop never ends, and neither does the port's (<see cref="TileLoopEnds"/> is
    /// that precondition).</summary>
    public static void BlendReflection(Span<byte> pixels, int gw, int gh, ReadOnlySpan<byte> fullPixels, ReadOnlySpan<byte> halfPixels, int factor)
    {
        int rowBytes = unchecked(gw * 3);
        int halfRows = (int)((uint)gh >> 1);
        int halfRowBytes = unchecked((int)((uint)gw >> 1) * 3);
        if (halfRows > 0)
        {
            int dst = unchecked(rowBytes * halfRows + halfRowBytes);
            int src = 0;
            for (int rows = halfRows; rows != 0; rows--)
            {
                for (int k = 0; k < halfRowBytes; k++) Blend(pixels, dst + k, fullPixels[src + k], factor);
                dst += rowBytes;
                src += halfRowBytes;
            }
        }
        int quarterRows = (int)((uint)gh >> 2);
        int quarterRowBytes = unchecked((int)((uint)gw >> 2) * 3);
        if (gh <= 0) return;
        int blockStride = unchecked(quarterRows * rowBytes);
        int blockRow = 0, rowOffset = 0;
        do
        {
            int column = 0;
            if (rowBytes > 0)
            {
                do
                {
                    if ((column < halfRowBytes || blockRow < halfRows) && quarterRows > 0)
                    {
                        int dst = rowOffset + column;
                        int src = 0;
                        for (int rows = quarterRows; rows != 0; rows--)
                        {
                            for (int k = 0; k < quarterRowBytes; k++) Blend(pixels, dst + k, halfPixels[src + k], factor);
                            dst += rowBytes;
                            src += quarterRowBytes;
                        }
                    }
                    column += quarterRowBytes;
                }
                while (column < rowBytes);
            }
            blockRow += quarterRows;
            rowOffset += blockStride;
        }
        while (blockRow < gh);
    }

    private static void Blend(Span<byte> pixels, int at, byte source, int factor)
    {
        int v = unchecked(source * factor + pixels[at]);
        if (v > 0xFF) v = 0xFF;
        pixels[at] = (byte)v;
    }

    /// <summary>00741BB0's step for +0x1338: the ini document destroyed (IniDocumentDtor), each entry's 00758F10(entry,
    /// 0) = 0067D360 (its +0x10 released and cleared, then its string freed), the vector's memory freed and its three
    /// pointers cleared; then the object freed and sclient +0x1338 = 0 (the caller).</summary>
    public void Destroy()
    {
        Ini = EnbRetailIniDocument.Parse("");
        IniLoaded = false;
        foreach (var entry in Entries.AsSpan())
        {
            if (!entry.Surface.IsNull) entry.Surface.ReleaseRef();
            entry.Surface = default;
            entry.Name = "";
        }
        Entries.Tidy();
    }
}
