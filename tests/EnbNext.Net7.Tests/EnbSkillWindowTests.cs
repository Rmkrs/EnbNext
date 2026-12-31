using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The skills as slots of a window (ui_skills.cpp) and the window with what one of them can do (ui_skill_info.cpp), with the installed skills, models, texts and styles. The page of the window of the character is over it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSkillWindowTests
{
    private const uint Left = 1, Right = 0x10, LeftUp = 4, RightUp = 0x40, InBar = 0x1000;

    private static EnbSkillAuxData* Skill(EnbItemsTestWorld world, int skill) => (EnbSkillAuxData*)world.Rpg->Skills.Begin[skill];

    /// <summary>The skills with the most to do that the player uses.</summary>
    private static int[] Used => [.. Enumerable.Range(0, EnbSkillNames.Count).Where(i => EnbSkillAbilities.OfSkill(i).ActivatedCount10 > 1).OrderByDescending(i => EnbSkillAbilities.OfSkill(i).Abilities.Length).ThenBy(i => i).Take(2)];

    // The player has two skills of the highest level; their slots lie on two parts of the model of the hold.
    private static void On(Action<EnbShortcutBarTests.Stage, EnbSkillWindow, int[]> body) => EnbShortcutBarTests.On(s =>
    {
        int[] used = Used;
        for (int i = 0; i < 61; i++)
        {
            EnbItemsTestWorld.Set(&Skill(s.World, i)->Availability, new EnbSkillAvailability { Value0 = used.Contains(i) ? 2u : 0u });
            EnbItemsTestWorld.Set(&Skill(s.World, i)->Level, used.Contains(i) ? 9 : 0);
        }
        EnbItemsTestWorld.Set(&s.World.Rpg->SkillPowerupAbilityNumber, -1);
        s.World.Gadgets1278 = s.View.Gadgets2C;
        s.Rig.Said.Clear();
        s.Bars.Open();
        var window = new Told(s.World);
        s.World.MakeShortcuts = section => new EnbSlotShortcuts(window, Encoding.ASCII.GetBytes(section), s.World);
        window.Load();
        window.SetView(s.View, false);
        var model = s.Rig.Assets.CreateRenderObj("TSI04A")!;
        for (int i = 0; i < used.Length; i++)
        {
            var part = model.GetSubObjectByName($"TSI04A.C{i:00}")!;
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            Assert.NotNull(window.AddSlot(part, used[i]));
            part.ReleaseRef();
        }
        try { body(s, window, used); }
        finally
        {
            window.SetView(null, false);
            window.Release();
            model.ReleaseRef();
            s.World.MakeShortcuts = null;
        }
    });

    /// <summary>What a slot tells is used up, whatever it was.</summary>
    private sealed class Told(IEnbInterfaceClient client) : EnbSkillWindow(client)
    {
        protected override bool HandleSlotEvent(EnbSlotGadget gadget, ref EnbInputEvent e, uint events)
        {
            bool used = base.HandleSlotEvent(gadget, ref e, events);
            Assert.True(used, $"{events:X}");
            return used;
        }
    }

    private static void Tell(EnbSkillWindow window, EnbSlotGadget gadget, uint events, bool up)
    {
        var e = new EnbInputEvent { Flags = (ushort)(up ? 0x1000 : 0) };
        ((IEnbSlotListener)window).OnSlotEvent(gadget, ref e, events);
    }

    private static EnbSlotShortcuts Bar(EnbSkillWindow window) => (EnbSlotShortcuts)window.Shortcuts84!;
    private static int AbilityOf(EnbSlotGadget gadget) => ((EnbSkillRender)gadget.Render64!).Ability34;
    private static string NameOf(int ability)
    {
        var text = EnbSkillAbilities.Get(ability).Name00;
        return Encoding.Latin1.GetString(text.Span);
    }
    private static string Texts(EnbRenderObjClass panel)
    {
        var set = EnbAttachedTexts.Instance!.Peek(panel)!;
        var lines = new List<string>();
        while (set.Find(Encoding.ASCII.GetBytes($"WRAP_SKILL_INFO_NAME_RIGHT_{lines.Count}\0")) is { } line) lines.Add(Rig.TextOf(line).TrimEnd());
        return string.Join(" ", lines);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatASkillCanDoIsChosenInTheBar() => On((s, window, used) =>
    {
        var bar = Bar(window).GetGadget(0);
        int skill = bar.GetSlot();
        Assert.Contains(skill, used);
        Assert.Equal((2, "0_Skills"), (Bar(window).GadgetCount, Encoding.ASCII.GetString(Bar(window).Section18)));
        var info = Assert.IsType<EnbSkillInfoWindow>(window.Info9C);
        var abilities = EnbSkillAbilities.OfSkill(skill).Abilities.ToArray();
        s.World.Triggers.Clear();
        Tell(window, bar, RightUp | InBar, true);
        Assert.Equal((true, abilities.Length), (info.Open7C, info.RowCount));
        Assert.Same(bar, info.SlotB0);
        Assert.Equal([0xE], s.World.Triggers);
        Assert.Equal(EnbSkillRender.InOpenShortcut, ((EnbSkillRender)bar.Render64!).Place38);
        Assert.Equal(abilities.Select(a => (a.Id10, NameOf(a.Id10))), Enumerable.Range(0, info.RowCount).Select(i => (info.GetAbility(i), Texts(info.GetPanel(i)))));
        var named = info.GetPanel(0).GetSubObjectByName("SKILL")!;
        int place = info.GetPanel(0).GetSubObjectBoneIndex(named);
        named.ReleaseRef();
        for (int i = 0; i < info.RowCount; i++)
        {
            Assert.Same(info.GetPanel(i), info.GetCircle(i).GetContainer());
            Assert.NotNull(info.GetPanel(i).PeekScene());
            // Its picture, before the circle, and what its button says.
            var icon = info.GetCircle(i).GetSubObjectByName("ICON")!;
            var colour = Vector3.One;
            var picture = EnbSkillAbilities.GetIcon(info.GetAbility(i), ref colour);
            Assert.NotNull(picture);
            Assert.Same(picture, EnbRenderObjFunctions.GetTexture(icon, 0));
            var materials = icon.GetMaterialInfo();
            Assert.Equal(colour, materials.VertexMaterials[0]!.GetEmissive());
            materials.ReleaseRef();
            picture.ReleaseRef();
            var on = info.GetPanel(i).GetSubObject(place)!;
            int level = icon.GetStaticSortLevel();
            Assert.Equal(level + 1, on.GetStaticSortLevel()); // with the texts
            int others = 0;
            for (int j = 0; j < info.GetCircle(i).GetNumSubObjects(); j++)
            {
                var ring = info.GetCircle(i).GetSubObject(j)!;
                if (ring != icon)
                {
                    Assert.Equal(level + 1, ring.GetStaticSortLevel());
                    others++;
                }
                ring.ReleaseRef();
            }
            Assert.True(others > 0);
            on.ReleaseRef();
            icon.ReleaseRef();
            var part = info.GetPanel(i).GetSubObjectByName("SKILL")!;
            Assert.Same(part, ((EnbUiButtonGadget)info.PartGadget(i)!).Object30);
            part.ReleaseRef();
            Assert.NotEqual(0, EnbGadget.TextOf(info.PartGadget(i)!.GetTooltip()).Length);
        }
        // Each row has materials of its own, so that only the one under the mouse is lit.
        var rows = new List<EnbVertexMaterialClass>();
        for (int i = 0; i < 2; i++)
        {
            var part = info.GetPanel(i).GetSubObjectByName("SKILL")!;
            var materials = part.GetMaterialInfo();
            rows.Add(materials.VertexMaterials[0]!);
            materials.ReleaseRef();
            part.ReleaseRef();
        }
        Assert.NotSame(rows[0], rows[1]);
        // Its left side on that of the slot, and over it, inside the screen.
        var (at, middle, size) = (((EnbSkillRender)bar.Render64).Object0C!.GetBoundingBox(), info.GetMiddle(), info.Window88.GetGivenSize());
        Assert.Equal((Math.Clamp(at.Center.X - at.Extent.X + size.X / 2f, -315f + size.X / 2f, 315f - size.X / 2f), Math.Clamp(at.Center.Y + at.Extent.Y + size.Y / 2f, -235f + size.Y / 2f, 235f - size.Y / 2f)), (middle.X, middle.Y),
            (a, b) => MathF.Abs(a.Item1 - b.Item1) < 0.01f && MathF.Abs(a.Item2 - b.Item2) < 0.01f);
        Assert.False(info.OnAction(99));
        Assert.True(info.OnAction(0xFFFFFF)); // its back
        Assert.True(info.Open7C);
        // Another ability; it closes.
        int other = abilities.First(a => a.Id10 != AbilityOf(bar)).Id10;
        Assert.True(info.OnAction(1 + Array.FindIndex(abilities, a => a.Id10 == other)));
        Assert.Equal((other, false, EnbSkillRender.InShortcutBar), (AbilityOf(bar), info.Open7C, ((EnbSkillRender)bar.Render64).Place38));
        Assert.Null(info.SlotB0);
        Assert.Empty(s.Rig.Said);

        // The right button once more closes it, so does a press on another slot.
        Tell(window, bar, RightUp | InBar, true);
        Tell(window, bar, Right | InBar, false);
        Assert.True(info.Open7C);
        Tell(window, bar, RightUp | InBar, true);
        Assert.False(info.Open7C);
        Tell(window, bar, RightUp | InBar, true);
        Tell(window, Bar(window).GetGadget(1), Left | InBar, false);
        Assert.False(info.Open7C);
        // It goes when the mouse is on neither for a second.
        Tell(window, bar, RightUp | InBar, true);
        bar.Flags2C |= 4;
        for (int i = 0; i < 80; i++) Step(s, info);
        Assert.True(info.Open7C);
        bar.Flags2C &= ~4u;
        for (int i = 0; i < 80; i++) Step(s, info);
        Assert.False(info.Open7C);
        // The player's level is not enough for all of them.
        uint least = abilities.Min(a => a.MinLevel18);
        EnbItemsTestWorld.Set(&Skill(s.World, skill)->Level, (int)least);
        Tell(window, bar, RightUp | InBar, true);
        Assert.Equal(abilities.Count(a => a.MinLevel18 <= least), info.RowCount);
        info.Close();
        // The slots of the window itself have none.
        Tell(window, window.GetGadget(0)!, RightUp, true);
        Assert.False(info.Open7C);
        Assert.Empty(s.Rig.Said);
        Assert.False(info.OnAction(1));
        Assert.False(info.SetSlot(new EnbSlotGadget(window, null)));
        Assert.Contains($"{0xD1}", s.Rig.Said);
        Assert.Equal($"{0xF3}", s.Rig.Said[^1]);
        Assert.False(info.Show(s.View, skill, true, false));
        Assert.Equal($"{0x51}", s.Rig.Said[^1]);
        var none = new EnbSkillInfoWindow(s.World, null);
        Assert.True(none.SetSlot(bar));
        Assert.False(none.Show(s.View, skill, true, false));
        Assert.Equal($"{0x52}", s.Rig.Said[^1]);
        none.Release();
        s.Rig.Said.Clear();
    });

    private static void Step(EnbShortcutBarTests.Stage s, EnbSkillInfoWindow info)
    {
        s.Rig.Pass(20);
        var sort = new EnbLocalInterfaceSort(info);
        info.Step();
        sort.Close();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ASkillIsUsedAndDragged() => On((s, window, used) =>
    {
        var bar = Bar(window).GetGadget(0);
        int ability = AbilityOf(bar);
        s.Sounds.Clear();
        Tell(window, bar, Left | InBar, false);
        Assert.Equal((0, "TextClick03.wav"), (s.World.AbilitiesUsed.Count, string.Join(",", s.Sounds)));
        Tell(window, bar, LeftUp | InBar, true);
        Assert.Equal([ability], s.World.AbilitiesUsed);
        Assert.Single(s.Sounds);
        s.World.AbilitiesUsed.Clear();
        var tree = (EnbSkillAbilityAuxData*)s.World.Rpg->SkillAbilities.Begin[ability];
        EnbItemsTestWorld.Set(&tree->CanBeUsedWhileIncapacitated, (byte)0);
        s.World.Incapacitated = true;
        Tell(window, bar, LeftUp | InBar, true);
        Assert.Empty(s.World.AbilitiesUsed);
        Assert.Equal(["17 Cannot perform action while incapacitated."], s.World.Chat);
        EnbItemsTestWorld.Set(&tree->CanBeUsedWhileIncapacitated, (byte)1);
        Tell(window, bar, LeftUp | InBar, true);
        Assert.Equal([ability], s.World.AbilitiesUsed);
        s.World.Incapacitated = false;
        s.World.AbilitiesUsed.Clear();
        ((EnbSkillRender)bar.Render64!).SetAbility(-1, false);
        Tell(window, bar, LeftUp | InBar, true);
        Assert.Empty(s.World.AbilitiesUsed);

        // Out of the window: pressed and let go does nothing; into a place of the bar it is a shortcut with its ability.
        var slot = window.GetGadget(1)!;
        int own = AbilityOf(slot), last = EnbSkillAbilities.OfSkill(used[1]).Abilities.ToArray().Last(a => a.IsActivated1C && a.Id10 != own).Id10;
        ((EnbSkillRender)slot.Render64!).SetAbility(last, true);
        var drag = window.DragA0!;
        Tell(window, slot, Right, false); // by the left button only
        Assert.Equal(EnbMouseDrag.Inactive, drag.State10);
        Tell(window, slot, LeftUp, true); // nothing was taken
        Assert.Empty(s.Rig.Said);
        Tell(window, slot, Left, false);
        Tell(window, window.GetGadget(0)!, Left, false); // one thing at a time
        Assert.Equal((EnbMouseDrag.Pressed, used[1]), (drag.State10, drag.GetSlot()));
        drag.Cancel();
        Tell(window, slot, Left, false);
        Assert.Equal((EnbMouseDrag.Pressed, used[1], last), (drag.State10, drag.GetSlot(), ((EnbSkillRender)drag.Render18!).Ability34));
        Tell(window, slot, LeftUp, true);
        Assert.Equal((EnbMouseDrag.Inactive, 0), (drag.State10, s.World.AbilitiesUsed.Count));
        int count = Bar(window).GadgetCount;
        foreach (bool over in new[] { false, true })
        {
            Tell(window, slot, Left, false);
            drag.Step(0.9f, 0.9f);
            Assert.Equal(EnbMouseDrag.Moves, drag.State10);
            EnbInventoryWindowTests.PutUnderMouse(s.World, over ? s.Bars.BarsAC[0].Places10[2] : null);
            Tell(window, slot, LeftUp, true);
            Assert.Equal((EnbMouseDrag.Inactive, count + (over ? 1 : 0)), (drag.State10, Bar(window).GadgetCount));
        }
        EnbInventoryWindowTests.PutUnderMouse(s.World, null);
        var made = Bar(window).GetGadget(count);
        Assert.Equal((used[1], last), (made.GetSlot(), AbilityOf(made)));
        Assert.Contains(NameOf(last), s.Disk.Text);
        // Let go on another slot than it was taken from: reported.
        Tell(window, slot, Left, false);
        Tell(window, window.GetGadget(0)!, LeftUp, true);
        Assert.Equal([$"{0xF2}"], s.Rig.Said);
        s.Rig.Said.Clear();
        drag.Cancel();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsSlotsAreSkills() => On((s, window, used) =>
    {
        Assert.True(window.HasSkills94);
        Assert.Equal(0, window.FlagsB8 & 8);
        for (int i = 0; i < 2; i++)
        {
            var gadget = window.GetGadget(i)!;
            Assert.Equal((used[i], EnbSkillRender.InSkillList), (gadget.GetSlot(), ((EnbSkillRender)gadget.Render64!).Place38));
        }
        // An ability that is used, and a level that is enough for it.
        var abilities = EnbSkillAbilities.OfSkill(used[0]).Abilities.ToArray();
        int least = (int)abilities.Where(a => a.IsActivated1C).Min(a => a.MinLevel18);
        Assert.True(window.CanHaveShortcut9C(used[0], true));
        EnbItemsTestWorld.Set(&Skill(s.World, used[0])->Level, least - 1);
        Assert.False(window.CanHaveShortcut9C(used[0], true));
        EnbItemsTestWorld.Set(&Skill(s.World, used[0])->Level, least);
        Assert.True(window.CanHaveShortcut9C(used[0], true));
        // Each skill at each level.
        for (int i = 0; i < EnbSkillNames.Count; i++)
        {
            var all = EnbSkillAbilities.OfSkill(i).Abilities.ToArray();
            for (int level = 0; level <= 9; level++)
            {
                EnbItemsTestWorld.Set(&Skill(s.World, i)->Level, level);
                Assert.Equal((i, level, all.Any(a => a.IsActivated1C && a.MinLevel18 <= level)), (i, level, window.CanHaveShortcut9C(i, true)));
            }
        }
        int passive = Enumerable.Range(0, EnbSkillNames.Count).First(i => EnbSkillAbilities.OfSkill(i).ActivatedCount10 == 0);
        EnbItemsTestWorld.Set(&Skill(s.World, passive)->Level, 9);
        Assert.False(window.CanHaveShortcut9C(passive, true));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItLeavesNothingBehindAndAFrameMakesNoGarbage() => On((s, window, used) =>
    {
        var bar = Bar(window).GetGadget(0);
        void Round(int i)
        {
            Tell(window, bar, RightUp | InBar, true);
            Step(s, (EnbSkillInfoWindow)window.Info9C!);
            if (i % 2 == 0) window.Info9C!.OnAction(1 + i % 3);
            else Tell(window, bar, RightUp | InBar, true);
            // One of its own, freed with its rows, and one that is about a slot still.
            var other = new EnbSkillInfoWindow(s.World, window.Skills);
            Assert.NotNull(EnbInterfaceLayoutMap.Instance!.Files.Find("fc_skillinfo.ini"));
            Assert.True(other.SetSlot(bar));
            Assert.True(other.Show(s.View, bar.GetSlot(), true, false));
            Assert.True(other.RowCount > 1);
            other.SetView(null, false);
            Assert.Null(other.SlotB0);
            Assert.True(other.SetSlot(bar));
            other.Release();
            Assert.Equal(EnbSkillRender.InShortcutBar, ((EnbSkillRender)bar.Render64!).Place38);
            s.World.Triggers.Clear();
        }
        uint Used() => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        var (render, second, bar1) = ((EnbSkillRender)bar.Render64!, (EnbSkillRender)Bar(window).GetGadget(1).Render64!, Bar(window).GetGadget(1));
        var picture = info0().Item1;
        (EnbTextureClass, int) info0()
        {
            var colour = Vector3.One;
            var texture = EnbSkillAbilities.GetIcon(render.Ability34, ref colour)!;
            texture.ReleaseRef();
            return (texture, texture.RefCount);
        }
        Round(0);
        Round(1);
        var listed = (EnbSkillRender)window.GetGadget(0)!.Render64!;
        int held = listed.RefCount;
        var counts = (render.RefCount, second.RefCount, picture.RefCount);
        for (int i = 0; i < 24; i++)
        {
            Round(i);
            var other = (EnbSkillInfoWindow)window.Info9C!;
            Assert.True(other.SetSlot(bar) && other.SetSlot(bar1));
            Assert.False(other.SetSlot(window.GetGadget(0)));
            render.Place38 = second.Place38 = EnbSkillRender.InShortcutBar; // retail leaves them as they were
            other.SetSlot(null);
        }
        render.SetAbility(render.Ability34, true);
        Assert.Equal((counts.Item1, counts.Item2, held), (render.RefCount, second.RefCount, listed.RefCount));
        Assert.InRange(picture.RefCount - counts.Item3, -4, 4);
        var before = (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, s.View.Gadgets2C!.GroupCount);
        for (int i = 0; i < 48; i++) Round(i);
        Assert.Equal(before, (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, s.View.Gadgets2C.GroupCount));
        Tell(window, bar, RightUp | InBar, true);
        bar.Flags2C |= 4;
        for (int i = 0; i < 20; i++) Step(s, (EnbSkillInfoWindow)window.Info9C!);
        EnbAllocations.None(300, () => Step(s, (EnbSkillInfoWindow)window.Info9C!));
        window.Info9C!.Close();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsLayoutGoesWithTheLastOne() => EnbShortcutBarTests.On(s =>
    {
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fc_skillinfo.ini"));
        var (one, two) = (new EnbSkillInfoWindow(s.World, null), new EnbSkillInfoWindow(s.World, null));
        Assert.NotNull(EnbInterfaceLayoutMap.Instance.Files.Find("fc_skillinfo.ini"));
        one.Release();
        Assert.NotNull(EnbInterfaceLayoutMap.Instance.Files.Find("fc_skillinfo.ini"));
        two.Release();
        Assert.Null(EnbInterfaceLayoutMap.Instance.Files.Find("fc_skillinfo.ini"));
    });
}
