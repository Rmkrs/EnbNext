using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbLightEnvironmentAddTests
{
    private static EnbLightClass Light(int type, Vector3 position, Vector3 diffuse, Vector3 ambient)
    {
        var light = new EnbLightClass(type)
        {
            AttenuationStart = 0f,
            AttenuationEnd = 10f,
            Diffuse = diffuse,
            Ambient = ambient,
        };
        light.Transform = EnbMatrix3D.Identity;
        light.Transform.M14 = position.X;
        light.Transform.M24 = position.Y;
        light.Transform.M34 = position.Z;
        return light;
    }

    private static EnbLightEnvironmentClass Env(Vector3 ambient)
    {
        var env = new EnbLightEnvironmentClass();
        env.Reset(Vector3.Zero, ambient);
        return env;
    }

    [Fact]
    public void ResetSetsTheCountPositionAndAmbient()
    {
        var env = new EnbLightEnvironmentClass();
        env.Count = 3;
        env.Reset(new Vector3(1, 2, 3), new Vector3(0.5f, 0.25f, 0.125f));
        Assert.Equal(0, env.Count);
        Assert.Equal(new Vector3(1, 2, 3), env.ObjectPosition);
        Assert.Equal(new Vector3(0.5f, 0.25f, 0.125f), env.Ambient);
    }

    [Fact]
    public void APointLightIsNormalizedAndAttenuated()
    {
        var env = Env(new Vector3(0.1f));
        env.AddLight(Light(0, new Vector3(3, 4, 0), Vector3.One, Vector3.One));
        Assert.Equal(1, env.Count);
        var e = env.Entries[0];
        float inv = 1f / 5f;
        Assert.Equal(new Vector3(inv * 3f, inv * 4f, inv * 0f), e.Direction);
        Assert.Equal(new Vector3(0.5f), e.Diffuse);
        Assert.Equal(new Vector3(0.5f), e.Ambient);
        Assert.False(e.Folded);
        Assert.Equal(new Vector3(0.5f + 0.1f), env.Ambient);
    }

    [Fact]
    public void ASpotLightAppliesTheConeTerm()
    {
        var env = Env(Vector3.Zero);
        var spot = Light(2, new Vector3(0, 0, 5), Vector3.One, Vector3.Zero);
        spot.Direction = new Vector3(0, 0, -1);
        spot.SpotCosine = 0.5f;
        env.AddLight(spot);
        Assert.Equal(new Vector3(0, 0, 1), env.Entries[0].Direction);
        Assert.Equal(new Vector3(0.5f), env.Entries[0].Diffuse);
    }

    [Fact]
    public void ADirectionalLightTakesTheNegatedThirdColumn()
    {
        var env = Env(Vector3.Zero);
        env.AddLight(Light(1, new Vector3(9, 9, 9), new Vector3(0.3f), new Vector3(0.2f)));
        var e = env.Entries[0];
        Assert.Equal(new Vector3(-0f, -0f, -1f), e.Direction);
        Assert.Equal(new Vector3(0.3f), e.Diffuse);
        Assert.Equal(new Vector3(0.2f), env.Ambient);
    }

    [Fact]
    public void AZeroDiffuseFoldsIntoTheAmbientAndIsNotListed()
    {
        var env = Env(Vector3.Zero);
        env.AddLight(Light(0, new Vector3(5, 0, 0), Vector3.Zero, Vector3.One));
        Assert.Equal(0, env.Count);
        Assert.Equal(new Vector3(0.5f), env.Ambient);
    }

    [Fact]
    public void EntriesAreSortedByDiffuseStrengthAndCappedAtFour()
    {
        var env = Env(Vector3.Zero);
        foreach (var s in new[] { 0.2f, 0.9f, 0.5f, 0.1f, 0.7f })
            env.AddLight(Light(1, Vector3.Zero, new Vector3(s), Vector3.Zero));
        Assert.Equal(4, env.Count);
        Assert.Equal([0.9f, 0.7f, 0.5f, 0.2f], [env.Entries[0].Diffuse.X, env.Entries[1].Diffuse.X, env.Entries[2].Diffuse.X, env.Entries[3].Diffuse.X]);
    }

    [Fact]
    public void TheFillIntensityScalesTheDiffuseByTheLightIntensity()
    {
        var env = Env(Vector3.Zero);
        env.FillIntensity = 1f;
        var light = Light(1, Vector3.Zero, new Vector3(0.5f), Vector3.Zero);
        light.Intensity = 0.5f;
        env.AddLight(light);
        Assert.Equal(new Vector3(0.25f), env.Entries[0].Diffuse);
    }

    [Fact]
    public void AnUnknownTypeAddsTheUnwrittenStackEntry()
    {
        var env = Env(Vector3.Zero);
        env.AddLight(Light(3, Vector3.Zero, Vector3.One, Vector3.One));
        Assert.Equal(1, env.Count);
        Assert.Equal(Vector3.Zero, env.Entries[0].Diffuse);
        Assert.Equal(Vector3.Zero, env.Ambient);
    }

    [Fact]
    public void TheFillLightTakesTheComplementaryHueOppositeTheLights()
    {
        var env = Env(Vector3.Zero);
        env.FillIntensity = 1f;
        env.AddLight(Light(1, Vector3.Zero, new Vector3(1, 0, 0), Vector3.Zero));
        env.PreRenderUpdate(EnbMatrix3D.Identity);
        Assert.Equal(2, env.Count);
        var fill = env.Entries[1];
        float sector = 180f * 0.016666668f;
        float f = sector - 3;
        Assert.Equal(new Vector3(0f, 1f - f, 1f), fill.Diffuse);
        float r = EnbCollisionMath.InvSqrt(1f);
        Assert.Equal(new Vector3(-0f * r * -1f, -0f * r * -1f, -1f * r * -1f), fill.Direction);
        Assert.Equal(fill.Diffuse, env.ViewEntries[1].Diffuse);
        Assert.Equal(fill.Direction, env.ViewEntries[1].Direction);
    }

    [Fact]
    public void AGreyLightGivesAGreyFillScaledByTheIntensity()
    {
        var env = Env(Vector3.Zero);
        env.FillIntensity = 0.5f;
        env.AddLight(Light(1, Vector3.Zero, new Vector3(0.8f), Vector3.Zero));
        env.PreRenderUpdate(EnbMatrix3D.Identity);
        Assert.Equal(new Vector3(0.8f * 0.5f), env.Entries[1].Diffuse);
    }

    [Fact]
    public void AZeroViewDirectionBecomesUnitX()
    {
        var env = Env(Vector3.Zero);
        var light = Light(1, Vector3.Zero, Vector3.One, Vector3.Zero);
        light.Transform = default;
        env.AddLight(light);
        env.PreRenderUpdate(EnbMatrix3D.Identity);
        Assert.Equal(1f, env.ViewEntries[0].Direction.X);
        Assert.Equal(Vector3.One, env.ViewEntries[0].Diffuse);
    }
}
