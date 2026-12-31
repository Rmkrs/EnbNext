using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The windows of the character, the skills, the missions, the factions, the jobs and the talk together: who makes them, and what one hands to another.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbCharacterInterfaceTests
{
    /// <summary>What the interfaces of the sclient leave to these windows is answered by the real ones, and by no default.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientGivesTheRealWindows() => EnbSkillPageTests.On(t =>
    {
        var client = new EnbSClient();
        IEnbInterfaceClient asked = client;
        var window = asked.MakeCharacterWindow();
        Assert.IsType<EnbCharacterWindow>(window);
        Assert.IsAssignableFrom<IEnbCharacterWindow>(window);
        window!.Release();
        var dialog = asked.MakeRescueDialog();
        Assert.IsType<EnbAvatarDialog>(dialog);
        dialog!.Release();
        var model = t.Rig.Assets.CreateRenderObj("TSI14A")!;
        var owner = new EnbPlayerWindows(client);
        var bars = asked.MakeExperienceBars(model, owner);
        Assert.IsType<EnbExperienceBars>(bars);
        bars!.Destroy();
        owner.Release();
        model.ReleaseRef();
        var skills = new EnbSkillData(t.World);
        var info = EnbSlotRenders.MakeExamination(t.World, skills);
        Assert.IsType<EnbSkillInfoWindow>(info);
        info!.Release();
        skills.ReleaseRef();
        client.Destroy();
        t.Rig.Said.Clear();
    });

    private static void Tell(EnbSkillWindow window, EnbSlotGadget gadget, uint events, bool up)
    {
        var e = new EnbInputEvent { Flags = (ushort)(up ? 0x1000 : 0) };
        ((IEnbSlotListener)window).OnSlotEvent(gadget, ref e, events);
    }

    /// <summary>From the page of the skills into the bar of the main view, and used there: the server hears of that ability, once.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnAbilityGoesFromThePageIntoTheBar() => EnbSkillPageTests.On(t =>
    {
        var page = t.Page;
        page.Open();
        t.Frame();
        page.Step();
        int at = Enumerable.Range(0, 5).First(i => page.List[i].Large10D);
        var skill = page.List[at];
        // One he can use now; its slot tells the page of a press, that of one he cannot use does not.
        var slot = skill.Slots.ToArray().First(s => s.Tells68);
        int ability = ((EnbSkillRender)slot.Render64!).Ability34;
        Assert.Equal((skill.Skill6C, false), (slot.GetSlot(), slot.Object30!.IsHidden()));
        var bar = (EnbSlotShortcuts)page.Shortcuts84!;
        int before = bar.GadgetCount;
        Tell(page, slot, 1, false);
        page.DragA0!.Step(0.9f, 0.9f);
        EnbInventoryWindowTests.PutUnderMouse(t.World, t.S.Bars.BarsAC[1].Places10[2]);
        Tell(page, slot, 4, true);
        EnbInventoryWindowTests.PutUnderMouse(t.World, null);
        Assert.Equal(before + 1, bar.GadgetCount);
        var made = bar.GetGadget(before);
        Assert.Equal((skill.Skill6C, ability), (made.GetSlot(), ((EnbSkillRender)made.Render64!).Ability34));
        Assert.Empty(t.World.AbilitiesUsed);
        page.Close();
        Tell(page, made, 1 | 0x1000, false);
        Tell(page, made, 4 | 0x1000, true);
        Assert.Equal([ability], t.World.AbilitiesUsed);
        Assert.Empty(t.World.SkillsTrained);
        t.Rig.Said.Clear();
    });

    /// <summary>The models that the windows of these files name are installed, so that none of them stays away without a word.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheirModelsAreInstalled() => Rig.With(rig =>
    {
        foreach (string name in new[] { "TSI12A", "TSI12B", "TSI12C", "TSI15A", "TSI22A", "tsi23a", "tsi30a", "TSI30B", "JNEWS00", "TLI00A", "TLI02A", "tsi01a_right", "tsi01a_circle" })
        {
            var model = rig.Assets.CreateRenderObj(name);
            Assert.True(model is not null, name);
            model!.ReleaseRef();
        }
        foreach (string file in new[] { "fa_att.ini", "fa_tsi12c.ini", "fa_cinfo.ini", "fa_tsi30a.ini", "fa_TSI22A.ini", "cfaction_t.ini" })
        {
            using var ini = new EnbIniClass();
            Assert.True(ini.LoadFile(rig.Files, file), file);
        }
    });
}
