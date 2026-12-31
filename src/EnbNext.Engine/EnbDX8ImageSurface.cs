using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The OpenGL adapter's IDirect3DSurface8 for CreateImageSurface (D3DPOOL_SYSTEMMEM): the pixels in a
/// native block of their own (<see cref="EnbNativeBlock"/>), pitch width * bytes per pixel or the 4 x 4 blocks of a DXT format, lockable whole or by rect.</summary>
public sealed class EnbDX8ImageSurface : IEnbDX8Surface
{
    private readonly EnbNativeBlock _bits;
    private readonly int _width, _height;
    private readonly uint _format;

    /// <summary>A surface of zeroes; none for a side of 0, a format without bytes, a DXT side that is not in fours, or without memory.</summary>
    public static EnbDX8ImageSurface? TryMake(int width, int height, uint format)
        => width > 0 && height > 0 && (!EnbOpenGlDX8Texture.IsCompressed(format) || ((width | height) & 3) == 0)
            && EnbNativeBlock.TryMake((long)RowBytes(format, width) * Rows(format, height)) is { } bits ? new(width, height, format, bits) : null;

    private static int RowBytes(uint format, int width) => EnbOpenGlDX8Texture.IsCompressed(format) ? EnbOpenGlDX8Texture.Pitch(format, width) : width * BytesPerPixel(format);
    private static int Rows(uint format, int height) => EnbOpenGlDX8Texture.Rows(format, height);

    // D3D8 takes a rect of a DXT surface only on its blocks; it may end where the surface ends.
    private static bool OnBlocks(uint format, EnbD3DXRect r, int width, int height) => !EnbOpenGlDX8Texture.IsCompressed(format)
        || ((r.Left | r.Top) & 3) == 0 && ((r.Right & 3) == 0 || r.Right == width) && ((r.Bottom & 3) == 0 || r.Bottom == height)
        && r.Left >= 0 && r.Top >= 0 && r.Left < r.Right && r.Top < r.Bottom && r.Right <= width && r.Bottom <= height;

    private EnbDX8ImageSurface(int width, int height, uint format, EnbNativeBlock bits)
    {
        _bits = bits;
        _width = width;
        _height = height;
        _format = format;
    }

    // Only a surface nobody released.
    ~EnbDX8ImageSurface() => _bits.Free();

    /// <summary>The D3DFORMAT's bytes a pixel for the formats the adapter makes image surfaces of besides DXT, 0 for any other.</summary>
    public static int BytesPerPixel(uint format) => format switch
    {
        20 => 3,
        21 or 22 => 4,
        23 or 24 or 25 or 26 => 2,
        0x1C or 0x32 => 1,
        _ => 0,
    };

    public EnbDX8SurfaceDesc GetDesc() => new() { Format = _format, Width = _width, Height = _height, Size = (uint)_bits.Length };
    /// <summary>The references: 1 for the caller of CreateImageSurface.</summary>
    internal int References { get; private set; } = 1;
    public void AddRef() => References++;
    /// <summary>The last reference frees the pixels.</summary>
    public void Release()
    {
        if (--References != 0) return;
        _bits.Free();
        GC.SuppressFinalize(this);
    }
    public Memory<byte> LockRect(EnbD3DXRect? rect, uint flags, out int pitch)
    {
        pitch = 0;
        if (rect is { } on && !OnBlocks(_format, on, _width, _height)) return default;
        pitch = RowBytes(_format, _width);
        int at = rect is { } r ? (Rows(_format, r.Top + 1) - 1) * pitch + RowBytes(_format, r.Left + 1) - RowBytes(_format, 1) : 0;
        return _bits.Memory[at..];
    }
    public void UnlockRect() { }

    /// <summary>CopyRects with D3D8 semantics for one rect: both surfaces locked, the rect's rows copied to the point;
    /// D3DERR_INVALIDCALL when the formats differ or a rect of a DXT surface is not on its blocks.</summary>
    public static int CopyRects(IEnbDX8Surface source, EnbD3DXRect rect, IEnbDX8Surface destination, int x, int y)
    {
        var s = source.GetDesc();
        var d = destination.GetDesc();
        var to0 = new EnbD3DXRect(x, y, x + rect.Right - rect.Left, y + rect.Bottom - rect.Top);
        if (s.Format != d.Format || !OnBlocks(s.Format, rect, s.Width, s.Height) || !OnBlocks(d.Format, to0, d.Width, d.Height)) return EnbD3DX.InvalidCall;
        int rowBytes = RowBytes(s.Format, rect.Right - rect.Left), rows = Rows(s.Format, rect.Bottom - rect.Top);
        var from = source.LockRect(rect, 0x10, out int sourcePitch).Span;
        var to = destination.LockRect(to0, 0, out int destinationPitch).Span;
        for (int row = 0; row < rows; row++)
            from.Slice(row * sourcePitch, rowBytes).CopyTo(to.Slice(row * destinationPitch, rowBytes));
        destination.UnlockRect();
        source.UnlockRect();
        return 0;
    }
}
