using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbDX8LightClassTests
{
    private static EnbLightClass Directional() => new(1)
    {
        Type = 1, Intensity = 0.5f,
        Ambient = new Vector3(0.2f, 0.4f, 0.6f), Diffuse = new Vector3(1, 0.5f, 0.25f), Specular = new Vector3(0.8f, 0.8f, 0.8f),
        AttenuationStart = 2, AttenuationEnd = 10, SpotAngle = 0.75f, Falloff = 1.5f, Direction = new Vector3(0, -1, 0),
        Transform = new EnbMatrix3D { M11 = 1, M22 = 1, M33 = 1, M14 = 3, M24 = 4, M34 = 5 },
    };

    [Fact]
    public void ADirectionalLightIsBuilt()
    {
        var wrapper = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var light = Directional();
        wrapper.SetLightClass(2, light);
        var built = wrapper.Light(2);
        Assert.Equal(3u, built.Type);
        Assert.Equal(new Vector4(light.Diffuse * 0.5f, 1), built.Diffuse);
        Assert.Equal(new Vector4(light.Specular * 0.5f, 1), built.Specular);
        Assert.Equal(new Vector4(light.Ambient * 0.5f, 1), built.Ambient);
        Assert.Equal(new Vector3(3, 4, 5), built.Position);
        Assert.Equal(light.Direction, built.Direction);
        Assert.Equal((10f, 1.5f, 1f, 0.5f, 0f), (built.Range, built.Falloff, built.Attenuation0, built.Attenuation1, built.Attenuation2));
        Assert.Equal((0.75f, 0.75f), (built.Theta, built.Phi));
        Assert.True(wrapper.LightEnabled(2));
        Assert.Equal(4u << 2, (uint)wrapper.Dirty & (4u << 2));
    }

    [Theory]
    [InlineData(0, 1u)]
    [InlineData(2, 2u)]
    public void PointAndSpotMap(int type, uint expected)
    {
        var wrapper = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var light = Directional();
        light.Type = type;
        wrapper.SetLightClass(0, light);
        Assert.Equal(expected, wrapper.Light(0).Type);
    }

    [Fact]
    public void EqualAttenuationsGiveZero()
    {
        var wrapper = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var light = Directional();
        light.AttenuationStart = light.AttenuationEnd = 4;
        wrapper.SetLightClass(0, light);
        Assert.Equal(0f, wrapper.Light(0).Attenuation1);
    }

    [Fact]
    public void ApplySendsTheBuiltLight()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        wrapper.SetLightClass(1, Directional());
        wrapper.ApplyDirtyState();
        Assert.Equal(["SetLight 1", "LightEnable 1 True"], device.Calls.Where(c => c.Contains("Light", StringComparison.Ordinal)));
        Assert.Equal(wrapper.Light(1), Assert.Single(device.Lights));
    }

    [Fact]
    public void AnyOtherTypeLeavesTheZeroedD3DType()
    {
        var light = Directional();
        light.Type = 3;
        var wrapper = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        wrapper.SetLightClass(0, light);
        Assert.Equal(0u, wrapper.Light(0).Type);
    }

    private static EnbMultiListClass<EnbLightClass> List(params EnbLightClass[] lights)
    {
        var list = new EnbMultiListClass<EnbLightClass>();
        foreach (var light in lights) list.AddTail(light);
        return list;
    }

    [Fact]
    public void SceneLightsReplaceTheFourSlots()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        wrapper.SetSceneLights(List(Directional(), Directional(), Directional(), Directional()));
        wrapper.ApplyDirtyState();
        device.Calls.Clear();
        wrapper.SetSceneLights(List(Directional(), Directional()));
        Assert.True(wrapper.LightEnabled(0) && wrapper.LightEnabled(1));
        Assert.False(wrapper.LightEnabled(2) || wrapper.LightEnabled(3));
        wrapper.ApplyDirtyState();
        Assert.Equal(["SetLight 0", "LightEnable 0 True", "SetLight 1", "LightEnable 1 True", "LightEnable 2 False", "LightEnable 3 False"],
            device.Calls.Where(c => c.Contains("Light", StringComparison.Ordinal)));
    }

    [Fact]
    public void AnEmptyListAfterNothingSendsNoLight()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        wrapper.SetSceneLights(List());
        wrapper.ApplyDirtyState();
        Assert.DoesNotContain(device.Calls, c => c.Contains("Light", StringComparison.Ordinal));
    }

    [Fact]
    public void FiveLightsSetOnlyFourSlots()
    {
        var wrapper = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var lights = Enumerable.Range(0, 5).Select(i => { var l = Directional(); l.Falloff = i; return l; }).ToArray();
        wrapper.SetSceneLights(List(lights));
        Assert.All(Enumerable.Range(0, 4), i => Assert.Equal((float)i, wrapper.Light(i).Falloff));
    }
}
