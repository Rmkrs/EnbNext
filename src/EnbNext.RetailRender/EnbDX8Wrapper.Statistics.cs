using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>An entry of the tracked-texture vector 00C0B760 (12 bytes): +0x00 the texture, +0x04 its references this
/// frame, +0x08 its changes (applies after a different texture).</summary>
public struct EnbTextureStatisticsEntry
{
    /// <summary>+0x00.</summary>
    public EnbTextureClass? Texture;
    /// <summary>+0x04.</summary>
    public int References;
    /// <summary>+0x08.</summary>
    public int Changes;
}

/// <summary>The DX8 draw statistics: the per-frame counters 00C00678 .. 00C00698 beside the call count 00C006AC, their
/// last-frame copies 00C006B0 .. 00C006D4, and the renderer's polygon / vertex counters 00C0B7D4 / 00C0B754 that
/// 00993260 adds to. Retail globals, kept as the wrapper's fields like the rest of its state.</summary>
public sealed partial class EnbDX8Wrapper
{
    /// <summary>00C0067C: one more per vertex material sent (writers: 3b).</summary>
    public int C0067C { get; private set; }
    /// <summary>00C00680: one more per vertex stream bound (009254A0, 00925070).</summary>
    public int C00680 { get; private set; }
    /// <summary>00C00684: one more per index buffer bound (009254A0, 00925070).</summary>
    public int C00684 { get; private set; }
    /// <summary>EnbDX8IndexedDrawCount 00C00698: one more per indexed draw (009252A0, 00925070).</summary>
    public int C00698 { get; private set; }

    /// <summary>00C006B0 .. 00C006D4: the last frame's C00678, C0067C, C00680, C00684, C00688, C0068C, C00690, C00694, the
    /// call count and C00698, in that order (00924730).</summary>
    public readonly int[] LastFrameStatistics = new int[10];

    /// <summary>00C0B7D4: the polygons drawn (00993260).</summary>
    public int DrawnPolygons { get; private set; }
    /// <summary>00C0B754: the vertices drawn (00993260).</summary>
    public int DrawnVertices { get; private set; }

    /// <summary>EnbDX8BeginStatistics 009246F0: C00678, C0067C, C00680, C00684, C00688, C0068C, C00690, C00694, the call
    /// count 00C006AC and C00698 = 0, in that order.</summary>
    public void BeginStatistics()
    {
        C00678 = 0;
        C0067C = 0;
        C00680 = 0;
        C00684 = 0;
        C00688 = 0;
        C0068C = 0;
        C00690 = 0;
        C00694 = 0;
        CallCount = 0;
        C00698 = 0;
    }

    /// <summary>EnbDX8EndStatistics 00924730: each counter copied into its last-frame slot 00C006B0 ..
    /// 00C006D4.</summary>
    public void EndStatistics()
    {
        var last = LastFrameStatistics;
        last[0] = C00678;
        last[1] = C0067C;
        last[2] = C00680;
        last[3] = C00684;
        last[4] = C00688;
        last[5] = C0068C;
        last[6] = C00690;
        last[7] = C00694;
        last[8] = CallCount;
        last[9] = C00698;
    }

