using System.Numerics;
using System.Text;
using System.Text.Json;
using EnbNext.Assets;
using EnbNext.Installation;

namespace EnbNext.Engine;

/// <summary>A tab of the Modern UI's chat: a name, and a filter over the store.</summary>
internal sealed class EnbOwnChatTab(string name)
{
    public const int LongestName = 16;

    public string Name = name;
    public readonly EnbModernChatFilter Filter = new();

    /// <summary>The number of the window it is in.</summary>
    public int Window;
}

/// <summary>Not in the original client: the chat of the Modern UI on the ported client: up to sixteen windows with the player's tabs, over the one store (<see cref="EnbModernChatStore"/>). What is typed is typed into the line of the ported chat
/// (<see cref="EnbChatGadget"/>), so its keys, places and commands are retail's, and the packets too; here it is only shown. Tabs, windows and places are in their file.</summary>
internal sealed unsafe class EnbOwnChat : IEnbModernChatFont, IEnbOwnChatKeys, IDisposable
{
    public const int MostWindows = 16;
    private const int IdleTime = 6000, FadeTime = 700, Colours = 24;
    private const int MostTyped = 0x100;

    // A damaged file can have a null anywhere.
    private sealed record TabFile(string? Name, string?[]? Kinds, string?[]? Channels, bool AllChannels, int Window = 0);
    private sealed record WindowFile(int Active, double? X, double? Y, double? Width, double? Height);
    private sealed record TabsFile(TabFile?[] Tabs, int Active, double? DialogX = null, double? DialogY = null, WindowFile?[]? Windows = null);

    private static readonly (string Label, EnbModernChatKind Kind)[] s_categories =
    [
        ("Say (in character)", EnbModernChatKind.Say), ("Out of character", EnbModernChatKind.OutOfCharacter), ("Local", EnbModernChatKind.Local), ("Broadcast", EnbModernChatKind.Broadcast),
        ("Private messages", EnbModernChatKind.Private), ("Group", EnbModernChatKind.Group), ("Guild", EnbModernChatKind.Guild), ("Combat", EnbModernChatKind.Combat),
        ("Loot and rewards", EnbModernChatKind.Loot), ("Game notices", EnbModernChatKind.Notices), ("Tips", EnbModernChatKind.Tips), ("Errors", EnbModernChatKind.Errors),
        ("Warnings and alerts", EnbModernChatKind.Warnings), ("Echo and debug", EnbModernChatKind.Echo),
    ];
    private const uint AllKinds = (1 << 14) - 1;

    public readonly EnbOwnDesk Desk;
    public readonly EnbModernChatStore Store;
    public readonly EnbSClient Client;

    internal readonly List<EnbOwnChatTab> Tabs = [];
    internal readonly List<EnbOwnChatWindow> Windows = [];

    /// <summary>The file with the tabs of a character; none: they last as long as the client.</summary>
    public Func<uint, string?>? TabsPath;

    /// <summary>Who plays.</summary>
    public Func<uint?> Character = static () => null;

    /// <summary>What the first window keeps clear of while the player has not placed it: the player's frame, where the bar of actions begins, and whether that has the room under the frame.</summary>
    public Func<(EnbUiRect PlayerFrame, double ClusterLeft, bool IsTaken)?>? Clearance;

    /// <summary>The mouse goes through the lines to what is behind them.</summary>
    public bool PassThrough { get => _passThrough; private set => Set(ref _passThrough, value); }

    /// <summary>When it does: at a terminal of a station.</summary>
    internal Func<bool> PassesThrough;
    public double TextSize { get => _textSize; set => Set(ref _textSize, value); }
    public bool Times { get => _times; set => Set(ref _times, value); }
    private bool _passThrough, _times;
    private double _textSize = 12;

    /// <summary>What went wrong with the file of the tabs, for the player.</summary>
    public string? Error;

    private bool _loaded, _open;

    /// <summary>There is a file of the tabs, but it could not be read (another client writes it): until then the ones everybody begins with stand there, and nothing is written over it.</summary>
    private bool _unread;
    private uint _triedAt;
    private uint? _owner;
    private int _session = -1;
    private EnbUiPoint? _dialogs;

    /// <summary>The middle of the windows behind the settings, as a part of the screen.</summary>
    internal EnbUiPoint DialogsAt { get => _dialogs ?? new(.5, .42); set => _dialogs = value; }
    internal readonly EnbOwnChatDialog Dialog;
    internal readonly EnbOwnSocial Social;
    internal readonly EnbOwnLocal Local;
    internal readonly EnbOwnTerminals Terminals;
    internal readonly EnbOwnMaps Maps;
    internal readonly EnbOwnQuit Quit;
    internal readonly EnbOwnCharacter Person;
    internal readonly EnbOwnCommands Commands;
    internal readonly EnbOwnTalks Talks;
    internal readonly EnbOwnChatReplies Replies;

    public EnbOwnChat(EnbOwnDesk desk, EnbModernChatStore store, EnbSClient client)
    {
        (Desk, Store, Client) = (desk, store, client);
        PassesThrough = () => client.CockpitView135C is EnbStationView { HasTerminal: true };
        _activeAt = desk.Clock();
        desk.TheirLine = () => Panel?.Input140 is { Active3C: true };
        Dialog = new(this);
        Social = new(desk, client);
        Local = new(desk, client);
        Terminals = new(desk, client);
        Maps = new(desk, client);
        Quit = new(desk, client);
        Person = new(desk, client);
        Commands = new(desk, client);
        Talks = new(desk, client);
        Replies = new(this);
    }

    public void Dispose()
    {
        _open = false;
        if (Client.OwnChatKeys == this) Client.OwnChatKeys = null;
        Maps.Leave();
        Quit.Leave();
        Person.Leave();
        Commands.Leave();
        Talks.Leave();
        Dialog.Leave();
        Local.Leave();
        Social.Leave();
        Terminals.Leave();
        Replies.Leave();
        LeaveWindows();
    }

    // ---- open and shut

    public void Open()
    {
        if (_open) return;
        _open = true;
        Client.OwnChatKeys = this;
        _activeAt = Desk.Clock();
        Load();
        ShowWindows();
    }

    // ---- its keys, which are the client's own

    /// <summary>The window the player did something with last; the keys scroll that one, and the first before there is one.</summary>
    internal EnbOwnChatWindow? Used { get; set; }

    /// <summary>Only the typed line is seen, and what the server offers.</summary>
    internal bool IsHidden { get; private set; }

    private EnbOwnChatWindow? Scrolled => Used is { } used && Windows.Contains(used) ? used : Windows.Count > 0 ? Windows[0] : null;
    public void ScrollLines(int lines) => Scrolled?.ScrollBy(lines);
    public void ScrollPages(int pages) => Scrolled?.ScrollBy(pages * Scrolled.Seen);

    public void ToggleHidden()
    {
        EndDrag();
        IsHidden = !IsHidden;
        Touch();
        Changed();
    }

    public void Close()
    {
        if (!_open) return;
        _open = false;
        if (Client.OwnChatKeys == this) Client.OwnChatKeys = null;
        if (Client.OwnLabels is { } labels) labels.IsModern = false;
        EndDrag();
        Maps.Leave();
        Quit.Leave();
        Person.Leave();
        Commands.Leave();
        Talks.Leave();
        Dialog.Leave();
        Local.Leave();
        Social.Leave();
        Terminals.Leave();
        Replies.Leave();
        foreach (var window in Windows) window.Close();
    }

    private void ShowWindows()
    {
        if (!_open) return;
        foreach (var window in Windows) if (!window.IsOpen) window.Open();
    }

    private void LeaveWindows()
    {
        foreach (var window in Windows) window.Leave();
        Windows.Clear();
    }

