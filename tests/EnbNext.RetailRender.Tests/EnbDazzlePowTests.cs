using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The dazzle powers go through the CRT pow 00A27C90: 0096AA70's three and Render's history weight with
/// its frame count loaded exactly by FILD.</summary>
public sealed class EnbDazzlePowTests
{
    [Fact]
    public void TheIntegerFormLoadsTheCountExactly()
    {
        // 2^24 + 1 is not a float; as a float y it would be even and give a positive result.
        Assert.Equal(-1f, EnbX87.CrtPow(-1f, (1u << 24) + 1u));
        Assert.Equal(1f, EnbX87.CrtPow(-1f, 1u << 24));
        Assert.Equal(0.125f, EnbX87.CrtPow(0.5f, 3u));
        Assert.Equal(EnbX87.CrtPow(0.9f, 7f), EnbX87.CrtPow(0.9f, 7u));
    }

    [Fact]
    public void TheIntensitiesUseTheCrtPow()
    {
        var type = new EnbDazzleTypeClass(new EnbDazzleTypeInit()) { DazzleArea = 1f, DazzleSizePow = 0.7f, DazzleIntensityPow = 1.3f,
            DazzleIntensity = 1f, HaloIntensity = 1f, HaloIntensityPow = 2.5f };
        float intensity = 0f, size = 0f, halo = 1f;
        var camDir = new Vector3(0f, 0f, -1f);
        var dir = new Vector3(0f, MathF.Sqrt(0.75f), 0.5f);
        type.ComputeIntensities(ref intensity, ref size, ref halo, camDir, Vector3.Zero, dir, 4f);
        Assert.Equal(EnbX87.CrtPow(0.5f, 0.7f), size);
        Assert.Equal(EnbX87.CrtPow(0.5f, 1.3f), intensity);
        Assert.Equal(EnbX87.CrtPow(0.5f, 2.5f), halo);
    }
}
