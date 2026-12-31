using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The game window (DAT_00C00638) as the mode set 00923070 sees it here: SDL's window belongs to the host, which sizes and
/// places it, so it answers as a child window (WS_CHILD, 0x40000000), whose style and size 00923070 leaves alone.</summary>
public sealed class EnbOpenGlHostWindow : IEnbDX8HostWindow
{
    private const int StyleIndex = -16, ChildStyle = 0x40000000;
    public nint Handle => 0;
    public int GetWindowLong(int index) => index == StyleIndex ? ChildStyle : 0;
    public int SetWindowLong(int index, int value) => GetWindowLong(index);
    public bool SetWindowPos(nint insertAfter, int x, int y, int cx, int cy, uint flags) => true;
    public int GetSystemMetrics(int index) => 0;
    public bool GetClientRect(ref EnbWin32Rect rect) => false;
    public nint GetMenu() => 0;
    public bool AdjustWindowRectEx(ref EnbWin32Rect rect, int style, bool menu, int exStyle) => false;
}
