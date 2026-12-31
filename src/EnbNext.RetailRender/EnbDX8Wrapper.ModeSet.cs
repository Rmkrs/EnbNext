namespace EnbNext.RetailRender;

/// <summary>The mode set Set_Device_Resolution 00923070 and the head of the device create 00921EF0: the present
/// parameters 00C005B8, the display-mode and depth-format searches 00924310 / 009243A0 / 009244A0, and CreateDevice over
/// the IDirect3D8 object C0065C.</summary>
public sealed partial class EnbDX8Wrapper
{
    /// <summary>DAT_00C0065C: the IDirect3D8 object (Direct3DCreate8 in 009211C0).</summary>
    public IEnbD3D8? Direct3D;
    /// <summary>DAT_00C00638: the game window.</summary>
    public IEnbDX8HostWindow? HostWindow;
    /// <summary>00BB9C44: the adapter; -1 in the image until the first mode set.</summary>
    public int Adapter = -1;
    /// <summary>00BB9C50: the colour depth in bits; 32 in the image.</summary>
    public int BitDepth = 32;
    /// <summary>00C00560: the adapter's display mode the mode set reads (only its format is used).</summary>
    public EnbD3DDisplayMode DisplayMode;
    /// <summary>00C00650: the CreateDevice behaviour flags (0x80 mixed vertex processing with hardware T&amp;L, else 0x20
    /// software).</summary>
    public uint BehaviorFlags;
    /// <summary>00C006A8: set to 1 by 00921EF0 before CreateDevice.</summary>
    public bool DeviceCreateStarted;
    /// <summary>The missing-texture tables the device create tail 009AF1E0 builds from (read from the installed client.exe
    /// by the owner, as for OnDeviceCreated).</summary>
    public EnbMissingTexture? MissingTextureTables;

    /// <summary>00BB9C58: the 16-bit back-buffer formats 00924310 tries (R5G6B5, X1R5G5B5, A1R5G5B5).</summary>
    private static readonly uint[] SixteenBitFormats = [0x17, 0x18, 0x19];
    /// <summary>00BB9C64: the other formats 00924310 tries (A8R8G8B8, X8R8G8B8, R8G8B8).</summary>
    private static readonly uint[] ThirtyTwoBitFormats = [0x15, 0x16, 0x14];
    /// <summary>The depth formats 009244A0 tries, in its order (D32, D24S8, D24X8, D24X4S4, D16, D15S1).</summary>
    private static readonly uint[] DepthFormats = [0x47, 0x4B, 0x4D, 0x4F, 0x50, 0x49];

