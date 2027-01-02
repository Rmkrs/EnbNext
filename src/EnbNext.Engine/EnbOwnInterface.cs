using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One window of Next's own on the ported client: a Modern window, a panel, the map notes. All of it on the client's thread. A fault in it closes this window alone (<see cref="EnbOwnInterface"/>).</summary>
public interface IEnbOwnWindow
{
    /// <summary>Its place in the picture: over the windows of the view and under the mouse's picture. The frame is open (between Begin_Render and End_Render); what is drawn here may set any state of the device through the wrapper.</summary>
    void Draw(EnbUiView view);

    /// <summary>In place of <see cref="Draw"/> while the client shows a picture of its own (<see cref="EnbUiView.IsWaiting"/>: the loading map): nothing of Next's is seen or under the mouse, and it hears no press. What is stepped by its drawing goes on here. <paramref name="first"/>: that began with this frame.</summary>
    void Rests(bool first) { }

    /// <summary>It always stands on the screen: the windows of the client's that are opened lie over it, and have the mouse there.</summary>
    bool IsUnderWindows => false;

    /// <summary>The first look at a key, a button or the wheel, pressed or let go of; true: it was for this window, and nobody else hears of it, neither one of Next's nor the client.</summary>
    bool Take(in EnbInputEvent e);

    /// <summary>The mouse is over it: then no gadget of the client is under it. One that holds a button keeps it.</summary>
    bool HasMouse { get; }

    /// <summary>That gadget of a window it stands for gets its keys all the same, in the client's own order: a line that is typed in there and shown here. Asked for a key alone.</summary>
    bool Hears(EnbGadget gadget) => false;

    /// <summary>It stands for this window of the client (<see cref="EnbInterfaceWindow.Key"/>, the group of its gadgets): that one is not drawn and nothing of it is under the mouse or gets a key. It is open all the same: it steps, hears the server and sends, and
    /// its gadgets can be asked to do what a click on them does. The answer may change with every frame.</summary>
    bool Replaces(nuint window);
}

/// <summary>Next's own windows, where the ported client asks for them. Without one it is as in retail: each place is one look at an empty list.
/// <para>A window that throws is closed, it alone, and the frame goes on; what it stood for of the client's is there again. It can be opened again; one that throws after each of <see cref="Openings"/> openings stays closed until the next sector.</para></summary>
public static class EnbOwnInterface
{
    /// <summary>So many openings in a row that end with a fault, and the window stays closed.</summary>
    public const int Openings = 3;

    private sealed class Entry(IEnbOwnWindow window)
    {
        public readonly IEnbOwnWindow Window = window;
        public bool Open;
        public int Faults;
    }

    // Those that are open, the last one in front. A new array with each change, so a window may open and close others while they are asked.
    private static Entry[] s_open = [];
    // Those that threw since the sector began, open or not.
    private static readonly List<Entry> s_faulty = [];
    private static Func<nuint, bool>? s_coming;
    // The last picture was the client's alone.
    private static bool s_rests;

    /// <summary>Next's windows that open with one of the client's say so before they are open (<see cref="EnbOwnDesk"/>): the client's opens in the middle of a frame, and would be seen until the next one, in which Next's lies over it.</summary>
    internal static Func<nuint, bool>? Coming
    {
        get => s_coming;
        set
        {
            s_coming = value;
            Set(s_open);
        }
    }

    /// <summary>It threw at each opening, and stays closed until the next sector.</summary>
    internal static bool IsShut(IEnbOwnWindow window)
    {
        foreach (var entry in s_faulty) if (ReferenceEquals(entry.Window, window)) return entry.Faults >= Openings;
        return false;
    }

    private static readonly Func<object, bool> s_replaces = static ui => ui is EnbInterfaceWindow window && Replaces(window.Key);

    /// <summary>A window was closed by a fault: it and why, once for each window until the next sector. What this throws goes nowhere.</summary>
    public static Action<IEnbOwnWindow, Exception>? Failed { get; set; }

    /// <summary>The player sees space or the room of a station alone (<see cref="EnbNextHiddenInterface"/>): no window of the client's or of Next's is drawn or has the mouse; space or the room has it (<see cref="EnbGadget.IsOfSpace"/>). The keys go on.</summary>
    internal static bool IsHidden;

    /// <summary>What Escape does then, before anybody else hears of it.</summary>
    internal static Action? Escape;

    public static bool IsOpen(IEnbOwnWindow window) => Find(window) is not null;

    /// <summary>For a recording: the kinds of those that are open, the last one in front.</summary>
    internal static string OpenKinds() => string.Join(' ', s_open.Select(static e => e.Window.GetType().Name));

    /// <summary>For a recording: another one after each change of what is open, or in front.</summary>
    internal static object WhatIsOpen => s_open;