    /// <summary>Something of it changed: every window is laid out anew.</summary>
    internal void Changed()
    {
        foreach (var window in Windows) window.Dirty();
    }

    private void Set<T>(ref T field, T value) where T : struct
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        Changed();
    }

    // ---- the tabs and their windows

    /// <summary>The tabs of who plays now.</summary>
    internal void Load()
    {
        var owner = Character();
        if (_session != Store.Sessions)
        {
            // A login begins with its history read: only what comes now is new.
            _session = Store.Sessions;
            foreach (var tab in Tabs) tab.Filter.Seen = Store.LastId;
        }
        if (_loaded && owner == _owner && !CanReadNow()) return;
        (_loaded, _owner) = (true, owner);
        EndDrag();
        Tabs.Clear();
        LeaveWindows();
        Read();
        if (Tabs.Count == 0) MakeDefaults();
        Normalize();
        foreach (var tab in Tabs) tab.Filter.Seen = Store.LastId;
    }

    // Once in a second.
    private bool CanReadNow()
    {
        if (!_unread || Desk.Clock() - _triedAt < 1000) return false;
        _triedAt = Desk.Clock();
        if (_owner is not { } character || TabsPath?.Invoke(character) is not { } path) return false;
        try
        {
            if (EnbPathCase.FileExists(path)) File.ReadAllBytes(EnbPathCase.Resolve(path));
            return true;
        }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>The file was written by somebody else: it is read again.</summary>
    public void Reload()
    {
        if (!_loaded) return;
        _loaded = false;
        Load();
    }

    private void Read()
    {
        (_unread, _triedAt) = (false, Desk.Clock());
        if (_owner is not { } character || TabsPath?.Invoke(character) is not { } path) return;
        try
        {
            if (!EnbPathCase.FileExists(path) || JsonSerializer.Deserialize<TabsFile>(File.ReadAllText(EnbPathCase.Resolve(path))) is not { Tabs.Length: > 0 } file) return;
            foreach (var saved in file.Tabs)
            {
                // From before there were kinds and channels, or no tab at all: the others stay.
                if (saved is not { Name: { } name, Kinds: { } kinds }) continue;
                var tab = new EnbOwnChatTab(name.Length > 0 ? name[..Math.Min(EnbOwnChatTab.LongestName, name.Length)] : "Tab") { Window = Math.Clamp(saved.Window, 0, MostWindows - 1) };
                foreach (string? kind in kinds) if (Enum.TryParse<EnbModernChatKind>(kind, out var known) && (int)known < s_categories.Length) tab.Filter.Kinds |= 1u << (int)known;
                tab.Filter.AllChannels = saved.AllChannels;
                foreach (string? channel in saved.Channels ?? []) if (channel is not null) tab.Filter.Channels.Add(channel);
                Tabs.Add(tab);
            }
            if (Tabs.Count > 0) ReadWindows(file);
            if (file is { DialogX: { } x, DialogY: { } y }) _dialogs = new(Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1));
        }
        catch (Exception fault) when (fault is IOException or JsonException or UnauthorizedAccessException)
        {
            // Then with the tabs everybody begins with.
            _unread = fault is not JsonException;
            Tabs.Clear();
            LeaveWindows();
        }
    }

    private void ReadWindows(TabsFile file)
    {
        int count = 0;
        foreach (var tab in Tabs) count = Math.Max(count, tab.Window + 1);
        for (int i = 0; i < count; i++)
        {
            var window = new EnbOwnChatWindow(this);
            Windows.Add(window);
            if (file.Windows is not { } list || i >= list.Length || list[i] is not { } saved) continue;
            if (saved is { X: { } x, Y: { } y } && double.IsFinite(x) && double.IsFinite(y)) window.Position = new(Math.Clamp(x, 0, 1), Math.Clamp(y, 0, 1));
            if (saved is { Width: { } width, Height: { } height } && double.IsFinite(width) && double.IsFinite(height))
                window.Size = new(Math.Max(EnbOwnChatWindow.LeastWidth, width), Math.Max(EnbOwnChatWindow.LeastHeight, height));
            int tabs = CountIn(i);
            if (tabs > 0) window.Active = TabIn(i, Math.Clamp(saved.Active, 0, tabs - 1));
        }
        // From before there were windows: one, with the tab that was seen.
        if (file.Windows is null) Windows[0].Active = Tabs[Math.Clamp(file.Active, 0, Tabs.Count - 1)];
    }

    internal void Save()
    {
        if (_owner is not { } character || TabsPath?.Invoke(character) is not { } path) return;
        if (_unread)
        {
            Error = "Could not save chat tabs: the file could not be read.";
            return;
        }
        try
        {
            Normalize();
            var tabs = new TabFile[Tabs.Count];
            for (int i = 0; i < tabs.Length; i++)
            {
                var (tab, kinds) = (Tabs[i], new List<string>());
                for (int kind = 0; kind < s_categories.Length; kind++) if ((tab.Filter.Kinds >> kind & 1) != 0) kinds.Add(((EnbModernChatKind)kind).ToString());
                tabs[i] = new(tab.Name, [.. kinds], [.. tab.Filter.Channels], tab.Filter.AllChannels, tab.Window);
            }
            var windows = new WindowFile[Windows.Count];
            for (int i = 0; i < windows.Length; i++) windows[i] = new(Math.Max(0, PlaceIn(i, Windows[i].Active)), Windows[i].Position?.X, Windows[i].Position?.Y, Windows[i].Size?.X, Windows[i].Size?.Y);
            var file = new TabsFile(tabs, Math.Max(0, Tabs.IndexOf(Windows[0].Active!)), _dialogs?.X, _dialogs?.Y, windows);
            EnbWholeFile.Write(path, JsonSerializer.Serialize(file));
        }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException)
        {
            Error = "Could not save chat tabs: " + fault.Message;
        }
    }

    private void MakeDefaults()
    {
        Tabs.Clear();
        Add("General", true, AllKinds & ~(1u << (int)EnbModernChatKind.Combat));
        Add("Social", true, Of(EnbModernChatKind.Say, EnbModernChatKind.OutOfCharacter, EnbModernChatKind.Local, EnbModernChatKind.Broadcast, EnbModernChatKind.Private, EnbModernChatKind.Group, EnbModernChatKind.Guild));
        // What one gets comes from the fight, so it stands with it.
        Add("Combat", false, Of(EnbModernChatKind.Combat, EnbModernChatKind.Loot));
        Add("System", false, Of(EnbModernChatKind.Notices, EnbModernChatKind.Tips, EnbModernChatKind.Errors, EnbModernChatKind.Warnings, EnbModernChatKind.Echo));
        Normalize();

        void Add(string name, bool channels, uint kinds)
        {
            var tab = new EnbOwnChatTab(name);
            (tab.Filter.AllChannels, tab.Filter.Kinds) = (channels, kinds);
            Tabs.Add(tab);
        }

        static uint Of(params ReadOnlySpan<EnbModernChatKind> kinds)
        {
            uint all = 0;
            foreach (var kind in kinds) all |= 1u << (int)kind;
            return all;
        }
    }

    internal int CountIn(int window)
    {
        int count = 0;
        foreach (var tab in Tabs) if (tab.Window == window) count++;
        return count;
    }

    private EnbOwnChatTab? TabIn(int window, int place)
    {
        foreach (var tab in Tabs) if (tab.Window == window && place-- == 0) return tab;
        return null;
    }

    private int PlaceIn(int window, EnbOwnChatTab? wanted)
    {
        int place = 0;
        foreach (var tab in Tabs)
        {
            if (tab.Window != window) continue;
            if (tab == wanted) return place;
            place++;
        }
        return -1;
    }

    private int EndOf(int window) => Tabs.FindLastIndex(t => t.Window == window) + 1;

    /// <summary>Each window has a tab, and shows one of its own; one without any goes.</summary>
    internal void Normalize()
    {
        if (Windows.Count == 0) Windows.Add(new(this));
        foreach (var tab in Tabs) if ((uint)tab.Window >= (uint)Windows.Count) tab.Window = 0;
        for (int i = Windows.Count - 1; i >= 0; i--)
        {
            if (Windows.Count == 1 || CountIn(i) > 0) continue;
            Windows[i].Leave();
            Windows.RemoveAt(i);
            foreach (var tab in Tabs) if (tab.Window > i) tab.Window--;
        }
        for (int i = 0; i < Windows.Count; i++)
            if (PlaceIn(i, Windows[i].Active) < 0) Windows[i].Active = TabIn(i, 0);
        ShowWindows();
        Changed();
    }

    internal void Select(EnbOwnChatWindow window, EnbOwnChatTab tab)
    {
        window.Active = tab;
        Used = window;
        Save();
        Changed();
    }

    /// <summary>A tab at the end of a window's, seen at once.</summary>
    internal void NewTab(int window)
    {
        var tab = new EnbOwnChatTab("Tab " + (Tabs.Count + 1)) { Window = window };
        (tab.Filter.AllChannels, tab.Filter.Kinds) = (true, AllKinds);
        Tabs.Insert(EndOf(window), tab);
        if ((uint)window < (uint)Windows.Count) Windows[window].Active = tab;
        Save();
        Changed();
    }

    /// <summary>Into a window: before the first tab to the right of that point in its row, else behind its last. One that is dropped there is seen.</summary>
    internal void MoveTab(EnbOwnChatTab tab, int window, EnbUiPoint? point)
    {
        Tabs.Remove(tab);
        tab.Window = window;
        int at = -1;
        if (point is { } dropped)
            foreach (var (other, bounds) in Windows[window].Row)
            {
                if (other == tab || dropped.X >= bounds.Center.X || (at = Tabs.IndexOf(other)) < 0) continue;
                break;
            }
        Tabs.Insert(at < 0 ? EndOf(window) : at, tab);
        if (point is not null) Windows[window].Active = tab;
    }

    /// <summary>A window of its own for a tab, there, as large as the one it came from.</summary>
    private void Part(EnbOwnChatTab tab, EnbOwnChatWindow from, EnbUiPoint at)
    {
        if (Windows.Count >= MostWindows || Desk.Size.Width <= 0 || Desk.Size.Height <= 0) return;
        Windows.Add(new(this) { Active = tab, Position = new(at.X / Desk.Size.Width, at.Y / Desk.Size.Height), Size = new(from.Bounds.Width / Zoom, from.Bounds.Height / Zoom) });
        Tabs.Remove(tab);
        tab.Window = Windows.Count - 1;
        Tabs.Add(tab);
    }

    // ---- dragged with the mouse

    /// <summary>What is held: a tab that comes out of its window, or a window (its row, its lines, its only tab), or its corner.</summary>
    internal EnbOwnChatTab? DraggedTab;
    internal EnbOwnChatWindow? DropAt;
    internal bool IsDragging;
    internal EnbUiPoint DragPoint, TabGrip;

    internal void EndDrag() => (DraggedTab, DropAt, IsDragging) = (null, null, false);

    /// <summary>For a tab the other window under the mouse; for a window the other one whose row of tabs is there, so that windows can still lie over each other.</summary>
    internal EnbOwnChatWindow? FindDrop(EnbUiPoint point, EnbOwnChatWindow source)
    {
        for (int i = Windows.Count - 1; i >= 0; i--)
            if (Windows[i] != source && (DraggedTab is not null ? Windows[i].Bounds : Windows[i].TabRow).Contains(point)) return Windows[i];
        return null;
    }

    internal void Drop(EnbOwnChatWindow source)
    {
        var point = DragPoint;
        if (DraggedTab is { } tab)
        {
            if (DropAt is { } target) MoveTab(tab, Windows.IndexOf(target), point);
            else if (source.TabRow.Contains(point)) MoveTab(tab, Windows.IndexOf(source), point); // another place among its own
            else if (!source.Bounds.Contains(point)) Part(tab, source, new(point.X - TabGrip.X, point.Y - TabGrip.Y));
        }
        else if (DropAt is { } joined)
        {
            // Dropped on the row of another one it joins that, with all its tabs.
            int from = Windows.IndexOf(source), to = Windows.IndexOf(joined);
            while (TabIn(from, 0) is { } moved) MoveTab(moved, to, null);
        }
        EndDrag();
        Normalize();
        Save();
    }

    // ---- once in a frame

    private uint _activeAt;
    private readonly Vector3[] _colours = new Vector3[Colours];
    private readonly byte[] _typed = new byte[MostTyped], _place = new byte[0x80], _asked = new byte[0x200];
    private int _typedLength, _placeLength, _askedLength, _caret = -1, _channel;
    private bool _inserts, _wasTyping;

    /// <summary>How well the fields and the tabs are seen, in tenths.</summary>
    internal int FadeLevel { get; private set; } = 10;

    /// <summary>What the server offers, as it is shown; none: nothing.</summary>
    internal string? Offer { get; private set; }

    internal EnbChatPanel? Panel => Client.ChatPanel as EnbChatPanel;

    /// <summary>The player types: a line of the chat, or the name of a tab.</summary>
    internal bool IsTyping => Renamed is not null || Panel?.Input140 is { Active3C: true };

    internal void Touch() => _activeAt = Desk.Clock();

    /// <summary>What has changed since the last frame; the first window asks for all of them.</summary>
    internal void Step()
    {
        Load();
        if (Client.OwnLabels is { } labels) labels.IsModern = _open;
        uint now = Desk.Clock();
        bool changed = false;
        foreach (var window in Windows) if (window.Hover.Part != EnbOwnWindow.Nothing || window.Held.Part != EnbOwnWindow.Nothing) _activeAt = now;
        if (IsTyping) _activeAt = now;
        long idle = (long)(now - _activeAt) - IdleTime;
        int level = idle <= 0 ? 10 : (int)Math.Round(10 * Math.Max(0, 1 - idle / (double)FadeTime));
        if (level != FadeLevel)
        {
            FadeLevel = level;
            changed = true;
        }
        for (int i = 0; i < Colours; i++)
        {
            var colour = ((IEnbInterfaceClient)Client).GetChatColour(i);
            changed |= colour != _colours[i];
            _colours[i] = colour;
        }
        // What the player does not want to hear is not shown, as in the client's own window; the lines are kept, and are there again when he wants them.
        uint hidden = 0;
        if (Panel?.Log13C is { } log) for (int kind = 0; kind < EnbChatLog.Kinds; kind++) if (log.IsOff(kind)) hidden |= 1u << kind;
        Store.HiddenTypes = hidden;
        // What stands at a terminal is behind the lines, and gets the mouse.
        PassThrough = PassesThrough();
        changed |= ReadLine() | ReadOffer();
        if (changed) Changed();
        Dialog.Follow();
        Social.Follow();
        Local.Follow();
        Terminals.Follow();
        Maps.Follow();
        Quit.Follow();
        Person.Follow();
        Commands.Follow();
        Talks.Follow();
        Replies.Follow();
    }

    // The typed line of the ported chat, and where it goes.
    private bool ReadLine()
    {
        var panel = Panel;
        var input = panel?.Input140;
        bool typing = input is { Active3C: true }, changed = typing != _wasTyping;
        _wasTyping = typing;
        if (!typing) return changed;
        int caret, channel = panel!.Channel148;
        bool inserts;
        byte* text = stackalloc byte[MostTyped];
        input!.GetText(text, MostTyped, &caret, &inserts);
        changed |= Keep(new(text, (int)EnbStringEditor.StrLen(text)), _typed, ref _typedLength) | Keep(PlaceOf(panel), _place, ref _placeLength) | caret != _caret | inserts != _inserts | channel != _channel;
        (_caret, _inserts, _channel) = (caret, inserts, channel);
        return changed;
    }

    private static ReadOnlySpan<byte> PlaceOf(EnbChatPanel panel) => (panel.Channel148 >= 6 ? panel.Player : panel.Place).TrimEnd((byte)0);

    internal static bool Keep(ReadOnlySpan<byte> text, byte[] kept, ref int length)
    {
        if (text.Length > kept.Length) text = text[..kept.Length];
        if (text.SequenceEqual(kept.AsSpan(0, length))) return false;
        text.CopyTo(kept);
        length = text.Length;
        return true;
    }

    private bool ReadOffer()
    {
        // A text on a button is never empty (without a word it is a space), so it tells that something is offered too.
        bool asking = Panel is { IsAsking264: true }, changed = Keep(asking ? Panel!.Asked : default, _asked, ref _askedLength);
        if (changed)
        {
            string text = Encoding.Latin1.GetString(_asked, 0, _askedLength).Trim();
            Offer = !asking ? null : text.Length == 0 ? "Incoming message" : text;
        }
        return changed;
    }

    /// <summary>The typed line, and the place of the caret in it.</summary>
    internal int Typed(Span<char> to, out int caret, out bool inserts)
    {
        if (Renamed is not null)
        {
            string name = Rename.Text;
            name.CopyTo(to);
            (caret, inserts) = (Math.Clamp(Rename.Editor.CaretIndex, 0, name.Length), Rename.Editor.InsertMode);
            return name.Length;
        }
        Encoding.Latin1.GetChars(_typed.AsSpan(0, _typedLength), to);
        (caret, inserts) = (Math.Clamp(_caret, 0, _typedLength), _inserts);
        return _typedLength;
    }

    /// <summary>Where the line goes, as it stands before it, and in which colour.</summary>
    internal int Destination(Span<char> to, out int kind)
    {
        kind = _channel switch { 1 => 7, 2 => 8, 3 => 4, 4 or 5 => 13, >= 6 => 3, _ => 2 };
        Span<char> place = stackalloc char[_place.Length];
        place = place[..Encoding.Latin1.GetChars(_place.AsSpan(0, _placeLength), place)];
        ReadOnlySpan<char> before = _channel >= 6 ? "To " : _channel == 4 && !place.IsEmpty && !place.StartsWith("Private ", StringComparison.OrdinalIgnoreCase) ? "Private " : default;
        before.CopyTo(to);
        place.CopyTo(to[before.Length..]);
        to[before.Length + place.Length] = ':';
        return before.Length + place.Length + 1;
    }

    /// <summary>Retail's button beside the line: the next place.</summary>
    internal void NextDestination() => Panel?.PressDestination();

    internal void AcceptOffer() => Panel?.Accept();

    internal EnbRgb ColourOf(int kind) => (uint)kind < Colours ? new(_colours[kind].X, _colours[kind].Y, _colours[kind].Z) : new(1, 1, 1);

    /// <summary>These windows of the client are not shown while Next's chat is there.</summary>
    internal bool Replaces(nuint window) => Panel is { } panel && (window == panel.Key || window == panel.Window138?.Key);

    // ---- a line that can be clicked

    /// <summary>A line that ends with this can be clicked, once.</summary>
    public void AddLink(string text, Action action)
    {
        Store.Links[text] = action;
        Changed();
    }

    internal string? LinkOf(ReadOnlySpan<char> line)
    {
        if (Store.Links.Count == 0) return null;
        foreach (var (text, _) in Store.Links) if (line.EndsWith(text, StringComparison.Ordinal)) return text;
        return null;
    }

    internal void FollowLink(string text)
    {
        if (!Store.Links.Remove(text, out var action)) return;
        Changed();
        action();
    }

    // ---- the menus

    /// <summary>The tab that gets another name, and the line in which that is typed.</summary>
    internal EnbOwnChatTab? Renamed { get; private set; }
    internal EnbOwnTextBox Rename => Windows[0].NameLine;

    private void StartRename(EnbOwnChatTab tab)
    {
        if (!Tabs.Contains(tab)) return;
        Renamed = tab;
        var line = Rename;
        line.Editor.Text = tab.Name;
        line.Editor.CaretIndex = tab.Name.Length;
        Desk.Type(line);
        Changed();
    }

    /// <summary>Enter keeps the name; anything else that ends it leaves the old one.</summary>
    internal void EndRename(bool keep)
    {
        if (Renamed is not { } tab) return;
        Renamed = null;
        string name = Rename.Text.Trim();
        if (Rename.IsTyping) Desk.Type(null);
        Changed();
        if (!keep || name.Length == 0) return;
        tab.Name = name[..Math.Min(EnbOwnChatTab.LongestName, name.Length)];
        Save();
    }

    private EnbUiPoint AnchorOf(EnbUiRect bounds)
    {
        var at = Desk.Layout?.Apply(EnbUiGroup.ModernChat, bounds) ?? bounds;
        return new(at.X, at.Y - 2);
    }

    internal void OpenTabMenu(EnbOwnChatTab tab, EnbUiRect at) => Desk.Menu.Show("mchat/tab", tab.Name, MenuOf(tab), AnchorOf(at), true, null, () => MenuOf(tab));

    internal void OpenEmoteMenu(EnbUiRect at)
    {
        if (Panel is not { } panel) return;
        var items = new List<EnbModernMenuItem>();
        for (int i = 0; i < panel.EmotesNow; i++)
        {
            string name = Encoding.ASCII.GetString(panel.EmoteNow(i));
            items.Add(new(name, () => Panel?.ChooseEmote(Encoding.ASCII.GetBytes(name))));
        }
        Desk.Menu.Show("mchat/emote", "Emote", items, AnchorOf(at), true);
    }

    // The channels a tab can have: the public ones, and the private one the player is in.
    private List<string> Channels()
    {
        var names = new List<string>();
        for (int i = 4; i < EnbChatPanel.Places; i++) names.Add(Encoding.ASCII.GetString(EnbChatPanel.PlaceName(i)));
        if (Panel is { } panel && Encoding.Latin1.GetString(panel.PrivateName.TrimEnd((byte)0)) is { Length: > 0 } own && !names.Contains(own, StringComparer.OrdinalIgnoreCase)) names.Add(own);
        return names;
    }

    internal List<EnbModernMenuItem> MenuOf(EnbOwnChatTab tab)
    {
        var filter = tab.Filter;
        void Filtered()
        {
            filter.Scroll = 0;
            filter.Changed();
            Save();
            Changed();
        }

        var kinds = new List<EnbModernMenuItem>();
        foreach (var (label, kind) in s_categories)
        {
            uint bit = 1u << (int)kind;
            kinds.Add(new(label, () =>
            {
                filter.Kinds ^= bit;
                Filtered();
            }) { Checked = (filter.Kinds & bit) != 0 });
        }
        var names = Channels();
        var channels = new List<EnbModernMenuItem>
        {
            new("All channels", () =>
            {
                filter.AllChannels = !filter.AllChannels;
                filter.Channels.Clear();
                Filtered();
            }) { Checked = filter.AllChannels },
        };
        foreach (string channel in names)
        {
            bool Shown() => filter.AllChannels || filter.Channels.Contains(channel, StringComparer.OrdinalIgnoreCase);
            channels.Add(new(channel, () =>
            {
                bool shown = Shown();
                if (filter.AllChannels)
                {
                    // One of all is taken away: the others stay.
                    filter.AllChannels = false;
                    filter.Channels.Clear();
                    filter.Channels.AddRange(names);
                }
                if (shown) filter.Channels.RemoveAll(c => c.Equals(channel, StringComparison.OrdinalIgnoreCase));
                else filter.Channels.Add(channel);
                Filtered();
            }) { Checked = Shown() });
        }
        var settings = new List<EnbModernMenuItem>();
        foreach (string setting in (string[])["Set Channels", "Set Messages", "Ignore List", "Reply List", "Private Channel"]) settings.Add(new(setting, () => Panel?.Choose(Encoding.ASCII.GetBytes(setting))));
        var items = new List<EnbModernMenuItem>
        {
            new("Rename", () => StartRename(tab)), new("Message types", Children: kinds), new("Channels", Children: channels), new("Chat settings", Children: settings), new("New tab", () => NewTab(tab.Window)),
        };
        if (CountIn(tab.Window) > 1 && Windows.Count < MostWindows) items.Add(new("Move to a new window", () => Split(tab)));
        if (tab.Window != 0)
            items.Add(new("Move to the first window", () =>
            {
                MoveTab(tab, 0, null);
                Windows[0].Active = tab;
                Normalize();
                Save();
            }));
        if (Tabs.Count > 1)
            items.Add(new("Delete tab", () =>
            {
                if (!Tabs.Remove(tab)) return;
                Normalize();
                Save();
            }));
        items.Add(new("Restore default tabs", () =>
        {
            MakeDefaults();
            Save();
        }));
        return items;
    }

    // Beside the window it was in.
    private void Split(EnbOwnChatTab tab)
    {
        if ((uint)tab.Window >= (uint)Windows.Count) return;
        var window = Windows[tab.Window];
        var from = window.Bounds;
        double apart = 28 * Zoom, x = from.Right + apart + from.Width <= Desk.Size.Width ? from.Right + apart : Math.Max(0, from.X - from.Width - apart);
        Part(tab, window, new(x, from.Y));
        Normalize();
        Save();
    }

    // ---- sizes

    internal double Zoom => Desk.Zoom;
    internal float Pixels => (float)(TextSize * Zoom * Desk.Scale);
    internal double LineHeight => Math.Round(TextSize * Zoom * 1.35);
    public double Measure(ReadOnlySpan<char> text) => Desk.Font is { } font ? font.Measure(text, Pixels) / Desk.Scale : 0;

    /// <summary>An older version placed the chat with the other parts of the layout: then it goes from the same place as there, and makes way for nobody else.</summary>
    internal bool IsPlacedByLayout => Desk.Layout?.HasStored(EnbUiGroup.ModernChat) == true;

    /// <summary>Where the first window stands until the player places it: at the bottom left, clear of the player's frame; on a narrow screen under that frame, as far as the bar of actions, or over it when the bar has that room.</summary>
    internal EnbUiRect FirstPlace
    {
        get
        {
            var screen = Desk.Size;
            double z = Zoom, band = Client.OwnLabels is { IsStripHidden: true } ? 0 : EnbGutterMeasures.Band, x = band * screen.Width / 640 + 6, y = band * screen.Height / 480 + 6;
            double width = Math.Clamp(screen.Width / 2 - 400 * z - x - 8, 240 * z, 520 * z), height = Math.Min(screen.Height * .32, 230 * z);
            if (Clearance?.Invoke() is { } clear && x + width > clear.PlayerFrame.X - 4 * z)
            {
                double edge = screen.Height - y, top = clear.PlayerFrame.Bottom + 4 * z, across = Math.Min(520 * z, clear.ClusterLeft - 8 * z - x);
                bool isPut = IsPlacedByLayout, isUnder = edge - top >= (Desk.Factor > 1 && !isPut ? 6 : 3) * LineHeight && across >= 160 * z;
                // As narrow as a window can be it would cover the bar or the frame: then it stands over that too.
                if (clear.IsTaken || !isPut && x + EnbOwnChatWindow.LeastWidth * z > (isUnder ? clear.ClusterLeft : clear.PlayerFrame.X))
                {
                    y = screen.Height - clear.PlayerFrame.Y + 4 * z;
                    // The meter stands over it.
                    top = Desk.MeterRoom > 0 && !isPut ? Desk.MeterRoom + EnbModernMeasures.GutterDesign * screen.Height / 480 : 0;
                    double over = clear.PlayerFrame.Y - 8 * z, under = edge - clear.PlayerFrame.Bottom - 4 * z;
                    if (top > 0 && over - top < EnbOwnChatWindow.LeastHeight * z)
                    {
                        // No room for both, as in a small picture of focus mode: under the frame, be it narrow, and without room there over the meter.
                        if (under >= EnbOwnChatWindow.LeastHeight * z && across >= 140 * z) (y, width, height) = (screen.Height - edge, across, under);
                        else top = 0;
                    }

                    if (y != screen.Height - edge) (width, height) = (Math.Clamp(clear.PlayerFrame.Right - x, 240 * z, 520 * z), Math.Min(height, over - top));
                }
                else
                {
                    width = across;
                    // Too little room there: beside the frame, as high as otherwise.
                    if (!isUnder) width = Math.Max(120 * z, clear.PlayerFrame.X - 4 * z - x);
                    else height = edge - top;
                }
            }

            var place = new EnbUiRect(x, screen.Height - y - height, width, height);
            return Desk.Layout?.ApplyStored(EnbUiGroup.ModernChat, place) ?? place;
        }
    }
}

