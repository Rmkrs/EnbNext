using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbDX8ApplyDirtyStateTests
{
    [Fact]
    public void FullMaskAppliesInRetailOrder()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var vb = new RecordingDX8Device.Buffer(64); var ib = new RecordingDX8Device.Buffer(64);
        wrapper.SetLight(0, new EnbDX8Light { Type = 3 });
        wrapper.SetWorldTransform(Matrix4x4.CreateTranslation(1, 2, 3));
        wrapper.SetViewTransform(Matrix4x4.CreateTranslation(0, 0, -5));
        wrapper.SetVertexBuffer(vb, 0, 32, 0x152, 4);
        wrapper.SetIndexBuffer(ib, 5);
        wrapper.ApplyDirtyState();
        Assert.Equal(["SetLight 0", "LightEnable 0 True", "SetTransform 100", "SetTransform 2", "SetStreamSource 0 32",
            "SetVertexShader 152", "SetStreamSource 1 0", "SetIndices 5"], device.Calls);
        Assert.Equal(EnbDX8DirtyMask.None, wrapper.Dirty);
    }

    [Fact]
    public void UnchangedTransformsAreNotSentAgain()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        var world = Matrix4x4.CreateTranslation(1, 2, 3);
        wrapper.SetWorldTransform(world); wrapper.SetViewTransform(Matrix4x4.Identity);
        wrapper.ApplyDirtyState();
        device.Calls.Clear();
        wrapper.SetWorldTransform(world); wrapper.SetViewTransform(Matrix4x4.Identity);
        wrapper.ApplyDirtyState();
        Assert.Empty(device.Calls);
    }

    [Fact]
    public void EmptyMaskMakesNoCallAndIdentityBitsStay()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        wrapper.ApplyDirtyState();
        Assert.Empty(device.Calls);
        wrapper.SetWorldIdentity();
        wrapper.Dirty |= EnbDX8DirtyMask.ViewIdentity;
        wrapper.ApplyDirtyState();
        Assert.Equal(EnbDX8DirtyMask.WorldIdentity | EnbDX8DirtyMask.ViewIdentity, wrapper.Dirty);
    }

    [Fact]
    public void DisabledLightIsTurnedOffOnlyWhenTheDeviceHasItOn()
    {
        var device = new RecordingDX8Device();
        var wrapper = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        wrapper.SetLight(1, null);
        wrapper.ApplyDirtyState();
        Assert.Empty(device.Calls);
        wrapper.SetLight(1, new EnbDX8Light { Type = 3 }); wrapper.ApplyDirtyState();
        device.Calls.Clear();
        wrapper.SetLight(1, null); wrapper.ApplyDirtyState();
        Assert.Equal(["LightEnable 1 False"], device.Calls);
    }

    [Fact]
    public void BitsWithoutAnApplyThrow()
    {
        // Retail's material slot only ever holds a VertexMaterialClass.
        var wrapper = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() };
        wrapper.SetMaterial(new object());
        Assert.Throws<InvalidCastException>(wrapper.ApplyDirtyState);
    }
}
