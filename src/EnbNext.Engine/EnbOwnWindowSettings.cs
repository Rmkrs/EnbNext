using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Not in the original client: how solid the backgrounds of the windows of the Modern UI are, 0 to 1, by the names of the windows. One without a value of its own has the one for all; without that it is as solid as its frame. The details of an item lie over the icons of other windows: they have only their own.</summary>
internal sealed class EnbOwnGrounds
{
    private const string All = "*", Apart = EnbOwnDetails.Called;
    private readonly Dictionary<string, double> _solid = new(StringComparer.Ordinal);

    /// <summary>What is kept now, which another client of the player may have changed; without it, what is here.</summary>
    public Func<Dictionary<string, double>?>? Kept;

    /// <summary>To be kept instead.</summary>
    public Action<Dictionary<string, double>>? Changed;

    /// <summary>Windows that are open can look different now.</summary>
    public event Action? Renewed;

    /// <summary>"Local" keeps its own with its other choices: the one that is there now hears it here.</summary>
    public Action<double>? LocalHas;

    /// <param name="atFirst">While nothing was chosen.</param>
    public double Of(string window, double atFirst = 1) => _solid.TryGetValue(window, out double solid) || window != Apart && _solid.TryGetValue(All, out solid) ? solid : atFirst;

    /// <summary>It is seen at once; <see cref="Keep"/> keeps it.</summary>
    public void Set(string window, double solid) => _solid[window] = solid;

    public void Keep(string window) => Changed?.Invoke(new(Kept is { } kept ? kept() ?? [] : _solid) { [window] = Of(window) });

    /// <summary>For all windows, those that were not open yet too; what each had of its own is gone, but not that of an item's details.</summary>
    public void SetAll(double solid)
    {
        double its = 1;
        bool has = (Kept is { } kept ? kept() : _solid)?.TryGetValue(Apart, out its) == true;
        _solid.Clear();
        _solid[All] = solid;
        if (has) _solid[Apart] = its;
        LocalHas?.Invoke(solid);
        Renewed?.Invoke();
        Changed?.Invoke(new(_solid));
    }

    /// <summary>What was kept.</summary>
    public void Restore(IReadOnlyDictionary<string, double>? kept)
    {
        _solid.Clear();
        if (kept is null) return;
        foreach (var (window, solid) in kept) if (double.IsFinite(solid)) _solid[window] = Math.Clamp(solid, 0, 1);
    }

    /// <summary>What another client of the player has changed in them.</summary>
    public void Take(IReadOnlyDictionary<string, double>? kept)
    {
        bool had = _solid.TryGetValue(All, out double before);
        Restore(kept);
        if (_solid.TryGetValue(All, out double now) && (!had || now != before)) LocalHas?.Invoke(now);
        Renewed?.Invoke();
    }
}

// The gear left of the cross and what folds out under it.
internal abstract partial class EnbOwnWindow
{
    /// <summary>What the gear and the entries under it say.</summary>
    internal const string SettingsTip = "Window settings", BackgroundTip = "How solid this window's background is.", ForAllTip = "Gives all your windows this background, also those you open later. The maps and an item's details keep their own.";

    // As laid out last.
    private double _ground = 1;

    /// <summary>It has a gear, and a background that can be seen through.</summary>
    protected virtual bool HasSettings => false;

    /// <summary>It has a background that can be seen through; the gear is not the only way to choose that.</summary>
    protected virtual bool HasGround => HasSettings;

    /// <summary>A frame that is the ground of the window, and no question or list that lies over it.</summary>
    protected virtual bool IsGround(int part) => part == Body;

    protected virtual double GroundSolid => Desk.Grounds.Of(Name);

    protected virtual void SetGround(double solid)
    {
        Desk.Grounds.Set(Name, solid);
        Dirty();
    }

    protected virtual void KeepGround() => Desk.Grounds.Keep(Name);

    /// <summary>What folds out under the gear.</summary>
    protected virtual List<EnbModernMenuItem> Settings() => [BackgroundEntry(() => GroundSolid, SetGround, KeepGround), new("Use for all windows", () => Desk.Grounds.SetAll(GroundSolid)) { Tip = ForAllTip }];

    protected static EnbModernMenuItem BackgroundEntry(Func<double> now, Action<double> set, Action keep) => new("Background") { Slider = new(now, set, keep), Tip = BackgroundTip };

    /// <summary>The mouse is on the window, or its settings are open: then one without a cross shows its gear.</summary>
    protected bool ShowsGear => Hover.Part != Nothing || Held.Part != Nothing || Desk.SettingsOf == this;

    /// <summary>The room the gear takes beside a cross of this size.</summary>
    protected double GearRoom(double cross) => HasSettings ? cross : 0;

    /// <summary>The gear in the middle of this place, dim until it is pointed at.</summary>
    protected void GearAt(EnbUiRect bounds)
    {
        if (!HasSettings) return;
        Place(Gear, 0, bounds, SettingsTip);
        int pixels = (int)Math.Round(bounds.Height * .72 * Desk.Scale);
        double side = pixels / Desk.Scale;
        bool hot = Hover.Part == Gear || Desk.SettingsOf == this;
        if (EnbModernSymbols.Get("options", pixels, hot) is { } gear) Picture(gear, new(Snap(bounds.Center.X - side / 2), Snap(bounds.Center.Y - side / 2), side, side), hot ? 1 : .45f);
    }

    /// <summary>The gear at the left of this cross.</summary>
    protected void GearBeside(EnbUiRect cross) => GearAt(cross with { X = cross.X - cross.Width });

    private protected virtual void OpenSettings(in Hit gear)
    {
        var at = PlacementOf(gear.Group).Apply(gear.Bounds, Desk.Size);
        Desk.Menu.Show("settings", null, Settings(), new(at.X, at.Bottom + 2), button: at, refresh: Settings);
        if (Desk.Menu.IsOpen) Desk.SettingsOf = this;
        LookAgain();
    }

    // The edge of a ground is seen however thin that is.
    private void Edge(EnbUiRect bounds, float solid)
    {
        var edge = EnbModernIcons.Fill(new(.36f, .45f, .7f), 255);
        float seen = (1 - solid) * .55f;
        Picture(edge, new(bounds.X, bounds.Y, bounds.Width, 1), seen);
        Picture(edge, new(bounds.X, bounds.Bottom - 1, bounds.Width, 1), seen);
        Picture(edge, new(bounds.X, bounds.Y + 1, 1, bounds.Height - 2), seen);
        Picture(edge, new(bounds.Right - 1, bounds.Y + 1, 1, bounds.Height - 2), seen);
    }
}
