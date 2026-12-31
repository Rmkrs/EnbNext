using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using EnbNext.Assets;

namespace EnbNext.RetailRender;

/// <summary>One 0x28-byte entry of the D3DX8 format table 00BB76B8 (statically linked into client.exe).</summary>
public readonly struct EnbD3DXFormatEntry
{
    /// <summary>+0x00 the D3DFORMAT.</summary>
    public uint Format { get; init; }
    /// <summary>+0x04 the format kind (008E36D4 matches kinds 0..3).</summary>
    public uint Kind { get; init; }
    /// <summary>+0x08 the bit count, the tie-break of 008E3754's nearest-format pick.</summary>
    public uint Bits { get; init; }
    /// <summary>+0x0C..+0x1C the five channel sizes 008E36D4 compares.</summary>
    public uint[] Channels { get; init; }
    /// <summary>+0x20: a candidate for a format it is not (008E36D4 returns -1 when 0).</summary>
    public uint Convertible { get; init; }
    /// <summary>+0x24: 008E3754 offers it to CheckDeviceFormat.</summary>
    public uint Usable { get; init; }
}

/// <summary>The D3DX8 format table: the entries 00BB76B8 up to the pointer stored at 00BB7B68, and the fallback entry
/// 00BB7B40 that 008E36B0 gives for a format not in it.</summary>
public sealed class EnbD3DXFormatTable
{
    public const uint TableVa = 0x00BB76B8, EndPointerVa = 0x00BB7B68, FallbackVa = 0x00BB7B40;
    private const int EntrySize = 0x28, ReadLength = 0x4B4; // 00BB76B8..00BB7B6C: 30 entries and the end pointer
    private const string ReadSha256 = "df7a105a775f6ec3998b96cb76a5e726634a31c4152a9f1743ff6ee04b87d53f";

    /// <summary>The loop range of 008E3754 (00BB76B8 up to [00BB7B68]).</summary>
    public EnbD3DXFormatEntry[] Entries { get; }
    /// <summary>00BB7B40.</summary>
    public EnbD3DXFormatEntry Fallback { get; }

    private EnbD3DXFormatTable(EnbD3DXFormatEntry[] entries, EnbD3DXFormatEntry fallback) { Entries = entries; Fallback = fallback; }

    private static EnbD3DXFormatTable? s_installed;

    /// <summary>The table read at run time from the installed client.exe (EnbInstalledAssetLocator).</summary>
    public static EnbD3DXFormatTable Installed => LazyInitializer.EnsureInitialized(ref s_installed, static () => Load(
        EnbInstalledAssetLocator.TryLocate()?.ClientExecutablePath
        ?? throw new InvalidOperationException("008E3754: no installed client.exe to read the D3DX format table 00BB76B8 from")));

    /// <summary>The 0x4B4 bytes at 00BB76B8 of the client executable, checked against their sha256 from the trace; a
    /// missing range or another hash throws naming the file.</summary>
    public static EnbD3DXFormatTable Load(string clientExecutablePath)
    {
        var bytes = EnbClientImage.Read(clientExecutablePath, TableVa, ReadLength, ReadSha256, "the D3DX format table").AsSpan();
        uint end = BinaryPrimitives.ReadUInt32LittleEndian(bytes[(int)(EndPointerVa - TableVa)..]);
        int count = (int)((end - TableVa) / EntrySize);
        if (end < TableVa || end > EndPointerVa) throw new InvalidDataException($"{clientExecutablePath}: the D3DX format table end 0x{end:X8} lies outside the table");
        var all = new EnbD3DXFormatEntry[(EndPointerVa - TableVa) / EntrySize];
        for (int i = 0; i < all.Length; i++)
        {
            byte[] e = bytes.Slice(i * EntrySize, EntrySize).ToArray();
            uint D(int at) => BinaryPrimitives.ReadUInt32LittleEndian(e.AsSpan(at));
            all[i] = new EnbD3DXFormatEntry
            {
                Format = D(0x00), Kind = D(0x04), Bits = D(0x08),
                Channels = [D(0x0C), D(0x10), D(0x14), D(0x18), D(0x1C)],
                Convertible = D(0x20), Usable = D(0x24),
            };
        }
        return new EnbD3DXFormatTable(all[..count], all[(FallbackVa - TableVa) / EntrySize]);
    }

    /// <summary>008E36B0: the first entry of the format, else the fallback 00BB7B40.</summary>
    public EnbD3DXFormatEntry Find(uint format)
    {
        foreach (var e in Entries) if (e.Format == format) return e;
        return Fallback;
    }

