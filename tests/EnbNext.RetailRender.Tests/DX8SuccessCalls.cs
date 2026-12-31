using EnbNext.RetailRender;

// The namespace encloses both test projects that compile this file.
namespace EnbNext;

/// <summary>The device calls of a test that expects them to succeed: the result is checked and the object given.</summary>
internal static class DX8SuccessCalls
{
    public static IEnbDX8VertexBuffer CreateVertexBuffer(this IEnbDX8Device device, int length, uint usage, uint fvf, int pool)
    {
        Assert.Equal(0, device.CreateVertexBuffer(length, usage, fvf, pool, out var buffer));
        return buffer!;
    }

    public static IEnbDX8IndexBuffer CreateIndexBuffer(this IEnbDX8Device device, int length, uint usage, uint format, int pool)
    {
        Assert.Equal(0, device.CreateIndexBuffer(length, usage, format, pool, out var buffer));
        return buffer!;
    }

    public static uint CreateVertexShader(this IEnbDX8Device device, uint[] declaration, byte[] function, uint usage)
    {
        Assert.Equal(0, device.CreateVertexShader(declaration, function, out uint handle, usage));
        return handle;
    }

    public static Span<byte> Lock(this IEnbDX8VertexBuffer? buffer, int offset, int size, uint flags)
    {
        Assert.Equal(0, buffer!.Lock(offset, size, out var bits, flags));
        return bits;
    }

    public static Span<byte> Lock(this IEnbDX8IndexBuffer? buffer, int offset, int size, uint flags)
    {
        Assert.Equal(0, buffer!.Lock(offset, size, out var bits, flags));
        return bits;
    }
}
