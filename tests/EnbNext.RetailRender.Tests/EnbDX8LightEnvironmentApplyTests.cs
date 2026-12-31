using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbDX8LightEnvironmentApplyTests
{
    private static EnbLightEnvironmentClass Env(Vector3 ambient, params (Vector3 Direction, Vector3 Diffuse)[] lights)
    {
        var env = new EnbLightEnvironmentClass();
        env.Reset(Vector3.Zero, ambient);
        foreach (var (direction, diffuse) in lights)
        {
            env.Entries[env.Count] = new EnbLightEnvironmentEntry { Direction = direction, Diffuse = diffuse };
            env.Count++;
        }
        return env;
    }

    [Fact]
    public void TheEnvironmentWritesTheAmbientAndItsEntriesAsDirectionalLights()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var environment = Env(new Vector3(1f, 0.5f, 0f), (new Vector3(0, 0, 1), Vector3.One), (new Vector3(1, 0, 0), new Vector3(0.5f, 0, 0)));
        wrapper.ApplyLightEnvironment(environment, true);
        Assert.Equal(["SetRenderState 8B FF7F00"], device.Calls);
        Assert.Equal(environment, wrapper.LightEnvironment);
        Assert.Equal((EnbDX8DirtyMask)0x3C, wrapper.Dirty);
        wrapper.ApplyDirtyState();
        Assert.Equal(["SetRenderState 8B FF7F00", "SetLight 0", "LightEnable 0 True", "SetLight 1", "LightEnable 1 True"], device.Calls);
    }

    [Fact]
    public void TheSameAmbientIsFilteredAndFewerEntriesSwitchTheRestOff()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        wrapper.ApplyLightEnvironment(Env(Vector3.Zero, (Vector3.UnitZ, Vector3.One), (Vector3.UnitX, Vector3.One)), true);
        wrapper.ApplyDirtyState();
        device.Calls.Clear();
        wrapper.ApplyLightEnvironment(Env(Vector3.Zero, (Vector3.UnitY, Vector3.One)), true);
        wrapper.ApplyDirtyState();
        Assert.Equal(["SetLight 0", "LightEnable 0 True", "LightEnable 1 False"], device.Calls);
    }

    [Fact]
    public void ADisabledOrMissingEnvironmentIsOnlyStored()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var environment = new EnbLightEnvironmentClass();
        wrapper.ApplyLightEnvironment(environment, false);
        Assert.Equal(environment, wrapper.LightEnvironment);
        wrapper.ApplyLightEnvironment(default, true);
        Assert.True(wrapper.LightEnvironment.IsNull);
        Assert.Empty(device.Calls);
        Assert.Equal(EnbDX8DirtyMask.None, wrapper.Dirty);
    }

    [Fact]
    public void AnUnknownLightTypeLeavesTheD3DTypeZero()
    {
        var wrapper = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        wrapper.SetLightClass(0, new EnbLightClass(0) { Type = 5 });
        Assert.Equal(0u, wrapper.Light(0).Type);
        Assert.Equal((EnbDX8DirtyMask)4, wrapper.Dirty & (EnbDX8DirtyMask)4);
    }

    [Fact]
    public void TheAttenuationTermComparesWithTheDoubleEpsilon()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        // |start - end| = 1e-5f is below the double 1e-5, so retail writes 0.
        var light = new EnbLightClass(0) { AttenuationStart = 0f, AttenuationEnd = 1e-5f };
        Assert.True((double)1e-5f < 1e-5);
        wrapper.SetLightClass(0, light);
        Assert.Equal(0f, wrapper.Light(0).Attenuation1);
    }

    [Fact]
    public void TheCopyConstructorCopiesTheLightFieldsButNotTheBase()
    {
        var light = new EnbLightClass(1) { Intensity = 2f, Diffuse = new Vector3(0.1f, 0.2f, 0.3f), SpotAngle = 0.5f };
        light.Transform.M14 = 7f;
        var copy = (EnbLightClass)light.Clone();
        Assert.Equal((1, 2f, new Vector3(0.1f, 0.2f, 0.3f), 0.5f), (copy.Type, copy.Intensity, copy.Diffuse, copy.SpotAngle));
        Assert.Equal(0f, copy.Transform.M14);
        Assert.Equal(0, (int)(copy.Bits & EnbRenderObjBits.ForceVisible));
    }
}