/// <summary>A window of the Modern UI's chat: a row of tabs, the lines of the one that is seen, and in the first one the line that is typed. The player moves it by its tabs or its lines.</summary>
internal sealed class EnbOwnChatWindow : EnbOwnWindow
{
    public const double LeastWidth = 180, LeastHeight = 80;
    internal const int Lines = 1, TabsRow = 2, Tab = 3, Earlier = 4, Later = 5, New = 6, Emote = 7, Link = 8, Destination = 9, Input = 10, Sizing = 11, Incoming = 12;

    private static readonly EnbRgb s_field = new(0, 0, 0), s_tab = new(18 / 255f, 30 / 255f, 52 / 255f), s_accent = new(70 / 255f, 160 / 255f, 210 / 255f), s_notice = new(230 / 255f, 180 / 255f, 60 / 255f);
    private static readonly EnbRgb s_quiet = new(.55f, .62f, .72f), s_light = new(1, 1, 1), s_plain = new(.75f, .8f, .88f), s_unread = new(1, .85f, .3f);

    private readonly EnbOwnChat _chat;
    private readonly EnbModernChatView _view;
    private readonly List<double> _widths = [];
    private readonly List<EnbOwnChatTab> _tabs = [];
    private readonly List<string> _linkTexts = [];
    private (long Last, int Generation, int Hidden, EnbUiRect Place) _shown;
    private int _firstTab, _lastTab, _firstLetter;
    private EnbOwnChatTab? _revealed;
    private bool _overflows, _left;
    private EnbUiRect _emote;

