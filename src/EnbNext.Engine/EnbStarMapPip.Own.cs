using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: what the sector map of the Modern UI wants of the scene of the star map. With one (<see cref="EnbStarMapPip.Own"/>) the map never leaves its sector, all players are on it, and the names go by kinds.</summary>
internal sealed class EnbOwnSectorView
{
    /// <summary>So much of the sector is free on every side, so that no icon is cut at the edge.</summary>
    public const float Margin = .06f;

    /// <summary>It can be made as small as in the original window.</summary>
    public bool IsFurther { get; set; }

    private int _names = 7;
    private uint _gate, _found;

    /// <summary>The kinds whose names are shown.</summary>
    public int Names { get => _names; set => Set(ref _names, value); }

    /// <summary>The gate the planned route goes through, 0: none. It has the colour and the name of a target.</summary>
    public uint Gate { get => _gate; set => Set(ref _gate, value); }

    /// <summary>What was found by its name, 0: nothing. It has its name whatever its kind.</summary>
    public uint Found { get => _found; set => Set(ref _found, value); }

    /// <summary>The names have to be made anew.</summary>
    internal bool Changed = true;

    internal EnbStarMapObjectLabel? GateLabel, FoundLabel;

    /// <summary>The place under the mouse and its colour, as retail says them (007C1C50): of the thing there, of the target, or of the mouse itself. Null: the mouse is not in the map.</summary>
    public (Vector3 At, Vector3 Colour)? Place { get; internal set; }

    private void Set<T>(ref T field, T value) where T : IEquatable<T>
    {
        if (field.Equals(value)) return;
        field = value;
        Changed = true;
    }

    /// <summary>The kind of an object, by its number in the legend.</summary>
    public static int KindOf(byte type) => type switch { 3 => 0, 0xC => 1, 0xB => 2, 0x25 => 3, 1 => 4, _ => 5 };

    // The player's own name stays while the ship calls for help.
    internal bool ShowsName(EnbClientGameObject obj, bool isOwn) => (_names & 1 << (isOwn ? 4 : KindOf(obj.ObjectType))) != 0 || isOwn && obj.IsRescueBeaconActive();
}

public sealed unsafe partial class EnbStarMapPip
{
    private static readonly byte[] s_route = " [Route]"u8.ToArray();

    /// <summary>Not in the original client: the map of the Modern UI; null: as in retail.</summary>
    internal EnbOwnSectorView? Own { get; private set; }

    // Not in the original client: what the client's own window wants of it, the gate of the route alone; the map is as in retail.
    private EnbOwnSectorView? _route;

    internal EnbOwnSectorView? RouteView => _route;

    // Whose gate and names are to be looked after.
    private EnbOwnSectorView? Marked => Own ?? _route;

    /// <summary>Not in the original client: the gate the planned route goes through, on the client's own map; 0: none.</summary>
    internal void SetRouteGate(uint gate)
    {
        if (gate == 0)
        {
            if (_route is not { } before) return;
            DropOwnLabels(before);
            MouseA4.Behind = TargetA0.Behind = null;
            _route = null;
            return;
        }

        if (Own is not null) return;
        (_route ??= new()).Gate = gate;
    }

    /// <summary>From now on for the Modern UI, or for the client's own window again. The map begins anew.</summary>
    internal void SetOwn(EnbOwnSectorView? own)
    {
        if (Own == own) return;
        SetRouteGate(0);
        if (Own is { } before) DropOwnLabels(before);
        if (own is null) LeaveOwnPlace();
        Own = own;
        TargetA0.Map = MouseA4.Map = own is null ? null : this;
        TargetA0.Text04.SetHidden(false);
        MouseA4.Text04.SetHidden(false);
        Reset();
        if (own is null) (Zoom58, Scale5C) = (1f, Fit54);
    }

    private static void DropOwnLabels(EnbOwnSectorView own)
    {
        own.GateLabel?.Destroy();
        own.FoundLabel?.Destroy();
        own.GateLabel = own.FoundLabel = null;
        own.Place = null;
        own.Changed = true;
    }

    // All of the sector is the smallest it gets, or what the original window shows at its smallest, which has no margin round the sector.
    private float Least => Own is null ? Smallest : Own.IsFurther ? Smallest * (1f + 2f * EnbOwnSectorView.Margin) : 1f;

    /// <summary>Not in the original client: it is no smaller than it can be now.</summary>
    internal void HoldZoom()
    {
        if (HasBounds50 && Zoom58 < Least) SetZoom(Least);
    }

    // The picture stays within the sector; in its middle where it is larger.
    private Vector2 KeepInside(Vector2 place)
    {
        var half = new Vector2(Place14.Width24, Place14.Height28) * (0.5f / Scale5C);
        Vector2 low = Least74 + half, high = Most7C - half;
        return new(low.X <= high.X ? Math.Clamp(place.X, low.X, high.X) : (Least74.X + Most7C.X) * 0.5f, low.Y <= high.Y ? Math.Clamp(place.Y, low.Y, high.Y) : (Least74.Y + Most7C.Y) * 0.5f);
    }

    // In FindBounds: room round what was found.
    private void AddMargin()
    {
        var room = Range84 * EnbOwnSectorView.Margin;
        Least74 -= room;
        Most7C += room;
        Range84 = Most7C - Least74;
    }

