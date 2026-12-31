using EnbNext.Net7.Retail;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What the player's other clients see of his shortcuts, with the real bars of the ported client, the installed model and the installed skills.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextShortcutLookTests
{
    private static EnbItemAuxData* Item(EnbShortcutBarTests.Stage s, int slot) => &s.World.Equipped(slot)->Item;

    /// <summary>The window of a slot: what it is told; what it does then is its own tests' (AShortcutUsesItsItem, ASkillIsUsedAndDragged).</summary>
    private sealed class Ears : IEnbSlotListener
    {
        public readonly List<string> Heard = [];
        public void OnSlotEvent(EnbSlotGadget gadget, ref EnbInputEvent e, uint events) => Heard.Add($"{gadget.GetSlot()} {events:X} {e.Flags:X}");
    }

    private static EnbNextShortcutState Look(EnbShortcutBarTests.Stage s, int index, int kind)
    {
        Assert.True(EnbNextShortcuts.TryLook(s.Bars, index, out int found, out var state));
        Assert.Equal(kind, found);
        return state;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheWeaponsOfBothBanks() => EnbShortcutBarTests.On(s =>
    {
        s.World.AddItem(81, 0xE, s.World.Icon2, "Lance", 2);
        for (int i = 0; i < 5; i++) EnbItemsTestWorld.Set(&Item(s, i)->StackCount, 1);
        EnbItemsTestWorld.Set(&Item(s, 4)->ItemTemplateID, 81);
        var window = s.Make();
        s.Bars.Open();
        window.SetView(s.View, false);
        s.Bars.BarsAC[0].SetGroup(0);
        Assert.Equal("0 1 2 | 3 4 - | - - - | - - -", s.All);
        s.Sounds.Clear();
        // The numbers: three for a bar, six for a bank.
        Assert.Equal([0, 1, 2, 6, 7], Enumerable.Range(-2, 20).Where(i => EnbNextShortcuts.TryLook(s.Bars, i, out _, out _)));
        Assert.Equal(new(true, false, false, -1), Look(s, 0, 80));
        Assert.Equal(new(true, false, false, -1), Look(s, 7, 81));
        var thing = EnbNextShortcuts.Describe(s.Bars, 7);
        Assert.Equal("Lance", thing.Name);
        Assert.StartsWith("Lance", thing.Tooltip);
        // The name of its file, by which the other client finds the same picture; the texture of the icon itself has none (the slots of the weapons were empty).
        var icon = s.World.FindItem(81)!.GetIconTexture()!;
        Assert.False(string.IsNullOrEmpty(thing.Icon));
        Assert.Equal(System.Text.Encoding.Latin1.GetString(EnbItemDefinition.Basset.FindEntry(System.Text.Encoding.ASCII.GetBytes("BASE-" + s.World.Icon2), "Icon"u8)!.Value.Value), thing.Icon);
        int counted = icon.RefCount;
        EnbNextShortcuts.Describe(s.Bars, 7);
        Assert.Equal(counted, icon.RefCount);
        icon.ReleaseRef();

        // On, and not ready yet, in the bank that is not shown.
        EnbItemsTestWorld.Set(&s.World.Equipped(4)->ItemState, (EnbItemState)1);
        s.World.Equipped(4)->ReadyTime.Value = (long)s.World.FrameTime10BC + 1;
        s.World.Equipped(4)->ReadyTime.Property.State = 2;
        Assert.Equal(new(true, true, true, -1), Look(s, 7, 81));
        s.World.Equipped(4)->ReadyTime.Value = s.World.FrameTime10BC;
        Assert.Equal(new(true, false, true, -1), Look(s, 7, 81));

        // The press goes to the slot that lies there; the bank that is shown stays, and so does who holds the mouse.
        var holder = new EnbUiButtonGadget(null, 0, 0);
        EnbGadget.StickyLeft = holder;
        var ears = new Ears();
        foreach (var gadget in new[] { s.Bars.BarsAC[0].GetContents(1, 1), s.Bars.BarsAC[0].GetContents(0, 1) }) ((EnbSlotGadget)gadget!).Listener60 = ears;
        Assert.True(EnbNextShortcuts.Press(s.Bars, 7));
        Assert.True(EnbNextShortcuts.Press(s.Bars, 1));
        Assert.Same(holder, EnbGadget.StickyLeft);
        EnbGadget.StickyLeft = null;
        Assert.Equal(["4 1001 0", "4 1004 1000", "1 1001 0", "1 1004 1000"], ears.Heard);
        Assert.Equal(0, s.Bars.BarsAC[0].Group4C);
        Assert.False(EnbNextShortcuts.Press(s.Bars, 3));
        Assert.False(EnbNextShortcuts.Press(s.Bars, 8));
        s.World.Incapacitated = true;
        Assert.False(Look(s, 7, 81).CanPress);
        Assert.False(EnbNextShortcuts.Press(s.Bars, 7));
        s.World.Incapacitated = false;
        Assert.Equal(4, ears.Heard.Count);
        s.Bars.BarsAC[0].Places10[1].KeyHeld6C = true; // the player holds the key of that place: not that one, but the one behind it
        Assert.False(EnbNextShortcuts.Press(s.Bars, 1));
        Assert.True(EnbNextShortcuts.Press(s.Bars, 7));
        s.Bars.BarsAC[0].Places10[1].KeyHeld6C = false;
        foreach (var gadget in new[] { s.Bars.BarsAC[0].GetContents(1, 1), s.Bars.BarsAC[0].GetContents(0, 1) }) ((EnbSlotGadget)gadget!).Listener60 = window;

        // None of it left, and a kind that is not known yet.
        EnbItemsTestWorld.Set(&Item(s, 1)->StackCount, 0);
        Assert.False(EnbNextShortcuts.TryLook(s.Bars, 1, out _, out _));
        EnbAllocations.None(1000, () =>
        {
            for (int i = 0; i < EnbNextShortcuts.Count; i++) EnbNextShortcuts.TryLook(s.Bars, i, out _, out _);
        });
        s.Rig.Said.Clear();
        window.SetView(null, false);
        window.Release();
    });

    /// <summary>Contents that do not take the mouse by themselves, and say what they are told.</summary>
    private sealed class Contents(EnbRenderObjClass? robj, in EnbRenderLayer layer) : EnbRenderObjectGadget(robj, in layer, 5)
    {
        public readonly List<(uint Events, uint Flags, EnbGadget? Holder)> Told = [];
        public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
        {
            Told.Add((events, e.Flags, StickyLeft));
            return true;
        }
    }

    /// <summary>As a key's (EnbShortcutBarTests.AKeyIsAPressAndARelease), but at once and in the bank that is not shown.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void APressAndARelease() => EnbShortcutBarTests.On(s =>
    {
        s.Bars.Open();
        var bar = s.Bars.BarsAC[1];
        var layer = new EnbRenderLayer();
        layer.SetScene(s.View.GetScene());
        layer.SetCamera(s.View.GetUiCamera());
        var contents = new Contents(bar.Places10[2].Object30, in layer);
        layer.Release();
        Assert.True(bar.Set(contents, 2, 1, false));
        var before = EnbGadget.StickyLeft;
        EnbGadget.StickyLeft = bar.Toggle40;
        Assert.True(bar.PressContents(1, 2));
        Assert.False(bar.PressContents(0, 2));
        Assert.Same(bar.Toggle40, EnbGadget.StickyLeft);
        EnbGadget.StickyLeft = before;
        Assert.Equal([(0x1001u, 0u, null), (0x1004u, 0x1000u, contents)], contents.Told);
        Assert.False(EnbNextShortcuts.TryLook(s.Bars, 11, out _, out _)); // no slot of a window
        bar.Set(null, 2, 1, false);
        EnbGadget.Destroy(contents);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSkills() => EnbShortcutBarTests.On(s =>
    {
        for (int i = 0; i < 61; i++)
        {
            var skill = (EnbSkillAuxData*)s.World.Rpg->Skills.Begin[i];
            EnbItemsTestWorld.Set(&skill->Availability, new EnbSkillAvailability { Value0 = 2 });
            EnbItemsTestWorld.Set(&skill->Level, 9);
        }
        EnbItemsTestWorld.Set(&s.World.Rpg->SkillPowerupAbilityNumber, -1);
        int[] used = [.. Enumerable.Range(0, EnbSkillNames.Count).Where(i => EnbSkillAbilities.OfSkill(i).ActivatedCount10 > 0).Take(1)];
        s.Bars.Open();
        var window = s.Make(true);
        window.Can = used.Contains;
        window.SetView(s.View, false);
        int ability = ((EnbSkillRender)window.Shortcuts.GetGadget(0).Render64!).Ability34;
        var state = Look(s, 3, -1 - ability);
        Assert.Equal((true, false, false, -1), (state.CanPress, state.Cooling, state.Active, state.Ring));
        var thing = EnbNextShortcuts.Describe(s.Bars, 3);
        Assert.Equal(EnbNextGalaxy.TextOf(EnbSkillAbilities.Get(ability).Name00.CStr()), thing.Name);
        Assert.Contains(thing.Name, thing.Tooltip);
        Assert.Equal(EnbSkillAbilities.Get(ability).Colour20, thing.Colour);
        Assert.False(string.IsNullOrEmpty(thing.Icon));

        var aux = (EnbSkillAuxData*)s.World.Rpg->Skills.Begin[used[0]];
        aux->LastActivation.Value = s.World.FrameTime10BC;
        aux->LastActivation.Property.State = 2;
        EnbItemsTestWorld.Set(&aux->RecycleTime, 5);
        Assert.True(Look(s, 3, -1 - ability).Cooling);
        EnbItemsTestWorld.Set(&aux->RecycleTime, 0);
        Assert.False(Look(s, 3, -1 - ability).Cooling);

        var ears = new Ears();
        window.Shortcuts.GetGadget(0).Listener60 = ears;
        Assert.True(EnbNextShortcuts.Press(s.Bars, 3));
        s.World.Incapacitated = true;
        Assert.False(EnbNextShortcuts.Press(s.Bars, 3));
        EnbItemsTestWorld.Set(&((EnbSkillAbilityAuxData*)s.World.Rpg->SkillAbilities.Begin[ability])->CanBeUsedWhileIncapacitated, (byte)1);
        Assert.True(EnbNextShortcuts.Press(s.Bars, 3));
        s.World.Incapacitated = false;
        Assert.Equal([$"{used[0]} 1001 0", $"{used[0]} 1004 1000", $"{used[0]} 1001 0", $"{used[0]} 1004 1000"], ears.Heard);
        window.Shortcuts.GetGadget(0).Listener60 = window;
        s.Rig.Said.Clear();
        window.SetView(null, false);
        window.Release();
    });

    /// <summary>The others are told -1, 0 or 15 of the ring.</summary>
    [Fact]
    public void TheRingIsTodays()
    {
        var random = new Random(292);
        float[] odd = [-1f, 0f, 1f, 500f, 1000f, 1000.5f, 2000f, 2001f, float.NaN, float.PositiveInfinity];
        int[] seen = new int[3];
        for (int i = 0; i < 20000; i++)
        {
            float distance = i < 400 ? odd[i % 10] : random.NextSingle() * 4000f, range = i < 400 ? odd[i / 10 % 10] : random.NextSingle() * 2000f;
            int works = i < 400 ? i % 3 : random.Next(3);
            int now = EnbNextShortcuts.RingOf(distance, range, works);
            NextFixed.Is(now);
            seen[now == 15 ? 2 : now + 1]++;
        }
        Assert.All(seen, static n => Assert.True(n > 100));
    }
}