    // What the button went down on.
    private bool _grabbed;
    private EnbUiPoint _grabStart, _grabOffset, _grabSize;

    internal readonly EnbOwnTextBox NameLine;

    public EnbOwnChatWindow(EnbOwnChat chat) : base(chat.Desk)
    {
        _chat = chat;
        _view = new(chat.Store);
        NameLine = MakeLine(EnbOwnChatTab.LongestName);
        NameLine.OtherKey = key =>
        {
            if (key is 0xD or 0x1B) _chat.EndRename(key == 0xD);
        };
    }

    public override string Name => "Chat";
    protected internal override int Layer => OnTheScreen;
    protected override bool ClosesWithEscape => false;
    public override bool Replaces(nuint window) => _chat.Replaces(window);

    // Enter and "/" begin the line; the client has it, with its commands and all that was typed before.
    public override bool Hears(EnbGadget gadget) => gadget is EnbChatGadget && gadget == _chat.Panel?.Input140;

    /// <summary>Its corner as a part of the screen and its size in the chat's units, once the player has moved or sized it.</summary>
    public EnbUiPoint? Position, Size;
    public EnbOwnChatTab? Active;

    internal EnbUiRect TabRow { get; private set; }

    /// <summary>The tabs that are seen, with their places.</summary>
    internal readonly List<(EnbOwnChatTab Tab, EnbUiRect Bounds)> Row = [];
    internal EnbModernChatView View => _view;

