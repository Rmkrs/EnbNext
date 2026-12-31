namespace EnbNext.RetailRender.Tests;

/// <summary>0093B510: the shader is applied.</summary>
public sealed class EnbDX8ShaderApplyTests
{
    private const uint Texturing = 0x10000, ColourWrite = 0x10, SrcOne = 1u << 14;

    private static (RecordingDX8Device Device, EnbDX8Wrapper Wrapper) Fresh(uint caps = uint.MaxValue)
    {
        var device = new RecordingDX8Device();
        return (device, new EnbDX8Wrapper(device) { Caps = TestCaps.Make(textureOpCaps: caps), ForceShader = false });
    }

    private static string? Stage(RecordingDX8Device device, int stage, uint type)
        => device.Calls.LastOrDefault(call => call.StartsWith($"SetTextureStageState {stage} {type:X} ", StringComparison.Ordinal));

    [Fact]
    public void ForceShaderIsClearedAfterWrite()
    {
        var (_, wrapper) = Fresh();
        wrapper.ForceShader = true;
        wrapper.SetShader(0);
        wrapper.ApplyDirtyState();
        Assert.False(wrapper.ForceShader);
        wrapper.SetShader(0);
        Assert.Equal(EnbDX8DirtyMask.None, wrapper.Dirty);
    }

    [Fact]
    public void StagesFirstThenReassertInRetailOrder()
    {
        var (device, wrapper) = Fresh();
        wrapper.SetShader(ColourWrite | SrcOne | Texturing | 0x8 | 0x20000);
        wrapper.ApplyDirtyState();
        int lastStage = device.Calls.FindLastIndex(call => call.StartsWith("SetTextureStageState", StringComparison.Ordinal));
        Assert.Equal(["SetRenderState 1D 0", "SetRenderState 17 1", "SetRenderState E 1", "SetRenderState 16 1",
            $"SetRenderState A4 {BitConverter.SingleToUInt32Bits(1f):X}", "SetRenderState F 0"], device.Calls.Skip(lastStage + 1));
        // A state set elsewhere is re-asserted on the next apply that leaves a changed bit.
        wrapper.SetRenderState(0x17, 8);
        device.Calls.Clear();
        wrapper.SetShader(ColourWrite | SrcOne | Texturing | 0x2000 | 0x20000);
        wrapper.ApplyDirtyState();
        Assert.Equal(["SetRenderState 1D 1", "SetRenderState 17 1", "SetRenderState E 0"], device.Calls);
    }

    [Fact]
    public void GradientsTwoAndFiveChangeOnlyTheColourOp()
    {
        var (device, wrapper) = Fresh();
        wrapper.SetShader(ColourWrite | SrcOne | Texturing | (2u << 10));
        wrapper.ApplyDirtyState();
        Assert.Equal("SetTextureStageState 0 1 7", Stage(device, 0, 1));
        Assert.Equal("SetTextureStageState 0 4 4", Stage(device, 0, 4));
        wrapper.SetShader(ColourWrite | SrcOne | Texturing | (5u << 10));
        wrapper.ApplyDirtyState();
        Assert.Equal("SetTextureStageState 0 1 5", Stage(device, 0, 1));
        Assert.Equal("SetTextureStageState 0 4 4", Stage(device, 0, 4));
    }

    [Fact]
    public void BumpGradientsTakeCurrentAsAlphaArg2()
    {
        var (device, wrapper) = Fresh();
        wrapper.SetShader(ColourWrite | SrcOne | Texturing | (3u << 10));
        wrapper.ApplyDirtyState();
        Assert.Equal("SetTextureStageState 0 1 16", Stage(device, 0, 1));
        Assert.Equal("SetTextureStageState 0 4 1", Stage(device, 0, 4));
        Assert.Equal("SetTextureStageState 0 6 1", Stage(device, 0, 6));
    }

    [Theory]
    [InlineData(3u, 0x40u, 7u)]   // ADDSMOOTH missing -> case 4 -> ADD
    [InlineData(3u, 0u, 1u)]      // ... and no ADD -> DISABLE
    [InlineData(9u, 0x40u, 7u)]
    [InlineData(10u, 0u, 1u)]
    [InlineData(11u, 0x8u, 4u)]   // MODULATE2X missing -> case 2 -> MODULATE
    [InlineData(11u, 0u, 1u)]
    [InlineData(12u, 0u, 1u)]     // no device flag, no ADD -> DISABLE
    [InlineData(12u, 0x40u, 7u)]
    public void StageOneFallbacksCheckTheirCaps(uint colourFunc, uint caps, uint op)
    {
        var (device, wrapper) = Fresh(caps);
        wrapper.SetShader(ColourWrite | SrcOne | Texturing | (colourFunc << 20));
        wrapper.ApplyDirtyState();
        Assert.Equal($"SetTextureStageState 1 1 {op:X}", Stage(device, 1, 1));
    }

    [Fact]
    public void ColourSixWithoutCapsKeepsItsArgs()
    {
        var (device, wrapper) = Fresh(0);
        wrapper.SetShader(ColourWrite | SrcOne | Texturing | (6u << 20));
        wrapper.ApplyDirtyState();
        Assert.Equal("SetTextureStageState 1 1 1", Stage(device, 1, 1));
        Assert.Equal("SetTextureStageState 1 2 2", Stage(device, 1, 2));
        Assert.Equal("SetTextureStageState 1 3 1", Stage(device, 1, 3));
    }

    [Fact]
    public void StageMasksAreSeparate()
    {
        var (device, wrapper) = Fresh();
        wrapper.SetShader(ColourWrite | SrcOne | Texturing);
        wrapper.ApplyDirtyState();
        device.Calls.Clear();
        wrapper.SetShader(ColourWrite | SrcOne | Texturing | (2u << 20));
        wrapper.ApplyDirtyState();
        Assert.All(device.Calls.Where(call => call.StartsWith("SetTextureStageState", StringComparison.Ordinal)),
            call => Assert.StartsWith("SetTextureStageState 1 ", call, StringComparison.Ordinal));
        device.Calls.Clear();
        wrapper.SetShader(ColourWrite | SrcOne | Texturing | (2u << 20) | (1u << 10));
        wrapper.ApplyDirtyState();
        Assert.All(device.Calls.Where(call => call.StartsWith("SetTextureStageState", StringComparison.Ordinal)),
            call => Assert.StartsWith("SetTextureStageState 0 ", call, StringComparison.Ordinal));
    }

    [Fact]
    public void FirstApplyAfterInitIsForced()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        Assert.True(wrapper.ForceShader);
        wrapper.SetShader(0);
        wrapper.ApplyDirtyState();
        Assert.Equal(["SetRenderState 13 1", "SetRenderState 14 2", "SetRenderState 1B 1", "SetRenderState 1C 0"],
            device.Calls.Take(4));
        Assert.Contains("SetRenderState F 0", device.Calls);
        Assert.False(wrapper.ForceShader);
    }
}