    /// <summary>Set_Device_Resolution 00923070(adapter, width, height, bits, windowed, resizeWindow) (cdecl), in the asm order:
    /// 00BB9C44 = adapter (-1 keeps it; while it is still -1 a -1 makes it 0); width / height into 00BB9C48 / 00BB9C4C (-1 keeps);
    /// Set_Screen_Resolution 0096FB20(0, 0, FILD width, FILD height) (009230E2); bits into 00BB9C50 and C0063D = windowed != 0 (-1
    /// keeps each); the 0xD dwords of 00C005B8 zeroed, then width, height, MultiSampleType 0, BackBufferCount = SwapEffect = 2 -
    /// windowed, C00560..C0056C 0, hDeviceWindow C00638, Windowed, EnableAutoDepthStencil 1, Flags / refresh / interval 0;
    /// GetAdapterDisplayMode (vt+0x20) into C00560 and its format into BackBufferFormat. Full screen: the style 0x80000000
    /// (SetWindowLongA -16), SetWindowPos(HWND_TOPMOST, 0, 0, GetSystemMetrics(0), GetSystemMetrics(1) (asked in the order 1, 0),
    /// 0x140), then 00924310. Windowed: a style without WS_CHILD (0x40000000) becomes 0x2CA0000 and sets resizeWindow; the display
    /// format gives the bits (0x14..0x16 -&gt; 32, 0x17 / 0x19 / 0x1A -&gt; 16, 0x1C / 0x29 / 0x32 -&gt; 8; any other returns false,
    /// jump table 009233D8 / 009233E8); 009244A0(format, format) for the depth format, failing: at 32 bits the bits become 16 and the
    /// back buffer R5G6B5 (0x17), tried again; else (or failing again) the depth format 0; with resizeWindow the window resized to the
    /// client rectangle (GetClientRect over a zeroed rect, right / bottom = width / height, AdjustWindowRectEx with the style, the
    /// menu and the extended style, SetWindowPos(0, 0, 0, w, h, 0x140)). Both: a depth format still 0 becomes D16 (0x50) below 32
    /// bits, else D32 (0x47); then the device create 00921EF0, whose result is returned.</summary>
    public bool SetDeviceResolution(int adapter, int width, int height, int bits, int windowed, bool resizeWindow)
    {
        if (Adapter == -1) Adapter = adapter == -1 ? 0 : adapter;
        else if (adapter != -1) Adapter = adapter;
        if (width != -1) ResolutionWidth = width;
        if (height != -1) ResolutionHeight = height;
        EnbRender2DRenderer.SetScreenResolution(new EnbRectClass(0f, 0f, ResolutionWidth, ResolutionHeight));
        if (bits != -1) BitDepth = bits;
        if (windowed != -1) Windowed = windowed != 0;
        bool isWindowed = Windowed;
        var window = HostWindow!;
        PresentParameters = default;
        PresentParameters.BackBufferWidth = (uint)ResolutionWidth;
        PresentParameters.BackBufferHeight = (uint)ResolutionHeight;
        PresentParameters.MultiSampleType = 0;
        uint count = isWindowed ? 1u : 2u;
        DisplayMode = default;
        PresentParameters.BackBufferCount = count;
        PresentParameters.SwapEffect = count;
        PresentParameters.DeviceWindow = (uint)window.Handle;
        PresentParameters.Windowed = isWindowed ? 1 : 0;
        PresentParameters.EnableAutoDepthStencil = 1;
        DisplayMode.Format = Direct3D!.GetAdapterDisplayMode((uint)Adapter);
        PresentParameters.BackBufferFormat = DisplayMode.Format;
        if (!Windowed)
        {
            window.SetWindowLong(-16, unchecked((int)0x80000000));
            int cy = window.GetSystemMetrics(1);
            int cx = window.GetSystemMetrics(0);
            window.SetWindowPos(-1, 0, 0, cx, cy, 0x140);
            FindFullScreenFormats();
        }
        else
        {
            if ((window.GetWindowLong(-16) & 0x40000000) == 0)
            {
                window.SetWindowLong(-16, 0x2CA0000);
                resizeWindow = true;
            }
            uint format = PresentParameters.BackBufferFormat;
            switch (format)
            {
                case 0x14: case 0x15: case 0x16: BitDepth = 0x20; break;
                case 0x17: case 0x19: case 0x1A: BitDepth = 0x10; break;
                case 0x1C: case 0x29: case 0x32: BitDepth = 8; break;
                default: return false;
            }
            if (!FindDepthFormat(format, format, ref PresentParameters.AutoDepthStencilFormat))
            {
                if (BitDepth == 0x20)
                {
                    BitDepth = 0x10;
                    PresentParameters.BackBufferFormat = 0x17;
                    if (!FindDepthFormat(0x17, 0x17, ref PresentParameters.AutoDepthStencilFormat))
                        PresentParameters.AutoDepthStencilFormat = 0;
                }
                else PresentParameters.AutoDepthStencilFormat = 0;
            }
            if (resizeWindow)
            {
                var rect = new EnbWin32Rect();
                window.GetClientRect(ref rect);
                int style = window.GetWindowLong(-16);
                int exStyle = window.GetWindowLong(-20);
                rect.Right = ResolutionWidth;
                rect.Bottom = ResolutionHeight;
                window.AdjustWindowRectEx(ref rect, style, window.GetMenu() != 0, exStyle); // NEG / SBB / NEG: menu != 0
                window.SetWindowPos(0, 0, 0, rect.Right - rect.Left, rect.Bottom - rect.Top, 0x140);
            }
        }
        if (PresentParameters.AutoDepthStencilFormat == 0)
            PresentParameters.AutoDepthStencilFormat = BitDepth != 0x20 ? 0x50u : 0x47u;
        return CreateDeviceAndInitialize();
    }

    /// <summary>Another size for the client area. Retail has no function for it: its window cannot be resized (the style 0x2CA0000)
    /// and only the start runs 00923070 (00442CB0). So what 00923070 writes for a size (00BB9C48 / 00BB9C4C, 0096FB20, the present
    /// parameters) and then the reset with the changed parameters, as 00923450 does it.</summary>
    public void ResizeBackBuffer(int width, int height)
    {
        ResolutionWidth = width;
        ResolutionHeight = height;
        EnbRender2DRenderer.SetScreenResolution(new EnbRectClass(0f, 0f, width, height));
        PresentParameters.BackBufferWidth = (uint)width;
        PresentParameters.BackBufferHeight = (uint)height;
        if (DeviceCreated) ResetLostDevice();
    }

    /// <summary>00924310(width, height, bits, &amp;format, &amp;depth) (cdecl): the list 00BB9C58 when 00BB9C50 is 16,
    /// else 00BB9C64 (the bits argument is not read); the first of its three formats 009243A0 finds a mode of (00BB9C48 x
    /// 00BB9C4C) for becomes the back-buffer format, then 009244A0(it, it) for the depth format. None: nothing
    /// written.</summary>
    private void FindFullScreenFormats()
    {
        var formats = BitDepth == 0x10 ? SixteenBitFormats : ThirtyTwoBitFormats;
        for (int i = 0; i < 3; i++)
        {
            if (!FindDisplayMode(formats[i], (uint)ResolutionWidth, (uint)ResolutionHeight, out _)) continue;
            PresentParameters.BackBufferFormat = formats[i];
            FindDepthFormat(formats[i], formats[i], ref PresentParameters.AutoDepthStencilFormat);
            return;
        }
    }