    /// <summary>For a recording: the player types into one of them.</summary>
    internal static bool Types
    {
        get
        {
            foreach (var entry in s_open) if (entry.Window is EnbOwnWindow { Desk.Typing: not null }) return true;
            return false;
        }
    }

    private static Entry? Find(IEnbOwnWindow window)
    {
        foreach (var entry in s_open) if (ReferenceEquals(entry.Window, window)) return entry;
        return null;
    }

    /// <summary>In front of the others; one that is open comes to the front. False: it threw at each opening, and stays closed until the next sector.</summary>
    public static bool Open(IEnbOwnWindow window)
    {
        var entry = Find(window) ?? s_faulty.Find(e => ReferenceEquals(e.Window, window)) ?? new Entry(window);
        if (entry.Faults >= Openings) return false;
        entry.Open = true;
        Set([.. s_open.Where(e => e != entry), entry]);
        return true;
    }

    /// <summary>Closed by the player or by itself: that opening went well.</summary>
    public static void Close(IEnbOwnWindow window)
    {
        if (Find(window) is not { } entry) return;
        entry.Faults = 0;
        TakeAway(entry);
    }

    public static void CloseAll()
    {
        foreach (var entry in s_open) entry.Open = false;
        s_rests = false;
        s_over.Clear();
        s_shown = null;
        s_gadgets = null;
        Set([]);
        NewSector();
    }

    /// <summary>The client is in a new sector: each window may be tried again, and a fault is told again.</summary>
    internal static void NewSector()
    {
        foreach (var entry in s_faulty) entry.Faults = 0;
        s_faulty.Clear();
    }

    private static void Set(Entry[] open)
    {
        s_open = open;
        EnbUiLayeredSortList.Replaced = open.Length == 0 && s_coming is null ? null : s_replaces;
    }

    private static void TakeAway(Entry entry)
    {
        entry.Open = false;
        Set([.. s_open.Where(e => e != entry)]);
    }

    private static void Leave(Entry entry, Exception fault)
    {
        entry.Faults++;
        TakeAway(entry);
        if (s_faulty.Contains(entry)) return;
        s_faulty.Add(entry);
        try { Failed?.Invoke(entry.Window, fault); }
        catch (Exception) { } // the log must never become the next fault
    }

    // The windows of the client's that lie over what stands on the screen, by the group of their gadgets, as last drawn.
    private static readonly HashSet<nuint> s_over = [];
    private static readonly Action<object> s_before = Before;
    private static EnbUiView? s_view;
    private static bool s_underDrawn;
    private static EnbGadgetListManager? s_gadgets;

    /// <summary>The interface of this view is drawn now, and <see cref="Draw"/> comes behind it.</summary>
    internal static void Begin(EnbUiView view)
    {
        EnbTurnParts.To(EnbTurnParts.Part.Interface);
        s_over.Clear();
        s_shown = null;
        s_underDrawn = false;
        s_view = s_open.Length == 0 || view.IsWaiting ? null : view;
        EnbUiLayeredSortList.Before = s_view is null ? null : s_before;
    }

    private static void Before(object ui)
    {
        if (s_view is not { } view || ui is not EnbInterfaceWindow window || EnbOwnClassicLayout.IsOnTheScreen(window)) return;
        s_over.Add(window.Key);
        s_shown = view;
        if (s_underDrawn) return;
        s_underDrawn = true;
        // A scene in a window of Next's sorts by itself, not into the list of the client's window that was drawn last.
        EnbWW3D.ResetStaticSortList();
        DrawUnder(view);
    }

    // What always stands on the screen, and what lies between that and the windows.
    private static void DrawUnder(EnbUiView view)
    {
        foreach (var entry in s_open) if (entry.Open) DrawOne(entry, view, true);
        view?.DrawUnderWindows();
    }

    private static void DrawOne(Entry entry, EnbUiView view, bool under)
    {
        if (entry.Window.IsUnderWindows != under) return;
        long from = EnbTurnParts.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
        try { entry.Window.Draw(view); }
        catch (Exception fault) { Leave(entry, fault); }
        if (from != 0) EnbTurnParts.Drew(entry.Window, System.Diagnostics.Stopwatch.GetTimestamp() - from);
    }

    /// <summary>Whose gadgets are asked for the mouse.</summary>
    internal static void Ask(EnbGadgetListManager gadgets) => s_gadgets = gadgets;

    /// <summary>A window of the client's that lies over what stands on the screen is at this place (0 to 1 across and down): a gadget of it, or anything of its picture.</summary>
    internal static bool IsCovered(float x, float y)
    {
        if (s_over.Count == 0 || s_gadgets is not { } gadgets) return false;
        var at = new EnbGadgetIterator(gadgets);
        while (at.Current() is { } gadget)
        {
            at.Next();
            if (gadget.IsGone || !s_over.Contains(gadget.Group08) || Replaces(gadget.Group08)) continue;
            float ownX = x, ownY = y;
            EnbOwnClassicLayout.ToWindow(gadget.Group08, ref ownX, ref ownY);
            if (gadget.HitTest(ownX, ownY)) return true;
        }

        if (s_shown?.GetSortList() is not { } list) return false;
        (s_x, s_y, s_isThere) = (x, y, false);
        list.RenderObjMap.Visit(s_look);
        return s_isThere;
    }

