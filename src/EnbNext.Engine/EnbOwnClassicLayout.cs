using EnbNext.Presentation;
using EnbNext.RetailRender;
using EnbUiPlace = (float X, float Y, float Scale);

namespace EnbNext.Engine;

/// <summary>Not in the original client: the windows of retail's interface where the player has put them, and as large, by the profile of the layout (<see cref="EnbUiLayoutProfiles"/>). A window without a place there lies exactly where retail has it, and while none has one nothing of this
/// is asked. A window that lies with another (<see cref="EnbInterfaceWindow.Local78"/>) goes with that one.</summary>
internal sealed class EnbOwnClassicLayout
{
    private static EnbOwnClassicLayout? s_now;

    private readonly EnbUiLayoutProfiles _layout;
    private readonly EnbUiPlace?[] _places = new EnbUiPlace?[Enum.GetValues<EnbUiGroup>().Length];
    // The part of each window by the group of its gadgets, as last drawn: a gadget knows only that.
    private readonly Dictionary<nuint, EnbUiGroup> _parts = [];
    private readonly Func<object, EnbUiPlace?> _placed;
    private int _revision = -1;
    private bool _any;

    public EnbOwnClassicLayout(EnbUiLayoutProfiles layout)
    {
        _layout = layout;
        _placed = Placed;
        s_now = this;
    }

    /// <summary>What of the interface a window is; None: it is no part of the layout (a question, a menu at the mouse, what is over the whole screen).</summary>
    public static EnbUiGroup PartOf(EnbInterfaceWindow window) => window.Local78 switch
    {
        EnbCockpitWindow or EnbShortcutBarWindow => EnbUiGroup.Cockpit,
        EnbBuffWindow => EnbUiGroup.Buffs,
        EnbScannerWindow or EnbVerbWindow => EnbUiGroup.Scanner,
        EnbTargetDisplay => EnbUiGroup.Target,
        EnbGroupWindow => EnbUiGroup.Group,
        EnbCockpitItemsWindow => EnbUiGroup.Loot,
        EnbEquipmentWindow => EnbUiGroup.Equipment,
        EnbCargoWindow => EnbUiGroup.Cargo,
        EnbVaultWindow => EnbUiGroup.Vault,
        EnbCharacterWindow => EnbUiGroup.Character,
        EnbStarMapWindow or EnbNextRouteBox => EnbUiGroup.Map,
        EnbOptionPage => EnbUiGroup.Options,
        EnbFriendsWindow => EnbUiGroup.Friends,
        EnbGuildWindow or EnbGuildTextsWindow => EnbUiGroup.Guild,
        EnbGroupFinderWindow or EnbFoundPlayersWindow => EnbUiGroup.GroupFinder,
        EnbChatPanelBase => EnbUiGroup.Chat,
        _ => EnbUiGroup.None,
    };

    /// <summary>It always stands on the screen, as the cockpit does; the others are opened by the player or by the server, and lie over everything of Next's that stands there too.</summary>
    public static bool IsOnTheScreen(EnbInterfaceWindow window) => PartOf(window) is EnbUiGroup.Cockpit or EnbUiGroup.Buffs or EnbUiGroup.Scanner or EnbUiGroup.Target or EnbUiGroup.Group || window.Local78 is EnbChatPanel or EnbPlayerWindows;

    /// <summary>Once a frame, behind <see cref="EnbUiLayoutProfiles.SetContext"/>.</summary>
    public void Step()
    {
        if (_revision == _layout.Revision) return;
        _revision = _layout.Revision;
        _any = false;
        for (int i = 1; i < _places.Length; i++)
        {
            var at = _layout.Placement((EnbUiGroup)i);
            _places[i] = at.IsIdentity ? null : ((float)at.X, (float)at.Y, (float)at.Scale);
            _any |= _places[i] is not null;
        }

        EnbUiLayeredSortList.Placed = _any ? _placed : null;
    }

    public void Leave()
    {
        if (s_now == this) s_now = null;
        if (EnbUiLayeredSortList.Placed == _placed) EnbUiLayeredSortList.Placed = null;
        _any = false;
    }

    private EnbUiPlace? Placed(object ui)
    {
        if (ui is not EnbInterfaceWindow window) return null;
        var part = PartOf(window);
        _parts[window.Key] = part;
        return _places[(int)part];
    }

    /// <summary>Where the parts lie that are open in this view, as retail has them; a window that Next has one of its own for is none.</summary>
    internal static void Look(EnbUiView view, EnbUiSize screen, Action<EnbUiGroup, EnbUiRect> found)
    {
        if (view.GetSortList() is not { } list) return;
        list.RenderObjMap.Visit((robj, layer) =>
        {
            if (layer?.Interface is not EnbInterfaceWindow window || PartOf(window) is var part && part == EnbUiGroup.None || !robj.IsInScene() || robj.IsHidden() || EnbUiLayeredSortList.Replaced?.Invoke(window) == true) return;
            Pieces(robj, part);
        });

        // A model by what of it is to be seen: its own box has the pieces that are hidden too.
        void Pieces(EnbRenderObjClass robj, EnbUiGroup part)
        {
            int count = robj.GetNumSubObjects();
            for (int i = 0; i < count; i++)
                if (robj.GetSubObject(i) is { } piece)
                {
                    if (!piece.IsHidden() && !piece.IsAnimationHidden()) Pieces(piece, part);
                    piece.ReleaseRef();
                }
            // A text that has nothing to say yet stands in the middle of the screen, as it was made.
            if (count > 0 || robj is not EnbMeshClass && robj.Transform is { M14: 0f, M24: 0f }) return;
            ref readonly var box = ref robj.GetBoundingBox();
            double left = Math.Max(0, (box.Center.X - box.Extent.X + 320) / 640), right = Math.Min(1, (box.Center.X + box.Extent.X + 320) / 640), top = Math.Max(0, (240 - box.Center.Y - box.Extent.Y) / 480), bottom = Math.Min(1, (240 - box.Center.Y + box.Extent.Y) / 480);
            if (right > left && bottom > top) found(part, new(left * screen.Width, top * screen.Height, (right - left) * screen.Width, (bottom - top) * screen.Height));
        }
    }

    /// <summary>A place of the screen as the gadgets of that window mean it.</summary>
    internal static void ToWindow(nuint window, ref float x, ref float y)
    {
        if (s_now is { _any: true } now && now._parts.TryGetValue(window, out var part) && now._places[(int)part] is { } at) (x, y) = ((x - at.X) / at.Scale, (y - at.Y) / at.Scale);
    }

    /// <summary>The mouse as the parts of this window mean it.</summary>
    internal static void GetMouse(EnbInterfaceWindow window, out float x, out float y)
    {
        EnbInputHandlers.GetMousePosition(out x, out y);
        if (s_now is { _any: true } now && now._places[(int)PartOf(window)] is { } at) (x, y) = ((x - at.X) / at.Scale, (y - at.Y) / at.Scale);
    }
}
