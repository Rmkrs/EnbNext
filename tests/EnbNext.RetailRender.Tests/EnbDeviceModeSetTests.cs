using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

/// <summary>Set_Device_Resolution 00923070, the searches 00924310 / 009243A0 / 009244A0 and the head of the device
/// create 00921EF0.</summary>
// The success path runs the create tail, which starts the texture loader (a process global): the texture tests' collection.
[Collection("RetailRenderStatics")]
public sealed class EnbDeviceModeSetTests
{
    private sealed class D3D(uint displayFormat, params uint[] depths) : IEnbD3D8
    {
        public uint Release() => 0;
        public readonly List<string> Calls = [];
        public readonly List<EnbDX8PresentParameters> Creates = [];
        public EnbD3DDisplayMode[] Modes = [];
        public uint DevCaps;
        public int CreateResult = unchecked((int)0x8876086A);
        public IEnbDX8Device? Created;
        public int IdentifierResult;
        public int GetAdapterIdentifier(uint adapter, uint flags, ref EnbD3DAdapterIdentifier identifier)
        {
            Calls.Add($"GetAdapterIdentifier {adapter} {flags} {identifier.VendorId:X}");
            if (IdentifierResult >= 0) identifier = new EnbD3DAdapterIdentifier { Driver = "", VendorId = 0x10DE };
            return IdentifierResult;
        }
        public bool CheckDeviceFormat(uint adapter, uint deviceType, uint adapterFormat, uint usage, uint resourceType, uint checkFormat)
        {
            Calls.Add($"CheckDeviceFormat {adapter} {deviceType} {adapterFormat:X} {usage} {resourceType} {checkFormat:X}");
            return depths.Contains(checkFormat);
        }
        public uint GetAdapterDisplayMode(uint adapter) { Calls.Add($"GetAdapterDisplayMode {adapter}"); return displayFormat; }
        public uint GetAdapterModeCount(uint adapter) => (uint)Modes.Length;
        public EnbD3DDisplayMode EnumAdapterModes(uint adapter, uint mode) { Calls.Add($"EnumAdapterModes {mode}"); return Modes[mode]; }
        public bool CheckDepthStencilMatch(uint adapter, uint deviceType, uint adapterFormat, uint renderTargetFormat, uint depthStencilFormat)
        {
            Calls.Add($"CheckDepthStencilMatch {adapterFormat:X} {renderTargetFormat:X} {depthStencilFormat:X}");
            return true;
        }
        public int GetDeviceCaps(uint adapter, uint deviceType, out EnbD3DCaps8 caps) { caps = new EnbD3DCaps8 { DevCaps = DevCaps }; return 0; }
        public int CreateDevice(uint adapter, uint deviceType, nint focusWindow, uint behaviorFlags, ref EnbDX8PresentParameters parameters, out IEnbDX8Device? device)
        {
            Calls.Add($"CreateDevice {adapter} {deviceType} {focusWindow} {behaviorFlags:X}");
            Creates.Add(parameters);
            device = CreateResult < 0 ? null : Created;
            return CreateResult;
        }
    }

    private sealed class Window(int style) : IEnbDX8HostWindow
    {
        public readonly List<string> Calls = [];
        public int Style = style;
        public nint Handle => 0x1234;
        public int GetWindowLong(int index) { Calls.Add($"GetWindowLong {index}"); return index == -16 ? Style : 0x100; }
        public int SetWindowLong(int index, int value) { Calls.Add($"SetWindowLong {index} {value:X}"); int old = Style; Style = value; return old; }
        public bool SetWindowPos(nint insertAfter, int x, int y, int cx, int cy, uint flags) { Calls.Add($"SetWindowPos {insertAfter} {x} {y} {cx} {cy} {flags:X}"); return true; }
        public int GetSystemMetrics(int index) { Calls.Add($"GetSystemMetrics {index}"); return index == 0 ? 1920 : 1080; }
        public bool GetClientRect(ref EnbWin32Rect rect) { Calls.Add("GetClientRect"); rect = new EnbWin32Rect { Left = 0, Top = 0, Right = 640, Bottom = 480 }; return true; }
        public nint GetMenu() { Calls.Add("GetMenu"); return 0; }
        public bool AdjustWindowRectEx(ref EnbWin32Rect rect, int style, bool menu, int exStyle)
        {
            Calls.Add($"AdjustWindowRectEx {style:X} {menu} {exStyle:X}");
            rect.Left -= 4; rect.Top -= 23; rect.Right += 4; rect.Bottom += 4;
            return true;
        }
    }

    private static EnbDX8Wrapper Wrapper(D3D d3d, Window window)
        => new(new RecordingDX8Device()) { Direct3D = d3d, HostWindow = window };