    /// <summary>It goes for good.</summary>
    internal void Leave()
    {
        if (_left) return;
        _left = true;
        Close();
        _view.Dispose();
    }

    private int Index => _chat.Windows.IndexOf(this);
    private bool IsFirst => _chat.Windows[0] == this;

    // The chat and all it opens hear the client also while the player waits; a tab that is dragged stays where it was.
    internal override void Rest(bool first)
    {
        base.Rest(first);
        if (_left || !IsFirst) return;
        if (first) _chat.EndDrag();
        _chat.Step();
    }

    protected override bool HasChanged()
    {
        if (_left) return false;
        if (IsFirst)
        {
            _chat.Step();
            if (_left) return false;
            if (_chat.Renamed is not null && !NameLine.IsTyping) _chat.EndRename(false); // the player went on to something else
        }
        var store = _chat.Store;
        return _shown != (store.LastId, store.Generation, store.HiddenVersion, Place());
    }

    private EnbUiRect Place()
    {
        double z = _chat.Zoom;
        var (screen, start) = (Desk.Size, _chat.FirstPlace);
        double width = Size is { } size ? size.X * z : start.Width, height = Size is { } kept ? kept.Y * z : start.Height;
        bool isFree = Size is null && !_chat.IsPlacedByLayout;
        double narrow = isFree ? Math.Min(LeastWidth * z, start.Width) : LeastWidth * z;
        width = Math.Clamp(width, Math.Min(narrow, screen.Width), Math.Max(narrow, screen.Width));
        double least = isFree && Desk.Factor > 1 ? Math.Min(LeastHeight * z, start.Height) : LeastHeight * z;
        height = Math.Clamp(height, Math.Min(least, screen.Height), Math.Max(least, screen.Height));
        double x = Position is { } at ? at.X * screen.Width : start.X, y = Position is { } top ? top.Y * screen.Height : start.Y;
        return new(Snap(Math.Clamp(x, 0, Math.Max(0, screen.Width - width))), Snap(Math.Clamp(y, 0, Math.Max(0, screen.Height - height))), width, height);
    }