    /// <summary>00C0B79C: the texture statistics mode (0 off, 2 the per-texture report of 00993450); set by 00993030, read
    /// by 00993040.</summary>
    public int TextureStatisticsMode { get; set; }
    /// <summary>00C0B7C0: texture applies this frame (00993050).</summary>
    public int TextureApplies { get; private set; }
    /// <summary>00C0B77C: texture applies whose texture differs from the last one (00993050).</summary>
    public int TextureApplyChanges { get; private set; }
    /// <summary>00C0B7C4: the texture of the last apply (00993050), or none.</summary>
    public EnbTextureClass? LastStatisticsTexture { get; private set; }
    /// <summary>00C0B760: the tracked textures (SimpleDynVecClass of 12-byte entries, vtable 00B13758: vt+4 Resize 00993900,
    /// vt+8 Uninitialised_Grow 009938C0; made by 00992FB0, destroyed by 00992FE0).</summary>
    public readonly EnbSimpleDynVecClass<EnbTextureStatisticsEntry> TrackedTextures = new();
    /// <summary>00C0B7E0: the textures counted as tracked this frame (raised even when the add fails).</summary>
    public int TrackedTextureCount { get; private set; }
    /// <summary>00C0B75C: tracked textures with +0x0D set.</summary>
    public int TrackedPlusNameTextures { get; private set; }
    /// <summary>00C0B790: tracked textures with +0x0F set.</summary>
    public int TrackedKeptTextures { get; private set; }
    /// <summary>00C0B7B4: the surface bytes of the tracked textures (0094C1D0).</summary>
    public int TrackedTextureBytes { get; private set; }
    /// <summary>00C0B7BC: the surface bytes of the tracked textures with +0x0D set.</summary>
    public int TrackedPlusNameBytes { get; private set; }
    /// <summary>00C0B7C8: the surface bytes of the tracked textures with +0x0F set.</summary>
    public int TrackedKeptBytes { get; private set; }

    /// <summary>00993050(texture) (cdecl; from the texture apply 0094BC80 at 0094BD39): C0B7C0 + 1; a texture other than
    /// C0B7C4: C0B77C + 1. Mode C0B79C 0: C0B7C4 = the texture. Else a null texture: C0B7C4 = 0. Else the first C0B7E0
    /// entries searched for it (the loop bound is C0B7E0, not the vector's count): found -&gt; with mode 2 its references +
    /// 1 and, when it is not C0B7C4, its changes + 1; C0B7C4 = it. Not found: below capacity, or when the grow 00993A40(0)
    /// (capacity + capacity / 4, at least capacity + 4, vt+4) succeeds, the entry {texture, 1, 1} appended; C0B7E0 + 1
    /// either way; +0x0D set: C0B75C + 1; +0x0F set: C0B790 + 1; C0B7B4 += 0094C1D0, C0B7C4 = it; +0x0D set: C0B7BC +=
    /// 0094C1D0 again; +0x0F set: C0B7C8 += 0094C1D0 again.</summary>
    public void RecordTextureStatistics(EnbTextureClass? texture)
    {
        TextureApplies++;
        if (!ReferenceEquals(texture, LastStatisticsTexture)) TextureApplyChanges++;
        int mode = TextureStatisticsMode;
        if (mode == 0)
        {
            LastStatisticsTexture = texture;
            return;
        }
        if (texture is null)
        {
            LastStatisticsTexture = null;
            return;
        }
        for (int i = 0; i < TrackedTextureCount; i++)
        {
            ref var entry = ref TrackedTextures[i];
            if (!ReferenceEquals(entry.Texture, texture)) continue;
            if (mode == 2)
            {
                entry.References++;
                if (!ReferenceEquals(texture, LastStatisticsTexture)) entry.Changes++;
            }
            LastStatisticsTexture = texture;
            return;
        }
        if (TrackedTextures.Count < TrackedTextures.Capacity) Append(texture);
        else if (GrowTrackedTextures(0)) Append(texture);
        TrackedTextureCount++;
        if (texture.PlusName) TrackedPlusNameTextures++;
        if (texture.Byte0F) TrackedKeptTextures++;
        int bytes = texture.SurfaceMemorySize();
        LastStatisticsTexture = texture;
        TrackedTextureBytes += bytes;
        if (texture.PlusName) TrackedPlusNameBytes += texture.SurfaceMemorySize();
        if (texture.Byte0F) TrackedKeptBytes += texture.SurfaceMemorySize();

        void Append(EnbTextureClass t)
        {
            ref var slot = ref TrackedTextures[TrackedTextures.Count++];
            slot.Texture = t;
            slot.References = 1;
            slot.Changes = 1;
        }
    }

    /// <summary>00993A40(minimum) (thiscall on 00C0B760): capacity + capacity / 4 (CDQ / AND 3 / SAR 2: toward zero), at
    /// least capacity + 4, at least the minimum; vt+4 Resize 00993900 with it, its result returned.</summary>
    private bool GrowTrackedTextures(int minimum)
    {
        int capacity = TrackedTextures.Capacity;
        int grown = capacity / 4 + capacity;
        if (grown <= capacity + 4) grown = capacity + 4;
        if (grown <= minimum) grown = minimum;
        return TrackedTextures.Resize(grown);
    }

