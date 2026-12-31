using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The end of a frame hands it over and does not wait for the graphics card.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOpenGlPresentTests
{
    [Fact]
    public void Present_makes_no_call_of_the_graphics_library()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            EnbOpenGlDX8DeviceTests.Calls.Clear();
            Assert.Equal(0, device.Present());
            Assert.Empty(EnbOpenGlDX8DeviceTests.Calls);
        });

    [Fact]
    public void The_display_depth_is_the_mode_sets()
    {
        // 00BB9C50 is 32 in the image; the mode set writes it.
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device());
        Assert.Equal(32, dx8.DisplayBitDepth);
        dx8.BitDepth = 16;
        Assert.Equal(16, dx8.DisplayBitDepth);
    }

    [Fact]
    public void A_frame_presented_without_a_wait_is_the_one_that_was_drawn()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            // 00924890: EndScene, then Present; the count of the frames goes on.
            var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
            uint frames = (uint)dx8.PresentedFrames;
            dx8.EndSceneAndPresent(true);
            Assert.Equal(frames + 1, (uint)dx8.PresentedFrames);
            Assert.False(dx8.DeviceLost);
            dx8.EndSceneAndPresent(false);
            Assert.Equal(frames + 1, (uint)dx8.PresentedFrames);
        });
}