    // ---- laid out

    private void Flat(EnbRgb colour, EnbUiRect bounds, float opacity = 1) => Next().Show(EnbTextureImage.WhiteTexel, bounds, colour, opacity);

    private EnbInterfaceTextElement? Words(ReadOnlySpan<char> text, EnbUiRect area, EnbRgb colour, float opacity, bool middle = false)
    {
        if (text.IsEmpty || opacity <= 0 || Desk.Font is not { } font) return null;
        float pixels = _chat.Pixels;
        if (font.Render(Upcoming().TextStorage, text, pixels, colour) is not { } picture) return null;
        double scale = Desk.Scale, pad = font.Padding(pixels) / scale, width = picture.Width / scale, height = picture.Height / scale;
        double x = middle ? area.Center.X - (width - 2 * pad) / 2 : area.X;
        return Next().Show(picture, new(x - pad, area.Center.Y - height / 2, width, height), opacity: opacity);
    }

    protected override void Build()
    {
        if (_left || Active is not { } active) return;
        Group = EnbUiGroup.ModernChat;
        var store = _chat.Store;
        double z = _chat.Zoom, line = _chat.LineHeight, pad = 4 * z;
        float fade = _chat.FadeLevel / 10f;
        bool typing = IsFirst && _chat.IsTyping;
        Bounds = Place();
        _shown = (store.LastId, store.Generation, store.HiddenVersion, Bounds);
        double rowHeight = Math.Round(line + 6 * z), inputHeight = typing ? Math.Round(line + 8 * z) : 0;
        TabRow = new(Bounds.X, Bounds.Y, Bounds.Width, rowHeight);
        var lines = new EnbUiRect(Bounds.X, TabRow.Bottom, Bounds.Width, Math.Max(line, Bounds.Height - rowHeight - inputHeight));
        if (_chat.IsHidden)
        {
            Row.Clear();
            if (IsFirst) BuildOfferAt(z);
            if (!typing) return;
            var written = new EnbUiRect(Bounds.X, lines.Bottom, Bounds.Width, inputHeight);
            Flat(s_field, written, .42f);
            BuildInput(written, z);
            return;
        }

        // A dark field that fades with the tabs; the text always stays.
        if (fade > 0) Flat(s_field, new(lines.X, lines.Y, lines.Width, lines.Height + inputHeight), .42f * fade);
        if (!_chat.PassThrough) Place(Lines, 0, lines);
        active.Filter.Seen = Math.Max(active.Filter.Seen, store.LastId);
        BuildTabs(active, fade, z);
        if (_chat.DropAt == this && _chat.IsDragging) Flat(s_accent, new(TabRow.X, TabRow.Bottom - Math.Max(1, 2 * z), TabRow.Width, Math.Max(1, 2 * z)));
        BuildLines(active, lines, fade, z);
        if (typing) BuildInput(new(Bounds.X, lines.Bottom, Bounds.Width, inputHeight), z);
        BuildCorner(fade, z);
        if (_chat.IsDragging && _chat.DraggedTab is { } dragged && _chat.Windows[^1] == this) BuildDragged(dragged, z);
    }

    private double SpanOf(double gap, int first, int last)
    {
        double sum = 0;
        for (int i = first; i <= last; i++) sum += _widths[i] + gap;
        return sum;
    }

