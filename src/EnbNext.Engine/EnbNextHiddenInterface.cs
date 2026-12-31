namespace EnbNext.Engine;

/// <summary>Not in the original client: "Hide user interface", in space, with both interfaces: only space and what is in it is drawn, and nothing of the interface has the mouse, which still flies the ship and moves the camera, but takes no target (<see cref="EnbOwnInterface.IsHidden"/>). The key again or Escape brings it back; so does a window that
/// opens, a line of the chat that is begun, and a station. What was open already when it was hidden does not.</summary>
internal sealed class EnbNextHiddenInterface(EnbSClient client, EnbOwnDesk desk)
{
    private const int Station = 1, Windows = 2, Map = 4, Talk = 8, Options = 0x10, Typing = 0x20, Pages = 0x40;

    private int _open;

    public bool IsHidden => EnbOwnInterface.IsHidden;

    /// <summary>The key. In a station, while a sector is loaded, or while the player types, it hides nothing.</summary>
    public void Toggle()
    {
        if (IsHidden)
        {
            Show();
            return;
        }

        _open = Open();
        if (client.IsLoading || (_open & (Station | Typing)) != 0) return;
        EnbOwnInterface.Escape = Show;
        EnbOwnInterface.IsHidden = true;
    }

    public void Show() => (EnbOwnInterface.IsHidden, EnbOwnInterface.Escape) = (false, null);

    /// <summary>Once a frame.</summary>
    public void Step()
    {
        if (!IsHidden) return;
        int before = _open;
        _open = Open();
        if ((_open & ~before) != 0) Show();
    }

    /// <summary>A window is open, or the player types.</summary>
    internal bool IsBusy => (Open() & ~Station) != 0;

    // What of it is there now.
    private int Open()
    {
        int open = client.IsInAvatarPresentation ? Station : 0;
        if (client.Player1284 is EnbPlayerWindows windows)
        {
            // The map by itself: another window that opens beside it is a new one. One that waits for the bridge is as good as open.
            for (int window = EnbPlayerWindows.Cargo; window <= EnbPlayerWindows.Vault; window++)
                if (windows.IsOpen(window)) open |= Windows;
            if (windows.IsOpen(EnbPlayerWindows.Map)) open |= Map;
            if (windows.Waiting is { } waiting) open |= waiting == windows.StarMapA8 ? Map : Windows;
        }

        if (client.CurrentTalk1298 is { Open7C: true } || client.Talk129C is { Open7C: true }) open |= Talk;
        if (client.ChatPanel is EnbChatPanel chat)
        {
            if (chat.PageF8 is not null || chat.Page104 is not null) open |= Options;
            if (chat.Input140 is { Active3C: true }) open |= Typing;
        }

        if (desk.Typing is not null) open |= Typing;
        if (desk.HasPage(false)) open |= Pages;
        if (desk.HasPage(true)) open |= Map;
        return open;
    }
}
