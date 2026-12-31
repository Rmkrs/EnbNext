using System.Numerics;
using System.Text;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the route planner on the client's own maps: a left click on a sector of the galaxy map sets the route there instead of moving the camera, a box at the lower edge says where to now and the way, a right click on it ends the route, and
/// on the map of the sector the gate that leads on has the colour of a target and " [Route]" behind its name.</summary>
public sealed unsafe partial class EnbStarMapWindow
{
    private Action<uint>? _chooses;

    /// <summary>The route; null: the player's option "Route planner" is off, or the maps of the Modern UI show it.</summary>
    internal EnbNextRoutes? OwnRoutes;

    /// <summary>The box; none before it is first wanted.</summary>
    internal EnbNextRouteBox? RouteBox { get; private set; }

    // Once a frame, while the window is open.
    private void StepOwnRoute()
    {
        var routes = OwnRoutes;
        GalaxyA4.ChoosesSector = routes is null ? null : _chooses ??= ChooseSector;
        StarMapA0.SetRouteGate(routes?.Gate ?? 0);
        // On the map of the sector only when there is a route; never while the help lies there.
        TellOfRoutes(routes is not null);
        bool wanted = routes is not null && !(HelpD8!.Open7C || HelpDC!.Open7C) && (routes.Destination is null ? Shows(1) : routes.Status.Length != 0 && (Shows(1) || !_client40.IsInAvatarPresentation));
        if (!wanted)
        {
            if (RouteBox is { Open7C: true } open) open.Close();
            return;
        }

        if (RouteBox is null)
        {
            RouteBox = new EnbNextRouteBox(_client40) { Ends = () => OwnRoutes?.Choose(null) };
            RouteBox.SetView(View48, false);
        }

        RouteBox.Show(routes!, in Shows(1) ? ref GalaxyA4.Place14 : ref StarMapA0.Place14);
    }

    /// <summary>The help of the galaxy says that a click on a sector is a route.</summary>
    internal bool HelpTellsOfRoutes { get; private set; }

    private void TellOfRoutes(bool plans)
    {
        if (plans == HelpTellsOfRoutes || HelpDC is not { Open7C: false } before) return;
        HelpTellsOfRoutes = plans;
        HelpDC = MakeGalaxyHelp(plans ? "   -Left click a sector for a route; elsewhere to zoom\0"u8 : "   -Left click anywhere to zoom to a location\0"u8);
        before.SetView(null, false);
        before.Release();
    }

    private void ChooseSector(uint sector) => OwnRoutes?.Choose(sector);

    private void DropRouteBox()
    {
        RouteBox?.SetView(null, false);
        RouteBox?.Release();
        RouteBox = null;
    }
}

/// <summary>Not in the original client: the two lines about the route at the lower edge of the client's own map, as wide as the map, in the look of the map's help. All of it, uncut, is in the tooltip.</summary>
internal sealed class EnbNextRouteBox : EnbPopupWindow
{
    internal const string Invitation = "Left-click a sector to set a route.", HowToEnd = "Right-click here to clear route.";
    private static ReadOnlySpan<byte> Look => "STARMAP_HOW_TO\0"u8;

    private (string Status, string Route, string Restriction, float Left, float Right, float Lower)? _shown;

    /// <summary>A right click on it.</summary>
    public Action? Ends;

    /// <summary>What stands there.</summary>
    internal string First { get; private set; } = "";
    internal string Second { get; private set; } = "";
    internal string Tip { get; private set; } = "";

    public EnbNextRouteBox(EnbSClient client) : base(client, Look, 2) => ClosesA8 = ClosesA9 = false;

    /// <summary>Written anew only when something of it is another, or the map is larger or smaller.</summary>
    public void Show(EnbNextRoutes routes, in EnbPipPlace map)
    {
        bool goes = routes.Destination is not null;
        var now = (Status: goes ? routes.Status : Invitation, Route: goes ? routes.RouteText : "", Restriction: goes ? routes.Restriction : "", Left: map.Left14, Right: map.Right1C, Lower: map.Bottom18);
        if (Open7C && _shown is { } was && was.Status == now.Status && was.Route == now.Route && was.Restriction == now.Restriction && (was.Left, was.Right, was.Lower) == (now.Left, now.Right, now.Lower)) return;
        _shown = now;
        if (Open7C) Close();
        Clear(false);
        float wide = map.Width24;
        double room = wide - 2f * Window88.Data60.Border18.X - 2f;
        (First, Second) = (EnbNextRouteText.Cut(now.Status, Measure, room), EnbNextRouteText.Compact(now.Route, Measure, room));
        AddText(Look, 0, EnbDynamicElement.Left, Bytes(First));
        AddText(Look, 1, EnbDynamicElement.Left, Bytes(Second.Length == 0 ? " " : Second)); // the box keeps its height
        Tip = goes ? now.Status + "\n" + now.Route + "\n" + (now.Restriction.Length > 0 ? now.Restriction + "\n" : "") + HowToEnd : Invitation;
        BackGadget!.SetTooltip(Bytes(Tip));
        Window88.SetLeastSize(Vector2.Zero);
        float high = Window88.GetSize().Y;
        Window88.SetLeastSize(new Vector2(wide, high));
        Open();
        CentreOn(new Vector2((map.Left14 + map.Right1C) * 0.5f, map.Bottom18 + high * 0.5f));
    }

    public override bool OnAction(int id)
    {
        if ((EnbGadget.EventFlags & 0x70) != 0) Ends?.Invoke();
        return true;
    }

    private static byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text + "\0");

    private static double Measure(string text)
    {
        if (text.Length == 0 || EnbDynamicText.Make(Look, Bytes(text), 0) is not { } line) return 0;
        float wide = line.GetSize().X;
        line.ReleaseRef();
        return wide;
    }
}

/// <summary>Not in the original client: the way of a route in as much room as there is.</summary>
internal static class EnbNextRouteText
{
    /// <summary>As many sectors from the first one as there is room for, and always the last: "Earth &gt; Mars &gt; ... &gt; Venus".</summary>
    public static string Compact(string route, Func<string, double> measure, double width)
    {
        if (measure(route) <= width) return route;
        var sectors = route.Split(" > ", StringSplitOptions.None);
        for (int count = sectors.Length - 2; count >= 1; count--)
        {
            string candidate = string.Join(" > ", sectors.Take(count)) + " > ... > " + sectors[^1];
            if (measure(candidate) <= width) return candidate;
        }

        return Cut(sectors.Length > 1 ? "... > " + sectors[^1] : route, measure, width);
    }

    /// <summary>The beginning of a text, with "..." where it is cut.</summary>
    public static string Cut(string text, Func<string, double> measure, double width)
    {
        if (measure(text) <= width) return text;
        while (text.Length > 0 && measure(text + "...") > width) text = text[..^1];
        return measure(text + "...") <= width ? text + "..." : "";
    }
}