    private void BuildTabs(EnbOwnChatTab active, float fade, double z)
    {
        Row.Clear();
        _tabs.Clear();
        _widths.Clear();
        int index = Index;
        foreach (var tab in _chat.Tabs)
        {
            if (tab.Window != index) continue;
            _tabs.Add(tab);
            _widths.Add(Math.Ceiling(_chat.Measure(tab.Name) + 14 * z));
        }
        double gap = 2 * z, button = TabRow.Height, emote = IsFirst ? Math.Ceiling(_chat.Measure("Emote") + 14 * z) : 0, controls = button + (IsFirst ? gap + emote : 0);
        int most = _tabs.Count - 1;
        _overflows = most >= 0 && SpanOf(gap, 0, most) + controls > TabRow.Width;
        double room = TabRow.Width - controls - (_overflows ? 2 * (button + gap) + gap : 0);
        if (!_overflows) _firstTab = 0;
        else
        {
            _firstTab = Math.Clamp(_firstTab, 0, most);
            // One that has become the seen one is brought into view; otherwise what the player has scrolled to stays.
            int shown = _tabs.IndexOf(active);
            if (_revealed != active && shown >= 0)
            {
                if (shown < _firstTab) _firstTab = shown;
                while (_firstTab < shown && SpanOf(gap, _firstTab, shown) > room) _firstTab++;
            }
            // No room left empty behind the last one while one before would fit.
            while (_firstTab > 0 && SpanOf(gap, _firstTab - 1, most) <= room) _firstTab--;
        }
        _revealed = active;
        Place(TabsRow, 0, TabRow);
        double x = TabRow.X;
        _lastTab = _firstTab - 1;
        Span<char> shortened = stackalloc char[EnbOwnChatTab.LongestName + 1];
        for (int i = _firstTab; i <= most; i++)
        {
            var tab = _tabs[i];
            double width = _widths[i];
            // Only whole ones; but the first is made shorter when it alone is wider than the room.
            if (x + width > TabRow.X + room + gap && i > _firstTab) break;
            width = Math.Min(width, Math.Max(button, TabRow.X + room - x));
            var bounds = new EnbUiRect(x, TabRow.Y, width, TabRow.Height);
            x = bounds.Right + gap;
            _lastTab = i;
            Row.Add((tab, bounds));
            bool selected = tab == active;
            // One that is being dragged out stays in its place, darker, until it is dropped.
            float opacity = fade * (tab == _chat.DraggedTab && _chat.IsDragging ? .35f : 1);
            if (opacity > 0)
            {
                Flat(selected ? s_field : s_tab, bounds, (selected ? .42f : .6f) * opacity);
                if (selected) Flat(s_accent, new(bounds.X, bounds.Y, bounds.Width, Math.Max(1, z)), opacity);
                Words(Fit(tab.Name, width - 14 * z, shortened), bounds with { X = bounds.X + 7 * z, Width = bounds.Width - 14 * z },
                    !selected && _chat.Store.HasUnread(tab.Filter) ? s_unread : selected || Hover == (Tab, i) ? s_light : s_plain, opacity);
            }
            Place(Tab, i, bounds);
        }
        if (_overflows)
        {
            x = TabRow.Right - controls - 2 * (button + gap);
            // A line nobody has seen on a tab that is not in view lights the arrow to it.
            bool before = false, behind = false;
            for (int i = 0; i <= most; i++)
            {
                if (i >= _firstTab && i <= _lastTab || !_chat.Store.HasUnread(_tabs[i].Filter)) continue;
                if (i < _firstTab) before = true;
                else behind = true;
            }
            Arrow(Earlier, new(x, TabRow.Y, button, button), "<", _firstTab > 0, before, fade);
            Arrow(Later, new(x + button + gap, TabRow.Y, button, button), ">", _lastTab < most, behind, fade);
            x += 2 * (button + gap);
        }
        var add = new EnbUiRect(x, TabRow.Y, button, button);
        Control(New, add, "+", fade);
        if (!IsFirst) return;
        _emote = new(add.Right + gap, TabRow.Y, emote, button);
        Control(Emote, _emote, "Emote", fade);
        BuildOfferAt(z);
    }

    // What the server offers stands above the window; under it when that is at the top of the screen.
    private void BuildOfferAt(double z)
    {
        double button = TabRow.Height, gap = 2 * z, above = TabRow.Y - button - gap;
        BuildOffer(new(Bounds.X, above >= 0 ? above : Bounds.Bottom + gap, 0, button), z);
    }

    private void Control(int part, EnbUiRect bounds, string text, float fade)
    {
        if (fade > 0)
        {
            Flat(s_tab, bounds, .6f * fade);
            Words(text, bounds, Hover.Part == part ? s_light : s_plain, fade, true);
        }
        Place(part, 0, bounds);
    }

    private void Arrow(int part, EnbUiRect bounds, string text, bool enabled, bool unread, float fade)
    {
        if (fade > 0)
        {
            Flat(s_tab, bounds, .6f * fade);
            Words(text, bounds, !enabled ? new(.4f, .44f, .5f) : unread ? s_unread : Hover.Part == part ? s_light : s_plain, fade, true);
        }
        Place(part, 0, bounds);
    }

    // A name in the room there is, with dots when it is too long.
    private ReadOnlySpan<char> Fit(string text, double width, Span<char> to)
    {
        if (_chat.Measure(text) <= width) return text;
        for (int length = text.Length - 1; length > 0; length--)
        {
            var part = text.AsSpan(0, length).TrimEnd();
            part.CopyTo(to);
            to[part.Length] = '…';
            if (_chat.Measure(to[..(part.Length + 1)]) <= width) return to[..(part.Length + 1)];
        }
        return "…";
    }

    private void BuildOffer(EnbUiRect at, double z)
    {
        if (_chat.Offer is not { } text) return;
        var bounds = at with { Width = Math.Ceiling(_chat.Measure(text) + 16 * z) };
        bool hot = Hover.Part == Incoming;
        Flat(s_tab, bounds, .85f);
        Flat(s_notice, new(bounds.X, bounds.Bottom - Math.Max(1, 2 * z), bounds.Width, Math.Max(1, 2 * z)), 1);
        Words(text, bounds with { X = bounds.X + 8 * z, Width = bounds.Width - 16 * z }, hot ? new(1, 1, .6f) : s_unread, 1);
        Place(Incoming, 0, bounds);
    }

    private void BuildLines(EnbOwnChatTab active, EnbUiRect area, float fade, double z)
    {
        double line = _chat.LineHeight, pad = 4 * z;
        // With the times on each message begins behind its own, and its further rows stand under its text.
        double timeWidth = _chat.Times ? Math.Ceiling(_chat.Measure("00:00") + 6 * z) : 0, width = area.Width - 2 * pad - Math.Round(10 * z);
        int visible = Seen = (int)Math.Max(1, (area.Height - pad) / line);
        _view.Fill(active.Filter, _chat, width, visible, timeWidth, 10 * z, _chat.Pixels);
        var rows = _view.Rows;
        double y = area.Bottom - pad / 2 - rows.Length * line;
        _linkTexts.Clear();
        Span<char> written = stackalloc char[64];
        foreach (ref readonly var row in rows)
        {
            var whole = new EnbUiRect(area.X + pad, y, area.Width - 2 * pad, line);
            y += line;
            if (row.Separator)
            {
                Words(written[.._view.Write(in row, written)], whole, s_quiet, 1, true);
                continue;
            }
            if (row.ShowsTime) Words(written[.._view.Write(in row, written)], whole with { Width = timeWidth }, s_quiet, 1);
            var bounds = new EnbUiRect(whole.X + row.Indent, whole.Y, whole.Width - row.Indent, line);
            var text = _view.TextOf(in row);
            ref readonly var from = ref _chat.Store[row.Line];
            if (_chat.LinkOf(from.Text) is not { } link)
            {
                Words(text, bounds, _chat.ColourOf(from.Type), 1);
                continue;
            }
            // One that can be clicked: light blue with a line under it, lighter while the mouse is on any of its rows.
            int number = _linkTexts.Count;
            _linkTexts.Add(link);
            bool over = Hover.Part == Link && _hoveredLink == link;
            var under = bounds with { Width = Math.Min(bounds.Width, Math.Ceiling(_chat.Measure(text))) };
            Words(text, bounds, over ? new(.75f, .95f, 1) : new(.4f, .78f, 1), 1);
            Flat(s_accent, new(under.X, whole.Y + line - Math.Max(1, z), under.Width, Math.Max(1, z)), over ? 1 : .6f);
            Place(Link, number, under);
        }
        int total = _view.CountRows(active.Filter, _chat);
        float opacity = active.Filter.Scroll > 0 ? 1 : fade;
        if (opacity > 0) ScrollBar(0, area, total, visible, total - visible - active.Filter.Scroll, 6 * z, 3 * z, opacity);
    }

