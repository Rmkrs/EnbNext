namespace EnbNext.RetailRender.Tests;

public sealed class EnbDX8TextureMaterialTests
{
    [Fact]
    public void SettersMarkOnlyAChange()
    {
        var wrapper = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        var texture = new object();
        wrapper.SetTexture(1, texture);
        Assert.Same(texture, wrapper.CachedTextures[1]);
        Assert.Equal(EnbDX8DirtyMask.Texture1, wrapper.Dirty);
        wrapper.Dirty = 0;
        wrapper.SetTexture(1, texture);
        Assert.Equal(EnbDX8DirtyMask.None, wrapper.Dirty);
        wrapper.SetMaterial(texture);
        Assert.Equal(EnbDX8DirtyMask.Material, wrapper.Dirty);
    }

    [Fact]
    public void NullTextureUnbindsOnlyAnAppliedOne()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(stages: 2) };
        wrapper.AppliedTextures[1] = new RecordingDX8Device.Texture(1, 1, 1, 0x15);
        wrapper.Dirty = EnbDX8DirtyMask.Texture0 | EnbDX8DirtyMask.Texture1;
        wrapper.ApplyDirtyState();
        Assert.Equal(["SetTexture 1"], device.Calls);
        Assert.Null(wrapper.AppliedTextures[1]);
        wrapper.Dirty = EnbDX8DirtyMask.Texture1;
        wrapper.ApplyDirtyState();
        Assert.Equal(["SetTexture 1"], device.Calls);
    }

    [Fact]
    public void NullMaterialSendsTheDefaultMaterialAndResetsStates()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(), Dirty = EnbDX8DirtyMask.Material };
        wrapper.ApplyDirtyState();
        var expected = new List<string> { "SetRenderState 89 0", "SetMaterial", "SetRenderState 93 0", "SetRenderState 91 0", "SetRenderState 94 0" };
        for (int stage = 0; stage < 8; stage++)
        {
            expected.Add($"SetTextureStageState {stage} B {stage:X}");
            expected.Add($"SetTextureStageState {stage} 18 0");
        }
        Assert.Equal(expected, device.Calls);
        // Through the caches: a second apply sends only the material and the uncached stage states (stages 2..7, 0x18).
        device.Calls.Clear();
        wrapper.Dirty = EnbDX8DirtyMask.Material;
        wrapper.ApplyDirtyState();
        var again = new List<string> { "SetMaterial" };
        for (int stage = 2; stage < 8; stage++) again.Add($"SetTextureStageState {stage} 18 0");
        Assert.Equal(again, device.Calls);
    }

    [Fact]
    public void ASetTextureReachesApply()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(stages: 1), TexturesEnabled = false };
        wrapper.SetTexture(0, new EnbTextureClass(wrapper, "a.tga", 0, 0, false));
        wrapper.TexturesEnabled = true;
        wrapper.ApplyDirtyState();
        Assert.Contains("SetTextureStageState 0 D 1", device.Calls);
        wrapper.SetTexture(0, new object());
        Assert.Throws<InvalidCastException>(wrapper.ApplyDirtyState);
    }
}
