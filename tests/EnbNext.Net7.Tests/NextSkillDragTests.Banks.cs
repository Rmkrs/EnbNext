using SDL;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using Hands = EnbNext.Net7.Tests.NextTypingTests.Hands;
using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;

namespace EnbNext.Net7.Tests;

public sealed unsafe partial class NextSkillDragTests
{
    /// <summary>"Engine in the middle, six slots", with the mouse and the keys as Windows sends them: the other six while Alt is held and no longer, each side by its round button, what each key uses then, what is dragged, and the line in the controls.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheOtherSixAreThereWithAltAndWithTheButtons()
    {
        EnbControlKeysManager.Forget(); // as at the start of the program: another test may have read control_keys.ini without Next's
        try { EnbHostLoopTests.Alone(ShowsOneBank); }
        finally { EnbControlKeysManager.Forget(); }
    }

    /// <summary>Items the server equips get their shortcut from the client itself: the side goes to the bank where the new one lies, with its sound, and the keys with it. And an item and a skill go out of their own windows, with Alt held all the way, into the places that are seen then.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheClientPutsThereIsSeen()
    {
        EnbControlKeysManager.Forget();
        try { EnbHostLoopTests.Alone(PutsThere); }
        finally { EnbControlKeysManager.Forget(); }
    }

    private void PutsThere(Server server)
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        var modern = client.Own.Things!.Modern!;
        var (desk, bar) = (client.Own.Things.Desk, modern.Screen.Bar);
        var ship = session.GetPlayerObject()!;
        const int Beam = 71;
        void Equip(int slot, int id)
        {
            var item = &((EnbEquippedItemAuxData*)EnbItemsTestWorld.InventoryOf(ship)->Equipped.Begin[slot])->Item;
            EnbItemsTestWorld.Set(&item->ItemTemplateID, id);
            EnbItemsTestWorld.Set(&item->StackCount, id < 0 ? 0 : 1);
            Assert.True(((EnbPlayerWindows)session.Player1284!).Equipment98!.Data98!.Step()); // as in the frame in which the server tells it: what is new is new until its end
            hands.Heard();
        }

        for (int i = 0; i < 20; i++) Equip(i, -1);
        EnbStationTestWorld.Packet(session, 0x25, new EnbPacketTestFrame().Net(Beam).Int(1, 2, 0xE).Byte(1).Append(new EnbPacketTestFrame().Int(4).Int(50)).Append(new EnbPacketTestFrame().Net(0, 0)).NetShort(0, 1, 9).Net(5, 100, 0).Int(0).Shared("Great Beam").Shared("").Shared(""));
        List<string> heard = [];
        var usual = desk.Sound;
        desk.Sound = heard.Add;
        int[] Seen() => [.. bar.Hits.Where(static h => h.Part == EnbOwnActionBar.Shortcut).OrderBy(static h => h.Bounds.X).Select(static h => h.Index)];
        EnbOwnWindow.Hit Button(int side) => bar.Hits.Single(h => h.Part == EnbOwnActionBar.BankButton && h.Index == side);
        int[] Full() => [.. Enumerable.Range(0, 12).Where(i => bar.ContentsOf(i) is not null)];
        string[] Toggles() => [.. heard.Where(static s => s.StartsWith("bank_toggle", StringComparison.Ordinal))];
        void Choose(bool on)
        {
            desk.Layout!.Begin();
            desk.Layout.SetOption(EnbOwnHud.OneBank, on);
            Assert.True(desk.Layout.Save(), desk.Layout.Error);
            hands.Heard();
        }