    /// <summary>008E36D4 (entry in ECX, the requested format's entry in EAX): -1 when the entry is not convertible or
    /// its kind does not fit (entry kind 0 for a requested kind 3; entry kind 3, 2 or 1 for another requested kind);
    /// else over the five channels, requested q against entry c: q &lt; c adds 0x100 when q is 0, else c - q; q &gt; c adds
    /// 0x1000000 when c is 0, else (q - c) &lt;&lt; 16 (unsigned, wrapping).</summary>
    public static uint Distance(in EnbD3DXFormatEntry entry, in EnbD3DXFormatEntry requested)
    {
        if (entry.Convertible == 0) return uint.MaxValue;
        uint e = entry.Kind, r = requested.Kind;
        if (e != r)
        {
            if (e == 0 && r == 3) return uint.MaxValue;
            if (e == 3 && r != e) return uint.MaxValue;
            if (e == 2 && r != e) return uint.MaxValue;
            if (e == 1 && r != e) return uint.MaxValue;
        }
        uint sum = 0;
        unchecked
        {
            for (int i = 0; i < 5; i++)
            {
                uint q = requested.Channels[i], c = entry.Channels[i];
                if (q < c) sum += q == 0 ? 0x100u : c - q;
                else if (q > c) sum += c == 0 ? 0x1000000u : (q - c) << 16;
            }
        }
        return sum;
    }
}

/// <summary>The D3DX8 texture creation statically linked into client.exe: D3DXCreateTexture 008E3FAA,
/// D3DXCheckTextureRequirements 008E3F82 and the requirements core 008E3754.</summary>
public static class EnbD3DX
{
    /// <summary>D3DERR_INVALIDCALL.</summary>
    public const int InvalidCall = unchecked((int)0x8876086C);
    /// <summary>D3DERR_NOTAVAILABLE.</summary>
    public const int NotAvailable = unchecked((int)0x8876086A);

    private static readonly uint[] Pow2Caps = [2, 0x20000, 0x40000];      // TEXTURECAPS POW2 / CUBEMAP_POW2 / VOLUMEMAP_POW2
    private static readonly uint[] MipCaps = [0x4000, 0x10000, 0x8000];    // MIPMAP / MIPCUBEMAP / MIPVOLUMEMAP
    private static readonly uint[] ResourceTypes = [3, 5, 4];              // D3DRTYPE TEXTURE / CUBETEXTURE / VOLUMETEXTURE

    /// <summary>008E3FAA D3DXCreateTexture(device, w, h, levels, usage, format, pool, out): a null device gives
    /// D3DERR_INVALIDCALL (the null out-pointer case has no counterpart: the out parameter always exists); usage -1 -> 0;
    /// 008E3F82 on w / h / levels / format; then device vt+0x50 CreateTexture with the adjusted values, whose result is
    /// returned.</summary>
    public static int CreateTexture(IEnbDX8Device? device, uint width, uint height, uint levels, uint usage, uint format, uint pool,
        out IEnbDX8Texture? texture)
    {
        texture = null;
        if (device == null) return InvalidCall;
        if (usage == uint.MaxValue) usage = 0;
        int hr = CheckTextureRequirements(device, ref width, ref height, ref levels, usage, ref format, pool);
        if (hr < 0) return hr;
        return device.CreateTexture((int)width, (int)height, (int)levels, usage, format, (int)pool, out texture);
    }

    /// <summary>008E3F82 D3DXCheckTextureRequirements: 008E3754(w, h, no depth, levels, usage, format, pool, kind 0).</summary>
    public static int CheckTextureRequirements(IEnbDX8Device? device, ref uint width, ref uint height, ref uint levels, uint usage,
        ref uint format, uint pool)
        => CheckRequirements(device, ref width, ref height, ref Unsafe.NullRef<uint>(), ref levels, usage, ref format, pool, 0);