    [Fact]
    public void A_windowed_mode_fills_the_present_parameters_resizes_the_window_and_tries_the_device()
    {
        var d3d = new D3D(0x16, 0x4B) { DevCaps = 0x10000 };
        var window = new Window(0);
        var dx8 = Wrapper(d3d, window);
        var before = dx8.Device;
        Assert.False(dx8.SetDeviceResolution(-1, 1024, 768, -1, 1, false));
        Assert.Equal(0, dx8.Adapter);
        Assert.Equal((1024, 768, 32), (dx8.ResolutionWidth, dx8.ResolutionHeight, dx8.BitDepth));
        Assert.Equal(new EnbRectClass(0f, 0f, 1024f, 768f), EnbRender2DRenderer.ScreenResolution);
        var p = dx8.PresentParameters;
        Assert.Equal((1024u, 768u, 0x16u, 1u, 0u, 1u, 0x1234u, 1, 1, 0x4Bu, 0u, 0u, 0u),
            (p.BackBufferWidth, p.BackBufferHeight, p.BackBufferFormat, p.BackBufferCount, p.MultiSampleType, p.SwapEffect,
             p.DeviceWindow, p.Windowed, p.EnableAutoDepthStencil, p.AutoDepthStencilFormat, p.Flags, p.FullScreenRefreshRateInHz,
             p.FullScreenPresentationInterval));
        // The style lacked WS_CHILD: set to 0x2CA0000, which also asks for the resize (client rect, right / bottom = size).
        Assert.Equal(["GetWindowLong -16", "SetWindowLong -16 2CA0000", "GetClientRect", "GetWindowLong -16", "GetWindowLong -20",
            "GetMenu", "AdjustWindowRectEx 2CA0000 False 100", "SetWindowPos 0 0 0 1032 795 140"], window.Calls);
        // D32 refused by CheckDeviceFormat, D24S8 taken; then GetDeviceCaps / identifier / CreateDevice (mixed VP).
        Assert.Contains("CheckDeviceFormat 0 1 16 2 1 47", d3d.Calls);
        Assert.Contains("CheckDepthStencilMatch 16 16 4B", d3d.Calls);
        Assert.Equal("CreateDevice 0 1 4660 80", Assert.Single(d3d.Calls, c => c.StartsWith("CreateDevice", StringComparison.Ordinal)));
        Assert.Equal(0x80u, dx8.BehaviorFlags);
        Assert.True(dx8.DeviceCreateStarted);
        Assert.Same(before, dx8.Device);
    }

    [Fact]
    public void A_16_bit_back_buffer_with_a_32_bit_depth_retries_the_device_with_D16()
    {
        var d3d = new D3D(0x17, 0x47);
        var dx8 = Wrapper(d3d, new Window(0x40000000));
        Assert.False(dx8.SetDeviceResolution(0, 800, 600, -1, 1, false));
        Assert.Equal(16, dx8.BitDepth);
        Assert.Equal(2, d3d.Creates.Count);
        Assert.Equal((0x47u, 0x50u), (d3d.Creates[0].AutoDepthStencilFormat, d3d.Creates[1].AutoDepthStencilFormat));
        Assert.Equal(0x20u, dx8.BehaviorFlags);
    }

    [Fact]
    public void A_32_bit_display_without_a_depth_format_falls_back_to_16_bits_and_then_D16()
    {
        var d3d = new D3D(0x16);
        var window = new Window(0x40000000);
        var dx8 = Wrapper(d3d, window);
        dx8.SetDeviceResolution(0, 800, 600, -1, 1, false);
        Assert.Equal((16, 0x17u, 0x50u), (dx8.BitDepth, dx8.PresentParameters.BackBufferFormat, dx8.PresentParameters.AutoDepthStencilFormat));
        Assert.Equal(["GetWindowLong -16"], window.Calls); // WS_CHILD kept, no resize asked
    }

    [Fact]
    public void An_unknown_windowed_display_format_returns_false_before_the_device()
    {
        var d3d = new D3D(0x18, 0x47);
        var dx8 = Wrapper(d3d, new Window(0x40000000));
        Assert.False(dx8.SetDeviceResolution(0, 800, 600, -1, 1, false));
        Assert.Empty(d3d.Creates);
        Assert.Equal(32, dx8.BitDepth);
    }