    /// <summary>00C0B7AC: the skin polygons (00993230).</summary>
    public int SkinPolygons { get; private set; }
    /// <summary>00C0B794: the skin vertices (00993230).</summary>
    public int SkinVertices { get; private set; }
    /// <summary>00C0B780: the skin meshes (00993230).</summary>
    public int SkinMeshes { get; private set; }
    /// <summary>00C0B7A0: the sorted triangles (00993350).</summary>
    public int SortedPolygons { get; private set; }
    /// <summary>00C0B7DC: the sorted vertices (00993350).</summary>
    public int SortedVertices { get; private set; }

    /// <summary>The last frame's renderer statistics FinishRendererStatistics 00993450 stores, in its order: 00C0B770
    /// (C0B7BC), 00C0B784 (C0B7B4), 00C0B798 (C0B7E0), 00C0B750 (C0B790), 00C0B778 (C0B75C), 00C0B774 (C0B7C8), 00C0B7A8
    /// (C0B7C0), 00C0B7D0 (C0B77C), then after the report 00C0B788 (C0B7AC), 00C0B78C (C0B794), 00C0B7D8 (C0B780),
    /// 00C0B7CC (C0B7D4), 00C0B7B0 (C0B754), 00C0B758 (C0B7A0), 00C0B7A4 (C0B7DC).</summary>
    public readonly int[] LastFrameRendererStatistics = new int[15];

    /// <summary>00C0B7B8: the texture report StringClass (made empty by the static initializer 00992F60, freed by
    /// 00992FA0), rebuilt by 00993450 each frame.</summary>
    public EnbStringClass TextureReport = new();

    /// <summary>00993230(polygons, vertices) (cdecl; from EnbSkinContainerRender 009797A0 at 0097983D): C0B7AC +=
    /// polygons, C0B794 += vertices, C0B780 + 1.</summary>
    public void RecordSkinStatistics(int polygons, int vertices)
    {
        SkinPolygons += polygons;
        SkinVertices += vertices;
        SkinMeshes++;
    }

    /// <summary>00993350(polygons, vertices) (cdecl; from EnbSortingInsertTriangles 00982C50 at 00982CB4): C0B7A0 +=
    /// polygons, C0B7DC += vertices.</summary>
    public void RecordSortedStatistics(int polygons, int vertices)
    {
        SortedPolygons += polygons;
        SortedVertices += vertices;
    }

    /// <summary>EnbRendererBeginStatistics 009933A0 (from WW3DBeginRender at 00917B1E): C0B7D4, C0B754, C0B7AC, C0B794,
    /// C0B780, C0B7A0, C0B7DC, C0B7B4, C0B7E0, C0B7BC, C0B75C, C0B7C8, C0B790, C0B7C0, C0B77C and C0B7C4 = 0 in that
    /// order; the tracked-texture vector with a capacity: the capacity 0 and its data freed; a count above the capacity
    /// cut to it; then EnbDX8BeginStatistics 009246F0.</summary>
    public void BeginRendererStatistics()
    {
        DrawnPolygons = 0;
        DrawnVertices = 0;
        SkinPolygons = 0;
        SkinVertices = 0;
        SkinMeshes = 0;
        SortedPolygons = 0;
        SortedVertices = 0;
        TrackedTextureBytes = 0;
        TrackedTextureCount = 0;
        TrackedPlusNameBytes = 0;
        TrackedPlusNameTextures = 0;
        TrackedKeptBytes = 0;
        TrackedKeptTextures = 0;
        TextureApplies = 0;
        TextureApplyChanges = 0;
        LastStatisticsTexture = null;
        var vector = TrackedTextures;
        if (vector.Capacity != 0)
        {
            vector.Capacity = 0;
            vector.Data = null;
        }
        if (vector.Capacity < vector.Count) vector.Count = vector.Capacity;
        BeginStatistics();
    }

