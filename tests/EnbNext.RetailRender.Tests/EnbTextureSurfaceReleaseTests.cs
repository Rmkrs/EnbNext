namespace EnbNext.RetailRender.Tests;

/// <summary>Every place that clears a texture's surface (+0x34) releases it, and the ones that share a D3D texture take a
/// reference of their own, so its count reaches 0 when nothing holds it.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbTextureSurfaceReleaseTests
{
    private static (EnbTextureClass Texture, RecordingDX8Device.Texture Surface, EnbDX8Wrapper Dx8, RecordingDX8Device Device) Blank(int pool = 1)
    {
        var device = new RecordingDX8Device { DeviceCaps = new EnbD3DCaps8 { MaxTextureWidth = 256, MaxTextureHeight = 256 } };
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make() };
        // 8 x 4 goes straight to the device's CreateTexture.
        var texture = EnbTextureClass.CreateBlank(dx8, 8, 4, 2, 1, pool, false);
        return (texture, Assert.Single(device.Textures), dx8, device);
    }

    [Fact]
    public void The_destructor_releases_it()
    {
        var (texture, surface, _, _) = Blank();
        Assert.Equal(1, surface.Refs);
        texture.ReleaseRef();
        Assert.Equal(0, surface.Refs);
        Assert.Null(texture.Surface);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Invalidate_and_the_hsv_shift_release_it(bool hsv)
    {
        var (texture, surface, _, _) = Blank();
        void Clear() { if (hsv) texture.SetHsvShift([1f, 2f, 3f]); else texture.Invalidate(); }
        Clear();
        Assert.Equal((1, true), (surface.Refs, texture.Loaded)); // +0x0F keeps it
        texture.Byte0F = false;
        Clear();
        Assert.Equal((0, false), (surface.Refs, texture.Loaded));
        Assert.Null(texture.Surface);
        Clear();
        Assert.Equal(0, surface.Refs);
    }

    [Fact]
    public void A_given_texture_is_referenced_and_the_old_one_released()
    {
        var (texture, old, _, _) = Blank();
        var next = new RecordingDX8Device.Texture(16, 8, 1, 21);
        texture.SetD3DTexture(next, true, false);
        Assert.Equal((0, 2, 0), (old.Refs, next.Refs, next.SurfaceRefs));
        Assert.Equal((16, 8), (texture.Width, texture.Height));
        // The surface class of a level keeps the one reference it takes itself, and gives it back.
        var level = texture.GetSurfaceLevel(0);
        Assert.False(level.IsNull);
        Assert.Equal(1, next.SurfaceRefs);
        level.ReleaseRef();
        Assert.Equal(0, next.SurfaceRefs);
    }

    [Fact]
    public void The_recovery_release_drops_it_and_the_recreate_makes_a_new_one()
    {
        var (texture, surface, dx8, device) = Blank(0);
        dx8.ReleaseTextureRecoveryResources();
        Assert.Equal(0, surface.Refs);
        Assert.Null(texture.Surface);
        dx8.ReleaseTextureRecoveryResources();
        Assert.Equal(0, surface.Refs);
        dx8.RecreateTextureRecoveryResources();
        Assert.Equal(2, device.Textures.Count);
        Assert.Same(device.Textures[1], texture.Surface);
        Assert.Equal(1, device.Textures[1].Refs);
    }

    [Fact]
    public void The_shared_missing_texture_gains_one_reference_for_each_holder()
        => EnbTextureLoadTests.WithFiles((dx8, _, _) =>
        {
            try
            {
                var missing = new RecordingDX8Device.Texture(8, 8, 1, 21);
                dx8.MissingTexture = missing;
                var foreground = new EnbTextureClass(dx8, "gone.tga", 0, 0, false);
                foreground.LoadForeground();
                Assert.Same(missing, foreground.Surface);
                Assert.Equal(2, missing.Refs);
                var background = new EnbTextureClass(dx8, "gone2.tga", 0, 0, false);
                EnbTextureLoader.RequestBackground(background);
                Assert.Equal(3, missing.Refs);
                // The tasks let the textures go, so the last reference destroys them.
                Assert.Null(foreground.BackgroundTask);
                foreground.ReleaseRef();
                background.ReleaseRef();
                Assert.Equal((1, 0, 0), (missing.Refs, foreground.RefCount, background.RefCount));
            }
            finally
            {
                dx8.MissingTexture = null;
                EnbTextureLoader.Stop();
            }
            return 0;
        });

    [Fact]
    public void A_foreground_load_takes_over_the_background_task()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            try
            {
                factory.Files["t.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
                var texture = new EnbTextureClass(dx8, "t.tga", 0, 0, false);
                EnbTextureLoader.RequestBackground(texture);
                var task = texture.BackgroundTask!;
                Assert.Equal(1, task.State);
                texture.LoadForeground();
                Assert.True(texture.Loaded);
                Assert.Null(texture.BackgroundTask);
                Assert.Equal((3, 1), (task.State, texture.RefCount));
                Assert.Same(EnbTextureLoader.FreeTasks, task.List);
                Assert.True(EnbTextureLoader.ToLoader.IsEmpty);
                var made = Assert.Single(device.Textures);
                Assert.Same(made, texture.Surface);
                Assert.Equal((1, made.Locks), (made.Refs, made.Unlocks));
            }
            finally { EnbTextureLoader.Stop(); }
            return 0;
        });
}
