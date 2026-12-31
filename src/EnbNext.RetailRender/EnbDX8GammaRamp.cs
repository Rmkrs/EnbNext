namespace EnbNext.RetailRender;

/// <summary>D3DGAMMARAMP (0x600 bytes): 256 red words, then 256 green, then 256 blue, as the gamma set 00926E80 builds
/// it on its stack.</summary>
public sealed class EnbDX8GammaRamp
{
    /// <summary>+0x000: the red words.</summary>
    public readonly ushort[] Red = new ushort[256];
    /// <summary>+0x200: the green words.</summary>
    public readonly ushort[] Green = new ushort[256];
    /// <summary>+0x400: the blue words.</summary>
    public readonly ushort[] Blue = new ushort[256];
}
