using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The page of the skills (ui_attrb_skills.cpp) with the player's sheet over it and what a skill brings beside it, on the installed models TSI12A, TSI12B and TSI12C with the installed skills, texts and styles. The client has the page with the
/// window of the character (16b), whose tests make it the client's way; here the Stage does what 005738B0 and 00573C70 do for it: it makes, loads and puts it into the view.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSkillPageTests
{
    private static EnbSkillAuxData* Skill(EnbItemsTestWorld world, int skill) => (EnbSkillAuxData*)world.Rpg->Skills.Begin[skill];

    internal sealed class Stage(EnbShortcutBarTests.Stage s)
    {
        public readonly EnbShortcutBarTests.Stage S = s;
        public EnbItemsTestWorld World => S.World;
        public Rig Rig => S.Rig;
        public EnbSkillPage Page = null!;
        public EnbClientAvatarObject Person = null!;

        public void Make()
        {
            Page = new EnbSkillPage(World);
            var page = Page;
            World.MakeShortcuts = section => new EnbSlotShortcuts(page, Encoding.ASCII.GetBytes(section), World);
            Page.Load();
            Page.SetView(S.View, false);
        }

        public void Free()
        {
            Page.SetView(null, false);
            Page.Release();
        }

        public void Frame(uint milliseconds = 20)
        {
            Rig.Pass(milliseconds);
            World.Now += milliseconds;
            S.View.UpdateView();
        }

        public void Known() => World.Tree->Property.Vt->NormalizeUpdatedState(&World.Tree->Property);

        /// <summary>He can have these skills, each at that level.</summary>
        public void Give(params (int Skill, int Level)[] skills)
        {
            for (int i = 0; i < EnbSkillNames.Count; i++) Say(i, 0, 0);
            foreach (var (skill, level) in skills) Say(skill, 2, level);
            EnbItemsTestWorld.Set(&World.Rpg->SkillPoints, 7);
        }

        public void Say(int skill, uint can, int level, uint needs = 0, uint much = 0, uint costs = 0, int quest = 99)
        {
            EnbItemsTestWorld.Set(&Skill(World, skill)->Availability, new EnbSkillAvailability { Value0 = can, Value4 = needs, Value8 = much, ValueC = costs });
            EnbItemsTestWorld.Set(&Skill(World, skill)->Level, level);
            EnbItemsTestWorld.Set(&Skill(World, skill)->MaxSkillLevels, 9);
            EnbItemsTestWorld.Set(&Skill(World, skill)->QuestOnlyLevels, quest);
        }

        /// <summary>Which skill of the list stands in which of the ten places; "*" with its abilities, "!" chosen.</summary>
        public string Places()
        {
            var places = new List<string>();
            for (int i = 0; i < Page.List.Length; i++)
            {
                var skill = Page.List[i];
                if (skill.Model70.GetContainer() is not { } list) continue;
                Assert.Same(Page.ModelBC, list);
                string bone = list.GetBoneName(list.GetSubObjectBoneIndex(skill.Model70))!;
                Assert.StartsWith("FILL_BONE", bone, StringComparison.OrdinalIgnoreCase);
                bool chosen = EnbRenderObjFunctions.GetTexture(skill.Object30, 0)!.Name.ToString().Equals("I_BLANK_SEL.tga", StringComparison.OrdinalIgnoreCase);
                places.Add($"{int.Parse(bone[9..])}:{i}{(skill.Large10D ? "*" : "")}{(chosen ? "!" : "")}");
            }
            return string.Join(" ", places);
        }

        public string Text(EnbRenderObjClass? model, string name) => Rig.TextOf(EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), model)).TrimEnd();
        public string Lines(string name)
        {
            var set = EnbAttachedTexts.Instance!.Peek(Page.DetailsFC!.Mesh84.Model1C)!;
            var lines = new List<string>();
            while (set.Find(Encoding.ASCII.GetBytes($"{name}_{lines.Count}\0")) is { } line) lines.Add(Rig.TextOf(line).Trim());
            return string.Join(" ", lines).Trim();
        }
        public string Sheet(string name) => Text(Page.SheetC0!.Model88, name);
        public string Details(string name) => Text(Page.DetailsFC!.Mesh84.Model1C, name);
        public bool IsThere(string name) => !EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), Page.DetailsFC!.Mesh84.Model1C).IsHidden();

        /// <summary>A press and its end on a gadget, as the view hands them on.</summary>
        public void Click(EnbGadget gadget)
        {
            Tell(gadget, false);
            Tell(gadget, true);
        }

        // RunInput gives the event to the gadget that is on and under the mouse, and the view hands on what comes of it.
        public void Tell(EnbGadget gadget, bool up)
        {
            var e = new EnbInputEvent { Key = 1, Flags = (ushort)(up ? 0x1000 : 0) };
            if (gadget.IsEnabled()) gadget.HandleInput(ref e, 0f, 0f, up ? 4u : 1u);
            S.View.Dispatcher04.Dispatch(in e);
        }
    }

    internal static void On(Action<Stage> body, int race = 0, int profession = 0, bool make = true) => EnbShortcutBarTests.On(s =>
    {
        var (personalities, tutorial, definitions) = (EnbPersonalityManager.Current, EnbTutorialManager.Current, new EnbReadFiles());
        EnbReadFiles.Looks = null;
        EnbTutorialManager.SetCurrent(new EnbTutorialManager(s.Rig.Files));
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(s.Rig.Files));
        var stage = new Stage(s);
        s.World.Gadgets1278 = s.View.Gadgets2C;
        s.World.PlayerId112C = 7;
        s.World.Player ??= s.World.Ship;
        stage.Person = Person(race, profession, "Jenna");
        s.World.People[7] = stage.Person;
        EnbItemsTestWorld.Set(&s.World.Rpg->SkillPowerupAbilityNumber, -1);
        var (p, a) = (Passive(8), Active(2));
        stage.Give((p[0], 1), (a[0], 9), (p[1], 0), (p[2], 3), (a[1], 0), (p[3], 2), (p[4], 2), (p[5], 2), (p[6], 2), (p[7], 2));
        s.Bars.Open();
        if (make) stage.Make();
        s.Rig.Said.Clear();
        s.Sounds.Clear();
        try { body(stage); }
        finally
        {
            if (make) stage.Free();
            s.World.People.Clear();
            stage.Person.ReleaseRef();
            s.World.MakeShortcuts = null;
            (EnbPersonalityManager.Current, EnbTutorialManager.Current) = (personalities, tutorial);
            definitions.Dispose();
        }
    });

    internal static EnbClientAvatarObject Person(int race, int profession, string name)
    {
        var looks = EnbClientAvatarData.CreateDefault(race, profession, 0);
        SetName(looks, name);
        return new EnbClientAvatarObject(looks, 1, 1, null);
    }

    // Where EnbClientAvatarData.FullName reads the first name; found by trying, so that the test does not know its layout.
    private static void SetName(EnbClientAvatarData looks, string name)
    {
        byte* text = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
        for (int at = 0; at + name.Length < 0xFC; at++)
        {
            byte old = looks.Bytes[at];
            looks.Bytes[at] = (byte)'~';
            EnbClientAvatarData.FullName(looks, text);
            looks.Bytes[at] = old;
            if (*text != (byte)'~') continue;
            looks.Bytes.AsSpan(at, EnbClientAvatarData.NameSize).Clear();
            Encoding.ASCII.GetBytes(name).CopyTo(looks.Bytes, at);
            return;
        }
    }

    private static int[] Passive(int count) => [.. Enumerable.Range(0, EnbSkillNames.Count).Where(i => EnbSkillAbilities.OfSkill(i).ActivatedCount10 == 0).Take(count)];
    private static int[] Active(int count) => [.. Enumerable.Range(0, EnbSkillNames.Count).Where(i => EnbSkillAbilities.OfSkill(i).Abilities.ToArray().Any(a => a.IsActivated1C && a.MinLevel18 <= (uint)EnbSkillNames.GetMostLevel(i, 0))).Take(count)];

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPartsAreThoseOfTheInstalledModels() => On(t =>
    {
        var page = t.Page;
        var (list, sheet, details) = (page.ModelBC!, page.SheetC0!.Model88!, page.DetailsFC!.Mesh84.Model1C!);
        Assert.Equal(("TSI12B", "TSI12A", "TSI12C"), (list.GetName()!.ToUpperInvariant(), sheet.GetName()!.ToUpperInvariant(), details.GetName()!.ToUpperInvariant()));
        foreach (var (model, name) in new[] { (list, "MINUS"), (list, "PLUS_00"), (list, "new_frame"), (sheet, "PICTURE"), (details, "EXIT"), (details, "UPGRADE") })
        {
            var part = model.GetSubObjectByName(name);
            Assert.True(part is not null, name);
            part!.ReleaseRef();
        }
        foreach (var (button, model, name) in new[] { (page.DetailsFC.ExitB8!, details, "EXIT"), (page.DetailsFC.TrainB4!, details, "UPGRADE"), (page.PlusDC!, list, "PLUS_00"), (page.MinusE0!, list, "MINUS") })
        {
            var part = model.GetSubObjectByName(name)!;
            Assert.Same(part, button.Object30);
            part.ReleaseRef();
        }
        // The back of the page is the frame, which it holds.
        var bare = t.Rig.Assets.CreateRenderObj("TSI12B")!;
        var (mine, its) = (list.GetSubObjectByName("new_frame")!, bare.GetSubObjectByName("new_frame")!);
        Assert.Equal(its.RefCount + 1, mine.RefCount);
        mine.ReleaseRef();
        its.ReleaseRef();
        bare.ReleaseRef();
        Assert.True(list.GetBoneIndex("CHAR_ATTRIB") > 0);
        for (int i = 0; i < 10; i++) Assert.True(list.GetBoneIndex($"FILL_BONE{i:00}") > 0, $"{i}");
        foreach (string name in new[] { "CHARACTER_NAME_ATT", "CHARACTER_LEVEL_ATT", "CHARACTER_CLASS_NAME_ATT", "CHARACTER_RANK_ATT", "CHARACTER_CREDITS_ATT", "EXP_DEBT_ATT", "Combat_val", "Trade_val", "Exploration_val" })
            Assert.True(EnbAttachedTexts.Instance!.Peek(sheet)!.Find(Encoding.ASCII.GetBytes(name)) is not null, name);
        foreach (string name in new[] { "TITLE_ATT", "LVL_ATT", "NOT_ACQUIRED_ATT", "NEXT_LVL_ATT", "UPGRADE_BUTTON_ATT", "POINTS_AVAILABLE_ATT", "UPGRADE_REQUIRES_ATT", "UPGRADE_COSTS_ATT", "WRAP_SKILL_DESC_ATT", "WRAP_LEVEL_DETAIL_ATT", "WRAP_NEXT_LEVEL_DETAIL_ATT" })
            Assert.True(EnbAttachedTexts.Instance!.Peek(details)!.Find(Encoding.ASCII.GetBytes(name)) is not null, name);
        Assert.NotNull(EnbAttachedTexts.Instance!.Peek(list)!.Find("SKILL_VAL_ATT"u8));
        Assert.NotEqual(0, EnbGadget.TextOf(page.PlusDC!.GetTooltip()).Length);
        Assert.NotEqual(EnbGadget.TextOf(page.PlusDC.GetTooltip()).ToArray(), EnbGadget.TextOf(page.MinusE0!.GetTooltip()).ToArray());
        Assert.Equal((5u, 5u, 0x55u, 3u), (page.PlusDC.EventMask10, page.PlusDC.Looks60, page.DetailsFC.TrainB4!.EventMask10, page.DetailsFC.TrainB4.Looks60));
        Assert.Same(page, page.SheetC0.Local78);
        Assert.Same(page, page.DetailsFC.Local78);
        Assert.False(page.Open7C || page.SheetC0.Open7C || page.DetailsFC.Open7C);
        // Ten skills he can have, in their order, and a shortcut for what he can use.
        Assert.Equal(10, page.List.Length);
        Assert.Equal(Enumerable.Range(0, 10).Select(i => page.Skills.GetKey(i)), page.List.ToArray().Select(g => g.Skill6C));
        Assert.Empty(t.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheListGrowsAPlaceEachFrame() => On(t =>
    {
        var page = t.Page;
        // Which skills of the ten, in the order of their numbers, take two places.
        bool[] two = [.. page.List.ToArray().Select(g => g.Abilities110 != 0)];
        Assert.Equal(2, two.Count(x => x));
        string Expected(int first, int places, int chosen = -1)
        {
            var all = new List<string>();
            for (int place = 10 - places, at = first; place < 10 && at < 10; place++, at++)
            {
                all.Add($"{place}:{at}{(two[at] && place < 9 ? "*" : "")}{(at == chosen ? "!" : "")}");
                if (two[at]) place++;
            }
            return string.Join(" ", all);
        }
        int Double(int places)
        {
            int left = places, count = 0;
            for (int i = 9; i >= 0 && left > 0; i--)
            {
                if (two[i]) (count, left) = (count + 1, left - 1);
                left--;
            }
            return count;
        }
        void Works(bool plus, bool minus, bool large, bool small) => Assert.Equal((plus, minus, large, small), (page.PlusDC!.IsEnabled(), page.MinusE0!.IsEnabled(), page.LargeSliderD4!.IsEnabled(), page.SmallSliderD8!.IsEnabled()));

        page.Open();
        Assert.Equal((true, true, false, 5, 0, -1), (page.Open7C, page.SheetC0!.Open7C, page.DetailsFC!.Open7C, page.PlacesF0, page.FirstE8, page.ChosenEC));
        Works(true, false, false, true);
        Assert.Equal(Expected(0, 5), t.Places());
        Assert.Equal((Double(5), 10f + Double(5), 5f), (page.DoubleF8, page.SmallSliderD8!.Count_C0, page.SmallSliderD8.Seen_C8));
        Assert.Equal((7, "7"), (page.PointsF4, t.Text(page.ModelBC, "SKILL_VAL_ATT")));
        page.Open(); // once
        t.Frame();
        Assert.Equal(Expected(0, 5), t.Places());

        // The bar moves it.
        page.SmallSliderD8.SetValue(2f, false);
        t.Frame();
        Assert.Equal((2, Expected(2, 5)), (page.FirstE8, t.Places()));

        t.Click(page.PlusDC!);
        Assert.True(page.LargeE4);
        for (int places = 6; places <= 10; places++)
        {
            t.Frame();
            Assert.Equal((places, Expected(page.FirstE8, places), places < 10), (page.PlacesF0, t.Places(), page.SheetC0.Open7C));
            if (places < 10) Works(false, false, false, false);
        }
        Works(false, true, true, false);
        Assert.Equal((2f, 2), (page.LargeSliderD4!.Value_D4, page.FirstE8));
        Assert.Equal((Double(10), 10f + Double(10), 10f), (page.DoubleF8, page.LargeSliderD4.Count_C0, page.LargeSliderD4.Seen_C8));
        t.Frame();
        Assert.Equal(10, page.PlacesF0);
        page.LargeSliderD4.SetValue(1f, false);
        t.Frame();
        Assert.Equal(1, page.FirstE8);

        t.Click(page.MinusE0!);
        for (int places = 9; places >= 5; places--)
        {
            t.Frame();
            Assert.Equal((places, Expected(page.FirstE8, places), true), (page.PlacesF0, t.Places(), page.SheetC0.Open7C));
            if (places > 5) Works(false, false, false, false);
        }
        Works(true, false, false, true);
        Assert.Equal((1f, 1, Double(5)), (page.SmallSliderD8.Value_D4, page.FirstE8, page.DoubleF8));

        // Turned back on its way.
        page.OnAction(EnbSkillPage.PlusId);
        t.Frame();
        t.Frame();
        page.OnAction(EnbSkillPage.MinusId);
        t.Frame();
        Works(false, false, false, false);
        t.Frame();
        Works(true, false, false, true);
        Assert.Equal((5, true), (page.PlacesF0, page.SheetC0.Open7C));

        // It opens small again, and none chosen.
        page.OnAction(EnbSkillPage.PlusId);
        for (int i = 0; i < 6; i++) t.Frame();
        t.Click(page.List[3]);
        Assert.Equal((3, true), (page.ChosenEC, page.DetailsFC.Open7C));
        Assert.Contains(":3", t.Places().Split(' ').Single(x => x.EndsWith('!')));
        page.Close();
        Assert.False(page.Open7C || page.SheetC0.Open7C || page.DetailsFC.Open7C);
        page.Close();
        page.Open();
        Works(true, false, false, true);
        Assert.Equal((5, false, -1, true), (page.PlacesF0, page.LargeE4, page.ChosenEC, page.SheetC0.Open7C));
        Assert.DoesNotContain("!", t.Places());
        Assert.True(page.OnAction(EnbSkillPage.BackId));
        Assert.Empty(t.Rig.Said);
        page.Close();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AnUpdateShowsAtOnce() => On(t =>
    {
        var page = t.Page;
        page.Open();
        t.Known();
        t.Frame();
        int at = Enumerable.Range(0, 5).First(i => page.List[i].Large10D);
        var gadget = page.List[at];
        int skill = gadget.Skill6C;
        Assert.Equal(9, gadget.Level104);
        Assert.Contains(gadget.Slots.ToArray(), slot => slot.Tells68);
        Skill(t.World, skill)->Level.Value = 3; // which nothing has told
        t.Frame();
        Assert.Equal(9, gadget.Level104);
        EnbItemsTestWorld.Set(&Skill(t.World, skill)->Level, 0);
        t.Frame();
        Assert.Equal(0, gadget.Level104);
        t.Frame(); // the slots follow the level the gadget had when the list told of it
        Assert.DoesNotContain(gadget.Slots.ToArray(), slot => slot.Tells68);
        // The points; those that are not new are not asked.
        t.Known();
        EnbItemsTestWorld.Set(&t.World.Rpg->SkillPoints, 1234);
        t.Frame();
        Assert.Equal((1234, "1234"), (page.PointsF4, t.Text(page.ModelBC, "SKILL_VAL_ATT")));
        t.Known();
        t.World.Rpg->SkillPoints.Value = 5;
        t.Frame();
        Assert.Equal(1234, page.PointsF4);
        // With them what is shown of a skill.
        page.OnAction(EnbSkillPage.FirstSkillId + at);
        Assert.Equal("Skill points available: 5", t.Details("POINTS_AVAILABLE_ATT"));
        EnbItemsTestWorld.Set(&t.World.Rpg->SkillPoints, 6);
        t.Frame();
        Assert.Equal("Skill points available: 6", t.Details("POINTS_AVAILABLE_ATT"));
        page.DetailsFC!.OnAction(EnbSkillTrainingWindow.ExitId);
        EnbItemsTestWorld.Set(&t.World.Rpg->SkillPoints, 8);
        t.Frame();
        Assert.Equal((false, "Skill points available: 6"), (page.DetailsFC.Open7C, t.Details("POINTS_AVAILABLE_ATT")));
        Assert.Empty(t.Rig.Said);
        page.Close();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatASkillBringsIsSaid() => On(t =>
    {
        var page = t.Page;
        var details = page.DetailsFC!;
        page.Open();
        string NameOf(int skill) => Encoding.Latin1.GetString(EnbGadget.TextOf(EnbSkillNames.GetName(skill)));
        static string Flat(string text) => string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        string LevelText(int skill, int level) => Flat(Encoding.Latin1.GetString(EnbSkillNames.GetLevelText(skill, (uint)level)));
        string[] words = ["", "", "Improved", "Advanced", "Expert", "Super", "Ultra", "Master", "Extreme", "Awesome"];
        var colours = new Dictionary<string, Vector3> { ["Combat"] = new(0.5f, 1f, 0.5f), ["Trade"] = new(0.75f, 0.25f, 1f), ["Explore"] = new(0.2f, 0.5f, 1f) };
        var seen = new HashSet<string>();
        // Each skill there is, by what its category is.
        for (int skill = 0; skill < EnbSkillNames.Count; skill++)
        {
            byte* own = EnbSkillNames.GetCategory(skill);
            string category = own == null ? "" : Encoding.Latin1.GetString(EnbGadget.TextOf(own));
            int level = skill % 10;
            t.Say(skill, 2, level, 0, 0, 3);
            details.Show(page.Skills, skill, 0);
            var title = EnbAttachedTexts.Instance!.Get("TITLE_ATT\0"u8, details.Mesh84.Model1C);
            bool known = colours.TryGetValue(category, out var colour);
            if (!known) colour = new Vector3(0f, 1f, 1f);
            seen.Add(known ? category : "");
            Assert.Equal((skill, known ? $"{words[level]} {NameOf(skill)}" : $"{NameOf(skill)} Level {level}"), (details.SkillAC, Rig.TextOf(title).TrimEnd()));
            Assert.Equal(new Vector4(colour, title.Colour494.W), title.Colour494);
            Assert.Equal(title.Colour494, title.Colour4A4);
            byte* about = EnbSkillNames.GetDescription(skill);
            Assert.Equal(Flat(about == null ? "" : Encoding.Latin1.GetString(EnbGadget.TextOf(about))), Flat(t.Lines("WRAP_SKILL_DESC_ATT")));
            Assert.Equal((level == 0, level != 0), (t.IsThere("NOT_ACQUIRED_ATT"), t.IsThere("LVL_ATT")));
            Assert.Equal(level == 0 ? Flat(Encoding.Latin1.GetString(EnbSkillNames.GetTrainer(skill, 0))) : LevelText(skill, level), Flat(t.Lines("WRAP_LEVEL_DETAIL_ATT")));
            Assert.Equal(LevelText(skill, level + 1), Flat(t.Lines("WRAP_NEXT_LEVEL_DETAIL_ATT")));
        }
        Assert.Superset(new HashSet<string> { "Combat", "Trade", "Explore" }, seen);

        // What is missing, and what can be done: the first number, the bits of the second, how much, the costs, the level and from where on only a mission gives one.
        int one = page.List[0].Skill6C;
        EnbAnalyzeWindowTests.SetText(&Skill(t.World, one)->Affiliations, "Terran Enforcers");
        void Check(uint can, uint needs, int level, int quest, bool trains, string missing, string costs)
        {
            t.Say(one, can, level, needs, 12, 4, quest);
            details.Show(page.Skills, one, 0);
            Assert.Equal((trains, !trains, trains, !trains), (details.TrainB4!.IsEnabled(), details.TrainB4!.Object30!.IsHidden(), t.IsThere("UPGRADE_BUTTON_ATT"), t.IsThere("UPGRADE_REQUIRES_ATT")));
            Assert.Equal((missing, costs), (t.Details("UPGRADE_REQUIRES_ATT"), t.Details("UPGRADE_COSTS_ATT")));
        }
        const string Costs = "Upgrade costs 4 skill points";
        Check(4, 0, 1, 9, true, "", Costs);
        Check(2, 0, 1, 2, true, "", Costs);
        Check(3, 0, 1, 9, false, "", "");
        Check(4, 0, 2, 2, false, "", "");
        Check(4, 0, 3, 2, false, "", "");
        Check(4, 0, 0, 0, false, "", "");
        Check(4, 1, 1, 9, false, "Upgrade requires level 12", Costs);
        Check(4, 2, 1, 9, false, "Insufficient skill points", Costs);
        Check(4, 4, 1, 9, false, "", Costs);
        Check(4, 8, 1, 9, false, "Requires combat level 12", Costs);
        Check(4, 0x10, 1, 9, false, "Requires trade level 12", Costs);
        Check(4, 0x20, 1, 9, false, "Requires explore level 12", Costs);
        Check(4, 0x80, 1, 9, false, "Terran Enforcers Only.", Costs);
        Check(4, 0xBF, 1, 9, false, "Terran Enforcers Only.", Costs);
        Check(4, 0x3F, 1, 9, false, "Upgrade requires level 12", Costs);
        Check(4, 0x3E, 1, 9, false, "Requires combat level 12", Costs);
        Check(4, 0x36, 1, 9, false, "Requires trade level 12", Costs);
        Check(4, 0x26, 1, 9, false, "Requires explore level 12", Costs);
        Check(3, 0x3F, 1, 9, false, "", "");
        Check(3, 0x80, 1, 9, false, "Terran Enforcers Only.", "");
        Check(4, 0x40, 9, 99, false, "Maximum Level Attained", "");
        Assert.Equal("You have already attained the maximum level for this skill.", Flat(t.Lines("WRAP_NEXT_LEVEL_DETAIL_ATT")));
        Check(4, 0xFF, 9, 99, false, "Maximum Level Attained", "");
        // A long text is cut, with an end.
        EnbAnalyzeWindowTests.SetText(&Skill(t.World, one)->Affiliations, new string('x', 200));
        Check(4, 0x80, 1, 9, false, new string('x', 63), Costs);
        Assert.Empty(t.Rig.Said);

        // It can be moved nowhere, and what is no button of it is not its.
        Assert.False(details.OnAction(EnbSkillTrainingWindow.BackId));
        t.S.Sounds.Clear();
        t.Click(details.ExitB8!);
        Assert.Equal((false, "Roll_Select02b.wav"), (details.Open7C, string.Join(",", t.S.Sounds)));
        page.Close();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ASkillIsTrainedOnceForAClick() => On(t =>
    {
        var page = t.Page;
        var details = page.DetailsFC!;
        page.Open();
        t.Frame();
        // Looking at a skill, moving the list and closing it say nothing to the server.
        for (int i = 0; i < 10; i++)
        {
            t.Say(page.List[i].Skill6C, 4, 1, 0, 0, 2);
            t.S.Sounds.Clear();
            page.OnAction(EnbSkillPage.FirstSkillId + i);
            Assert.Equal((i, page.List[i].Skill6C, true, "fontclick.wav"), (page.ChosenEC, details.SkillAC, details.Open7C, string.Join(",", t.S.Sounds)));
            t.Frame();
        }
        t.Click(details.ExitB8!);
        page.OnAction(EnbSkillPage.PlusId);
        for (int i = 0; i < 8; i++) t.Frame();
        page.OnAction(EnbSkillPage.MinusId);
        for (int i = 0; i < 8; i++) t.Frame();
        page.Close();
        page.Open();
        Assert.Empty(t.World.SkillsTrained);

        // One that cannot be learned has no button.
        int skill = page.List[1].Skill6C;
        t.Say(skill, 4, 1, 2);
        page.OnAction(EnbSkillPage.FirstSkillId + 1);
        t.Click(details.TrainB4!);
        Assert.Empty(t.World.SkillsTrained);
        t.Say(skill, 4, 1);
        page.OnAction(EnbSkillPage.FirstSkillId + 1);
        t.S.Sounds.Clear();
        // The press sends one; its end does not, whatever the frames after it do.
        t.Tell(details.TrainB4!, false);
        Assert.Equal([skill], t.World.SkillsTrained);
        t.Tell(details.TrainB4!, true);
        for (int i = 0; i < 10; i++) t.Frame();
        Assert.Equal([skill], t.World.SkillsTrained);
        Assert.Equal("skill_train_1.wav", string.Join(",", t.S.Sounds));
        // The server's answer: the next level, with fewer points.
        EnbItemsTestWorld.Set(&t.World.Rpg->SkillPoints, 5);
        t.Say(skill, 4, 2, 2);
        t.Frame();
        Assert.False(details.TrainB4!.IsEnabled());
        Assert.Equal("Insufficient skill points", t.Details("UPGRADE_REQUIRES_ATT"));
        t.Click(details.TrainB4!);
        Assert.Equal([skill], t.World.SkillsTrained);
        Assert.Empty(t.Rig.Said);
        page.Close();
    });

    private static void SetMoney(EnbItemsTestWorld world, ulong value)
    {
        var money = &((EnbLocalPlayerAuxData*)world.Tree)->Money;
        money->Value = value;
        money->Property.Vt->FinalizeIncomingUpdate(&money->Property, &money->Property);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSheetSaysWhoHeIs() => On(t =>
    {
        var page = t.Page;
        var sheet = page.SheetC0!;
        var player = (EnbLocalPlayerAuxData*)t.World.Tree;
        EnbItemsTestWorld.Set(&t.World.Rpg->CombatLevel, 12);
        EnbItemsTestWorld.Set(&t.World.Rpg->TradeLevel, 30);
        SetMoney(t.World, 1234567);
        var ship = (EnbShipAuxData*)t.World.GetPlayerObject()!.AuxDataTree;
        EnbAnalyzeWindowTests.SetText(&ship->Rank, "Consul");
        player->RPGInfo.ExploreLevel.Property.State = 0; // the server has not told of it yet
        page.Open();
        Assert.Equal(("Jenna", "Terran Enforcer", "Consul"), (t.Sheet("CHARACTER_NAME_ATT"), t.Sheet("CHARACTER_CLASS_NAME_ATT"), t.Sheet("CHARACTER_RANK_ATT")));
        Assert.Equal(("12", "30", "-1", "Level: 42"), (t.Sheet("Combat_val"), t.Sheet("Trade_val"), t.Sheet("Exploration_val"), t.Sheet("CHARACTER_LEVEL_ATT")));
        Assert.Equal(("Credits: 1,234,567", ""), (t.Sheet("CHARACTER_CREDITS_ATT"), t.Sheet("EXP_DEBT_ATT")));
        // It stands on the list, and his picture comes with the first frame, from near.
        Assert.Same(page.ModelBC, sheet.Model88!.GetContainer());
        Assert.Null(sheet.PictureA8!.Person2C);
        t.Frame();
        Assert.Equal((t.Person, true), (sheet.PictureA8.Person2C, sheet.PictureA8.Near38));
        t.Rig.Said.Clear(); // what the person says about its own parts here is not the window's
        t.Known();
        t.World.GetPlayerObject()!.NormalizeAuxData();

        // What changes is said, one by one; what does not is not looked at.
        t.World.Rpg->CombatLevel.Value = 13;
        t.Frame();
        Assert.Equal(("12", "Level: 42"), (t.Sheet("Combat_val"), t.Sheet("CHARACTER_LEVEL_ATT")));
        EnbItemsTestWorld.Set(&t.World.Rpg->ExploreLevel, 5);
        t.Frame();
        Assert.Equal(("12", "30", "5", "Level: 48"), (t.Sheet("Combat_val"), t.Sheet("Trade_val"), t.Sheet("Exploration_val"), t.Sheet("CHARACTER_LEVEL_ATT")));
        t.Known();
        EnbItemsTestWorld.Set(&t.World.Rpg->CombatLevel, 14);
        EnbItemsTestWorld.Set(&t.World.Rpg->TradeLevel, 31);
        EnbItemsTestWorld.Set(&player->XPDebt, 250);
        SetMoney(t.World, 9);
        EnbAnalyzeWindowTests.SetText(&ship->Rank, "Praetor");
        t.Frame();
        Assert.Equal(("14", "31", "Level: 50"), (t.Sheet("Combat_val"), t.Sheet("Trade_val"), t.Sheet("CHARACTER_LEVEL_ATT")));
        Assert.Equal(("Credits: 9", "XP Debt: 250", "Praetor"), (t.Sheet("CHARACTER_CREDITS_ATT"), t.Sheet("EXP_DEBT_ATT"), t.Sheet("CHARACTER_RANK_ATT")));
        t.Known();
        t.World.GetPlayerObject()!.NormalizeAuxData();
        player->Money.Value = 77;
        player->XPDebt.Value = 77;
        t.Frame();
        Assert.Equal(("Credits: 9", "XP Debt: 250", "Praetor"), (t.Sheet("CHARACTER_CREDITS_ATT"), t.Sheet("EXP_DEBT_ATT"), t.Sheet("CHARACTER_RANK_ATT")));
        EnbItemsTestWorld.Set(&player->XPDebt, 0);
        t.Frame();
        Assert.Equal("", t.Sheet("EXP_DEBT_ATT"));

        // In a station the room says when the picture moves.
        sheet.PictureA8.Leave();
        t.Frame();
        Assert.Same(t.Person, sheet.PictureA8.Person2C);
        sheet.PictureA8.Leave();
        t.World.IsStationShown = true;
        t.Frame();
        Assert.Null(sheet.PictureA8.Person2C);
        sheet.StepPicture();
        Assert.Same(t.Person, sheet.PictureA8.Person2C);
        t.World.IsStationShown = false;
        page.Close();
        Assert.Null(sheet.PictureA8.Person2C);
        Assert.Null(sheet.Model88.GetContainer());
        // Not before the first frame.
        page.Open();
        Assert.Equal("Praetor", t.Sheet("CHARACTER_RANK_ATT")); // known since long
        sheet.StepPicture();
        Assert.Null(sheet.PictureA8.Person2C);
        page.Close();
        t.Rig.Said.Clear();

        // Without a person, a rank and money.
        t.World.People.Clear();
        player->Money.Property.State = 0;
        ship->Rank.Property.State = 0;
        page.Open();
        Assert.Equal(("Not Found", "Terran Enforcer", "", "Credits: 0"), (t.Sheet("CHARACTER_NAME_ATT"), t.Sheet("CHARACTER_CLASS_NAME_ATT"), t.Sheet("CHARACTER_RANK_ATT"), t.Sheet("CHARACTER_CREDITS_ATT")));
        Assert.Equal([$"{0xED}"], t.Rig.Said);
        page.OnAction(EnbSkillPage.FirstSkillId); // nothing is shown of a skill then
        Assert.False(page.DetailsFC!.Open7C);
        page.Close();
        t.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void EachOfTheNineClassesHasItsName()
    {
        string[] expected = ["Terran Enforcer", "Terran Tradesman", "Terran Scout", "Jenquai Defender", "Jenquai Seeker", "Jenquai Explorer", "Progen Warrior", "Progen Privateer", "Progen Sentinel"];
        for (int i = 0; i < 9; i++)
        {
            int kind = i;
            On(t =>
            {
                t.Page.Open();
                Assert.Equal(expected[kind], t.Sheet("CHARACTER_CLASS_NAME_ATT"));
                t.Rig.Said.Clear();
                // Where he learns it is by his class.
                // One that not all of them learn in the same place.
                int at = Enumerable.Range(0, 10).First(k => EnbSkillNames.GetTrainer(t.Page.List[k].Skill6C, (uint)kind).Length > 0 && Enumerable.Range(0, 9).Any(o => !EnbSkillNames.GetTrainer(t.Page.List[k].Skill6C, (uint)o).SequenceEqual(EnbSkillNames.GetTrainer(t.Page.List[k].Skill6C, (uint)kind))));
                int skill = t.Page.List[at].Skill6C;
                t.Say(skill, 4, 0);
                t.Page.OnAction(EnbSkillPage.FirstSkillId + at);
                Assert.Equal(string.Join(" ", Encoding.Latin1.GetString(EnbSkillNames.GetTrainer(skill, (uint)kind)).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)), t.Lines("WRAP_LEVEL_DETAIL_ATT"));
                t.Page.Close();
                t.Rig.Said.Clear();
            }, kind / 3, kind % 3);
        }
    }

    // The middle of a part as the mouse has it.
    private static bool IsHit(EnbRenderObjectGadget gadget)
    {
        var box = gadget.Object30!.GetBoundingBox();
        return gadget.HitTest((box.Center.X + 320f) / 640f, (240f - box.Center.Y) / 480f);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPartsStandInItsViewAndGoWithIt() => On(t =>
    {
        t.Make();
        var page = t.Page;
        var (list, sheet) = (page.ModelBC!, page.SheetC0!.Model88!);
        list.AddRef();
        sheet.AddRef();
        Assert.Null(list.PeekScene());
        page.Open();
        Assert.Same(t.S.View.GetScene(), list.PeekScene());
        t.Frame();
        Assert.True(IsHit(page.List[0]) && IsHit(page.PlusDC!));
        Assert.False(page.List[9].HitTest(0.5f, 0.5f));
        // The two buttons, the two bars and the back, the skills and the slots of what they can do.
        int slots = page.List.ToArray().Sum(g => g.Slots.Length);
        Assert.True(slots > 0);
        Assert.Equal((5 + 10 + slots, slots), (page.Gadgets64.Count, page.GadgetCount));

        // Opened once more nothing is begun anew.
        page.OnAction(EnbSkillPage.FirstSkillId + 1);
        var first = page.List[0];
        page.Open();
        Assert.Equal(1, page.ChosenEC);
        // The skills are listed anew while it is open: it stays so, with as many.
        t.Rig.Said.Clear();
        page.Skills.Refresh();
        Assert.True(page.Open7C);
        Assert.DoesNotContain($"{0x1E6}", t.Rig.Said); // closed while its skills change
        Assert.NotSame(first, page.List[0]);
        Assert.Equal((10, 5 + 10 + slots, slots), (page.List.Length, page.Gadgets64.Count, page.GadgetCount));
        Assert.Equal(Enumerable.Range(0, 10).Select(i => page.Skills.GetKey(i)), page.List.ToArray().Select(g => g.Skill6C));
        Assert.DoesNotContain(page.List.ToArray(), g => g.Model70.GetContainer() is not null); // shown with the next change, as in retail
        page.OnAction(EnbSkillPage.MinusId);
        t.Frame();
        Assert.True(IsHit(page.List[0]));
        page.Close();
        first = page.List[0];
        page.Open();
        Assert.Same(first, page.List[0]);
        page.Close();
        page.SetView(null, false);
        page.Release();
        t.Rig.Said.Clear();
        Assert.Equal((1, 1), (list.RefCount, sheet.RefCount));
        list.ReleaseRef();
        sheet.ReleaseRef();
    }, make: false);

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsKnownSinceLongIsSaidWhenItOpens() => On(t =>
    {
        t.Known();
        t.World.GetPlayerObject()!.NormalizeAuxData();
        t.Make();
        var page = t.Page;
        // Each bar on its own bones, the large list's behind the small one's.
        Assert.NotEqual(0, page.ModelBC!.GetBoneIndex("slider_01_min"));
        Assert.Equal((page.ModelBC.GetBoneIndex("slider_01_min"), page.ModelBC.GetBoneIndex("slider_00_min")), (page.LargeSliderD4!.MinBone78, page.SmallSliderD8!.MinBone78));
        Assert.Equal(3, page.DetailsFC!.Gadgets64.Count); // the exit, the button and the back
        page.Open();
        Assert.Equal((7, "7"), (page.PointsF4, t.Text(page.ModelBC, "SKILL_VAL_ATT")));
        t.Frame();
        // The chosen one stays it when the list moves.
        page.OnAction(EnbSkillPage.FirstSkillId + 2);
        Assert.EndsWith("!", t.Places().Split(' ').Single(x => x.Contains(":2")));
        page.SmallSliderD8.SetValue(1f, false);
        t.Frame();
        Assert.Equal(1, page.FirstE8);
        Assert.EndsWith("!", t.Places().Split(' ').Single(x => x.Contains(":2")));
        Assert.Equal(1, t.Places().Count(c => c == '!'));
        page.Close();
        var (sheet, details, texts) = (page.SheetC0!, page.DetailsFC, EnbAttachedTexts.Instance!);
        var models = new EnbRenderObjClass[] { page.ModelBC, sheet.Model88!, details.Mesh84.Model1C! };
        foreach (var model in models) model.AddRef();
        t.Free();
        Assert.All(models, model => Assert.Equal((1, null), (model.RefCount, texts.Peek(model))));
        foreach (var model in models) model.ReleaseRef();
        Assert.Equal((null, null, null, null, null, null, null), (page.ModelBC, page.SheetC0, page.DetailsFC, page.PlusDC, page.MinusE0, page.LargeSliderD4, page.SmallSliderD8));
        Assert.Equal((null, null, null), (sheet.Model88, sheet.PictureA8, sheet.Bars8C));
        t.Rig.Said.Clear();
    }, make: false);

    /// <summary>With the list moved on, those that are shown follow an update, and the slots of the others wait until they are shown.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OnlyWhatIsShownFollowsAnUpdate() => On(t =>
    {
        var page = t.Page;
        page.Open();
        t.Frame();
        page.SmallSliderD8!.SetValue(5f, false);
        t.Frame();
        Assert.Equal(5, page.FirstE8);
        t.Known();
        var shown = page.List[6];
        Assert.True(shown.IsEnabled());
        EnbItemsTestWorld.Set(&Skill(t.World, shown.Skill6C)->Level, 4);
        t.Frame();
        Assert.Equal(4, shown.Level104);
        // One that can do something and is not in the list now.
        int at = Enumerable.Range(0, 10).First(i => page.List[i].Slots.Length > 0 && !page.List[i].IsEnabled());
        var hidden = page.List[at];
        string Tells() => string.Concat(hidden.Slots.ToArray().Select(slot => slot.Tells68 ? 'x' : '-'));
        string before = Tells();
        t.Known();
        int level = Skill(t.World, hidden.Skill6C)->Level.Value;
        EnbItemsTestWorld.Set(&Skill(t.World, hidden.Skill6C)->Level, level == 0 ? 9 : 0);
        t.Frame();
        t.Frame();
        Assert.Equal(before, Tells());
        page.SmallSliderD8.SetValue(0f, false);
        t.Frame();
        page.Close();
        t.Rig.Said.Clear();
    });

    /// <summary>Who alone can have a skill is a text of the tree; something else there is asserted and is nobody.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoCanHaveASkillIsAText() => On(t =>
    {
        int skill = t.Page.List[0].Skill6C;
        var affiliations = &Skill(t.World, skill)->Affiliations;
        EnbAnalyzeWindowTests.SetText(affiliations, "Enforcers");
        ref var peek = ref t.Page.Skills.Skills50;
        Assert.Equal("Enforcers", Encoding.ASCII.GetString(EnbGadget.TextOf(peek.GetAffiliations(skill))));
        Assert.Equal(0u, peek.GetAvailability(skill).Value4);
        Assert.NotEqual(EnbPeekState.None, peek.State5C);
        t.Rig.Said.Clear();
        var tag = affiliations->Property.TypeTag;
        affiliations->Property.TypeTag = (byte*)tag + 1;
        Assert.True(peek.GetAffiliations(skill) == null);
        affiliations->Property.TypeTag = tag;
        Assert.Equal((EnbPeekState.None, $"{0x9C}"), (peek.State5C, string.Join(" ", t.Rig.Said)));
        t.Rig.Said.Clear();
    });

    /// <summary>The fourth race has a name, and no class (chartemplate.cpp says so).</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheFourthRaceHasNoClass() => On(t =>
    {
        t.Person.AvatarData.Bytes[0x10] = 3;
        t.Page.Open();
        Assert.Equal("Vrix", t.Sheet("CHARACTER_CLASS_NAME_ATT"));
        Assert.Contains($"{0x55}", t.Rig.Said);
        t.Page.Close();
        t.Person.AvatarData.Bytes[0x10] = 0;
        t.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void SkillsThatComeLateAreListedWhenItOpens() => On(t =>
    {
        t.Give();
        t.Make();
        var page = t.Page;
        Assert.Equal(0, page.List.Length);
        // The last ones all take two places.
        int[] active = Active(EnbSkillNames.Count), used = [.. active.TakeLast(5)];
        int[] passive = [.. Enumerable.Range(0, used[0]).Where(i => EnbSkillAbilities.OfSkill(i).ActivatedCount10 == 0).Take(3)];
        t.Give([.. passive.Concat(used).Select(i => (i, 9))]);
        page.Open();
        int few = passive.Length;
        Assert.True(few > 0);
        Assert.Equal(few + 5, page.List.Length);
        Assert.All(page.List[few..].ToArray(), g => Assert.NotEqual(0, g.Abilities110));
        Assert.Equal((3, few + 8f), (page.DoubleF8, page.SmallSliderD8!.Count_C0)); // 2 + 2, and 1 that has no room any more
        page.SmallSliderD8.SetValue(few + 3f, false);
        t.Frame();
        Assert.Equal($"5:{few + 3}* 7:{few + 4}*", t.Places());
        page.Close();
        t.Free();
        t.Rig.Said.Clear();
    }, make: false);

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsLayoutsGoWithTheLastOne() => On(t =>
    {
        bool Has(string file) => EnbInterfaceLayoutMap.Instance!.Files.Find(file) is not null;
        Assert.False(Has("fa_att.ini") || Has("fa_tsi12c.ini"));
        var list = t.Rig.Assets.CreateRenderObj("TSI12B")!;
        var sheet = new EnbPlayerSheetWindow(t.World, list);
        Assert.False(Has("fa_att.ini"));
        sheet.Load();
        Assert.True(Has("fa_att.ini"));
        sheet.Release();
        Assert.False(Has("fa_att.ini"));
        Assert.Equal(1, list.RefCount);
        list.ReleaseRef();
        t.Make();
        Assert.True(Has("fa_att.ini") && Has("fa_tsi12c.ini"));
        t.Free();
        Assert.False(Has("fa_att.ini") || Has("fa_tsi12c.ini"));
        t.Rig.Said.Clear();
    }, make: false);

    /// <summary>What a window sends once the line is gone (the talk's 0x55 at the end of the client) is refused, whoever sends it.</summary>
    [InstalledRetailFact]
    public void WithoutALineNothingIsSentAndNothingFalls() => Rig.With(rig =>
    {
        var client = new EnbSClient();
        IEnbInterfaceClient window = client;
        int sent = 0;
        foreach (var send in new Action[] { () => window.SendTrainSkill(3), () => window.SendTalkAction(0xE6), () => window.SendAbility(2), () => window.SendMissionForfeit(1), () => window.SendUseItem(1, 2) })
        {
            rig.Said.Clear();
            send();
            Assert.Equal((++sent, "0"), (sent, string.Join(",", rig.Said)));
        }
        rig.Said.Clear();
        client.Destroy();
    });

    [InstalledRetailFact]
    public void NoClassIsReported() => Rig.With(rig =>
    {
        for (uint race = 0; race < 5; race++)
            for (uint profession = 0; profession < 5; profession++)
            {
                rig.Said.Clear();
                Assert.Equal(race < 3 && profession < 3 ? race * 3 + profession : 9, EnbSkillNames.KindOf(race, profession));
                Assert.Equal(race > 2 ? [$"{0x55}"] : profession > 2 ? [$"{0x56}"] : Array.Empty<string>(), rig.Said);
            }
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothingAndAFrameMakesNoGarbage() => On(t =>
    {
        t.Page.Open();
        t.Frame();
        t.Page.Close();
        t.Free();
        void Round(int i)
        {
            t.Make();
            t.Page.Open();
            Assert.Equal(10, t.Page.List.Length);
            t.Page.OnAction(EnbSkillPage.FirstSkillId + i % 10);
            Assert.True(t.Page.DetailsFC!.Open7C);
            t.Frame();
            if (i % 3 == 0) t.Page.OnAction(EnbSkillPage.PlusId);
            for (int k = 0; k < i % 7; k++) t.Frame();
            if (i % 2 == 0) t.Page.Close();
            t.Page.SetView(null, false);
            t.Page.Release();
            t.Rig.Said.Clear();
            t.S.Sounds.Clear();
            t.World.Triggers.Clear();
        }
        uint Used() => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        // The person's own parts settle first; its picture is not what is counted here.
        for (int i = 0; i < 42; i++) Round(i);
        var before = (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, t.S.View.Gadgets2C!.GroupCount, t.Person.RefCount);
        for (int i = 0; i < 84; i++) Round(i);
        Assert.Equal(before, (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, t.S.View.Gadgets2C.GroupCount, t.Person.RefCount));

        t.Make();
        t.Page.Open();
        t.Page.OnAction(EnbSkillPage.FirstSkillId + 1);
        for (int i = 0; i < 60; i++) t.Frame();
        t.Known();
        t.World.GetPlayerObject()!.NormalizeAuxData();
        t.Rig.Said.Clear();
        EnbAllocations.None(300, () => t.Frame());
        // A frame in which it grows or gets smaller shows each skill anew, with its tooltip in lines: some 2,300 bytes, measured.
        long made = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 240; i++)
        {
            if (i % 12 == 0) t.Page.OnAction(i % 24 == 0 ? EnbSkillPage.PlusId : EnbSkillPage.MinusId);
            t.Frame();
        }
        Assert.InRange((GC.GetAllocatedBytesForCurrentThread() - made) / 100, 0, 4000);
        t.Page.Close();
        t.Rig.Said.Clear();
    });
}