    /// <summary>FinishRendererStatistics 00993450 (from WW3DEndRender at 009181A6): the first eight last-frame copies; the
    /// report C0B7B8 = "" (00BDA908: EnsureCapacity(1), length 0, one byte). Mode C0B79C 2: _snprintf 00A26513(stack 0x400,
    /// 0x400, 00BBB86C, C0B7A8, C0B7D0) appended (the own length 00510CC0, 009CF2D0, the length, the bytes); per entry below
    /// C0B7E0: a fresh local L, a local G = " " (00B7CDC8; 009CF040(3, 0) then 0048CA70), L = 009CF640(00BBB84C, 0, references,
    /// changes, G) appended (00510BE0); a local T = "" (0048CA70 of 00BDA908); with a texture "*" (00B73004) when it is not
    /// loaded (+0x0C) else " " appended (006CE730), L = 009CF640(00BBB838, 0094C1D0 &gt;&gt; 10 (SHR)) appended; without one
    /// "N/A " (00BBB830); then the texture's name (+0x38; a null texture faults there in retail), T and "\n" (00B70824)
    /// appended and T, G, L freed (009CF4B0). Then the eight legend lines 00BBB7E4 .. 00BBB68C and "\n". Then the last seven
    /// copies and EnbDX8EndStatistics 00924730.</summary>
    public void FinishRendererStatistics()
    {
        var last = LastFrameRendererStatistics;
        last[0] = TrackedPlusNameBytes;
        last[1] = TrackedTextureBytes;
        last[2] = TrackedTextureCount;
        last[3] = TrackedKeptTextures;
        last[4] = TrackedPlusNameTextures;
        last[5] = TrackedKeptBytes;
        last[6] = TextureApplies;
        last[7] = TextureApplyChanges;
        ref var report = ref TextureReport;
        report.AssignCString("\0"u8);
        if (TextureStatisticsMode == 2)
        {
            Span<int> header = stackalloc int[2];
            header[0] = last[6];
            header[1] = last[7];
            Span<byte> local = stackalloc byte[0x400];
            CFormat(local, "Set_DX8_Texture count: %d\nactual changes: %d\n\nid      refs changes  size      name\n--------------------------------------\n\0"u8, header, default);
            report.AppendCString(local);
            Span<int> values = stackalloc int[3];
            Span<byte> name = stackalloc byte[0x400];
            for (int i = 0; i < TrackedTextureCount; i++)
            {
                var line = new EnbStringClass();
                var texture = TrackedTextures[i].Texture;
                EnbStringClass gap = default;
                gap.ConstructCString("  \0"u8);
                values[0] = 0;
                values[1] = TrackedTextures[i].References;
                values[2] = TrackedTextures[i].Changes;
                FormatInto(ref line, "%4.4d  %3.3d   %3.3d     %s \0"u8, values, gap.Text);
                report.Append(line);
                EnbStringClass tail = default;
                tail.ConstructCString("\0"u8);
                if (texture is not null)
                {
                    int bytes = texture.SurfaceMemorySize();
                    report.AppendCString(texture.Loaded ? "  \0"u8 : "*\0"u8);
                    values[0] = (int)((uint)bytes >> 10);
                    FormatInto(ref line, "%4.4dkb         \0"u8, values[..1], default);
                    report.Append(line);
                }
                else report.AppendCString("N/A  \0"u8);
                var source = texture!.Name;
                int n = System.Text.Encoding.Latin1.GetBytes(source, name);
                name[n] = 0;
                report.AppendCString(name);
                report.Append(tail);
                report.AppendCString("\n\0"u8);
                tail.Free();
                gap.Free();
                line.Free();
            }
            report.AppendCString("\nid              = id of texture. Use with command 'flash_texture [id]'\n\0"u8);
            report.AppendCString("refs          = # of times texture is used when rendering\n\0"u8);
            report.AppendCString("changes    = # of times texture change needed - BAD IF HIGH!\n\0"u8);
            report.AppendCString("red         = texture reduction factor\n\0"u8);
            report.AppendCString("size          = amount of memory needed for texture\n\0"u8);
            report.AppendCString("(w/o red)     = size of reduction not used\n\0"u8);
            report.AppendCString("percent    = savings of reduction system, in percents\n\0"u8);
            report.AppendCString("\n* = thumbnail used\n\0"u8);
            report.AppendCString("\n\0"u8);
        }
        last[8] = SkinPolygons;
        last[9] = SkinVertices;
        last[10] = SkinMeshes;
        last[11] = DrawnPolygons;
        last[12] = DrawnVertices;
        last[13] = SortedPolygons;
        last[14] = SortedVertices;
        EndStatistics();
    }

