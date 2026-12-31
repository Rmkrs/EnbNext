namespace EnbNext.RetailRender.Tests;

public sealed class EnbDX8DefaultStateTests
{
    private static readonly (uint State, uint Value)[] Expected =
    [
        (0x07, 1), (0x09, 2), (0x0E, 1), (0x0F, 0), (0x13, 2), (0x14, 1), (0x16, 2), (0x17, 4), (0x18, 0), (0x19, 4),
        (0x1A, 0), (0x1B, 0), (0x1C, 0), (0x1D, 0), (0x2F, 0), (0x34, 0), (0x35, 1), (0x36, 1), (0x37, 1), (0x38, 8),
        (0x39, 0), (0x3A, 0xFFFFFFFF), (0x3B, 0xFFFFFFFF), (0x3C, 0), (0x88, 1), (0x89, 0), (0x8D, 1), (0x99, 0),
        (0xA8, 0xF), (0xAB, 1),
    ];

    private static readonly (uint Type, Func<int, uint> Value)[] Stage =
    [
        (1, _ => 1), (2, _ => 2), (3, _ => 0), (4, _ => 1), (5, _ => 2), (6, _ => 0), (11, s => (uint)s), (13, _ => 1),
        (14, _ => 1), (15, _ => 0), (24, _ => 0),
    ];

    [Fact]
    public void InvalidatingSendsTheSameValueAgain()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        dx8.SetRenderState(7, 1);
        dx8.SetRenderState(7, 1);
        dx8.SetTextureStageState(0, 1, 4);
        dx8.ForceShader = false;
        dx8.InvalidateStateCaches();
        dx8.SetRenderState(7, 1);
        dx8.SetTextureStageState(0, 1, 4);
        Assert.Equal(["SetRenderState 7 1", "SetTextureStageState 0 1 4", "SetRenderState 7 1", "SetTextureStageState 0 1 4"], device.Calls);
        Assert.True(dx8.ForceShader);
    }

    [Fact]
    public void TheDefaultStatesGoOutInOrder()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(stages: 2) };
        dx8.CachedTextures[0] = new object();
        dx8.CachedTextures[1] = new object();
        dx8.Dirty = 0;
        dx8.SetDefaultStates();
        var expected = Expected.Select(e => $"SetRenderState {e.State:X} {e.Value:X}").ToList();
        for (int s = 0; s < 2; s++)
            expected.AddRange(Stage.Select(e => $"SetTextureStageState {s} {e.Type:X} {e.Value(s):X}"));
        expected.Add("SetVertexShader 252");
        Assert.Equal(expected, device.Calls);
        Assert.Equal((null, null), (dx8.CachedTextures[0], dx8.CachedTextures[1]));
        Assert.Equal((EnbDX8DirtyMask)0xC0, dx8.Dirty & (EnbDX8DirtyMask)0xC0);
    }

    [Fact]
    public void ASecondCallIsCached()
    {
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(stages: 2) };
        dx8.SetDefaultStates();
        device.Calls.Clear();
        dx8.Dirty = 0;
        dx8.CachedTextures[1] = new object();
        dx8.SetDefaultStates();
        Assert.Empty(device.Calls);
        // 00927507: only a stage that had a texture is dirty.
        Assert.Equal((EnbDX8DirtyMask)0x80, dx8.Dirty & (EnbDX8DirtyMask)0xC0);
    }
}