    /// <summary>009243A0(format, width, height, &amp;index) (cdecl): GetAdapterModeCount(0) (vt+0x18) modes;
    /// EnumAdapterModes(0, i) (vt+0x1C) from 0 until one has the width, height and format; none: false. From that one on
    /// while they keep matching: all to the end -&gt; index = the first match; a mode that differs -&gt; index = the one
    /// before it. True.</summary>
    public bool FindDisplayMode(uint format, uint width, uint height, out uint index)
    {
        var d3d = Direct3D!;
        uint count = d3d.GetAdapterModeCount(0);
        bool found = false;
        uint i = 0;
        while (i < count && !found)
        {
            var mode = d3d.EnumAdapterModes(0, i);
            if (mode.Width == width && mode.Height == height && mode.Format == format) found = true;
            i++;
        }
        uint first = i - 1;
        if (!found)
        {
            index = 0;
            return false;
        }
        bool same = true;
        uint at = first;
        while (at < count)
        {
            if (!same) break;
            var mode = d3d.EnumAdapterModes(0, at);
            same = mode.Width == width && mode.Height == height && mode.Format == format;
            at++;
        }
        index = same ? first : at - 2;
        return true;
    }

    /// <summary>009244A0(adapterFormat, renderTargetFormat, &amp;depth) (cdecl): for D32, D24S8, D24X8, D24X4S4, D16, D15S1
    /// in turn, CheckDeviceFormat(0, HAL, adapterFormat, D3DUSAGE_DEPTHSTENCIL 2, D3DRTYPE_SURFACE 1, it) (vt+0x28) and
    /// then CheckDepthStencilMatch(0, HAL, adapterFormat, renderTargetFormat, it) (vt+0x30) both not negative: depth = it,
    /// true. None: false, depth untouched.</summary>
    public bool FindDepthFormat(uint adapterFormat, uint renderTargetFormat, ref uint depth)
    {
        var d3d = Direct3D!;
        foreach (uint candidate in DepthFormats)
        {
            if (!d3d.CheckDeviceFormat(0, 1, adapterFormat, 2, 1, candidate)) continue;
            if (!d3d.CheckDepthStencilMatch(0, 1, adapterFormat, renderTargetFormat, candidate)) continue;
            depth = candidate;
            return true;
        }
        return false;
    }

    /// <summary>The device create 00921EF0, its head before the tail OnDeviceCreated: GetDeviceCaps(00BB9C44, HAL)
    /// (IDirect3D8 vt+0x34) negative -&gt; false; the identifier block BFF838 (0x10B dwords) zeroed and
    /// GetAdapterIdentifier(00BB9C44, 2) (vt+0x14) into it, negative -&gt; false (00921F45); C006A8 = 1; C00650 = 0x80 when
    /// the caps' DevCaps has HWTRANSFORMANDLIGHT (0x10000), else 0x20; CreateDevice(00BB9C44, HAL, C00638, C00650,
    /// 00C005B8, &amp;C00660) (vt+0x3C). Negative: only a 16-bit back buffer (0x17 / 0x18 / 0x19) with a D32 / D24S8 /
    /// D24X8 depth retries, with D16 (0x50); any other or a second failure -&gt; false. Then the tail (OnDeviceCreated with
    /// the display format) and true.</summary>
    public bool CreateDeviceAndInitialize()
    {
        var d3d = Direct3D!;
        if (d3d.GetDeviceCaps((uint)Adapter, 1, out var caps) < 0) return false;
        AdapterIdentifier = default;
        if (d3d.GetAdapterIdentifier((uint)Adapter, 2, ref AdapterIdentifier) < 0) return false;
        DeviceCreateStarted = true;
        BehaviorFlags = (caps.DevCaps & 0x10000) != 0 ? 0x80u : 0x20u;
        nint window = HostWindow!.Handle;
        if (d3d.CreateDevice((uint)Adapter, 1, window, BehaviorFlags, ref PresentParameters, out var device) < 0)
        {
            uint format = PresentParameters.BackBufferFormat, depth = PresentParameters.AutoDepthStencilFormat;
            if (format is not (0x17 or 0x18 or 0x19) || depth is not (0x47 or 0x4B or 0x4D)) return false;
            PresentParameters.AutoDepthStencilFormat = 0x50;
            if (d3d.CreateDevice((uint)Adapter, 1, window, BehaviorFlags, ref PresentParameters, out device) < 0) return false;
        }
        Device = device!;
        OnDeviceCreated(d3d, (int)DisplayMode.Format, AdapterIdentifier, MissingTextureTables!);
        return true;
    }
}
