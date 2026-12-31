namespace EnbNext.RetailRender;

/// <summary>The game window DAT_00C00638 as the mode set 00923070 and the device create 00921EF0 use it: the user32
/// calls they make on it (imports 00C4422C GetWindowLongA, 00C44238 SetWindowLongA, 00C44204 SetWindowPos, 00C441D0
/// GetSystemMetrics, 00C441B8 GetClientRect, 00C44248 GetMenu, 00C4424C AdjustWindowRectEx). An adapter outside the
/// wall implements it.</summary>
public interface IEnbDX8HostWindow
{
    /// <summary>The window handle (C00638): the present parameters' hDeviceWindow and CreateDevice's focus window.</summary>
    nint Handle { get; }
    /// <summary>GetWindowLongA(hwnd, index) (import 00C4422C).</summary>
    int GetWindowLong(int index);
    /// <summary>SetWindowLongA(hwnd, index, value) (import 00C44238); the previous value.</summary>
    int SetWindowLong(int index, int value);
    /// <summary>SetWindowPos(hwnd, insertAfter, x, y, cx, cy, flags) (import 00C44204).</summary>
    bool SetWindowPos(nint insertAfter, int x, int y, int cx, int cy, uint flags);
    /// <summary>GetSystemMetrics(index) (import 00C441D0).</summary>
    int GetSystemMetrics(int index);
    /// <summary>GetClientRect(hwnd, rect) (import 00C441B8): the client rectangle written over the rect; false (rect
    /// untouched) on failure.</summary>
    bool GetClientRect(ref EnbWin32Rect rect);
    /// <summary>GetMenu(hwnd) (import 00C44248): the menu handle, 0 for none.</summary>
    nint GetMenu();
    /// <summary>AdjustWindowRectEx(rect, style, menu, exStyle) (import 00C4424C).</summary>
    bool AdjustWindowRectEx(ref EnbWin32Rect rect, int style, bool menu, int exStyle);
}

/// <summary>A Win32 RECT. Type: +0x10.</summary>
public struct EnbWin32Rect
{
    /// <summary>+0</summary>
    public int Left;
    /// <summary>+4</summary>
    public int Top;
    /// <summary>+8</summary>
    public int Right;
    /// <summary>+0xC</summary>
    public int Bottom;
}

/// <summary>D3DDISPLAYMODE (00C00560 for the mode set; the 0x10-byte stack copy of 009243A0). Type: +0x10.</summary>
public struct EnbD3DDisplayMode
{
    /// <summary>+0</summary>
    public uint Width;
    /// <summary>+4</summary>
    public uint Height;
    /// <summary>+8</summary>
    public uint RefreshRate;
    /// <summary>+0xC: the D3DFORMAT.</summary>
    public uint Format;
}