    private void BuildInput(EnbUiRect area, double z)
    {
        double pad = 4 * z;
        Flat(s_accent, new(area.X, area.Y, area.Width, Math.Max(1, z)), .8f);
        Span<char> caption = stackalloc char[0x100];
        bool renaming = _chat.Renamed is not null;
        int kind = 0;
        if (renaming) "Tab name:".CopyTo(caption);
        caption = caption[..(renaming ? 9 : _chat.Destination(caption, out kind))];
        var place = new EnbUiRect(area.X + pad, area.Y, Math.Ceiling(_chat.Measure(caption) + 4 * z), area.Height);
        Words(caption, place, renaming ? s_unread : _chat.ColourOf(kind), 1);
        if (!renaming) Place(Destination, 0, place);
        var field = new EnbUiRect(place.Right + 2 * z, area.Y, area.Right - place.Right - 2 * z - pad, area.Height);
        Place(renaming ? Line : Input, 0, field);
        if (renaming) NameLine.Bounds = field;
        Span<char> typed = stackalloc char[0x100];
        typed = typed[.._chat.Typed(typed, out int caret, out bool inserts)];
        // What is seen begins where the caret still fits.
        int start = Math.Min(_firstLetter, caret);
        while (start < caret && _chat.Measure(typed[start..caret]) > field.Width - 6) start++;
        _firstLetter = start;
        int end = typed.Length;
        while (end > caret && _chat.Measure(typed[start..end]) > field.Width - 2) end--;
        Words(typed[start..end], field, s_light, 1);
        double height = _chat.LineHeight * .8;
        // A thin line where letters are put in, a block where they are written over.
        double wide = inserts ? Math.Max(1, z) : Math.Max(4, _chat.Measure(caret < typed.Length ? typed.Slice(caret, 1) : "n"));
        Flat(s_accent, new(field.X + _chat.Measure(typed[start..caret]), field.Center.Y - height / 2, wide, height), inserts ? .95f : .5f);
    }

    private void BuildCorner(float fade, double z)
    {
        int pixels = (int)Math.Round(12 * z * Desk.Scale);
        double side = pixels / Desk.Scale;
        var bounds = new EnbUiRect(Snap(Bounds.Right - side - z), Snap(Bounds.Bottom - side - z), side, side);
        bool held = Held.Part == Sizing;
        if (held || fade > 0) Picture(EnbModernIcons.Grip(pixels, held || Hover.Part == Sizing), bounds, held ? 1 : fade);
        Place(Sizing, 0, bounds);
    }

    // It follows the mouse.
    private void BuildDragged(EnbOwnChatTab tab, double z)
    {
        var bounds = new EnbUiRect(_chat.DragPoint.X - _chat.TabGrip.X, _chat.DragPoint.Y - _chat.TabGrip.Y, Math.Ceiling(_chat.Measure(tab.Name) + 14 * z), Math.Round(_chat.LineHeight + 6 * z));
        Flat(s_field, bounds, .8f);
        Flat(s_accent, new(bounds.X, bounds.Y, bounds.Width, Math.Max(1, z)));
        Words(tab.Name, bounds with { X = bounds.X + 7 * z, Width = bounds.Width - 14 * z }, s_light, 1);
    }

    // ---- the mouse

    private string? _hoveredLink;

    /// <summary>How many lines it has room for.</summary>
    internal int Seen { get; private set; } = 1;

    /// <summary>So many lines towards the older ones.</summary>
    internal void ScrollBy(int lines)
    {
        if (Active is not { } active) return;
        active.Filter.Scroll = Math.Max(0, active.Filter.Scroll + lines);
        _chat.Touch();
        Dirty();
    }

    protected override void Hovers(int part, int index) => _hoveredLink = part == Link && index < _linkTexts.Count ? _linkTexts[index] : null;

    // Everything here is done with the press; only a drag waits for the release.
    protected override void Down(int part, int index, bool right)
    {
        _grabbed = false;
        _chat.Used = this;
        if (right)
        {
            if (part == Tab) _chat.OpenTabMenu(_tabs[index], BoundsOf(_tabs[index]));
            else if (part == Destination) _chat.NextDestination();
            return;
        }
        switch (part)
        {
            case Lines or TabsRow or Sizing or Tab:
                if (part == Tab) _chat.Select(this, _tabs[index]);
                Grab(part, index);
                break;
            // At the end of the row they do nothing.
            case Earlier when _firstTab > 0: ScrollTabs(-1); break;
            case Later when _lastTab < _tabs.Count - 1: ScrollTabs(1); break;
            case New: _chat.NewTab(Index); break;
            case Emote: _chat.OpenEmoteMenu(_emote); break;
            case Link: _chat.FollowLink(_linkTexts[index]); break;
            case Destination: _chat.NextDestination(); break;
            case Incoming: _chat.AcceptOffer(); break;
            case ScrollTrack: TurnPage(index, PressPoint); break;
        }
    }

    private EnbUiRect BoundsOf(EnbOwnChatTab tab)
    {
        foreach (var (each, bounds) in Row) if (each == tab) return bounds;
        return TabRow;
    }

    private void Grab(int part, int index)
    {
        double z = _chat.Zoom;
        _chat.EndDrag();
        _grabbed = true;
        _grabStart = _chat.DragPoint = PressPoint;
        _grabOffset = new(PressPoint.X - Bounds.X, PressPoint.Y - Bounds.Y);
        _grabSize = new(Bounds.Width, Bounds.Height);
        _chat.TabGrip = new(7 * z, 4 * z);
        if (part != Tab) return;
        var bounds = BoundsOf(_tabs[index]);
        _chat.TabGrip = new(PressPoint.X - bounds.X, PressPoint.Y - bounds.Y);
    }

    protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to)
    {
        if (!_grabbed) return;
        double z = _chat.Zoom;
        _chat.DragPoint = to;
        _chat.Touch();
        if (!_chat.IsDragging)
        {
            double x = to.X - _grabStart.X, y = to.Y - _grabStart.Y;
            if (x * x + y * y < 36 * z * z) return;
            _chat.IsDragging = true;
            // One of several tabs comes out of its window; the only one takes the window with it.
            if (part == Tab && _tabs.Count > 1) _chat.DraggedTab = _tabs[index];
            else if (Desk.Size.Width > 0 && Desk.Size.Height > 0)
            {
                Position ??= new(Bounds.X / Desk.Size.Width, Bounds.Y / Desk.Size.Height);
                Size ??= new(Bounds.Width / z, Bounds.Height / z);
            }
        }
        if (part == Sizing) Size = new(Math.Max(LeastWidth, (_grabSize.X + to.X - _grabStart.X) / z), Math.Max(LeastHeight, (_grabSize.Y + to.Y - _grabStart.Y) / z));
        else
        {
            if (_chat.DraggedTab is null && Desk.Size.Width > 0 && Desk.Size.Height > 0) Position = new((to.X - _grabOffset.X) / Desk.Size.Width, (to.Y - _grabOffset.Y) / Desk.Size.Height);
            _chat.DropAt = _chat.FindDrop(to, this);
        }
        _chat.Changed();
    }

    protected override bool Dropped(int part, int index, EnbUiPoint at)
    {
        if (!_grabbed) return part == ScrollTrack; // it had its page with the press
        _grabbed = false;
        if (_chat.IsDragging) _chat.Drop(this);
        return true;
    }

    protected override void Closed()
    {
        if (_grabbed) _chat.EndDrag();
        _grabbed = false;
    }

    private void ScrollTabs(int by)
    {
        _firstTab = Math.Clamp(_firstTab + by, 0, Math.Max(0, _tabs.Count - 1));
        _chat.Touch();
        Dirty();
    }

    protected override void Wheel(int part, int index, int by)
    {
        if (part == TabsRow && _overflows) ScrollTabs(-by);
        else if (part is TabsRow or Lines or Link or ScrollTrack or ScrollThumb && Active is { } active)
        {
            active.Filter.Scroll = Math.Max(0, active.Filter.Scroll + 3 * by);
            _chat.Used = this;
            _chat.Touch();
        }
    }

    protected override void Scroll(int bar, int first)
    {
        if (Bars.Count == 0 || Active is not { } active) return;
        active.Filter.Scroll = Math.Max(0, Bars[0].Total - Bars[0].Visible - first);
        _chat.Used = this;
        _chat.Touch();
        Dirty();
    }
}