    // The view whose interface was drawn last, while a window lies over what stands on the screen.
    private static EnbUiView? s_shown;
    private static float s_x, s_y;
    private static bool s_isThere;
    private static readonly Action<EnbRenderObjClass, EnbUiSortSubList?> s_look = static (robj, layer) =>
    {
        if (s_isThere || layer?.Interface is not EnbInterfaceWindow window || !s_over.Contains(window.Key) || !robj.IsInScene() || robj.IsHidden() || Replaces(window.Key)) return;
        float x = s_x, y = s_y;
        EnbOwnClassicLayout.ToWindow(window.Key, ref x, ref y);
        (x, y) = (x * 640f - 320f, 240f - y * 480f);
        (s_low, s_high) = (new(float.MaxValue), new(float.MinValue));
        Measure(robj);
        s_isThere = x >= s_low.X && x <= s_high.X && y >= s_low.Y && y <= s_high.Y;
    };

    private static System.Numerics.Vector2 s_low, s_high;

    // What a model takes of the plane of the interface: from the first to the last of its meshes that are to be seen, for there are seams between them.
    private static void Measure(EnbRenderObjClass robj)
    {
        if (robj is EnbMeshClass)
        {
            ref readonly var box = ref robj.GetBoundingBox();
            System.Numerics.Vector2 center = new(box.Center.X, box.Center.Y), extent = new(box.Extent.X, box.Extent.Y);
            (s_low, s_high) = (System.Numerics.Vector2.Min(s_low, center - extent), System.Numerics.Vector2.Max(s_high, center + extent));
            return;
        }

        int count = robj.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            if (robj.GetSubObject(i) is not { } piece) continue;
            if (!piece.IsHidden() && !piece.IsAnimationHidden()) Measure(piece);
            piece.ReleaseRef();
        }
    }

    /// <summary>The last one that was opened is drawn over the others; none in a picture of the client's own. What stands on the screen was drawn already when a window of the client's lies over it.</summary>
    internal static void Draw(EnbUiView view)
    {
        EnbTurnParts.To(EnbTurnParts.Part.Own);
        s_view = null;
        EnbUiLayeredSortList.Before = null;
        bool under = s_underDrawn;
        s_underDrawn = false;
        bool rests = view is { IsWaiting: true }, first = rests && !s_rests;
        s_rests = rests;
        if (!rests && !under) DrawUnder(view);
        foreach (var entry in s_open)
        {
            if (!entry.Open) continue;
            if (!rests)
            {
                DrawOne(entry, view, false);
                continue;
            }

            try { entry.Window.Rests(first); }
            catch (Exception fault) { Leave(entry, fault); }
        }
    }

    /// <summary>The one in front is asked first.</summary>
    internal static bool Take(in EnbInputEvent e)
    {
        if (IsHidden && (e.Flags & 0x1000) == 0)
        {
            if (e.Key == 0x1B)
            {
                Escape?.Invoke();
                return true;
            }

            if (e.Key is 1 or 2 or 4 or 0x101 or 0x102) return false;
        }

        // Who heard a press hears its release all the same.
        if (s_rests && (e.Flags & 0x1000) == 0) return false;
        var open = s_open;
        for (int i = open.Length - 1; i >= 0; i--)
        {
            if (!open[i].Open) continue;
            try { if (open[i].Window.Take(in e)) return true; }
            catch (Exception fault) { Leave(open[i], fault); }
        }
        return false;
    }

    internal static bool HasMouse
    {
        get
        {
            if (IsHidden) return true;
            if (s_rests) return false;
            foreach (var entry in s_open)
            {
                if (!entry.Open) continue;
                try { if (entry.Window.HasMouse) return true; }
                catch (Exception fault) { Leave(entry, fault); }
            }
            return false;
        }
    }

    internal static bool Hears(EnbGadget gadget)
    {
        foreach (var entry in s_open)
        {
            if (!entry.Open) continue;
            try { if (entry.Window.Hears(gadget)) return true; }
            catch (Exception fault) { Leave(entry, fault); }
        }
        return false;
    }

    internal static bool Replaces(nuint window)
    {
        foreach (var entry in s_open)
        {
            if (!entry.Open) continue;
            try { if (entry.Window.Replaces(window)) return true; }
            catch (Exception fault) { Leave(entry, fault); }
        }
        return s_coming is { } coming && coming(window);
    }
}
