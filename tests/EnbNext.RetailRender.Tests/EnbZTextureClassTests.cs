namespace EnbNext.RetailRender.Tests;

/// <summary>ZTextureClass 0094D050 (vtable 00B11A10), its recovery entry 00B11A08, the depth texture creation 00925DD0 and
/// 009268C0.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbZTextureClassTests : IDisposable
{
    private const int OutOfVideoMemory = unchecked((int)0x8876017C);
    private readonly RecordingDX8Device _device = new();
    private readonly EnbDX8Wrapper _dx8;
    private readonly EnbW3DAssetManager? _savedManager = EnbW3DAssetManager.Instance;
    private readonly EnbMeshRenderer? _savedRenderer = EnbWW3D.MeshRenderer;

    public EnbZTextureClassTests()
    {
        _dx8 = new EnbDX8Wrapper(_device) { Caps = TestCaps.Make() };
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };
        EnbWW3D.MeshRenderer ??= new EnbMeshRenderer(_dx8);
    }

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedManager;
        EnbWW3D.MeshRenderer = _savedRenderer;
    }

    private RecordingDX8Device.Texture Made => _device.Textures[^1];

    [Fact]
    public void Constructor_slots_and_destructor()
    {
        _dx8.TextureClock = 77;
        int serial = _dx8.TextureSerial;
        var z = new EnbZTextureClass(_dx8, 64, 32, 4, 1, 0);
        Assert.Equal((64, 32, 1, 2u, 0x4Bu, 0), _device.TextureRequests[^1]);
        Assert.Equal((64, 32, 4, 1, 0), (z.Width, z.Height, z.Format, z.MipLevels, z.Pool));
        Assert.Equal((true, true, true, 77u, serial), (z.Loaded, z.Byte0F, z.RecoveryRegistered, z.LastUsed, z.Serial));
        Assert.Same(Made, z.Surface);
        // 00925DD0 takes a reference of its own beside the creation's.
        Assert.Equal(2, Made.Refs);
        Assert.Null(z.AsTextureClass());
        Assert.Equal("", z.Name);
        var entry = Assert.IsType<EnbZTextureRecoveryEntry>(Assert.Single(_dx8.TextureRecovery.Items()));
        Assert.Same(z, entry.Texture);

        z.Surface = null;
        _dx8.RecreateTextureRecoveryResources();
        Assert.Same(Made, z.Surface);
        Assert.Equal((64, 32, 1, 2u, 0x4Bu, 0), _device.TextureRequests[^1]);
        z.ReleaseRef();
        Assert.Empty(_dx8.TextureRecovery.Items());

        // Pools 1 and 2 pass on and are not registered; another pool is D3D's 0 and is not registered either.
        foreach (var (pool, d3d) in new[] { (1, 1), (2, 2), (5, 0) })
        {
            var other = new EnbZTextureClass(_dx8, 8, 8, 5, 1, pool);
            Assert.Equal((8, 8, 1, 2u, 0x50u, d3d), _device.TextureRequests[^1]);
            Assert.False(other.RecoveryRegistered);
        }
        Assert.Empty(_dx8.TextureRecovery.Items());
    }

    [Fact]
    public void Apply_keeps_the_references_of_the_applied_textures()
    {
        var a = new EnbZTextureClass(_dx8, 8, 8, 1, 1, 1);
        var first = Made;
        var b = EnbTextureClass.CreateBlank(_dx8, 8, 8, 2, 1, 1, false);
        var second = Made;
        _device.Calls.Clear();
        int calls = _dx8.CallCount, sets = _dx8.C0068C;
        a.Apply(1);
        a.Apply(1);
        Assert.Equal(["SetTexture 1"], _device.Calls);
        Assert.Equal((calls + 1, sets + 1), (_dx8.CallCount, _dx8.C0068C));
        Assert.Same(first, _dx8.AppliedTextures[1]);
        Assert.Equal((3, 1), (first.Refs, second.Refs));
        b.Apply(1);
        Assert.Equal((2, 2), (first.Refs, second.Refs));
        a.Apply(1);
        Assert.Equal((3, 1), (first.Refs, second.Refs));
        a.Surface = null;
        a.Apply(1);
        Assert.Null(_dx8.AppliedTextures[1]);
        Assert.Equal(2, first.Refs);
        Assert.Equal(sets + 4, _dx8.C0068C);
    }

    [Theory]
    [InlineData(0x46u, 1)]
    [InlineData(0x47u, 2)]
    [InlineData(0x49u, 3)]
    [InlineData(0x4Bu, 4)]
    [InlineData(0x4Du, 6)]
    [InlineData(0x4Fu, 7)]
    [InlineData(0x50u, 0)] // D16 lies above the table's test
    [InlineData(0x15u, 0)]
    public void A_new_surface(uint format, int depthFormat)
    {
        var z = new EnbZTextureClass(_dx8, 8, 8, 2, 1, 1) { InactivityTime = 5, Loaded = false };
        var old = Made;
        var next = new RecordingDX8Device.Texture(16, 4, 1, format);
        z.SetD3DTexture(next, false, false);
        Assert.Equal((8, 8, 2, 5u, false), (z.Width, z.Height, z.Format, z.InactivityTime, z.Loaded));
        Assert.Equal((1, 2), (old.Refs, next.Refs));
        z.SetD3DTexture(next, true, true);
        Assert.Equal((16, 4, depthFormat, 0u, true), (z.Width, z.Height, z.Format, z.InactivityTime, z.Loaded));
        Assert.Equal(2, next.Refs);
    }

    [Fact]
    public void Creation_failures()
    {
        _device.TextureResults.Enqueue(EnbD3DX.NotAvailable);
        Assert.Null(_dx8.CreateDepthTexture(8, 8, 1, 1, 0));
        Assert.Single(_device.TextureRequests);
        _device.TextureResults.Enqueue(OutOfVideoMemory);
        Assert.NotNull(_dx8.CreateDepthTexture(8, 8, 1, 1, 0));
        Assert.Equal(3, _device.TextureRequests.Count);
        _device.TextureResults.Enqueue(OutOfVideoMemory);
        _device.TextureResults.Enqueue(OutOfVideoMemory);
        Assert.Null(_dx8.CreateDepthTexture(8, 8, 1, 1, 0));
        // Any other failure: the reference is taken through the null texture.
        _device.TextureResults.Enqueue(EnbD3DX.InvalidCall);
        Assert.Throws<NullReferenceException>(() => _dx8.CreateDepthTexture(8, 8, 1, 1, 0));
    }

    [Fact]
    public void A_render_target_with_its_depth_texture()
    {
        var caps = _dx8.Caps!;
        caps.DeviceCaps = caps.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 128 };
        caps.RenderTargetFormats[2] = true;
        caps.RenderTargetFormats[4] = false;
        caps.DepthFormats[4] = true;
        caps.DepthFormats[2] = false;
        EnbTextureClass? target = null;
        EnbZTextureClass? depth = null;
        int calls = _dx8.CallCount;
        _dx8.CreateRenderTargetWithDepth(100, 50, 2, 4, ref target, ref depth);
        Assert.Equal((64, 64, 2, 1), (target!.Width, target.Height, target.Format, target.MipLevels));
        Assert.Equal((64, 64, 4, 1), (depth!.Width, depth.Height, depth.Format, depth.MipLevels));
        var (keptTarget, keptDepth) = (target, depth);
        _dx8.CreateRenderTargetWithDepth(100, 50, 4, 4, ref target, ref depth);
        _dx8.CreateRenderTargetWithDepth(100, 50, 2, 2, ref target, ref depth);
        Assert.Same(keptTarget, target);
        Assert.Same(keptDepth, depth);
        _dx8.CreateRenderTargetWithDepth(300, 0, 2, 4, ref target, ref depth);
        Assert.Equal((128, 128), (target!.Width, depth!.Height));
        _dx8.CreateRenderTargetWithDepth(100, 50, 0, 4, ref target, ref depth);
        Assert.Null(target);
        Assert.Null(depth);
        Assert.Equal(calls + 5, _dx8.CallCount);
    }
}
