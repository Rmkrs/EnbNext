using EnbNext.Net7.Retail;

namespace EnbNext.Engine;

/// <summary>Not in the original client: "Hide user interface", in space and in a station, with both interfaces: only space or the room and what is in it is drawn, and nothing of the interface has the mouse, which still flies the ship, moves the camera or walks, but takes no target and speaks to nobody (<see cref="EnbOwnInterface.IsHidden"/>). The key again or Escape brings
/// it back; so does a window that opens, a question, a trade, a talk, a line of the chat that is begun, and the way into a station or out of it. What was open already when it was hidden does not.
/// A small picture of focus mode can hide it in space by itself (<see cref="IEnbOwnFocus.IsHidden"/>): what brings it back does so for <see cref="Stays"/>, or as long as somebody waits for an answer.</summary>
internal sealed unsafe class EnbNextHiddenInterface(EnbSClient client, EnbOwnDesk desk)
{
    private const int Station = 1, Windows = 2, Map = 4, Talk = 8, Options = 0x10, Typing = 0x20, Pages = 0x40, Asked = 0x80, Trade = 0x100, Terminal = 0x200, Loot = 0x400;

    /// <summary>So long what comes by itself in a small picture is seen (milliseconds).</summary>
    internal const long Stays = 5000;

    internal Func<long> Clock = static () => Environment.TickCount64;

    private int _open;
    private bool _small, _byItself;
    private long _since;
    private float _hull;
    private int _heard, _asked;

    public bool IsHidden => EnbOwnInterface.IsHidden;

    /// <summary>The key. While a sector is loaded, or while the player types, it hides nothing.</summary>
    public void Toggle()
    {
        if (IsHidden)
        {
            Show();
            return;
        }

        _open = Open();
        if (client.IsLoading || (_open & Typing) != 0) return;
        _byItself = false;
        Hide();
    }

    // What he says himself can come back from the server as a private message too, with his first name.
    private bool IsOwnName(ReadOnlySpan<byte> name)
    {
        if (client.FindAvatar(client.PlayerObjectId) is not { } person) return false;
        byte* own = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
        int length = EnbClientAvatarData.FullName(person.AvatarData, own);
        name = name.TrimEnd((byte)0);
        return name.Length > 0 && name.Length <= length && System.Text.Ascii.EqualsIgnoreCase(name, new ReadOnlySpan<byte>(own, name.Length)) && (name.Length == length || own[name.Length] == ' ');
    }

    private void Hide() => (EnbOwnInterface.Escape, EnbOwnInterface.IsHidden) = (Show, true);

    public void Show() => (EnbOwnInterface.IsHidden, EnbOwnInterface.Escape) = (false, null);

    /// <summary>Once a frame. <paramref name="small"/>: this client is a small picture that hides it by itself.</summary>
    public void Step(bool small)
    {
        if (!IsHidden && !small && !_small) return;
        int before = _open;
        _open = Open();
        bool comes = (_open & ~before) != 0 || ((_open ^ before) & Station) != 0;
        if (IsHidden && comes) Show();
        ByItself(small, comes);
    }

    private void ByItself(bool small, bool comes)
    {
        bool begins = small && !_small;
        _small = small;
        if (!small)
        {
            if (_byItself && IsHidden) Show();
            _byItself = false;
            return;
        }

        bool again = false;
        if (client.ChatPanel is EnbChatPanel chat && chat.TimesHeard != _heard)
        {
            _heard = chat.TimesHeard;
            again = !begins && !IsOwnName(chat.LastWriter);
        }

        // It lights the button until the server takes it back or the player says yes: nobody has to answer it.
        int asked = client.ActionsOnTheButton;
        if (asked > _asked && !begins) again = true;
        _asked = asked;

        var tree = client.GetPlayerObject() is { } ship ? ship.AuxDataTree : null;
        if (tree != null)
        {
            float hull = EnbShipHealthGauges.GetNumber(tree, EnbAuxDataNames.HullPoints);
            if (hull < _hull && !begins) again = true;
            _hull = hull;
        }

        if (again)
        {
            comes = true;
            if (_byItself) Show();
        }

        long now = Clock();
        if (comes || (_open & (Asked | Trade | Typing)) != 0) _since = now;
        else if (begins) _since = now - Stays;
        if (IsHidden || client.IsLoading || (_open & Station) != 0 || now - _since < Stays) return;
        Hide();
        _byItself = true;
    }

    /// <summary>A window is open, or the player types; a question alone is none.</summary>
    internal bool IsBusy => (Open() & ~(Station | Asked)) != 0;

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

        if (client.OpenHulk != 0 || client.Mined is not null) open |= Loot; // the original look has both in the cockpit
        if (client.CurrentTalk1298 is { Open7C: true } || client.Talk129C is { Open7C: true }) open |= Talk;
        if (client.ShownQuestion is { Open7C: true }) open |= Asked;
        if (client.ShownTrade is { Open7C: true }) open |= Trade;
        if (client.CockpitView135C is EnbStationView { HasTerminal: true }) open |= Terminal;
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
