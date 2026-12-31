using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>SurfaceClass on the retail heap (0x10, vtable 00B11A28: vt+0 0045CC10 through thunk 00406573, vt+4 the scalar deleting
/// destructor 0094D5D0): +0x04 the reference count, +0x08 the IDirect3DSurface8, +0x0C its WW3D format. This is the pointer to
/// one: an assignment copies the pointer and counts nothing, <c>default</c> is null.</summary>
public readonly unsafe struct EnbSurfaceClass : IEquatable<EnbSurfaceClass>
{
    private struct Block
    {
        /// <summary>+0x00, +0x04.</summary>
        public EnbHeapRefCountClass Counted;
        /// <summary>+0x08.</summary>
        public EnbManagedRef D3DSurface;
        /// <summary>+0x0C.</summary>
        public int Format;
    }

    [ThreadStatic]
    private static int t_live;

    private readonly Block* _block;

    private static readonly EnbHeapRefCountClassVt* s_table = MakeTable();

    private static EnbHeapRefCountClassVt* MakeTable()
    {
        var table = EnbRetailHeap.StaticTable<EnbHeapRefCountClassVt>(typeof(EnbSurfaceClass));
        table->DeleteThis = &EnbHeapRefCountClass.DeleteThis;
        table->ScalarDeletingDestructor = &Delete;
        return table;
    }

    /// <summary>The surfaces this thread made and did not free yet, for the tests.</summary>
    public static int LiveOfThread => t_live;

    /// <summary>Whether the pointer is null.</summary>
    public bool IsNull => _block == null;

    /// <summary>+0x04.</summary>
    public int RefCount => _block->Counted.RefCount;

    /// <summary>+4 + 1.</summary>
    public void AddRef() => _block->Counted.RefCount++;

    /// <summary>+4 - 1, and at 0 vt+0.</summary>
    public void ReleaseRef() => EnbHeapRefCountClass.ReleaseRef(&_block->Counted);

    /// <summary>+0x08: the IDirect3DSurface8 (one reference of its own, released by the destructor).</summary>
    public IEnbDX8Surface? D3DSurface => _block->D3DSurface.Get<IEnbDX8Surface>();
    /// <summary>+0x0C: 00995980 of the description's Format.</summary>
    public int Format => _block->Format;

    /// <summary>0094D680(surface): ref 1, the vtable, +0x08 = surface and its AddRef (vt+4) when there is one; then
    /// GetDesc (vt+0x20) through +0x08 into a zeroed 0x20-byte description (a failure goes to 00921140, which only formats
    /// the error text) and +0x0C = 00995980(Format). With no surface retail calls GetDesc through null.</summary>
    public EnbSurfaceClass(IEnbDX8Surface? surface)
    {
        _block = Allocate();
        _block->D3DSurface.Take(surface);
        var desc = surface!.GetDesc();
        _block->Format = EnbDX8Wrapper.FromD3DFormat(desc.Format);
    }

    private EnbSurfaceClass(Block* block) => _block = block;

    // AllocateMemory(0x10), and what the three constructors begin with: ref 1, +0x08 = 0, the vtable.
    private static Block* Allocate()
    {
        var block = EnbRetailHeap.AllocateMemory<Block>();
        block->Counted.RefCount = 1;
        block->D3DSurface.Construct();
        block->Counted.Vt = s_table;
        t_live++;
        return block;
    }

    /// <summary>0094D590(width, height, format) (thiscall, RET 0xC): +0x0C = format, ref 1, +0x08 = 0, the vtable
    /// 00B11A28, then +0x08 = 00925F30(width, height, format) (the device's image surface; its one reference is this
    /// object's, no AddRef).</summary>
    public static EnbSurfaceClass Create(EnbDX8Wrapper dx8, int width, int height, int format)
    {
        var block = Allocate();
        block->Format = format;
        block->D3DSurface.TakeOver(dx8.CreateImageSurface(width, height, format));
        return new(block);
    }

    /// <summary>0094D610(name) (thiscall): ref 1, +0x08 = 0, the vtable 00B11A28; +0x08 = 00925F80(name) (its one
    /// reference is this object's, no AddRef); GetDesc (vt+0x20) into a zeroed description (00921140 on a failure, which
    /// only formats the text); +0x0C = 00995980(Format).</summary>
    public static EnbSurfaceClass FromFile(EnbDX8Wrapper dx8, IEnbFileFactory files, string name)
    {
        var block = Allocate();
        var surface = dx8.CreateSurfaceFromFile(files, name);
        block->D3DSurface.TakeOver(surface);
        block->Format = EnbDX8Wrapper.FromD3DFormat(surface!.GetDesc().Format);
        return new(block);
    }

    /// <summary>The alpha bits of a WW3D format as 0094E2A0 / 0094DFC0 read them (the byte table 0094E44C over the jump
    /// table 0094E43C of format - 2, 0..0x16): 2, 9, 10, 12, 15 -&gt; 8; 6, 0x15 -&gt; 1; 7, 0x10, 0x16..0x18 -&gt; 4; any
    /// other 0.</summary>
    public static int AlphaBits(int format) => format switch
    {
        2 or 9 or 10 or 12 or 15 => 8,
        6 or 0x15 => 1,
        7 or 0x10 or 0x16 or 0x17 or 0x18 => 4,
        _ => 0,
    };

    /// <summary>The alpha mask of 0094E2A0 / 0094DFC0: 1 alpha bit -&gt; 1, 4 -&gt; 0xF, 8 -&gt; 0xFF, else 0.</summary>
    public static int AlphaMask(int alphaBits) => alphaBits switch { 1 => 1, 4 => 0xF, 8 => 0xFF, _ => 0 };

    /// <summary>0094E2A0(x) (thiscall, RET 4): GetDesc into a zeroed description; the format (00995980), its alpha bits
    /// and mask, its bytes a pixel (the table 0094E474 over 0094E464, as <see cref="BytesPerPixel"/>); the RECT (x, 0, x +
    /// 1, Height) locked READONLY (0x10); for each row y while y &lt; Height (signed) the pixel's last byte (bits + bytes
    /// - 1 + y * pitch) shifted right by 8 - alpha bits and tested with the mask: set -&gt; unlocked, false. None set:
    /// unlocked, true (the column is empty).</summary>
    public bool ColumnIsEmpty(int x)
    {
        var surface = D3DSurface!;
        var desc = surface.GetDesc();
        int format = EnbDX8Wrapper.FromD3DFormat(desc.Format);
        int alphaBits = AlphaBits(format);
        int mask = AlphaMask(alphaBits);
        int n = BytesPerPixel(format);
        int height = desc.Height;
        var bits = surface.LockRect(new EnbD3DXRect(x, 0, x + 1, height), 0x10, out int pitch).Span;
        int at = n - 1;
        for (int y = 0; y < height; y++)
        {
            if (((byte)mask & (byte)(bits[at] >> (8 - alphaBits))) != 0)
            {
                surface.UnlockRect();
                return false;
            }
            at += pitch;
        }
        surface.UnlockRect();
        return true;
    }

    /// <summary>0094DFC0(min, max) (thiscall, RET 8): GetDesc into a zeroed description; the format (00995980), its alpha
    /// bits and mask, its bytes a pixel; the RECT (min.x, min.y, max.x, max.y) locked READONLY (0x10). The found box starts
    /// as min = max's corner and max = min's corner; for y from min.y while y &lt; max.y and x from min.x while x &lt;
    /// max.x (signed) the pixel's last byte (bits + (y - min.y) * pitch + (x - min.x + 1) * bytes - 1) shifted right by 8 -
    /// alpha bits and tested with the mask; set -&gt; found min.x = x when it is &gt;= x, found max.x = x when it is &lt;=
    /// x, found min.y = y when it is &gt;= y, found max.y = y when it is &lt;= y. Unlocked; max = the found max, min = the
    /// found min.</summary>
    public void AlphaBounds(ref int minX, ref int minY, ref int maxX, ref int maxY)
    {
        var surface = D3DSurface!;
        var desc = surface.GetDesc();
        int format = EnbDX8Wrapper.FromD3DFormat(desc.Format);
        int alphaBits = AlphaBits(format);
        int mask = AlphaMask(alphaBits);
        var bits = surface.LockRect(new EnbD3DXRect(minX, minY, maxX, maxY), 0x10, out int pitch).Span;
        int n = BytesPerPixel(format);
        int foundMinX = maxX, foundMinY = maxY, foundMaxX = minX, foundMaxY = minY;
        int row = 0;
        for (int y = minY; y < maxY; y++)
        {
            int at = row + n - 1;
            for (int x = minX; x < maxX; x++)
            {
                if (((byte)mask & (byte)(bits[at] >> (8 - alphaBits))) != 0)
                {
                    if (foundMinX >= x) foundMinX = x;
                    if (foundMaxX <= x) foundMaxX = x;
                    if (foundMinY >= y) foundMinY = y;
                    if (foundMaxY <= y) foundMaxY = y;
                }
                at += n;
            }
            row += pitch;
        }
        surface.UnlockRect();
        maxX = foundMaxX;
        maxY = foundMaxY;
        minX = foundMinX;
        minY = foundMinY;
    }

    private IEnbDX8Surface Surface(string address)
        => D3DSurface!;

    /// <summary>0094D720(out) (thiscall, RET 4): GetDesc (vt+0x20) of +0x08 into a zeroed description (00921140 on a
    /// failure, which only formats the text); out +0 = 00995980(Format), +4 = Width, +8 = Height.</summary>
    public (int Format, int Width, int Height) GetDescription()
    {
        var desc = Surface("0094D720").GetDesc();
        return (EnbDX8Wrapper.FromD3DFormat(desc.Format), desc.Width, desc.Height);
    }

    /// <summary>0094D780(&amp;pitch) (thiscall, RET 4): LockRect (vt+0x24) of +0x08 with no rect (the whole surface)
    /// and flags 0 into a zeroed D3DLOCKED_RECT (a failure goes to 00921140, which only formats the text); the pitch
    /// out; the bits returned.</summary>
    public Memory<byte> Lock(out int pitch) => Surface("0094D780").LockRect(null, 0, out pitch);

    /// <summary>0094E490(x, y, out) (thiscall, RET 0xC): the colour of one pixel, not right of the last column or below the last row; only that pixel is locked, for reading (0x10).</summary>
    public System.Numerics.Vector3 GetPixel(int x, int y)
    {
        var surface = Surface("0094E490");
        var desc = surface.GetDesc();
        x = x < desc.Width - 1 ? x : desc.Width - 1;
        y = y < desc.Height - 1 ? y : desc.Height - 1;
        var bits = surface.LockRect(new EnbD3DXRect(x, y, x + 1, y + 1), 0x10, out _).Span;
        var colour = ColourOf(EnbDX8Wrapper.FromD3DFormat(desc.Format), bits);
        surface.UnlockRect();
        return colour;
    }

    /// <summary>0094D310(out, format, bits) (cdecl): red, green and blue, 0 to 1. The formats 1 to 4, 6 and 7; for another (5 too) retail scales what the caller had there: black here.</summary>
    public static System.Numerics.Vector3 ColourOf(int format, ReadOnlySpan<byte> bits)
    {
        if (format is >= 1 and <= 3) return new System.Numerics.Vector3(bits[2], bits[1], bits[0]) * 0.003921569f;
        if (format is not (4 or 6 or 7)) return default;
        int v = bits[0] | bits[1] << 8;
        var (r, g, b) = format switch
        {
            4 => (v >> 8 & 0xF8, v >> 3 & 0xFC, (v & 0x1F) << 3),
            6 => (v >> 7 & 0xF8, v >> 2 & 0xF8, (v & 0x1F) << 3),
            _ => (v >> 4 & 0xF0, v & 0xF0, (v & 0xF) << 4),
        };
        return new System.Numerics.Vector3(r, g, b) * 0.003921569f;
    }

    /// <summary>0094D7E0 (fastcall): UnlockRect (vt+0x28) of +0x08 (00921140 on a failure).</summary>
    public void Unlock() => Surface("0094D7E0").UnlockRect();

    /// <summary>0094D800 (fastcall): GetDesc (vt+0x20) of +0x08 into a zeroed description (00921140 on a failure, which
    /// only formats the text); n = the byte table 0094D8FC over the jump table 0094D8EC of 00995980(Format) (the same
    /// values as <see cref="BytesPerPixel"/>); LockRect (vt+0x24) of the whole surface with flags 0; Height rows of
    /// Width * n zero bytes (REP STOSD, then STOSB), the bits advanced by the pitch; UnlockRect (vt+0x28).</summary>
    public void Clear()
    {
        var surface = D3DSurface!;
        var desc = surface.GetDesc();
        int n = BytesPerPixel(EnbDX8Wrapper.FromD3DFormat(desc.Format));
        var bits = surface.LockRect(null, 0, out int pitch).Span;
        int rowBytes = unchecked(desc.Width * n);
        int at = 0;
        for (uint rows = (uint)desc.Height; rows != 0; rows--)
        {
            bits.Slice(at, rowBytes).Clear();
            at += pitch;
        }
        surface.UnlockRect();
    }

    /// <summary>0094DD30(destX, destY, srcX, srcY, width, height, source) (thiscall, RET 0x1C): this surface's
    /// description and format (00995980), then the source's; the source rect (srcX, srcY, srcX + width, srcY + height)
    /// with right and bottom clamped (signed) to the source's Width / Height. The same format and the same Width and
    /// Height as the source: the device's CopyRects (vt+0x70) of that rect to the point (destX, destY), EnbDX8CallCount
    /// + 1. Otherwise the destination rect (destX, destY, destX + width, destY + height) clamped the same way to this
    /// surface and D3DXLoadSurfaceFromSurface 008E41E3(this, null, that rect, source, null, the source rect, filter 1
    /// NONE, 0) (a failure only formats the text, 00921140).</summary>
    public void Copy(EnbDX8Wrapper dx8, int destX, int destY, int srcX, int srcY, int width, int height, EnbSurfaceClass source)
    {
        var destination = Surface("0094DD30");
        var destDesc = destination.GetDesc();
        int destFormat = EnbDX8Wrapper.FromD3DFormat(destDesc.Format);
        var src = source.Surface("0094DD30");
        var srcDesc = src.GetDesc();
        int srcFormat = EnbDX8Wrapper.FromD3DFormat(srcDesc.Format);
        int right = unchecked(srcX + width), bottom = unchecked(srcY + height);
        if (right > srcDesc.Width) right = srcDesc.Width;
        if (bottom > srcDesc.Height) bottom = srcDesc.Height;
        var srcRect = new EnbD3DXRect(srcX, srcY, right, bottom);
        if (destFormat == srcFormat && destDesc.Width == srcDesc.Width && destDesc.Height == srcDesc.Height)
        {
            dx8.CopyRects(src, srcRect, destination, destX, destY);
            return;
        }
        int destRight = unchecked(destX + width), destBottom = unchecked(destY + height);
        if (destRight > destDesc.Width) destRight = destDesc.Width;
        if (destBottom > destDesc.Height) destBottom = destDesc.Height;
        EnbD3DXSurface.LoadSurfaceFromSurface(destination, null, new EnbD3DXRect(destX, destY, destRight, destBottom), src, null, srcRect, 1, 0);
    }

    /// <summary>0094DEC0(destX, destY, destWidth, destHeight, srcX, srcY, srcWidth, srcHeight, source) (thiscall, RET 0x24):
    /// this surface's description and format, then the source's (both unused); then D3DXLoadSurfaceFromSurface 008E41E3(this,
    /// null, (destX, destY, destX + destWidth, destY + destHeight), source, null, (srcX, srcY, srcX + srcWidth, srcY +
    /// srcHeight), filter 4 TRIANGLE, 0) (a failure only formats the text).</summary>
    public void LoadStretched(int destX, int destY, int destWidth, int destHeight, int srcX, int srcY, int srcWidth, int srcHeight, EnbSurfaceClass source)
    {
        var destination = Surface("0094DEC0");
        _ = EnbDX8Wrapper.FromD3DFormat(destination.GetDesc().Format);
        var src = source.Surface("0094DEC0");
        _ = EnbDX8Wrapper.FromD3DFormat(src.GetDesc().Format);
        EnbD3DXSurface.LoadSurfaceFromSurface(destination, null,
            new EnbD3DXRect(destX, destY, unchecked(destX + destWidth), unchecked(destY + destHeight)), src, null,
            new EnbD3DXRect(srcX, srcY, unchecked(srcX + srcWidth), unchecked(srcY + srcHeight)), 4, 0);
    }

    /// <summary>0094DBB0(width out, height out, bytes-per-pixel out, flip) (thiscall, RET 0x10): GetDesc into a zeroed
    /// description; n = the byte table 0094DD20 over the jump table 0094DD10 of 00995980(Format) (the same values as <see
    /// cref="BytesPerPixel"/>); the outs = Width, Height, n; a new buffer of Width * Height * n bytes (0041066D); LockRect
    /// (vt+0x24) of the whole surface with D3DLOCK_READONLY (0x10); Height rows of Width * n bytes copied from the bits
    /// (advanced by the pitch) to the buffer, from its first row down, or with flip from its last row up; UnlockRect
    /// (vt+0x28); the buffer returned, the caller frees it (none for a surface without pixels).</summary>
    public EnbNativeBlock? ReadPixels(out int width, out int height, out int bytesPerPixel, bool flip)
    {
        var surface = Surface("0094DBB0");
        var desc = surface.GetDesc();
        int n = BytesPerPixel(EnbDX8Wrapper.FromD3DFormat(desc.Format));
        width = desc.Width;
        height = desc.Height;
        bytesPerPixel = n;
        var block = EnbNativeBlock.TryMake(unchecked((uint)desc.Width * (uint)desc.Height * (uint)n));
        if (block is null) return null;
        var buffer = block.GetSpan();
        var bits = surface.LockRect(null, 0x10, out int pitch).Span;
        if ((uint)desc.Height != 0)
        {
            int rowBytes = unchecked(desc.Width * n);
            int forward = 0;
            int backward = unchecked((desc.Height - 1) * desc.Width * n);
            int at = 0;
            for (uint rows = (uint)desc.Height; rows != 0; rows--)
            {
                bits.Slice(at, rowBytes).CopyTo(buffer.Slice(flip ? backward : forward, rowBytes));
                at += pitch;
                backward -= rowBytes;
                forward += rowBytes;
            }
        }
        surface.UnlockRect();
        return block;
    }

    /// <summary>0094D910(data) (thiscall, RET 4): GetDesc into a zeroed description; n = the byte table 0094DA20 over
    /// the jump table 0094DA10 of 00995980(Format) (the same values as <see cref="BytesPerPixel"/>); LockRect
    /// (vt+0x24) of the whole surface with flags 0; Height rows of Width * n bytes copied from data (advanced by Width
    /// * n) to the bits (advanced by the pitch); UnlockRect (vt+0x28).</summary>
    public void WritePixels(ReadOnlySpan<byte> data)
    {
        var surface = Surface("0094D910");
        var desc = surface.GetDesc();
        int n = BytesPerPixel(EnbDX8Wrapper.FromD3DFormat(desc.Format));
        var bits = surface.LockRect(null, 0, out int pitch).Span;
        if ((uint)desc.Height != 0)
        {
            int rowBytes = unchecked(desc.Width * n);
            int from = 0, at = 0;
            for (uint rows = (uint)desc.Height; rows != 0; rows--)
            {
                data.Slice(from, rowBytes).CopyTo(bits.Slice(at, rowBytes));
                from += rowBytes;
                at += pitch;
            }
        }
        surface.UnlockRect();
    }

    /// <summary>vt+4 0094D5D0: the surface at +0x08 released (vt+8) and +0x08 = 0 when there is one; then the base vtable
    /// 00AE7FB0, and with bit 0 of the flags FreeMemory.</summary>
    private static void* Delete(EnbHeapRefCountClass* counted, byte flags)
    {
        ((Block*)counted)->D3DSurface.Release();
        if ((flags & 1) != 0)
        {
            EnbRetailHeap.FreeMemory(counted);
            t_live--;
        }
        return counted;
    }

    /// <summary>The same object (the pointers).</summary>
    public bool Equals(EnbSurfaceClass other) => _block == other._block;
    public override bool Equals(object? obj) => obj is EnbSurfaceClass other && Equals(other);
    public override int GetHashCode() => ((nint)_block).GetHashCode();
    public static bool operator ==(EnbSurfaceClass a, EnbSurfaceClass b) => a.Equals(b);
    public static bool operator !=(EnbSurfaceClass a, EnbSurfaceClass b) => !a.Equals(b);

    /// <summary>0094DA30's bytes per pixel of a WW3D format (the byte table 0094DB94 over the jump table 0094DB84,
    /// indexed by format - 1): 1 -> 3; 2, 3 -> 4; 4..7, 10, 11, 12, 15 -> 2; 8, 9, 13, 14, 16 -> 1; any other 0.</summary>
    public static int BytesPerPixel(int format) => format switch
    {
        1 => 3,
        2 or 3 => 4,
        4 or 5 or 6 or 7 or 10 or 11 or 12 or 15 => 2,
        8 or 9 or 13 or 14 or 16 => 1,
        _ => 0,
    };

    /// <summary>0094DA30(min, max, data) (thiscall, RET 0xC): GetDesc (vt+0x20) of +0x08 into a zeroed description
    /// (00921140 on a failure); n = BytesPerPixel(00995980(Format)); LockRect (vt+0x24) of the RECT (min.x, min.y, max.x,
    /// max.y) with flags 0; for y = min.y while y &lt; max.y (signed) the n * (max.x - min.x) bytes from data + (min.x +
    /// Width * y) * n (Width from the description) copied to the locked bits (REP MOVSD, then MOVSB), the bits advanced by
    /// the pitch; then UnlockRect (vt+0x28).</summary>
    public void CopyRect(int minX, int minY, int maxX, int maxY, ReadOnlySpan<byte> data)
    {
        var surface = D3DSurface!;
        var desc = surface.GetDesc();
        int n = BytesPerPixel(EnbDX8Wrapper.FromD3DFormat(desc.Format));
        var bits = surface.LockRect(new EnbD3DXRect(minX, minY, maxX, maxY), 0, out int pitch).Span;
        int rowBytes = (int)((uint)n * (uint)(maxX - minX));
        int at = 0;
        for (int y = minY; y < maxY; y++)
        {
            data.Slice((minX + desc.Width * y) * n, rowBytes).CopyTo(bits.Slice(at, rowBytes));
            at += pitch;
        }
        surface.UnlockRect();
    }
}
