using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>How a shortcut is at this moment, for the player's other clients: whether the ship lets him use it, that it is not ready yet, that it is on, and the ring of its range: -1 none, 0 the target is too far, 15 within it.</summary>
public readonly record struct EnbNextShortcutState(bool CanPress, bool Cooling, bool Active, int Ring);

/// <summary>What a shortcut is: its name, its tooltip as it was at the first look, the name of its picture, and the colour of that.</summary>
public sealed record EnbNextShortcutThing(string Name, string Tooltip, string? Icon, Vector3 Colour);

/// <summary>The twelve places of the player's shortcuts, also those of the bank that is not shown, as his other clients see and press them (Next's own). The numbers are (EnbRemoteShortcut.Index): six for each bank, three for each bar. It only looks:
/// no picture is made or changed and nothing is heard.</summary>
public static unsafe class EnbNextShortcuts
{
    public const int Count = 12, NoRing = -1, FarRing = 0, NearRing = 15;

    private static EnbSlotGadget? Find(EnbShortcutBarWindow bars, int index) => (uint)index < Count ? bars.BarsAC[index % 6 / 3].GetContents(index / 6, index % 3) as EnbSlotGadget : null;

    /// <summary>What lies there now: <paramref name="kind"/> is the same as long as it is the same thing (the kind of the item, or -1 less the ability). False: nothing, or nothing the client knows.</summary>
    public static bool TryLook(EnbShortcutBarWindow bars, int index, out int kind, out EnbNextShortcutState state)
    {
        (kind, state) = (0, default);
        return Find(bars, index)?.Render64 switch
        {
            EnbSkillRender skill => LookAtSkill(skill, ref kind, ref state),
            EnbInventoryRender item => LookAtItem(item, ref kind, ref state),
            _ => false,
        };
    }

    private static bool LookAtSkill(EnbSkillRender render, ref int kind, ref EnbNextShortcutState state)
    {
        int skill = render.Slot20, ability = render.Ability34;
        if (skill < 0 || ability < 0 || render.Data08 is not EnbSkillData data || data.Client20?.GetSClient() is not { } client) return false;
        ref var abilities = ref data.AbilitiesB0;
        bool ready = unchecked(data.Skills50.GetLastActivation(skill) + data.Skills50.GetRecycleTime(skill)) <= client.FrameTime10BC;
        bool works = (abilities.GetValidity(ability) & 0x3F8) == 0 && (abilities.GetTargets(ability) & 0x34) != 0;
        kind = -1 - ability;
        state = new(abilities.CanBeUsedWhileIncapacitated(ability) || !client.IsPlayerIncapacitated(), !ready, false, RingOf(DistanceOf(client), abilities.GetRange(ability), works ? 2 : 0));
        return true;
    }

    private static bool LookAtItem(EnbInventoryRender render, ref int kind, ref EnbNextShortcutState state)
    {
        int slot = render.Slot20;
        if (slot < 0 || render.Data08 is not EnbInventoryData data || data.Client20?.GetSClient() is not { } client) return false;
        ref var items = ref data.Items54;
        if (items.GetStackCount(slot) <= 0 || items.FindItem(slot, false) is not { } item || item.Id00 == uint.MaxValue) return false;
        kind = (int)item.Id00;
        state = new(!client.IsPlayerIncapacitated(), false, false, NoRing);
        if (render is not EnbInventoryActionRender) return true; // out of the hold
        uint now = (uint)items.GetItemState(slot);
        float range;
        int works;
        switch (item.ItemType0C)
        {
            case 1 or 5 or 0xE or 0xF or 0x10 or 0x11:
                range = items.GetTargetRange(slot);
                works = (now & 0x36) != 0 ? 0 : (now & 0x800) != 0 ? 1 : 2;
                break;
            case 0 or 2 or 6 or 7 or 8 or 0xB or 0xC:
                uint targets = (uint)items.GetEffectTargets(slot);
                range = (targets & 0x44) != 0 ? items.GetEffectRange(slot) : 0f;
                works = ((uint)items.GetEffectUsage(slot) & 5) != 0 && ((uint)items.GetEffectValidity(slot) & 0x3F8) == 0 && (targets & 0x34) != 0 ? 2 : 0;
                break;
            default:
                return true;
        }
        state = state with { Cooling = items.GetReadyTime(slot) > client.FrameTime10BC, Active = (now & 1) != 0, Ring = RingOf(DistanceOf(client), range, works) };
        return true;
    }

    private static float DistanceOf(IEnbInterfaceClient client) => client.GetCurrentTarget00744FE0() is { } target && client.GetPlayerObject() is { } player ? EnbClientDistance.BetweenSurfaces(target, player) : -1f;

    /// <summary>The ring of <see cref="EnbShortcutRangeGauge"/>, near or not. <paramref name="works"/>: 0 no ring, 1 not on this target, 2 it does.</summary>
    internal static int RingOf(float distance, float range, int works)
        => works == 0 || !(distance >= 0f) || !(range > 0f) || !float.IsFinite(distance) || !float.IsFinite(range) ? NoRing : works == 2 && distance <= range ? NearRing : FarRing;

    /// <summary>What lies there, made anew; <see cref="TryLook"/> has said that something does.</summary>
    public static EnbNextShortcutThing Describe(EnbShortcutBarWindow bars, int index)
    {
        var render = Find(bars, index)!.Render64!;
        string name;
        string? picture;
        var colour = Vector3.One;
        if (render is EnbSkillRender skill)
        {
            name = EnbNextGalaxy.TextOf(EnbSkillAbilities.Get(skill.Ability34).Name00.CStr());
            var icon = EnbSkillNames.GetIcon(skill.Slot20);
            picture = icon?.Name.ToString();
            icon?.ReleaseRef();
        }
        else
        {
            var item = ((EnbInventoryData)render.Data08!).Items54.FindItem(render.Slot20, false)!;
            name = EnbNextGalaxy.TextOf(item.Name14.CStr());
            picture = item.IconName; // its texture has no name
        }
        render.GetColour(ref colour);
        EnbHeapString text = default;
        text.Construct();
        string tooltip = render.GetTooltip(ref text) == null ? name : EnbNextGalaxy.TextOf(text.CStr());
        text.Destruct();
        return new(name, tooltip.Length == 0 ? name : tooltip, picture, colour);
    }

    /// <summary>The key of that place is pressed and let go, whichever bank is shown. False: nothing is there, or the ship does not let him.</summary>
    public static bool Press(EnbShortcutBarWindow bars, int index)
    {
        if (!TryLook(bars, index, out _, out var state) || !state.CanPress) return false;
        return bars.BarsAC[index % 6 / 3].PressContents(index / 6, index % 3);
    }
}

public unsafe partial class EnbSClient
{
    /// <summary><see cref="EnbNextShortcuts.TryLook"/> for the player's own; false without a cockpit.</summary>
    public virtual bool LookAtShortcut(int index, out int kind, out EnbNextShortcutState state)
    {
        (kind, state) = (0, default);
        return CockpitWindow?.ShortcutsDC is { } bars && EnbNextShortcuts.TryLook(bars, index, out kind, out state);
    }

    public virtual EnbNextShortcutThing DescribeShortcut(int index) => EnbNextShortcuts.Describe(CockpitWindow!.ShortcutsDC!, index);

    public virtual bool PressShortcut(int index) => CockpitWindow?.ShortcutsDC is { } bars && EnbNextShortcuts.Press(bars, index);
}
