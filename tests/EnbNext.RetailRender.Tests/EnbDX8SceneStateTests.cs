using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbDX8SceneStateTests
{
    [Fact]
    public void AmbientChopsAndIsCached()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        wrapper.SetSceneAmbient(new Vector3(0.5f, 0.25f, 1f));
        Assert.Equal(["SetRenderState 8B 7F3FFF"], device.Calls);
        Assert.Equal(new Vector3(0.5f, 0.25f, 1f), wrapper.SceneAmbient);
        wrapper.SetSceneAmbient(new Vector3(0.5f, 0.25f, 1f));
        Assert.Single(device.Calls);
        wrapper.SetSceneAmbient(new Vector3(0.999f, 0f, 0f));
        Assert.Equal("SetRenderState 8B FE0000", device.Calls[^1]);
        wrapper.SetSceneAmbient(Vector3.Zero);
        Assert.Equal("SetRenderState 8B 0", device.Calls[^1]);
    }

    [Fact]
    public void FogColourIsPackedByChopAndWritesNoState()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), ForceShader = false };
        wrapper.SetSceneFogColor(true, new Vector3(0.5f, 0.25f, 1f));
        Assert.True(wrapper.FogOn);
        Assert.Equal(0x7F3FFFu, wrapper.FogColor);
        Assert.Empty(device.Calls);
        wrapper.SetShader(0x100);
        wrapper.ApplyDirtyState();
        Assert.Contains("SetRenderState 1C 1", device.Calls);
        Assert.Contains("SetRenderState 22 7F3FFF", device.Calls);
    }

    /// <summary>00965531: the next scene has another fog, and its first shader is the one the last scene ended with.</summary>
    [Fact]
    public void EachSceneHasItsOwnFogThoughTheShaderIsTheSame()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        void Scene(bool on, Vector3 colour)
        {
            device.Calls.Clear();
            wrapper.SetSceneFogColor(on, colour);
            wrapper.SetShader(0x100);
            wrapper.ApplyDirtyState();
        }

        Scene(false, Vector3.Zero);
        Assert.Contains("SetRenderState 1C 0", device.Calls);
        Scene(true, new Vector3(1f, 0f, 0f));
        Assert.Contains("SetRenderState 1C 1", device.Calls);
        Assert.Contains("SetRenderState 22 FF0000", device.Calls);
        Scene(true, new Vector3(0f, 0f, 1f));
        Assert.Contains("SetRenderState 22 FF", device.Calls);
        Scene(false, Vector3.Zero);
        Assert.Contains("SetRenderState 1C 0", device.Calls);
    }

    [Fact]
    public void FogStartThenEnd()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        wrapper.SetSceneFog(10f, 500f);
        Assert.Equal([$"SetRenderState 24 {BitConverter.SingleToUInt32Bits(10f):X}", $"SetRenderState 25 {BitConverter.SingleToUInt32Bits(500f):X}"], device.Calls);
    }
}