    [Fact]
    public void Full_screen_takes_the_first_listed_format_with_the_mode_and_the_default_depth()
    {
        var d3d = new D3D(0x16)
        {
            Modes =
            [
                new() { Width = 800, Height = 600, RefreshRate = 60, Format = 0x16 },
                new() { Width = 1024, Height = 768, RefreshRate = 60, Format = 0x15 },
                new() { Width = 1024, Height = 768, RefreshRate = 75, Format = 0x15 },
                new() { Width = 1024, Height = 768, RefreshRate = 60, Format = 0x16 },
            ],
        };
        var window = new Window(0);
        var dx8 = Wrapper(d3d, window);
        dx8.SetDeviceResolution(0, 1024, 768, 32, 0, false);
        Assert.False(dx8.Windowed);
        Assert.Equal(["SetWindowLong -16 80000000", "GetSystemMetrics 1", "GetSystemMetrics 0", "SetWindowPos -1 0 0 1920 1080 140"], window.Calls);
        var p = dx8.PresentParameters;
        Assert.Equal((0x15u, 2u, 2u, 0, 0x47u), (p.BackBufferFormat, p.BackBufferCount, p.SwapEffect, p.Windowed, p.AutoDepthStencilFormat));
        // 009243A0: the first match (1), then while the modes keep matching; mode 3 differs: the one before it (2).
        Assert.True(dx8.FindDisplayMode(0x15, 1024, 768, out uint index));
        Assert.Equal(2u, index);
        Assert.True(dx8.FindDisplayMode(0x16, 1024, 768, out index));
        Assert.Equal(3u, index); // matching to the end: the first match
        Assert.False(dx8.FindDisplayMode(0x14, 1024, 768, out _));
    }

    [Fact]
    public void Minus_one_keeps_the_adapter_size_bits_and_windowed_flag()
    {
        var d3d = new D3D(0x16, 0x47);
        var dx8 = Wrapper(d3d, new Window(0x40000000));
        dx8.SetDeviceResolution(2, 640, 480, 32, 1, false);
        dx8.SetDeviceResolution(-1, -1, -1, -1, -1, false);
        Assert.Equal((2, 640, 480, 32, true), (dx8.Adapter, dx8.ResolutionWidth, dx8.ResolutionHeight, dx8.BitDepth, dx8.Windowed));
    }

    [Fact]
    public void A_failed_adapter_identifier_returns_false_before_the_device_with_the_block_zeroed()
    {
        var d3d = new D3D(0x16, 0x47) { DevCaps = 0x10000, IdentifierResult = unchecked((int)0x8876086C) }; // D3DERR_INVALIDCALL
        var dx8 = Wrapper(d3d, new Window(0x40000000));
        dx8.AdapterIdentifier = new EnbD3DAdapterIdentifier { Driver = "old", VendorId = 0x8086 };
        Assert.False(dx8.CreateDeviceAndInitialize());
        // 00921F2E: BFF838 zeroed before vt+0x14 (the fake sees VendorId 0); 00921F45: negative -> false, C006A8 not set.
        Assert.Equal(["GetAdapterIdentifier 4294967295 2 0"], d3d.Calls); // 00BB9C44 is still the image's -1 (no mode set)
        Assert.Equal(default, dx8.AdapterIdentifier);
        Assert.False(dx8.DeviceCreateStarted);
        Assert.Empty(d3d.Creates);
    }

    [Fact]
    public void A_good_adapter_identifier_is_written_into_the_wrappers_block()
    {
        var d3d = new D3D(0x16, 0x47);
        var dx8 = Wrapper(d3d, new Window(0x40000000));
        Assert.False(dx8.CreateDeviceAndInitialize()); // the fake's CreateDevice fails
        Assert.Equal(0x10DEu, dx8.AdapterIdentifier.VendorId);
        Assert.True(dx8.DeviceCreateStarted);
    }

    [InstalledRetailFact]
    public void A_made_device_replaces_the_wrapper_device_and_runs_the_create_tail()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var made = new RecordingDX8Device { DeviceCaps = new EnbD3DCaps8 { MaxTextureWidth = 2048, MaxTextureHeight = 2048, MaxSimultaneousTextures = 4 } };
        var d3d = new D3D(0x16, 0x47) { CreateResult = 0, Created = made };
        var dx8 = Wrapper(d3d, new Window(0x40000000));
        dx8.SystemModules = new EnbLandDisplacementTests.NoSystemModules();
        dx8.MissingTextureTables = EnbMissingTexture.Load(paths.ClientExecutablePath);
        var assets = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager();
        try
        {
            Assert.True(dx8.SetDeviceResolution(0, 800, 600, 32, 1, false));
            Assert.Same(made, dx8.Device);
            Assert.NotNull(dx8.Caps);
            Assert.Contains("SetRenderState 23 0", made.Calls);
        }
        finally
        {
            dx8.OnDeviceDestroyed();
            EnbW3DAssetManager.Instance = assets;
        }
    }
}