    /// <summary>009CF640(format, ...) as 00993450 calls it: the 0x200-byte stack buffer zeroed, the CRT conversion into
    /// it, then <see cref="EnbStringClass.SetFormatted"/>.</summary>
    private static void FormatInto(ref EnbStringClass target, ReadOnlySpan<byte> format, ReadOnlySpan<int> values, ReadOnlySpan<byte> text)
    {
        Span<byte> buffer = stackalloc byte[0x200];
        buffer.Clear();
        CFormat(buffer, format, values, text);
        target.SetFormatted(buffer);
    }

    /// <summary>The CRT integer conversions the report's formats use (_output of the statically linked runtime): "%d" and
    /// "%W.Pd" (the digits zero-padded to the precision, a '-' before them, then spaces on the left to the width) take
    /// the next value, "%s" the text, any other byte is copied; the conversion stops at the format's 0 and writes the 0.
    /// The report's lines are far below the buffers (0x400 / 0x200).</summary>
    private static void CFormat(Span<byte> output, ReadOnlySpan<byte> format, ReadOnlySpan<int> values, ReadOnlySpan<byte> text)
    {
        int o = 0, v = 0;
        Span<byte> digits = stackalloc byte[16];
        for (int f = 0; format[f] != 0; f++)
        {
            byte c = format[f];
            if (c != (byte)'%')
            {
                output[o++] = c;
                continue;
            }
            f++;
            int width = 0, precision = -1;
            while (format[f] is >= (byte)'0' and <= (byte)'9') width = width * 10 + (format[f++] - '0');
            if (format[f] == (byte)'.')
            {
                f++;
                precision = 0;
                while (format[f] is >= (byte)'0' and <= (byte)'9') precision = precision * 10 + (format[f++] - '0');
            }
            if (format[f] == (byte)'s')
            {
                for (int i = 0; i < text.Length && text[i] != 0; i++) output[o++] = text[i];
                continue;
            }
            long value = values[v++];
            bool negative = value < 0;
            ulong magnitude = (ulong)(negative ? -value : value);
            int count = 0;
            do
            {
                digits[count++] = (byte)('0' + (int)(magnitude % 10));
                magnitude /= 10;
            } while (magnitude != 0);
            int zeros = precision > count ? precision - count : 0;
            int length = count + zeros + (negative ? 1 : 0);
            for (int i = length; i < width; i++) output[o++] = (byte)' ';
            if (negative) output[o++] = (byte)'-';
            for (int i = 0; i < zeros; i++) output[o++] = (byte)'0';
            while (count > 0) output[o++] = digits[--count];
        }
        output[o] = 0;
    }

    /// <summary>EnbRendererRecordDrawStatistics 00993260(polygons, vertices, &amp;shader) (cdecl), with the packed
    /// shader BFFC80: its bit 0x20000 (N-patches) set and the caps byte +0xDF set -&gt; C0B7D4 += 00BB965C * 00BB965C
    /// * polygons (IMUL, the segment dword as an integer); otherwise C0B7D4 += polygons; C0B754 += vertices either
    /// way.</summary>
    public void RecordDrawStatistics(int polygons, int vertices)
    {
        if ((Shader & 0x20000) == 0x20000 && Caps!.NPatches)
        {
            int segments = unchecked((int)PatchSegments); // MOV EAX, [00BB965C]; IMUL
            DrawnPolygons += segments * segments * polygons;
        }
        else DrawnPolygons += polygons;
        DrawnVertices += vertices;
    }
}
