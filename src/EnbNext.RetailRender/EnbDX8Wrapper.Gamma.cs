namespace EnbNext.RetailRender;

/// <summary>WW3D's gamma set 00919090 with the wrapper's 00926E80, and the texture reduction set 00918CB0.</summary>
public sealed partial class EnbDX8Wrapper
{
    /// <summary>C0063D: the device is windowed. The DX8 init 009211C0 clears it; Set_Device_Resolution 00923070 sets it
    /// from its fifth argument (-1 keeps it, else != 0) and copies it into the present parameters' Windowed (C005D4);
    /// 00917840 and the display-mode reads 00923B50 / 00923B80 return it. The gamma set 00926E80 gives the ramp to the
    /// device only while it is clear.</summary>
    public bool Windowed;

    /// <summary>00919090(gamma, bright, contrast, calibrate) (cdecl): 00926E80 with its fifth argument 1.</summary>
    public void SetGamma(float gamma, float bright, float contrast, bool calibrate)
        => SetGamma(gamma, bright, contrast, calibrate, true);

    /// <summary>00926E80(gamma, bright, contrast, calibrate, useLimit) (cdecl): gamma
    /// below 0.6 (00AEC88C; FCOM, TEST AH,1, so NaN too) is 0.6, else above 6.0 (00B024F4; TEST AH,0x41) is 6.0; bright
    /// -0.5 (00AF3F1C) .. 0.5 (00AE7930) and contrast 0.5 .. 2.0 (00AE7964) the same way; inv = 1.0f / gamma; the call
    /// count C006AC + 1; offset = useLimit ? (contrast - 1.0f) * contrast * 0.5f : 0. For i in 0..255: x = (float)i *
    /// 0.00390625f (00AE9AAC) - offset (FST float), below 0 (00AE7244) 0, else above 1 1; y = _CIpow(x, inv) (00A27C90)
    /// * contrast + bright, clamped 0..1 the same way; __ftol(y * 65535.0f (00AE8734)) into the red, green and blue word
    /// i. Then with the caps' gamma (C006A0 +0xDE) and C0063D clear: the device (C00660) vt+0x48 SetGammaRamp(calibrate,
    /// ramp); else, in a window, the desktop DC's SetDeviceGammaRamp, for all that is on the desktop. Next never touches the desktop: its device changes its own picture by the ramp, in a window
    /// as on the whole screen.</summary>
    public void SetGamma(float gamma, float bright, float contrast, bool calibrate, bool useLimit)
    {
        if (!(gamma >= 0.6f)) gamma = 0.6f;
        else if (gamma > 6f) gamma = 6f;
        if (!(bright >= -0.5f)) bright = -0.5f;
        else if (bright > 0.5f) bright = 0.5f;
        if (!(contrast >= 0.5f)) contrast = 0.5f;
        else if (contrast > 2f) contrast = 2f;
        float inv = 1f / gamma;
        CallCount++;
        uint flags = calibrate ? 1u : 0u;
        float offset = useLimit ? (contrast - 1f) * contrast * 0.5f : 0f;
        var ramp = new EnbDX8GammaRamp();
        for (int i = 0; i < 256; i++)
        {
            float x = (float)i * 0.00390625f - offset;
            if (!(x >= 0f)) x = 0f;
            else if (x > 1f) x = 1f;
            float y = EnbX87.CrtPow(x, inv) * contrast + bright;
            if (!(y >= 0f)) y = 0f;
            else if (y > 1f) y = 1f;
            ushort word = unchecked((ushort)EnbX87.Ftol(y * 65535f));
            ramp.Red[i] = word;
            ramp.Green[i] = word;
            ramp.Blue[i] = word;
        }
        Device.SetGammaRamp(flags, ramp);
    }

    /// <summary>00918CB0(level) (cdecl): only when BFAE80 differs from level: BFAE80 = level and, with an asset manager
    /// (DAT_00BFAEE0; none: nothing more), the loader flush 009497B0, then 0094BA10 (Invalidate) on every texture of
    /// its name table (bucket 0 .. capacity - 1, each chain).</summary>
    public void SetTextureReduction(int level)
    {
        if (TextureReduction == level) return;
        TextureReduction = level;
        var manager = EnbW3DAssetManager.Instance;
        if (manager is null) return;
        EnbTextureLoader.FlushPendingLoadTasks();
        foreach (var texture in manager.WalkTextures()) texture.Invalidate();
    }
}