    /// <summary>008E3754 (device in EAX): the requirements of a texture (kind 0), cube texture (1) or volume texture (2);
    /// each in / out value may be absent (a null reference, retail's null pointer). Order as the asm: argument checks, GetDirect3D
    /// (vt+0x18), GetDeviceCaps (vt+0x1C), GetDisplayMode (vt+0x20), the sizes, power of two, DXTn rounding, levels, the
    /// format pick over the table, the D3D8 release (vt+8, on every path past the argument checks), the outs.</summary>
    public static int CheckRequirements(IEnbDX8Device? device, ref uint width, ref uint height, ref uint depth, ref uint levels, uint usage,
        ref uint format, uint pool, uint kind)
    {
        if (device == null) return InvalidCall;
        if (usage == uint.MaxValue) usage = 0;
        if (usage != (usage & 3)) return InvalidCall;
        if (kind == 2 && (usage & 3) != 0) return InvalidCall;
        if (pool != 0 && pool != 1 && pool != 2) return InvalidCall;
        // Retail indexes three-entry stack arrays by kind; its callers pass 0..2 only (another kind is the index fault below).
        IEnbD3D8 d3d = device.GetDirect3D();
        EnbD3DCaps8 caps = device.GetDeviceCaps();
        uint displayFormat = device.GetDisplayModeFormat();

        uint w = Unsafe.IsNullRef(ref width) ? uint.MaxValue : width;
        uint h = Unsafe.IsNullRef(ref height) ? uint.MaxValue : height;
        uint d = Unsafe.IsNullRef(ref depth) ? uint.MaxValue : depth;
        if (w == uint.MaxValue && h == uint.MaxValue)
        {
            w = 0x100;
            h = 0x100;
        }
        else
        {
            if (w == uint.MaxValue) w = h;
            else if (h == uint.MaxValue) h = w;
            if (w == 0) w = 1;
            if (h == 0) h = 1;
        }
        if (kind == 1 && h < w) h = w;
        if (kind == 1) w = h;
        if (d == uint.MaxValue || d == 0) d = 1;

        unchecked
        {
            uint extent = caps.MaxVolumeExtent;
            bool heightByExtent;
            if (kind == 2)
            {
                if (extent < d) d = extent;
                if (extent < w) w = extent;
                heightByExtent = true;
            }
            else
            {
                if (caps.MaxTextureWidth < w) w = caps.MaxTextureWidth;
                if (caps.MaxTextureHeight < h) h = caps.MaxTextureHeight;
                heightByExtent = false;
                if (kind == 0)
                {
                    uint aspect = caps.MaxTextureAspectRatio;
                    if ((caps.TextureCaps & 0x20) != 0) aspect = 1; // SQUAREONLY
                    if (aspect != 0)
                    {
                        if (aspect * h < w) w = aspect * h;
                        extent = aspect * w;
                        heightByExtent = true;
                    }
                }
            }
            if (heightByExtent && extent < h) h = extent;

            if ((Pow2Caps[kind] & caps.TextureCaps) != 0)
            {
                w = UpToPowerOfTwo(w);
                h = UpToPowerOfTwo(h);
                d = UpToPowerOfTwo(d);
            }

            uint requested = Unsafe.IsNullRef(ref format) ? 0 : format;
            if (requested is 0x31545844 or 0x32545844 or 0x33545844 or 0x34545844 or 0x35545844) // DXT1..DXT5
            {
                w = (w + 3) & 0xFFFFFFFC;
                h = (h + 3) & 0xFFFFFFFC;
            }

            uint l = Unsafe.IsNullRef(ref levels) ? uint.MaxValue : levels;
            if ((MipCaps[kind] & caps.TextureCaps) == 0 || (w & (w - 1)) != 0 || (h & (h - 1)) != 0 || (d & (d - 1)) != 0)
                l = 1;
            else
            {
                uint lw = LevelCount(w), lh = LevelCount(h), ld = LevelCount(d);
                if (lw <= lh) lw = lh;
                if (kind == 2 && lw < ld) lw = ld;
                if (lw < l || l == 0) l = lw;
            }

            var table = EnbD3DXFormatTable.Installed;
            var requestedEntry = table.Find(requested);
            uint chosen = 0, best = uint.MaxValue;
            // The best entry's copy (local_138) is uninitialised stack before the first pick; its +8 is read when the
            // first candidate's distance equals the initial best (-1). Modelled as 0: such a tie never wins.
            uint bestBits = 0;
            foreach (var entry in table.Entries)
            {
                if (entry.Usable == 0) continue;
                if (!d3d.CheckDeviceFormat(caps.AdapterOrdinal, caps.DeviceType, displayFormat, usage, ResourceTypes[kind], entry.Format)) continue;
                if (entry.Format == requested)
                {
                    chosen = requested;
                    break;
                }
                if (entry.Convertible == 0) continue;
                uint distance = EnbD3DXFormatTable.Distance(entry, requestedEntry);
                if (distance < best || (distance == best && entry.Bits < bestBits))
                {
                    chosen = entry.Format;
                    bestBits = entry.Bits;
                    best = distance;
                }
            }
            d3d.Release();
            if (chosen == 0) return NotAvailable;
            if (!Unsafe.IsNullRef(ref width)) width = w;
            if (!Unsafe.IsNullRef(ref height)) height = h;
            if (!Unsafe.IsNullRef(ref depth)) depth = d;
            if (!Unsafe.IsNullRef(ref levels)) levels = l;
            if (!Unsafe.IsNullRef(ref format)) format = chosen;
            return 0;
        }
    }

    // 008E3754's power-of-two loop: 1, doubled while below the value (from 2 up).
    private static uint UpToPowerOfTwo(uint value)
    {
        uint p = 1;
        if (1 < value)
            do p <<= 1; while (p < value);
        return p;
    }

    // 008E3754's level count: 1 plus the trailing zero bits.
    private static uint LevelCount(uint value)
    {
        uint n = 1;
        for (uint v = value; v != 0 && (v & 1) == 0; v >>= 1) n++;
        return n;
    }
}
