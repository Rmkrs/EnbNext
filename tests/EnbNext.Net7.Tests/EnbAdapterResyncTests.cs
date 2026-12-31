using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The Next layers run at MainView's transitional point change GL behind the D3D8-over-GL adapter, and the
/// wrapper's state cache does not send a state again that it believes is set; the adapter re-sends the GL side of its
/// device state (the depth, blend and cull states that were set, the viewport) at the end of DrawNotYetSwitchedNextLayers,
/// so the next draws (and the next frame's first states) find GL as the device state says.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAdapterResyncTests
{
    private static void SetStates(EnbOpenGlDX8Device device)
    {
        device.SetRenderState(0x17, 4);  // ZFUNC LESSEQUAL
        device.SetRenderState(0xE, 0);   // ZWRITEENABLE off
        device.SetRenderState(0x1B, 1);  // ALPHABLENDENABLE
        device.SetRenderState(0x13, 5);  // SRCBLEND SRCALPHA
        device.SetRenderState(0x14, 6);  // DESTBLEND INVSRCALPHA
        device.SetRenderState(0x16, 2);  // CULLMODE CW
        device.SetViewport(new EnbDX8Viewport { X = 0, Y = 0, Width = 640, Height = 480, MinZ = 0f, MaxZ = 1f });
    }

    private static readonly string[] Resent =
        ["DepthFunc 203", "DepthMask 0", "Enable BE2", "BlendFunc 302 303", "Enable B44", "CullFace 405", "Viewport 0 0 640 480", "DepthRange 0 1"];

    [Fact]
    public void TheSetStatesAreSentAgain()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            SetStates(device);
            EnbOpenGlDX8DeviceTests.Calls.Clear();
            device.ResyncGlState();
            var calls = EnbOpenGlDX8DeviceTests.Calls;
            foreach (var call in Resent) Assert.Contains(call, calls);
            // The blend factors once.
            Assert.Single(calls, c => c.StartsWith("BlendFunc", StringComparison.Ordinal));
        });

    [Fact]
    public void AStateNeverSetIsNotSent()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            EnbOpenGlDX8DeviceTests.Calls.Clear();
            device.ResyncGlState();
            Assert.Empty(EnbOpenGlDX8DeviceTests.Calls);
        });
}
