using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the missions the player follows, for the missions window.</summary>
internal interface IEnbOwnTrackedMissions
{
    bool IsTracked(int mission);
    void Toggle(int mission);
}

/// <summary>Not in the original client: the windows of the Modern UI that stand for the client's window of the character, whose pages are windows of their own here: each opens and closes alone and at once. The client's is never open then; what it would tell
/// the server (0x44: it opens, a page of it, it closes) is told by this. What they show is read from the player's tree, and what they send goes through the client.</summary>
internal sealed class EnbOwnCharacter
{
    internal readonly IEnbInterfaceClient Client;
    internal readonly EnbOwnSkills Skills;
    internal readonly EnbOwnMissions Missions;
    internal readonly EnbOwnFactions Factions;
    private readonly EnbOwnCharacterPage[] _pages;
    private readonly EnbOwnDesk _desk;

    public EnbOwnCharacter(EnbOwnDesk desk, IEnbInterfaceClient client)
    {
        (Client, _desk) = (client, desk);
        Skills = new(desk, this);
        Missions = new(desk, this);
        Factions = new(desk, this);
        _pages = [Skills, Missions, Factions];
    }

    /// <summary>The missions that are followed; none: the player's option "Mission tracker" is off, and there is no button for it.</summary>
    public IEnbOwnTrackedMissions? Tracked;

    /// <summary>The wiki opens with the page of a mission; none: there is no button for it.</summary>
    public Action<string>? OpenWiki;

    private EnbPlayerWindows? Windows => Client.PlayerWindows1284 as EnbPlayerWindows;

    /// <summary>Once a frame.</summary>
    public void Follow()
    {
        if (Windows is { } all) all.OwnCharacter = this;
        foreach (var page in _pages) page.Follow();
    }

    /// <summary>The Modern UI goes.</summary>
    public void Leave()
    {
        if (Windows is { } all && all.OwnCharacter == this) all.OwnCharacter = null;
        foreach (var page in _pages)
        {
            page.Want(false);
            page.Leave();
        }
    }

    /// <summary>What the player has open goes (another sector, a station).</summary>
    public void CloseAll()
    {
        foreach (var page in _pages) page.Close();
    }

    /// <summary>Its key or its button.</summary>
    internal void Toggle(EnbOwnCharacterPage page)
    {
        if (page.IsWanted) page.Close();
        else page.Want(true);
        _desk.Sound?.Invoke("TextClick03.wav");
    }

    /// <summary>That mission is shown, as after a click on its row; false: the player does not have it.</summary>
    public bool ShowMission(int mission)
    {
        if (!Missions.Has(mission)) return false;
        Missions.Want(true);
        Missions.Choose(mission);
        if (Missions.IsOpen) Missions.Open();
        _desk.Sound?.Invoke("TextClick03.wav");
        return true;
    }

    /// <summary>What a faction is called when the player's list has it, by the key a ship says; else null. The menu of the target asks.</summary>
    public string? FactionName(string key) => Factions.Find(key) is { } found ? Factions.Called(found) : null;

    /// <summary>That faction is shown, as after a click on its line; false: the player's list does not have it.</summary>
    public bool ShowFaction(string key)
    {
        if (Factions.Find(key) is not { } found) return false;
        Factions.Want(true);
        Factions.Choose(found);
        if (Factions.IsOpen) Factions.Open();
        _desk.Sound?.Invoke("TextClick03.wav");
        return true;
    }

    /// <summary>A page was opened or closed: the server hears what the client's window would say.</summary>
    internal void Changed(EnbOwnCharacterPage page, bool open)
    {
        int others = 0;
        foreach (var one in _pages) if (one != page && one.IsWanted) others++;
        if (others == 0) Client.SendUiTrigger(open ? 2 : 3);
        if (open) Client.SendUiTrigger(page.Trigger);
    }
}

/// <summary>A window of the player's own (<see cref="EnbOwnCharacter"/>): a list, and beside it a pane with what was chosen in it.</summary>
internal abstract class EnbOwnCharacterPage(EnbOwnDesk desk, EnbOwnCharacter all) : EnbOwnPage(desk)
{
    /// <summary>The pane beside the list, and its cross.</summary>
    internal const int Pane = 20, PaneCross = 21;
    protected override bool IsGround(int part) => part is Body or Pane;

    protected readonly EnbOwnCharacter All = all;
    protected IEnbInterfaceClient Client => All.Client;
    protected static readonly EnbRgb Muted = new(.75f, .8f, .92f), Refused = new(1, .55f, .3f);
    private readonly List<string> _lines = [];

    /// <summary>It is open, or will be with the next frame.</summary>
    public bool IsWanted { get; private set; }

    /// <summary>What the server hears when it opens.</summary>
    internal abstract int Trigger { get; }

    /// <summary>Nothing is chosen any more.</summary>
    protected abstract void Forget();

    internal void Want(bool open)
    {
        if (IsWanted == open) return;
        IsWanted = open;
        Forget();
        All.Changed(this, open);
    }

    protected sealed override bool Stands => IsWanted;
    protected sealed override void CloseTheirs() => Want(false);
    protected override void Crossed() => Desk.Sound?.Invoke("TextClick03.wav");

    /// <summary>One step back: what was asked, what was chosen; false: there is nothing, and Escape closes the window.</summary>
    protected abstract bool StepBack();

    protected internal override bool Key(in EnbInputEvent e)
    {
        if (e.Key != EnbInventoryKeys.Escape || (e.Flags & 0x700) != 0 || !StepBack()) return base.Key(in e);
        Dirty();
        return true;
    }

    /// <summary>As the place says it now: it can change while the mouse rests there.</summary>
    protected override string? Says(int part, int index)
    {
        for (int i = Hits.Count - 1; i >= 0; i--) if (Hits[i].Part == part && Hits[i].Index == index) return Hits[i].Tip;
        return ""; // it is gone
    }

    /// <summary>The cross of the pane.</summary>
    protected void ClosePane(EnbUiRect bounds)
    {
        Place(PaneCross, 0, bounds, "Close");
        int pixels = (int)Math.Round(bounds.Height * Desk.Scale);
        Picture(EnbModernIcons.CloseButton(pixels, Hover.Part == PaneCross), new(Snap(bounds.X), Snap(bounds.Y), pixels / Desk.Scale, pixels / Desk.Scale));
    }

    /// <summary>The pane stands at the right of the window, or at its left when there is no room.</summary>
    protected double BesideX(double width)
    {
        double gap = 4 * Unit;
        return Bounds.Right + gap <= Desk.Size.Width - width ? Bounds.Right + gap : Math.Max(0, Bounds.X - gap - width);
    }

    /// <summary>A text in lines of that width; the list is the window's own and holds until the next one.</summary>
    protected List<string> Wrapped(string text, double width, double size)
    {
        Wrap(text.Replace("\\n", "\n", StringComparison.Ordinal), width, size, _lines);
        return _lines;
    }
}
