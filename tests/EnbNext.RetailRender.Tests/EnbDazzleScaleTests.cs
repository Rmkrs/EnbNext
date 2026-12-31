namespace EnbNext.RetailRender.Tests;

// DazzleRenderObjClass's own vt+0x164 Scale 0096BAB0: +0xE8 times the argument.
public sealed class EnbDazzleScaleTests
{
    [Fact]
    public void ScaleMultipliesTheSizeScaleOnly()
    {
        var dazzle = new EnbDazzleRenderObjClass(0);
        Assert.Equal(1f, dazzle.DazzleScale);
        float radius = dazzle.Radius, intensity = dazzle.LensflareIntensity;
        EnbRenderObjClass obj = dazzle;
        obj.Scale(2f);
        Assert.Equal(2f, dazzle.DazzleScale);
        obj.Scale(0.3f);
        Assert.Equal(2f * 0.3f, dazzle.DazzleScale);
        Assert.Equal(radius, dazzle.Radius);
        Assert.Equal(intensity, dazzle.LensflareIntensity);
    }
}