    // Once a frame, before the retail's own names: what the mouse is on and the target have the word of the route when they are its gate, and the gate and what was found have a name of their own.
    private void RefreshOwnLabels(EnbOwnSectorView own, EnbClientGameObject? target, EnbClientGameObject? underMouse)
    {
        MouseA4.Behind = underMouse != null && underMouse.ObjectId == own.Gate ? s_route : null;
        TargetA0.Behind = target != null && target.ObjectId == own.Gate ? s_route : null;
        var gate = own.Gate == 0 ? null : _client34.FindClientObjectByObjectId(own.Gate);
        if (gate == target || gate == underMouse) gate = null;
        if (gate != null) own.GateLabel ??= MakeOwnLabel(s_route, false);
        own.GateLabel?.SetObject(gate);
        var found = own.Found == 0 || own.Found == own.Gate ? null : _client34.FindClientObjectByObjectId(own.Found);
        if (found == target || found == underMouse) found = null;
        if (found != null) own.FoundLabel ??= MakeOwnLabel(null, true);
        own.FoundLabel?.SetObject(found);
    }

    /// <summary>A name stands over its icon and stays in the picture: beside an edge it moves inward, under the upper one it goes below its icon. An icon that is not seen has none.</summary>
    internal void PlaceName(EnbInterfaceTextElementRenderObj text, EnbStarMapObjectPresentation shown)
    {
        var at = shown.GetIconPlace();
        float radius = RadiusOf(shown);
        var eye = Eye68;
        EnbPixelGrid.Snap(ref eye.X, ref eye.Y);
        float across = Place14.Width24 * 0.5f, down = Place14.Height28 * 0.5f;
        bool isSeen = Math.Abs(at.X - eye.X) < across + radius && Math.Abs(at.Y - eye.Y) < down + radius;
        text.SetHidden(!isSeen);
        if (!isSeen) return;
        var box = default(EnbAABoxClass);
        text.GetObjectBox(ref box);
        float wide = box.Extent.X, high = box.Extent.Y + box.Extent.Y, low = at.Y + radius;
        if (low + high > eye.Y + down) low = at.Y - radius - high;
        low = Math.Clamp(low, eye.Y - down, Math.Max(eye.Y - down, eye.Y + down - high));
        float x = Math.Clamp(at.X, eye.X - across + wide, Math.Max(eye.X - across + wide, eye.X + across - wide));
        text.SetPosition(new(x - box.Center.X, low + box.Extent.Y - box.Center.Y, at.Z));
    }

    // The farthest corner of the icon, or of the picture of the thing where that is larger.
    private float RadiusOf(EnbStarMapObjectPresentation shown)
    {
        if (shown.Element?.PeekScene() is not null) return Scale5C * shown.Scale30;
        var box = default(EnbAABoxClass);
        shown.IconRenderObject?.GetObjectBox(ref box);
        return Math.Max(Math.Abs(box.Center.X) + box.Extent.X, Math.Abs(box.Center.Y) + box.Extent.Y);
    }

    // What has its name already, as the target, under the mouse or by the route, has it once.
    private void HideDoubles(EnbOwnSectorView own)
    {
        foreach (var label in LabelsC4.AsSpan())
        {
            uint id = label.ObjectId00;
            if (id != 0 && (id == TargetA0.ObjectId00 || id == MouseA4.ObjectId00 || id == own.GateLabel?.ObjectId00 || id == own.FoundLabel?.ObjectId00)) label.Text04.SetHidden(true);
        }
    }

    private EnbStarMapObjectLabel MakeOwnLabel(byte[]? behind, bool plain)
    {
        var label = new EnbStarMapObjectLabel(Scene08!, plain, EnbStarMapLabelKind.Chosen) { Behind = behind, Map = this };
        var eye = Eye68;
        EnbPixelGrid.Snap(ref eye.X, ref eye.Y);
        TellBounds(label, in eye);
        return label;
    }

    /// <summary>When all icons were looked at, for the radar system.</summary>
    internal void LookAtNames(EnbClientGameObject? target)
    {
        if (Own is null || _mouse9C is not { Best: null, CurrentKind: 0 } mouse || FindByName() is not { } found) return;
        // On the name of the target it is on the target, as on its icon.
        if (found == target) mouse.CurrentKind = 3;
        else mouse.Best = found;
    }

    // The mouse is on a name: then it is on the thing that has it, when it is on nothing else.
    private EnbClientGameObject? FindByName()
    {
        var mouse = Gadget38!.Mouse38;
        var eye = Eye68;
        EnbPixelGrid.Snap(ref eye.X, ref eye.Y);
        var at = new Vector2((mouse.X - 0.5f) * Place14.Width24 + eye.X, (0.5f - mouse.Y) * Place14.Height28 + eye.Y);
        EnbStarMapObjectLabel? best = null;
        float nearest = float.MaxValue;
        void Look(EnbStarMapObjectLabel? label)
        {
            if (label is null || !label.Covers(at, out float distance) || distance >= nearest) return;
            (best, nearest) = (label, distance);
        }

        Look(MouseA4);
        Look(TargetA0);
        Look(Own!.GateLabel);
        Look(Own.FoundLabel);
        foreach (var label in LabelsC4.AsSpan()) Look(label);
        return best is null ? null : _client34.FindClientObjectByObjectId(best.ObjectId00);
    }
}
