using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

internal static class EnbDX8TextureTestExtensions
{
    /// <summary>CreateTexture (vt+0x50) that must succeed, as the adapter's own texture.</summary>
    public static EnbNext.Engine.EnbOpenGlDX8Texture MakeTexture(this IEnbDX8Device device, int width, int height, int levels, uint usage, uint format, int pool)
    {
        Assert.Equal(0, device.CreateTexture(width, height, levels, usage, format, pool, out var texture));
        return (EnbNext.Engine.EnbOpenGlDX8Texture)texture!;
    }
}