        Choose(true);
        int[] first = [0, 1, 2, 3, 4, 5], left = [6, 7, 8, 3, 4, 5];
        // The second bank of a side without anything is shown, and the first thing goes into the first one.
        hands.Click(bar, Button(0));
        Assert.Equal(left, Seen());
        heard.Clear();
        Equip(0, Beam);
        Assert.Equal([0], Full());
        Assert.Equal(first, Seen());
        Assert.Equal(["bank_toggle_b_sn_1.wav"], Toggles());
        // There is room in the bank that is seen.
        heard.Clear();
        Equip(1, Beam);
        Equip(2, Beam);
        Assert.Equal([0, 1, 2], Full());
        Assert.Equal(first, Seen());
        Assert.Empty(Toggles());
        // There is none any more.
        Equip(3, Beam);
        Assert.Equal([0, 1, 2, 6], Full());
        Assert.Equal(left, Seen());
        Assert.Equal(["bank_toggle_a_sn_1.wav"], Toggles());
        var window = ((EnbCockpitWindow)session.MainView1354!.Interface1D0!).ShortcutsDC!;
        List<object> used = [];
        foreach (var its in window.BarsAC) its.Used = used.Add;
        hands.Press(SDL_Scancode.SDL_SCANCODE_1, '1', '1');
        Assert.Equal([bar.ContentsOf(6)!], used);
        // While Alt is held nothing is switched.
        hands.Click(bar, Button(0));
        hands.WithAlt(() =>
        {
            Equip(4, Beam);
            Assert.Equal([6, 7, 8, 9, 10, 11], Seen());
        });
        Assert.Equal([0, 1, 2, 6, 7], Full());
        Assert.Equal(first, Seen());

        // Out of the hold and out of the skills, with Alt held from before the press until after the release.
        const int Coolant = 72, InHold = 1;
        EnbStationTestWorld.Packet(session, 0x25, new EnbPacketTestFrame().Net(Coolant).Int(80, 2, 0xC).Byte(1).Append(new EnbPacketTestFrame().Int(0)).Append(new EnbPacketTestFrame().Net(0, 0)).NetShort(0, 1, 2).Net(5, 100, 0).Int(0x80).Shared("Coolant").Shared("").Shared(""));
        for (int i = 0; i < 4; i++)
        {
            var item = (EnbItemAuxData*)EnbItemsTestWorld.InventoryOf(ship)->Cargo.Begin[i];
            EnbItemsTestWorld.Set(&item->ItemTemplateID, i == InHold ? Coolant : -1);
            EnbItemsTestWorld.Set(&item->StackCount, i == InHold ? 4 : 0);
        }

        hands.Click(modern.Screen.Buttons, modern.Screen.Buttons.Hits.Single(static h => h.Index == (int)EnbOwnButton.Inventory));
        hands.UntilHeard(() => modern.Hold.IsOpen && modern.Hold.Hits.Any(static h => h is { Part: EnbOwnItemWindow.ItemSlot, Index: InHold }), "the hold");
        hands.Heard();
        void Pull(EnbUiPoint from, int place) => hands.WithAlt(() =>
        {
            hands.Move(desk, from);
            hands.Button(true);
            hands.Move(desk, new(from.X + 9, from.Y));
            hands.Move(desk, bar.SlotBounds(place).Center);
            hands.Button(false);
        });
        Pull(modern.Hold.Hits.Last(static h => h is { Part: EnbOwnItemWindow.ItemSlot, Index: InHold }).Bounds.Center, 3);
        Assert.Equal([0, 1, 2, 6, 7, 9], Full());
        Assert.Equal((InHold, EnbInventoryKind.Cargo), (((EnbSlotGadget)bar.ContentsOf(9)!).GetSlot(), ((EnbInventoryData)((EnbSlotGadget)bar.ContentsOf(9)!).GetData()!).Kind50));
        hands.Escape();
        Assert.False(modern.Hold.IsOpen);

        int number = Enumerable.Range(0, EnbSkillNames.Count).First(static i => Of(i).Length > 1);
        var ability = Of(number)[0];
        var rpg = &Tree(session)->RPGInfo;
        EnbItemsTestWorld.Set(&rpg->Race, (EnbPlayerRace)0);
        EnbItemsTestWorld.Set(&rpg->Profession, (EnbPlayerProfession)0);
        var skill = (EnbSkillAuxData*)rpg->Skills.Begin[number];
        EnbItemsTestWorld.Set(&skill->Availability, new EnbSkillAvailability { Value0 = 2 });
        EnbItemsTestWorld.Set(&skill->Level, 9);
        EnbItemsTestWorld.Set(&skill->MaxSkillLevels, 9);
        hands.Heard();
        var skills = modern.Chat.Person.Skills;
        hands.Click(modern.Screen.Buttons, modern.Screen.Buttons.Hits.Single(static h => h.Index == (int)EnbOwnButton.Skills));
        hands.UntilHeard(() => skills.IsOpen && skills.Hits.Any(h => h.Part == EnbOwnSkills.Ability && h.Index == ability.Id10), "the skills");
        hands.Heard();
        int[] before = Full();
        Pull(skills.Hits.Last(h => h.Part == EnbOwnSkills.Ability && h.Index == ability.Id10).Bounds.Center, 4);
        Assert.Equal(before.Append(10).Order(), Full());
        Assert.Equal(ability.Id10, ((EnbSkillRender)bar.ContentsOf(10)!.Render64!).Ability34);
        Assert.Equal(first, Seen());

