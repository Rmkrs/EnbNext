namespace EnbNext.RetailRender.Tests;

public sealed class EnbDX8ShaderTests
{
    // Opaque: depth LESSEQUAL (3 -> 4), depth write, colour write, src ONE (1<<14), dst ZERO (0), cull, texturing, gradient 1.
    private const uint Opaque = 3 | 0x8 | 0x10 | (1u << 14) | 0x80000 | 0x10000 | (1u << 10);

    private static List<string> States(RecordingDX8Device device)
        => device.Calls.Where(call => call.StartsWith("SetRenderState", StringComparison.Ordinal)).ToList();

    [Fact]
    public void OpaqueShaderWritesItsGroupsInRetailOrder()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), ForceShader = false };
        wrapper.SetShader(Opaque);
        Assert.Equal(EnbDX8DirtyMask.Shader, wrapper.Dirty);
        wrapper.ApplyDirtyState();
        Assert.Equal(["SetRenderState 1B 0", "SetRenderState 1D 0", "SetRenderState 17 4", "SetRenderState E 1", "SetRenderState 16 2", "SetRenderState F 0"], States(device));
        Assert.Equal(["SetTextureStageState 0 1 4", "SetTextureStageState 0 2 2", "SetTextureStageState 0 3 0",
            "SetTextureStageState 0 4 4", "SetTextureStageState 0 5 2", "SetTextureStageState 0 6 0",
            "SetTextureStageState 1 1 1", "SetTextureStageState 1 2 2", "SetTextureStageState 1 3 1",
            "SetTextureStageState 1 4 1", "SetTextureStageState 1 5 2", "SetTextureStageState 1 6 1"],
            device.Calls.Where(call => call.StartsWith("SetTextureStageState", StringComparison.Ordinal)));
        Assert.Equal(EnbDX8DirtyMask.None, wrapper.Dirty);
    }

    [Fact]
    public void OnlyChangedGroupsAreWrittenAndTheCacheFiltersRepeats()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), ForceShader = false };
        wrapper.SetShader(Opaque); wrapper.ApplyDirtyState();
        device.Calls.Clear();
        wrapper.SetShader(Opaque);
        Assert.Equal(EnbDX8DirtyMask.None, wrapper.Dirty);
        wrapper.SetShader(Opaque & ~0x8u);
        wrapper.ApplyDirtyState();
        Assert.Equal(["SetRenderState E 0"], device.Calls);
        device.Calls.Clear();
        wrapper.SetRenderState(0xE, 0);
        Assert.Empty(device.Calls);
        wrapper.SetTextureStageState(2, 1, 1); wrapper.SetTextureStageState(2, 1, 1);
        Assert.Equal(2, device.Calls.Count);
    }

    [Fact]
    public void AlphaBlendAndAlphaTestFollowTheTables()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), ForceShader = false };
        // src SRCALPHA (2<<14), dst INVSRCALPHA (5<<5), alpha test.
        wrapper.SetShader(0x10 | (2u << 14) | (5u << 5) | 0x40000);
        wrapper.ApplyDirtyState();
        Assert.Equal(["SetRenderState 13 5", "SetRenderState 14 6", "SetRenderState 1B 1", "SetRenderState 18 60",
            "SetRenderState 19 7", "SetRenderState 1D 0", "SetRenderState 17 1", "SetRenderState E 0", "SetRenderState 16 1",
            "SetRenderState F 1"], States(device));
        device.Calls.Clear();
        wrapper.SetShader(0x10 | (3u << 14) | (1u << 5) | 0x40000);
        wrapper.ApplyDirtyState();
        Assert.Equal(["SetRenderState 13 6", "SetRenderState 14 2", "SetRenderState 18 9F", "SetRenderState 19 4"], States(device));
    }

    [Fact]
    public void ColourWriteOffBlendsZeroOne()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), ForceShader = false };
        wrapper.SetShader(1u << 14 | 0x8);
        wrapper.ApplyDirtyState();
        Assert.Equal(["SetRenderState 13 1", "SetRenderState 14 2", "SetRenderState 1B 1", "SetRenderState 1D 0",
            "SetRenderState 17 1", "SetRenderState E 1", "SetRenderState 16 1", "SetRenderState F 0"], States(device));
    }

    [Fact]
    public void FogNeedsCapsAndSceneFog()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), ForceShader = false, FogColor = 0x123456 };
        wrapper.SetShader(0x100);
        wrapper.ApplyDirtyState();
        Assert.Contains("SetRenderState 1C 0", device.Calls);
        Assert.DoesNotContain(device.Calls, call => call.StartsWith("SetRenderState 22", StringComparison.Ordinal));
        wrapper.FogOn = true; wrapper.ForceShader = true;
        wrapper.SetShader(0x100); wrapper.ApplyDirtyState();
        Assert.Contains("SetRenderState 1C 1", device.Calls);
        Assert.Contains("SetRenderState 22 123456", device.Calls);
    }

    [Fact]
    public void StageOneSingleDisableBecomesSelectArg2()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), ForceShader = false };
        // texturing, colour func 2 (MODULATE), alpha func 0.
        wrapper.SetShader(0x10 | (1u << 14) | 0x10000 | (2u << 20));
        wrapper.ApplyDirtyState();
        Assert.Contains("SetTextureStageState 1 1 4", device.Calls);
        Assert.Contains("SetTextureStageState 1 4 3", device.Calls);
        device.Calls.Clear();
        wrapper.SetShader(0x10 | (1u << 14) | 0x10000 | (6u << 20));
        wrapper.ApplyDirtyState();
        Assert.Contains("SetTextureStageState 1 1 A", device.Calls);
        Assert.Contains("SetTextureStageState 1 2 1", device.Calls);
        Assert.Contains("SetTextureStageState 1 3 2", device.Calls);
    }

    [Fact]
    public void PatchSegmentsAreWrittenAsAFloat()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), ForceShader = false, PatchSegments = 4 };
        wrapper.SetShader(0x20000);
        wrapper.ApplyDirtyState();
        Assert.Contains($"SetRenderState A4 {BitConverter.SingleToUInt32Bits(4f):X}", device.Calls);
    }
}
