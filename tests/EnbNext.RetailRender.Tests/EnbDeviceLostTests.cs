namespace EnbNext.RetailRender.Tests;

/// <summary>The device-lost path of DX8WrapperEndSceneAndPresent 00924890: a failed Present tests the cooperative level;
/// D3DERR_DEVICENOTRESET resets the device (009179F0, the stream / index slots, 009507A0 / 00951670, 00995C70, 00A07E60,
/// Reset(00C005B8), 00A07E00, the shader constant caches, 00995CB0, 00921C20, 00921880); a device still lost sleeps 200
/// ms (009DF020). The texture recovery registry (00995C20 / 00995C70 / 00995CB0, entry vtable 00B119E8).</summary>
[Collection("EnbWW3DBeginEndRender")]
public sealed class EnbDeviceLostTests : IDisposable
{
    private const int DeviceLost = unchecked((int)0x88760868);
    private const int DeviceNotReset = unchecked((int)0x88760869);
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;
    private readonly List<uint> _sleeps = [];
    private readonly Action<uint> _hostSleep = EnbDX8Wrapper.HostSleep;

    public EnbDeviceLostTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make(), SystemModules = new EnbLandDisplacementTests.NoSystemModules() };
        EnbDX8Wrapper.HostSleep = ms => _sleeps.Add(ms);
    }

    public void Dispose()
    {
        EnbDX8Wrapper.HostSleep = _hostSleep;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
    }

    private List<string> CallsAfterPresent() => _device.Calls.Skip(_device.Calls.IndexOf("Present") + 1).ToList();

    [Fact]
    public void A_presented_frame_clears_the_lost_byte_and_counts()
    {
        _dx8.DeviceLost = true;
        _dx8.PresentedFrames = 4;
        _dx8.EndSceneAndPresent(true);
        Assert.False(_dx8.DeviceLost);
        Assert.Equal(5, _dx8.PresentedFrames);
        Assert.DoesNotContain("TestCooperativeLevel", _device.Calls);
        Assert.Empty(_sleeps);
    }

    [Fact]
    public void The_readiness_recovery_of_a_device_not_lost_tests_nothing()
    {
        Assert.Equal(0, EnbWW3D.RecoverDevice(_dx8));
        Assert.DoesNotContain("TestCooperativeLevel", _device.Calls);
    }

    [Fact]
    public void The_readiness_recovery_gives_up_on_any_level_but_not_reset_and_keeps_the_lost_byte()
    {
        _dx8.DeviceLost = true;
        _device.CooperativeLevels.Enqueue(0);
        _device.CooperativeLevels.Enqueue(DeviceLost);
        Assert.Equal(5, EnbWW3D.RecoverDevice(_dx8)); // 00921C70: only 0x88760869 goes on, 0 included
        Assert.True(_dx8.DeviceLost);
        Assert.Equal(5, EnbWW3D.RecoverDevice(_dx8));
        Assert.True(_dx8.DeviceLost);
        Assert.Empty(_device.Resets);
        Assert.Empty(_sleeps);
    }

    [Fact]
    public void The_readiness_recovery_resets_a_device_not_reset_and_clears_the_lost_byte()
    {
        _dx8.PresentParameters = new EnbDX8PresentParameters { BackBufferWidth = 800, BackBufferHeight = 600 };
        _dx8.DeviceLost = true;
        _dx8.PresentedFrames = 9;
        _device.CooperativeLevels.Enqueue(DeviceNotReset);
        _device.CooperativeLevels.Enqueue(0);
        int calls = _dx8.CallCount;
        Assert.True(_dx8.RecoverLostDevice());
        Assert.False(_dx8.DeviceLost);
        Assert.Equal(0, _dx8.PresentedFrames);
        Assert.Equal(800u, (uint)Assert.Single(_device.Resets).BackBufferWidth);
        Assert.Equal(2, _device.Calls.Count(c => c == "TestCooperativeLevel"));
        Assert.True(_device.Calls.IndexOf("Reset") < _device.Calls.LastIndexOf("TestCooperativeLevel"));
        Assert.True(_dx8.CallCount > calls); // Reset and 00921880's sends are counted
        Assert.Empty(_sleeps);
    }

    [Fact]
    public void The_readiness_recovery_without_the_device_up_skips_the_reset_and_fails_while_still_lost()
    {
        _dx8.DeviceCreated = false;
        _dx8.DeviceLost = true;
        _device.CooperativeLevels.Enqueue(DeviceNotReset);
        _device.CooperativeLevels.Enqueue(DeviceNotReset);
        Assert.False(_dx8.RecoverLostDevice());
        Assert.Empty(_device.Resets);
        Assert.True(_dx8.DeviceLost);
    }

    [Fact]
    public void A_lost_device_sleeps_200_ms_without_a_reset()
    {
        _device.PresentResult = DeviceLost;
        _device.CooperativeLevels.Enqueue(DeviceLost);
        _dx8.PresentedFrames = 5;
        int calls = _dx8.CallCount;
        _dx8.EndSceneAndPresent(true);
        Assert.True(_dx8.DeviceLost);
        Assert.Equal(5, _dx8.PresentedFrames);
        Assert.Equal([200u], _sleeps);
        Assert.Empty(_device.Resets);
        Assert.Single(_device.Calls, c => c == "TestCooperativeLevel");
        Assert.Equal(calls + 2, _dx8.CallCount); // EndScene and Present; TestCooperativeLevel is not counted
    }

    [Fact]
    public void A_device_not_reset_is_reset_with_the_present_parameters_and_recovers()
    {
        var texture = EnbTextureClass.CreateBlank(_dx8, 8, 4, 2, 1, 0, false);
        var before = texture.Surface;
        Assert.NotNull(before);
        _dx8.PresentParameters = new EnbDX8PresentParameters { BackBufferWidth = 1024, BackBufferHeight = 768 };
        EnbDynamicVBAccess.GpuCapacity = 6000;
        EnbDynamicIBAccess.GpuCapacity = 6000;
        _dx8.SetRenderState(0x23, 0);
        _device.PresentResult = DeviceLost;
        _device.CooperativeLevels.Enqueue(DeviceNotReset);
        _device.CooperativeLevels.Enqueue(0);
        _dx8.PresentedFrames = 7;
        int requests = _device.TextureRequests.Count;
        _dx8.EndSceneAndPresent(true);

        Assert.False(_dx8.DeviceLost);
        Assert.Equal(0, _dx8.PresentedFrames);
        Assert.Empty(_sleeps);
        var reset = Assert.Single(_device.Resets);
        Assert.Equal((1024u, 768u), ((uint)reset.BackBufferWidth, (uint)reset.BackBufferHeight));
        Assert.Equal((5000, 5000), ((int)EnbDynamicVBAccess.GpuCapacity, (int)EnbDynamicIBAccess.GpuCapacity));
        Assert.Null(EnbDynamicVBAccess.GpuBuffer);
        Assert.Null(EnbDynamicIBAccess.GpuBuffer);
        // 0094B360 made the surface again in pool 0; +0x48 = 1.
        Assert.NotNull(texture.Surface);
        Assert.NotSame(before, texture.Surface);
        Assert.True(texture.RecoveryRegistered);
        Assert.Equal(requests + 1, _device.TextureRequests.Count);
        Assert.Equal((8, 4, 0), (_device.TextureRequests[^1].Width, _device.TextureRequests[^1].Height, _device.TextureRequests[^1].Placement));
        // The state caches were invalidated before 00921880, so its defaults are all sent again, after Reset.
        var after = CallsAfterPresent();
        int resetAt = after.IndexOf("Reset");
        Assert.Equal(2, after.Count(c => c == "TestCooperativeLevel"));
        Assert.True(resetAt > after.IndexOf("TestCooperativeLevel"));
        string[] defaults = ["SetRenderState 30 ", "SetRenderState 23 0", "SetRenderState 8C 3", "SetRenderState 92 0",
            "SetRenderState 8D 1", "SetRenderState 2F 0", "SetTextureStageState 1 16 3F800000", "SetTextureStageState 1 17 0",
            "SetTextureStageState 0 7 3F800000", "SetTextureStageState 0 8 0", "SetTextureStageState 0 9 0",
            "SetTextureStageState 0 A 3F800000"];
        int at = resetAt;
        foreach (var d in defaults)
        {
            int next = after.FindIndex(at + 1, c => c.StartsWith(d, StringComparison.Ordinal));
            Assert.True(next > at, d);
            at = next;
        }
        Assert.True(after.LastIndexOf("TestCooperativeLevel") > at);
    }

    [Fact]
    public void A_device_not_reset_that_stays_lost_is_reset_then_sleeps()
    {
        _device.PresentResult = DeviceLost;
        _device.CooperativeLevels.Enqueue(DeviceNotReset);
        _device.CooperativeLevels.Enqueue(DeviceLost);
        _dx8.EndSceneAndPresent(true);
        Assert.Single(_device.Resets);
        Assert.True(_dx8.DeviceLost);
        Assert.Equal([200u], _sleeps);
    }

    [Fact]
    public void Without_the_D3D8_object_the_reset_is_skipped_but_the_level_is_tested_again()
    {
        _dx8.DeviceCreated = false;
        _device.PresentResult = DeviceLost;
        _device.CooperativeLevels.Enqueue(DeviceNotReset);
        _device.CooperativeLevels.Enqueue(0);
        _dx8.EndSceneAndPresent(true);
        Assert.Empty(_device.Resets);
        Assert.False(_dx8.DeviceLost);
        Assert.Empty(_sleeps);
        Assert.Equal(2, CallsAfterPresent().Count(c => c == "TestCooperativeLevel"));
    }

    [Theory]
    [InlineData(0u, 0x80000000u)]
    [InlineData(1u, 1u)]
    [InlineData(2u, 2u)]
    [InlineData(3u, 4u)]
    [InlineData(4u, 1u)]
    [InlineData(0xFFFFFFFFu, 1u)]
    public void The_presentation_interval_resets_the_device_with_the_new_parameters(uint mode, uint interval)
    {
        var texture = EnbTextureClass.CreateBlank(_dx8, 8, 4, 2, 1, 0, false);
        var before = texture.Surface;
        _dx8.PresentParameters = new EnbDX8PresentParameters { BackBufferWidth = 1024, FullScreenPresentationInterval = 9 };
        _dx8.PresentedFrames = 7;
        _dx8.ForceShader = false;
        _dx8.SetRenderState(0x23, 0);
        _device.Calls.Clear();
        int calls = _dx8.CallCount, states = _dx8.C00690, stages = _dx8.C00694;
        EnbWW3D.SetPresentationInterval(_dx8, mode);
        var reset = Assert.Single(_device.Resets);
        Assert.Equal((1024u, interval), (reset.BackBufferWidth, reset.FullScreenPresentationInterval));
        Assert.Equal((0, true), (_dx8.PresentedFrames, _dx8.ForceShader));
        Assert.NotSame(before, texture.Surface);
        // The caches were filled with 0x12345678, so every state is sent, in this order, and each is counted.
        string[] sent = ["SetRenderState 30 ", "SetRenderState 23 0", "SetRenderState 8C 3", "SetRenderState 92 0",
            "SetRenderState 8D 1", "SetRenderState 2F 0", "SetTextureStageState 1 16 3F800000", "SetTextureStageState 1 17 0",
            "SetTextureStageState 0 7 3F800000", "SetTextureStageState 0 8 0", "SetTextureStageState 0 9 0",
            "SetTextureStageState 0 A 3F800000"];
        var after = _device.Calls.Skip(_device.Calls.LastIndexOf("CreateTexture") + 1).ToList();
        Assert.Equal(sent.Length, after.Count);
        Assert.All(sent.Zip(after), p => Assert.StartsWith(p.First, p.Second, StringComparison.Ordinal));
        Assert.Equal((states + 6, stages + 6), (_dx8.C00690, _dx8.C00694));
        Assert.True(_dx8.CallCount >= calls + 13); // the Reset and the twelve states
        Assert.DoesNotContain("TestCooperativeLevel", _device.Calls);
    }

    [Fact]
    public void The_presentation_interval_without_the_device_up_is_only_stored()
    {
        _dx8.DeviceCreated = false;
        _dx8.SetPresentationInterval(2);
        Assert.Equal(2u, _dx8.PresentParameters.FullScreenPresentationInterval);
        Assert.Empty(_device.Resets);
    }

    [Fact]
    public void Recovery_release_clears_the_surfaces_and_the_texture_destructor_drops_its_entry()
    {
        var a = EnbTextureClass.CreateBlank(_dx8, 8, 8, 2, 1, 0, false);
        var b = EnbTextureClass.CreateBlank(_dx8, 4, 4, 2, 1, 0, false);
        var managed = EnbTextureClass.CreateBlank(_dx8, 4, 4, 2, 1, 1, false);
        Assert.Equal(2, _dx8.TextureRecovery.Items().Length);
        _dx8.ReleaseTextureRecoveryResources();
        Assert.Null(a.Surface);
        Assert.Null(b.Surface);
        Assert.NotNull(managed.Surface);
        _dx8.RecreateTextureRecoveryResources();
        Assert.NotNull(a.Surface);
        Assert.NotNull(b.Surface);
        a.ReleaseRef();
        var left = Assert.Single(_dx8.TextureRecovery.Items());
        Assert.Same(b, left.Texture);
        managed.ReleaseRef();
        Assert.Single(_dx8.TextureRecovery.Items());
    }
}