        // All twelve are seen: nothing is switched and nothing heard.
        Choose(false);
        heard.Clear();
        Equip(5, Beam);
        Assert.Contains(8, Full());
        Assert.Equal(12, Seen().Length);
        Assert.Empty(Toggles());
        Choose(true);
        Assert.Equal(first, Seen());
        desk.Sound = usual;
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    }

    private void ShowsOneBank(Server server)
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        var things = client.Own.Things!;
        var (desk, bar) = (things.Desk, things.Modern!.Screen.Bar);
        int number = Enumerable.Range(0, EnbSkillNames.Count).First(static i => Of(i).Length > 1);
        var abilities = Of(number);
        var skill = (EnbSkillAuxData*)Tree(session)->RPGInfo.Skills.Begin[number];
        EnbItemsTestWorld.Set(&skill->Availability, new EnbSkillAvailability { Value0 = 2 });
        EnbItemsTestWorld.Set(&skill->Level, 9);
        EnbItemsTestWorld.Set(&skill->MaxSkillLevels, 9);
        hands.Heard();
        var from = ((EnbCharacterWindow)((EnbPlayerWindows)session.Player1284!).CharacterA4!).SkillsB4!;
        foreach (int place in new[] { 0, 6 }) Assert.True(bar.TakeAbility(from, abilities[place == 0 ? 0 : 1].Id10, bar.SlotBounds(place).Center));
        hands.Heard();
        var window = ((EnbCockpitWindow)session.MainView1354!.Interface1D0!).ShortcutsDC!;
        List<object> used = [];
        foreach (var its in window.BarsAC) its.Used = used.Add;
        int[] Seen() => [.. bar.Hits.Where(static h => h.Part == EnbOwnActionBar.Shortcut).OrderBy(static h => h.Bounds.X).Select(static h => h.Index)];
        EnbOwnWindow.Hit Button(int side) => bar.Hits.Single(h => h.Part == EnbOwnActionBar.BankButton && h.Index == side);
        object In(int place) => bar.ContentsOf(place)!;
        object[] Uses(SDL_Scancode key, uint sign, bool alt)
        {
            used.Clear();
            if (alt) hands.WithAlt(() => hands.Press(key, sign));
            else hands.Press(key, sign, (char)sign);
            return [.. used];
        }

        bool IsListed()
        {
            fixed (byte* name = "Shift Shortcuts"u8)
            {
                var definition = EnbControlKeysManager.FindDefinition(new(name, 15));
                EnbHeapVector<nint> list = default;
                list.Construct();
                EnbControlKeysManager.Find(session)!.GetKeysOf(definition->Context, &list);
                bool there = false;
                foreach (nint its in list.Entries) there |= ((EnbKeyMapping*)its)->Definition == definition;
                list.Destruct();
                return there;
            }
        }

        void Choose(bool on)
        {
            desk.Layout!.Begin();
            desk.Layout.SetOption(EnbOwnHud.OneBank, on);
            Assert.True(desk.Layout.Save(), desk.Layout.Error);
            hands.Heard();
        }

        Assert.Equal(12, Seen().Length);
        Assert.False(IsListed());
        // The client shows the bank into which it puts something by itself: the first key stays that of the first place.
        window.BarsAC[0].SetGroup(1);
        hands.Heard();
        Assert.Equal(0, window.BarsAC[0].Group4C);
        Choose(true);
        int[] first = [0, 1, 2, 3, 4, 5], second = [6, 7, 8, 9, 10, 11], left = [6, 7, 8, 3, 4, 5];
        Assert.Equal(first, Seen());
        Assert.True(IsListed());

        // Alt, and what the keys and the mouse use meanwhile.
        hands.Move(desk, Button(0).Bounds.Center);
        Assert.Equal("Slots 1-3: first set\nClick to switch to the second set.", bar.Tip);
        hands.WithAlt(() =>
        {
            Assert.Equal(second, Seen());
            Assert.Equal("Slots 1-3: second set\nClick to switch to the first set.", bar.Tip);
            used.Clear();
            hands.Click(bar, bar.Hits.Single(static h => h.Index == 6));
            Assert.Equal([In(6)], used);
        });
        Assert.Equal(first, Seen());
        Assert.Equal([In(0)], Uses(SDL_Scancode.SDL_SCANCODE_1, '1', false));
        Assert.Equal([In(6)], Uses(SDL_Scancode.SDL_SCANCODE_1, '1', true));

        // What lies under the mouse is another one, though the mouse did not move.
        hands.Move(desk, bar.SlotBounds(0).Center);
        Assert.Equal((EnbOwnActionBar.Shortcut, 0), bar.Hover);
        hands.WithAlt(() => Assert.Equal((EnbOwnActionBar.Shortcut, 6), bar.Hover));
        Assert.Equal((EnbOwnActionBar.Shortcut, 0), bar.Hover);

        // One side is switched: its keys are for what is seen, and Alt is for the other bank of each.
        hands.Click(bar, Button(0));
        Assert.Equal(left, Seen());
        Assert.Equal("Slots 1-3: second set\nClick to switch to the first set.", bar.Tip);
        Assert.Equal([In(6)], Uses(SDL_Scancode.SDL_SCANCODE_1, '1', false));
        Assert.Equal([In(0)], Uses(SDL_Scancode.SDL_SCANCODE_1, '1', true));
        hands.WithAlt(() => Assert.Equal([0, 1, 2, 9, 10, 11], Seen()));
        Assert.Equal(left, Seen());
        // With Alt held too, and it stays.
        hands.WithAlt(() =>
        {
            hands.Click(bar, Button(0));
            Assert.Equal(second, Seen());
        });
        Assert.Equal(first, Seen());
        Assert.Equal([In(0)], Uses(SDL_Scancode.SDL_SCANCODE_1, '1', false));

        // The side in which nothing lies is switched too, and something is dragged into its second bank, with Alt pressed on the way.
        hands.Click(bar, Button(1));
        Assert.Equal([0, 1, 2, 9, 10, 11], Seen());
        Assert.Equal("Slots 4-6: second set\nClick to switch to the first set.", bar.Tip);
        hands.Click(bar, Button(1));
        int mine = In(0) is EnbSlotGadget { Render64: EnbSkillRender render } ? render.Ability34 : -1;
        hands.Move(desk, bar.SlotBounds(0).Center);
        hands.Button(true);
        hands.Move(desk, bar.SlotBounds(1).Center);
        Assert.True(desk.DraggedShortcut.IsOpen);
        hands.WithAlt(() =>
        {
            hands.Move(desk, bar.SlotBounds(4).Center);
            hands.Button(false);
        });
        Assert.False(desk.DraggedShortcut.IsOpen);
        Assert.Null(bar.ContentsOf(0));
        Assert.Null(bar.ContentsOf(4));
        Assert.Equal(mine, ((EnbSkillRender)bar.ContentsOf(10)!.Render64!).Ability34);
        Assert.Equal(first, Seen());

        // Alt goes up in another program.
        void Front(bool on)
        {
            client.Surface.Events.Enqueue(new SDL_Event { type = (uint)(on ? SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED : SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST) });
            hands.Heard();
        }

        foreach (int[] rest in new[] { first, left })
        {
            if (rest == left) hands.Click(bar, Button(0));
            hands.With(SDL_Scancode.SDL_SCANCODE_LALT, 0x400000E2, SDL_Keymod.SDL_KMOD_LALT, true);
            Assert.NotEqual(rest, Seen());
            Front(false);
            Assert.Equal(rest, Seen());
            client.Surface.Modifiers = default;
            Front(true);
            hands.With(SDL_Scancode.SDL_SCANCODE_LALT, 0x400000E2, default, false);
            Assert.Equal(rest, Seen());
        }

        // Without the choice all twelve are there, with their own keys.
        Choose(false);
        Assert.Equal(12, Seen().Length);
        Assert.False(IsListed());
        Assert.Equal(0, window.BarsAC[0].Group4C);
        Assert.Equal([In(6)], Uses(SDL_Scancode.SDL_SCANCODE_1, '1', true));
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    }
}
