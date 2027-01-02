namespace EnbNext.Rendering;

/// <summary>Optional machine-wide scene effects; Classic is the default.</summary>
// What a file of before does not have is as the constructor has it, and not nothing.
[method: System.Text.Json.Serialization.JsonConstructor]
public readonly record struct EnbEnhancedGraphicsOptions(bool Enabled, bool Bloom, bool Hdr = false, bool Supersampling = false, bool AnisotropicFiltering = false, int BloomStrength = 100)
{
    public static EnbEnhancedGraphicsOptions Default => new(false, true);
    public bool AnisotropicFilteringActive => Enabled && AnisotropicFiltering;
    public bool SupersamplingActive => Enabled && Supersampling;
    public bool HdrActive => Enabled && Hdr;
    /// <summary>At no strength there is nothing of it to draw.</summary>
    public bool BloomActive => Enabled && Bloom && BloomStrength > 0;
    /// <summary>How much of its light is added, 0 to 1.</summary>
    public float BloomPart => Math.Clamp(BloomStrength, 0, 100) / 100f;
}
