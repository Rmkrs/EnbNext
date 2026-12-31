using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: "Loot all" in the original window of what the player has found, for the option of that name: the hand of the scanner's own button for a wreck (vb_loot), at the left where the button that ends the window is at the right. It
/// is there while something lies in it, and dim while one thing after the other is taken (<see cref="EnbNextLootAll"/>). It comes with the opening of the window.</summary>
public sealed unsafe partial class EnbCockpitItemsWindow
{
    internal const int LootAllNumber = 0x20;
    private static readonly string[] s_slots = [.. Enumerable.Range(0, SlotCount).Select(static i => "s" + i.ToString("00", System.Globalization.CultureInfo.InvariantCulture))];

    /// <summary>What the window is about, as long as the player wants the button; null: he does not.</summary>
    internal Func<uint>? LootAllOf { get; set; }
    internal EnbUiButtonGadget? LootAll { get; private set; }
    internal bool TakesAll => _all.IsRunning;

    private readonly EnbNextLootAll _all = new();
    private uint _allClock;
    private float _allSize;
    private bool _allPlaced;

    // Before the window opens.
    private void ReadyLootAll()
    {
        _allPlaced = false;
        if (LootAll is not null || LootAllOf is null || View48 is not { } view || Scene44 is not { } scene) return;
        if (EnbW3DAssetManager.Instance!.CreateRenderObj("vb_loot") is not { } hand) return;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(hand, false);
        _allSize = 1f;
        var button = LootAll = new EnbUiButtonGadget(hand, 0x55, 3);
        hand.ReleaseRef();
        var layer = new EnbRenderLayer();
        layer.SetScene(view.GetScene());
        layer.SetCamera(view.GetUiCamera());
        button.SetView(in layer);
        layer.Release();
        button.SetTooltip("Loot all\0"u8);
        Objects58.Add(hand, scene);
        Gadgets64.Add(button, LootAllNumber, view);
        button.SetEnabled(false);
        button.SetHidden(true);
    }

    // Once a frame while the window is open.
    private void StepLootAll()
    {
        _allClock += (uint)(EnbGroupWindow.FrameSeconds() * 1000f + 0.5f);
        _all.Step(this, LootAllOf?.Invoke() ?? 0, _allClock);
        if (LootAll is not { Object30: { } hand } button) return;
        if (!_allPlaced || FoldsE1) PlaceLootAll(hand);
        _allPlaced = true;
        bool there = LootAllOf is not null && HasAnything(), on = there && !_all.IsRunning;
        if (hand.IsHidden() == there) button.SetHidden(!there);
        if (button.IsEnabled() != on) button.SetEnabled(on);
    }

    private bool HasAnything()
    {
        for (int i = 0; i < Items.GetSlotCount(); i++) if (Items.Items54.GetItemId(Items.GetKey(i)) is not (-1 or -2)) return true;
        return false;
    }

    // As far from the left end of the slots as the other button is from their right one, and in its middle; as large as its shorter side. It goes with the window while that folds out.
    private void PlaceLootAll(EnbRenderObjClass hand)
    {
        if (MeshD4?.Model1C is not { } model) return;
        var close = EnbOwnParts.BoxOf(model, "X_SPECIALS");
        float left = float.MaxValue, right = float.MinValue;
        foreach (string slot in s_slots)
        {
            var box = EnbOwnParts.BoxOf(model, slot);
            (left, right) = (Math.Min(left, EnbOwnParts.Left(box)), Math.Max(right, EnbOwnParts.Right(box)));
        }

        // The hand is made for a button of 24.
        float wide = 2f * close.Extent.X, size = Math.Min(wide, 2f * close.Extent.Y), scale = size / 24f;
        hand.Scale(scale / _allSize);
        _allSize = scale;
        hand.SetPosition(new Vector3(left + right - EnbOwnParts.Right(close) + wide - size / 2f, close.Center.Y, 0f));
    }

    private void PressLootAll()
    {
        if (LootAll?.IsEnabled() == true && LootAllOf is { } of) _all.Begin(this, of(), _allClock);
    }
}

public sealed partial class EnbCockpitWindow
{
    private Func<uint>? _ownHulk, _ownHarvest;

    /// <summary>Not in the original client: the player wants "Loot all" in the two windows of what he has found.</summary>
    internal void OfferLootAll(bool on)
    {
        if (HulkC8 is { } hulk) hulk.LootAllOf = on ? _ownHulk ??= () => CurrentHulkF8?.ObjectId ?? 0 : null;
        if (HarvestCC is { } harvest) harvest.LootAllOf = on ? _ownHarvest ??= () => CurrentHarvest114?.ObjectId ?? 0 : null;
    }
}
