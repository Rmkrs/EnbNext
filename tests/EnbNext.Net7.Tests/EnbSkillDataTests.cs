using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The skills and what they can do (skillnam.cpp, skill_ability_names.cpp), what the player has of them (skill_data.cpp and its peeks) and what draws one in a slot (skill_render.cpp), with the installed files.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSkillDataTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public EnbSkillDataTests()
    {
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, kind) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name) + " " + kind);
            return null;
        };
    }

    public void Dispose() => EnbRslSoundSystem.LoadAudioResource = _soundsBefore;

    private sealed class Placed(EnbItemsTestWorld world, byte type) : EnbClientGameObject(world.World, type, 9)
    {
        public Vector3 Place = new(3000f, 0f, 0f);
        public override float GetDistanceRadius() => 100f;
        public override Vector3 GetPosition() => Place;
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
    private static string Text(byte* text) => text == null ? "-" : Encoding.Latin1.GetString(EnbGadget.TextOf(text));
    private static string Text(ReadOnlySpan<byte> text) => Encoding.Latin1.GetString(text);
    private static string? TextureOf(EnbTextureClass? texture)
    {
        string? name = texture?.Name.ToString().ToLowerInvariant();
        texture?.ReleaseRef();
        return name;
    }
    private static string? TextureOn(EnbRenderObjClass? robj) => EnbRenderObjFunctions.GetTexture(robj, 0)?.Name.ToString().ToLowerInvariant();

    private static void With(Action<Rig, EnbItemsTestWorld> body) => EnbItemPropertyTests.With((rig, world) =>
    {
        world.AddPlayer();
        rig.Said.Clear();
        body(rig, world);
        world.Player = null;
    });

    private static EnbSkillAuxData* Skill(EnbItemsTestWorld world, int skill) => (EnbSkillAuxData*)world.Rpg->Skills.Begin[skill];
    private static EnbSkillAbilityAuxData* Ability(EnbItemsTestWorld world, int ability) => (EnbSkillAbilityAuxData*)world.Rpg->SkillAbilities.Begin[ability];

    private static int Find(string name)
    {
        fixed (byte* p = Encoding.Latin1.GetBytes(name + "\0")) return EnbSkillNames.Find(p);
    }

    private static string Value(EnbIniClass ini, string section, string entry, string none)
        => ini.FindEntry(Encoding.Latin1.GetBytes(section), Encoding.Latin1.GetBytes(entry)) is { } found ? Encoding.Latin1.GetString(found.Value) : none;

    [InstalledRetailFact(windowsOnly: true)]
    public void EverySkillOfTheInstalledFilesIsAsTheyHaveIt() => With((rig, world) =>
    {
        // The pictures stay loaded, that of what is missing too.
        for (int i = 0; i <= EnbSkillNames.Count; i++) EnbSkillNames.GetIcon(i)?.ReleaseRef();
        EnbSkillNames.Forget();
        rig.Said.Clear();
        uint used = Used;
        var ini = new EnbIniClass();
        Assert.True(ini.LoadFile(rig.Files, "cskill_t.ini"));
        Assert.True(ini.LoadFile(rig.Files, "cskill_ex_t.ini"));
        string[] kinds = ["Enforcer", "Tradesman", "Scout", "Defender", "Seeker", "Explorer", "Warrior", "Privateer", "Sentinel"];
        EnbSkillNames.Load(rig.Files);
        int count = EnbSkillNames.Count, pictures = 0, trainers = 0, levels = 0, plain = 0, noCategory = 0;
        Assert.Equal(ini.FindSection("All Skills"u8)!.Value.EntryCount, count);
        for (int i = 0; i < count; i++)
        {
            string name = Value(ini, "All Skills", i.ToString(), "?");
            Assert.Equal((name, i, i, -1), (Text(EnbSkillNames.GetName(i)), Find(name.ToUpperInvariant()), EnbSkillNames.FindExact(Encoding.Latin1.GetBytes(name)), EnbSkillNames.FindExact(Encoding.Latin1.GetBytes(name.ToUpperInvariant()))));
            Assert.Equal((Value(ini, name, "Category", "-"), Value(ini, name, "Description", "-")), (Text(EnbSkillNames.GetCategory(i)), Text(EnbSkillNames.GetDescription(i))));
            if (EnbSkillNames.GetCategory(i) == null) noCategory++;
            string icon = Value(ini, name, "Icon", "skill_.tga").Trim().ToLowerInvariant();
            if (icon == "skill_.tga") plain++;
            else pictures++;
            Assert.Equal(icon, TextureOf(EnbSkillNames.GetIcon(i)));
            Assert.Equal(("You do not have this skill yet", "You have achieved the highest level for this skill."), (Text(EnbSkillNames.GetLevelText(i, 0)), Text(EnbSkillNames.GetLevelText(i, 10))));
            string[] ranges = Value(ini, name, "Range", "").Split(',', StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(0, EnbSkillNames.GetRange(i, 0));
            for (int level = 1; level <= 9; level++) Assert.Equal(Value(ini, name, "Desc_" + level, "Skill level description not available."), Text(EnbSkillNames.GetLevelText(i, (uint)level)));
            for (int level = 1; level <= ranges.Length; level++) Assert.Equal(int.Parse(ranges[level - 1]), EnbSkillNames.GetRange(i, (uint)level));
            for (int kind = 0; kind < 9; kind++)
            {
                Assert.Equal(int.Parse(Value(ini, name, kinds[kind], "0")), EnbSkillNames.GetMostLevel(i, (uint)kind));
                string where = name + "\\" + kinds[kind], says = Text(EnbSkillNames.GetTrainer(i, (uint)kind));
                if (ini.FindSection(Encoding.Latin1.GetBytes(where)) is null)
                {
                    Assert.Equal("Bug: Report Me", says);
                    continue;
                }
                trainers++;
                string learnt = Value(ini, where, "Learn Lvl", "0");
                if (learnt != "0") levels++;
                Assert.Equal($"See {Value(ini, where, "Trainer", "Unknown")} at {Value(ini, where, "Location", "Unknown")} in {Value(ini, where, "Sector", "Unknown")}, {Value(ini, where, "System", "Unknown")} System"
                    + (learnt == "0" ? "." : $" upon reaching level {learnt}."), says);
            }
        }
        // The files say something of each kind, so the test has seen them all.
        Assert.True(count > 50 && pictures > 20 && plain > 5 && trainers > 80 && levels > 20 && trainers > levels, $"{count} {pictures} {plain} {trainers} {levels}");
        Assert.Empty(rig.Said);

        // Numbers that are none.
        const string None = "?Skill Error?";
        Assert.Equal((None, None, None), (Text(EnbSkillNames.GetName(count)), Text(EnbSkillNames.GetDescription(-1)), Text(EnbSkillNames.GetCategory(count))));
        Assert.Equal((None, 0, 0), (Text(EnbSkillNames.GetLevelText(count, 1)), EnbSkillNames.GetRange(count, 1), EnbSkillNames.GetMostLevel(count, 0)));
        Assert.Equal(0, EnbSkillNames.GetTrainer(count, 0).Length);
        Assert.Equal("?skill error?", TextureOf(EnbSkillNames.GetIcon(count))); // which is not there, and has the picture of what is missing
        Assert.Equal(new[] { 0x13E, 0x145, 0x171, 0x14C, 0x152, 0x189, 0x18F, 0x15A }.Select(l => l.ToString()), rig.Said);
        rig.Said.Clear();
        Assert.Equal(("Invalid Skill Level", 0, 0, "Bug"), (Text(EnbSkillNames.GetLevelText(0, 11)), EnbSkillNames.GetRange(0, 99), EnbSkillNames.GetMostLevel(0, 9), Text(EnbSkillNames.GetTrainer(0, 9))));
        Assert.Equal(new[] { 0x7B, 0x8B, 0x7F, 0x84 }.Select(l => l.ToString()), rig.Said);
        rig.Said.Clear();
        Assert.Equal(-1, Find("No such skill"));
        EnbSkillNames.Release();
        ini.Dispose();
        Assert.Equal(used, Used);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void EveryAbilityOfTheInstalledFilesIsAsTheyHaveIt() => With((rig, world) =>
    {
        EnbSkillNames.Load(rig.Files);
        for (int i = 0; i < EnbSkillNames.Count; i++) EnbSkillNames.GetIcon(i)?.ReleaseRef(); // the pictures stay loaded
        uint used = Used;
        var ini = new EnbIniClass();
        var empty = new EnbIniClass();
        Assert.True(ini.LoadFile(rig.Files, "cskill_ability_t.ini"));
        Assert.True(ini.LoadFile(rig.Files, "cskill_ability_ex_t.ini"));
        EnbSkillAbilities.Load(rig.Files);
        // What the files themselves leave out is reported, one line for each.
        int missing = 0, activated = ini.FindSection("Activated Abilities"u8)!.Value.EntryCount, count = activated + ini.FindSection("Passive Abilities"u8)!.Value.EntryCount;
        Assert.Equal(count, EnbSkillAbilities.Count);
        int own = 0, dear = 0, notTheSame = 0;
        EnbHeapString text = default;
        text.Construct();
        var said = rig.Said.ToArray();
        rig.Said.Clear();
        for (int i = 0; i < count; i++)
        {
            string name = Value(ini, i < activated ? "Activated Abilities" : "Passive Abilities", i.ToString(), "");
            string skill = Value(ini, name, "Skill", "").Trim();
            int level = int.Parse(Value(ini, name, "MinLevel", "0"));
            var ability = EnbSkillAbilities.Get(i);
            if (name == "" || skill == "" || level < 1)
            {
                missing++;
                Assert.Equal(("null", -1, -1), (Text(ability.Name00.CStr()), ability.Id10, ability.Skill14));
                Assert.Equal([$"{0xC3}"], rig.Said);
                rig.Said.Clear();
                continue;
            }
            Assert.Equal((name, i, i), (Text(ability.Name00.CStr()), ability.Id10, EnbSkillAbilities.Find(ability.Name00.Span)));
            Assert.Equal((Find(skill), (uint)level, i < activated), (ability.Skill14, ability.MinLevel18, ability.IsActivated1C));
            string colour = Value(ini, name, "Color", Value(ini, "AbilityColors", "Level_" + level, "1,1,1"));
            if (Value(ini, name, "Color", "") != "") own++;
            var parts = colour.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            Assert.Equal(new Vector3(parts[0], parts[1], parts[2]), ability.Colour20);
            int cost = (int)float.Parse(Value(ini, name, "Cost", "0"), System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal((cost, Value(ini, name, "Desc", "").Trim()), (ability.Cost2C, Text(ability.Description30.CStr())));
            Vector3 tint = default;
            Assert.Equal(Value(empty, "", "", "x") == "x" ? TextureOf(EnbSkillNames.GetIcon(ability.Skill14)) : "", TextureOf(EnbSkillAbilities.GetIcon(i, ref tint)));
            Assert.Equal(ability.Colour20, tint);
            if (cost < 0) notTheSame++;
            else if (cost > 0) dear++;

            // At its own level, and at a higher one.
            for (uint at = 0; at <= 9; at += 3)
            {
                EnbSkillAbilities.Describe(ref text, i, at == 0, at);
                string all = Text(text.Span);
                float range = EnbSkillNames.GetRange(ability.Skill14, Math.Max((uint)level, at)) * 0.001f;
                Assert.StartsWith($"{name}\n\nEnergy cost: {(cost < 0 ? "Variable" : cost.ToString())}\nRange: {range.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)}k units\n\n", all);
                Assert.Equal(at == 0, all.EndsWith($"\nRequires Level {level} Skill Upgrade", StringComparison.Ordinal));
                if (at == 0) continue;
                string[] lines = all.Split('\n')[5..^1];
                Assert.All(lines, l => Assert.InRange(l.Length, 0, 40));
                Assert.Equal(Text(ability.Description30.CStr()).Replace(" ", ""), string.Concat(lines).Replace(" ", ""));
            }
        }
        Assert.Equal(missing, said.Length);
        Assert.True(count > 150 && own > 0 && dear > 50 && missing < count / 2, $"{count} {own} {dear} {notTheSame} {missing}");
        Assert.Empty(rig.Said);

        // By skill, in the order of their levels.
        int all2 = 0, several = 0;
        for (int i = 0; i < EnbSkillNames.Count; i++)
        {
            var list = EnbSkillAbilities.OfSkill(i);
            uint before = 0;
            int used2 = 0;
            foreach (var ability in list.Abilities)
            {
                Assert.True(ability.Skill14 == i && ability.MinLevel18 >= before);
                before = ability.MinLevel18;
                if (ability.IsActivated1C) used2++;
                all2++;
            }
            Assert.Equal(used2, list.ActivatedCount10);
            if (used2 > 2) several++;
        }
        Assert.Equal((count - missing, true), (all2, several > 10));
        Assert.Equal((0, 0), (EnbSkillAbilities.OfSkill(-1).Abilities.Length, EnbSkillAbilities.OfSkill(1000).ActivatedCount10));
        int skills = EnbSkillNames.Count;
        while (EnbSkillAbilities.OfSkill(skills - 1).Abilities.Length == 0) skills--;
        for (int i = skills; i < skills + 200; i++) Assert.Equal(0, EnbSkillAbilities.OfSkill(i).Abilities.Length); // the first number behind the last skill too

        // Numbers that are none.
        Assert.Equal(("null", -1, 0u, false, Vector3.One, 0, ""), (Text(EnbSkillAbilities.Get(count).Name00.CStr()), EnbSkillAbilities.Get(-1).Id10, EnbSkillAbilities.Get(-1).MinLevel18, EnbSkillAbilities.Get(-1).IsActivated1C, EnbSkillAbilities.Get(-1).Colour20,
            EnbSkillAbilities.Get(-1).Cost2C, Text(EnbSkillAbilities.Get(-1).Description30.CStr())));
        Assert.Empty(rig.Said);
        Assert.Equal(-1, EnbSkillAbilities.Find("cloak"u8));
        EnbSkillAbilities.Describe(ref text, count, true, 3);
        Vector3 none = default;
        Assert.Null(EnbSkillAbilities.GetIcon(count, ref none));
        Assert.Equal(("Error: Invalid skill index.", default), (Text(text.Span), none));
        Assert.Equal([$"{0xE5}", $"{0xD6}"], rig.Said);
        rig.Said.Clear();
        text.Destruct();
        EnbSkillAbilities.Release();
        ini.Dispose();
        empty.Dispose();
        Assert.Equal(used, Used);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void FilesWithoutSenseAreReported() => With((rig, world) =>
    {
        var files = EnbClientGameObject.Files;
        void Load(string text, params int[] says)
        {
            EnbSkillNames.Forget();
            var test = new EnbIniTestDocs.TextFiles(text);
            rig.Said.Clear();
            EnbSkillNames.Load(test);
            EnbSkillAbilities.Load(test);
            Assert.Equal(says.Select(l => l.ToString()), rig.Said);
            rig.Said.Clear();
        }
        try
        {
            Load("", 0xBC, 0x4A);
            Assert.Equal((0, 0), (EnbSkillNames.Count, EnbSkillAbilities.Count));
            Load("[All Skills]\r\n0=Knit\r\n1=Weave\r\n[Knit]\r\nScout=-3\r\nSeeker=$1F\r\nRange= 10, 20 ,x,-5,7\r\nSelectable=Yes\r\nIcon= \r\n[Weave]\r\nRange=,4\r\n[Knit\\Scout]\r\nSystem=Sol\r\nLearn Lvl=x\r\n", 0xFB);
            Assert.Equal((0, 0x1F), (EnbSkillNames.GetMostLevel(0, 2), EnbSkillNames.GetMostLevel(0, 4)));
            Assert.Equal("See Unknown at Unknown in Unknown, Sol System.", Text(EnbSkillNames.GetTrainer(0, 2)));
            Assert.Equal([0, 10, 20, 5, 7], Enumerable.Range(0, 5).Select(l => EnbSkillNames.GetRange(0, (uint)l)));
            Assert.Equal([0, 0, 4], Enumerable.Range(0, 3).Select(l => EnbSkillNames.GetRange(1, (uint)l)));
            Assert.Empty(rig.Said);
            Assert.Equal(0, EnbSkillNames.GetRange(0, 5));
            Assert.Equal([$"{0x8B}"], rig.Said);

            // Abilities: one that is not there, one without a skill, without a level, of no skill; those of a level stay in their order.
            Load("[All Skills]\r\n0=Knit\r\n[Activated Abilities]\r\n0=A\r\n2=B\r\n3=C\r\n4=D\r\n1=E\r\n7=F\r\n[Passive Abilities]\r\n6=G\r\n7=H\r\n8=I\r\n"
                + "[A]\r\nSkill=Knit\r\nMinLevel=5\r\nCost=2.9\r\n[B]\r\nMinLevel=1\r\n[C]\r\nSkill=Knit\r\n[D]\r\nSkill=knit\r\nMinLevel=1\r\n[E]\r\nSkill=Knit\r\nMinLevel=2\r\nCost=-1\r\nColor=0.5,0.25,0\r\n"
                + "[G]\r\nSkill=Knit\r\nMinLevel=5\r\n[H]\r\nSkill=Knit\r\nMinLevel=2\r\n[I]\r\nSkill=Knit\r\nMinLevel=1\r\n[AbilityColors]\r\nLevel_5=0.1,0.2,0.3\r\nLevel_2=1,0,0\r\n", 0x7C, 0x7F, 0x89, 0x72);
            Assert.Equal(["I", "E", "H", "A", "G"], EnbSkillAbilities.OfSkill(0).Abilities.ToArray().Select(a => Text(a.Name00.CStr())));
            Assert.Equal((2, 9, 6), (EnbSkillAbilities.OfSkill(0).ActivatedCount10, EnbSkillAbilities.Count, EnbSkillAbilities.Find("G"u8)));
            Assert.Equal((2, -1, new Vector3(0.1f, 0.2f, 0.3f), new Vector3(0.5f, 0.25f, 0f), new Vector3(1f, 0f, 0f), Vector3.One),
                (EnbSkillAbilities.Get(0).Cost2C, EnbSkillAbilities.Get(1).Cost2C, EnbSkillAbilities.Get(0).Colour20, EnbSkillAbilities.Get(1).Colour20, EnbSkillAbilities.Get(7).Colour20, EnbSkillAbilities.Get(8).Colour20));
            EnbHeapString text = default;
            text.Construct();
            EnbSkillNames.Release();
            EnbSkillNames.Load(new EnbIniTestDocs.TextFiles("[All Skills]\r\n0=Knit\r\n[Knit]\r\nRange=1,1,1,1,1,1,1,1,1\r\n"));
            EnbSkillAbilities.Describe(ref text, 1, false, 0);
            Assert.StartsWith("E\n\nEnergy cost: Variable\nRange: 0.00k units\n\n", Text(text.Span));
            text.Destruct();

            // The name of a picture is read into 0xFF letters, with the 0 at the end.
            string file = "[All Skills]\r\n0=Knit\r\n[Knit]\r\nIcon=" + new string('k', 300) + "\r\n[Activated Abilities]\r\n0=A\r\n[A]\r\nSkill=Knit\r\nMinLevel=1\r\n";
            Load(file);
            Assert.Equal(new string('k', 254), TextureOf(EnbSkillNames.GetIcon(0)));
            // Read once more, the first ones are gone.
            uint used = Used;
            for (int i = 0; i < 3; i++) EnbSkillNames.Load(new EnbIniTestDocs.TextFiles(file));
            Assert.Equal(used, Used);

            // Of two with one name the exact search gives the last one, that without the case the first.
            Load("[All Skills]\r\n0=Knit\r\n1=Knit\r\n[Activated Abilities]\r\n0=A\r\n1=A\r\n[A]\r\nSkill=Knit\r\nMinLevel=1\r\n");
            Assert.Equal((1, 0, 1), (EnbSkillNames.FindExact("Knit"u8), Find("Knit"), EnbSkillAbilities.Find("A"u8)));
        }
        finally
        {
            EnbClientGameObject.Files = files;
            EnbSkillNames.Forget();
            rig.Said.Clear();
        }
    });

    [Fact]
    public void AVectorOfAFileIsReadAsFarAsItGoes()
    {
        var ini = new EnbIniClass();
        Assert.True(ini.LoadFile(new EnbIniTestDocs.TextFiles("[A]\r\nAll= 1,2.5,-3\r\nTwo=1,2\r\nOther=1/2/3\r\nNone= \r\n"), "a.ini"));
        var none = new Vector3(7f, 8f, 9f);
        ini.PutString("A"u8, "Empty"u8, " \0"u8);
        Assert.Equal(none, ini.GetVector3("A"u8, "Empty"u8, none));
        Assert.Equal(new Vector3(1f, 2.5f, -3f), ini.GetVector3("A"u8, "All"u8, none));
        Assert.Equal(new Vector3(1f, 2f, 0f), ini.GetVector3("A"u8, "Two"u8, none));
        var other = ini.GetVector3("A"u8, "Other"u8, none);
        Assert.Equal((1f, 0f), (other.X, other.Z));
        Assert.NotEqual(2f, other.Y);
        Assert.Equal((none, none, none), (ini.GetVector3("A"u8, "None"u8, none), ini.GetVector3("A"u8, "Five"u8, none), ini.GetVector3("B"u8, "All"u8, none)));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSharedResourcesHaveTheSkills() => With((rig, world) =>
    {
        int before = EnbSClientSharedResources.RefCount;
        EnbSClientSharedResources.RefCount = 0;
        EnbSClientSharedResources.Acquire(rig.Files);
        var files = EnbClientGameObject.Files;
        try
        {
            // Nothing is read any more when it is asked for.
            EnbClientGameObject.Files = null;
            Assert.True(EnbSkillNames.Count > 50 && EnbSkillAbilities.Count > 150);
        }
        finally { EnbClientGameObject.Files = files; }
        uint used = Used;
        EnbSClientSharedResources.Release();
        Assert.True(Used < used - 10000);
        EnbSClientSharedResources.RefCount = before;
        rig.Said.Clear();
    });

    private static int Level(EnbSkillData data, int skill) => data.Skills50.GetLevel(skill);

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatThePlayerHasOfTheSkillsAreTheSlots() => With((rig, world) =>
    {
        EnbSkillNames.Load(rig.Files);
        for (int i = 0; i < EnbSkillNames.Count; i++) EnbItemsTestWorld.Set(&Skill(world, i)->Availability, new EnbSkillAvailability { Value0 = i % 4 == 0 ? 0u : i % 4 == 1 ? 1u : 2u, ValueC = (uint)i });
        uint used = Used;
        var data = new EnbSkillData(world);
        Assert.Empty(rig.Said);
        var told = new List<int>();
        Assert.Equal(0, data.GetSlotCount());
        Assert.True(data.Step());
        int shown = 0;
        for (int i = 0; i < EnbSkillNames.Count; i++)
        {
            Assert.Equal(i % 4 < 2 ? -1 : shown, data.GetItem(i));
            if (i % 4 < 2) continue;
            Assert.Equal(i, data.GetKey(shown++));
        }
        Assert.Equal(shown, data.GetSlotCount());
        // The slots stay as they are, whatever comes; that something came is told.
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        Assert.False(data.Step());
        EnbItemsTestWorld.Set(&Skill(world, 0)->Availability, new EnbSkillAvailability { Value0 = 3 });
        Assert.True(data.Step());
        Assert.Equal((shown, -1), (data.GetSlotCount(), data.GetItem(0)));
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        EnbItemsTestWorld.Set(&Ability(world, 100)->Range, 7);
        Assert.True(data.Step());
        // Read anew they are made anew.
        data.Refresh();
        Assert.Equal((shown + 1, 0, 0), (data.GetSlotCount(), data.GetItem(0), data.GetKey(0)));

        ref var skills = ref data.Skills50;
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        EnbItemsTestWorld.Set(&Skill(world, 5)->Level, 6);
        Assert.Equal((6, EnbPeekState.New), (skills.GetLevel(5), skills.State5C));
        Assert.True(skills.IsNew(5) && skills.IsNew() && !skills.IsNew(4) && !skills.IsNew(-1));
        EnbItemsTestWorld.Set(&Skill(world, 5)->RecycleTime, -2);
        EnbItemsTestWorld.Set(&Skill(world, 5)->MaxSkillLevels, 8);
        EnbItemsTestWorld.Set(&Skill(world, 5)->QuestOnlyLevels, 3);
        Skill(world, 5)->LastActivation.Value = 0x1_0000_0005;
        Assert.Equal((-2L, 0x1_0000_0005L, 8, 3, 5u), (skills.GetRecycleTime(5), skills.GetLastActivation(5), skills.GetMostLevel(5), skills.GetQuestOnlyLevels(5), skills.GetAvailability(5).ValueC));
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        Assert.Equal((6, EnbPeekState.Known), (skills.GetLevel(5), skills.State5C));
        Skill(world, 5)->Level.Property.State = 0;
        Assert.Equal((6, EnbPeekState.None), (skills.GetLevel(5), skills.State5C));
        Assert.Equal((0, EnbPeekState.None, 0L), (skills.GetLevel(1000), skills.State5C, skills.GetLastActivation(-1)));
        Assert.Equal((0, EnbPeekState.None), (skills.GetLevel(skills.Count3C), skills.State5C));
        Assert.Empty(rig.Said);
        ref var abilities = ref data.AbilitiesB0;
        EnbItemsTestWorld.Set(&Ability(world, 9)->Targets, (EnbAbilityTargets)0x34);
        EnbItemsTestWorld.Set(&Ability(world, 9)->Validity, (EnbAbilityValidity)0x108);
        EnbItemsTestWorld.Set(&Ability(world, 9)->Range, 2500);
        EnbItemsTestWorld.Set(&Ability(world, 9)->CanBeUsedWhileIncapacitated, (byte)1);
        Assert.Equal((0x34u, 0x108u, 2500, true, false), (abilities.GetTargets(9), abilities.GetValidity(9), abilities.GetRange(9), abilities.CanBeUsedWhileIncapacitated(9), abilities.CanBeUsedWhileIncapacitated(8)));
        Assert.Empty(rig.Said);

        // The points, and what is being prepared.
        Assert.Equal((0, 0), (data.GetPoints(), data.GetPowerupAbility()));
        Assert.Equal([$"{0x41}", $"{0x5C}"], rig.Said);
        rig.Said.Clear();
        EnbItemsTestWorld.Set(&world.Rpg->SkillPoints, 12);
        EnbItemsTestWorld.Set(&world.Rpg->SkillPowerupAbilityNumber, 28);
        Assert.Equal((12, 28), (data.GetPoints(), data.GetPowerupAbility()));
        Assert.Equal(0f, data.GetPowerupProgress());
        Assert.Equal([$"{0x4A}", $"{0x52}"], rig.Said);
        rig.Said.Clear();
        void Times(long start, long end)
        {
            world.Rpg->SkillPowerupStart.Value = start;
            world.Rpg->SkillPowerupEnd.Value = end;
            world.Rpg->SkillPowerupStart.Property.State = world.Rpg->SkillPowerupEnd.Property.State = 1;
        }
        Times(1000, 4000);
        foreach (var (now, far) in ((uint, float)[])[(999, 0f), (1000, 0f), (1001, 1f / 3000f), (2000, 1f / 3f), (3999, 2999f / 3000f), (4000, 0f), (5000, 0f)])
        {
            world.Now = now;
            Assert.Equal(far, data.GetPowerupProgress());
        }
        Assert.Empty(rig.Said);
        Times(1000, 0x1_0000_0000);
        world.Now = 1000 + (int.MaxValue - 1000) / 2;
        Assert.Equal(0.5f, data.GetPowerupProgress(), 1e-6f);
        Assert.Equal([$"{0xBE}"], rig.Said);
        rig.Said.Clear();
        data.ReleaseRef();
        Assert.Equal(used, Used);

        // Without a client, and without a tree.
        var none = new EnbSkillData(null);
        Assert.Equal((0f, 0, 0, false), (none.GetPowerupProgress(), none.GetPoints(), none.GetPowerupAbility(), none.Step()));
        Assert.Equal([$"{0x63}", $"{0x3E}", $"{0x59}"], rig.Said);
        rig.Said.Clear();
        none.ReleaseRef();
        Assert.Equal(used, Used);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AListWithoutItsPartsIsReported() => With((rig, world) =>
    {
        void Broken(EnbAuxDataProperty** place, Action<EnbSkillData> ask, params int[] says)
        {
            var kept = *place;
            *place = null;
            var data = new EnbSkillData(world);
            ask(data);
            *place = kept;
            Assert.Equal(says.Select(l => l.ToString()), rig.Said);
            rig.Said.Clear();
            data.ReleaseRef();
        }
        Broken(world.Rpg->Skills.Begin, d => Assert.Equal(0, Level(d, 1)), 0xEC);
        Broken(world.Rpg->Skills.Begin + 1, d => Assert.Equal(0, Level(d, 1)), 0xBA);
        Broken(world.Rpg->SkillAbilities.Begin, d => Assert.Equal(0, d.AbilitiesB0.GetRange(1)), 0xD4);
        Broken(world.Rpg->SkillAbilities.Begin + 1, d => Assert.Equal(0, d.AbilitiesB0.GetRange(1)), 0x9F);
        Broken(((EnbAuxDataObject*)world.Rpg->Skills.Begin[0])->Begin, d => Assert.Equal(0, Level(d, 1)), 0xF5);
        Broken(((EnbAuxDataObject*)world.Rpg->Skills.Begin[1])->Begin, d => Assert.Equal(0, Level(d, 1)), 0xD3);
        Broken(((EnbAuxDataObject*)world.Rpg->SkillAbilities.Begin[1])->Begin + 3, d => Assert.Equal(0, d.AbilitiesB0.GetRange(1)), 0xB8);
        // An element with fewer fields than the first one.
        var few = (EnbAuxDataObject*)world.Rpg->Skills.Begin[1];
        var end = few->End;
        EnbItemsTestWorld.Set(&Skill(world, 1)->Level, 6);
        few->End = few->Begin;
        var shorter = new EnbSkillData(world);
        Assert.Equal(0, Level(shorter, 1));
        few->End = end;
        Assert.Equal(6, Level(shorter, 1));
        Assert.Equal([$"{0xD3}"], rig.Said);
        rig.Said.Clear();
        shorter.ReleaseRef();
        // A field of another class.
        void* tag = Skill(world, 1)->Level.Property.TypeTag, range = Ability(world, 1)->Range.Property.TypeTag, targets = Ability(world, 1)->Targets.Property.TypeTag;
        Skill(world, 1)->Level.Property.TypeTag = Ability(world, 1)->Range.Property.TypeTag = Ability(world, 1)->Targets.Property.TypeTag = null;
        var other = new EnbSkillData(world);
        Assert.Equal((0, 0, 0u), (Level(other, 1), other.AbilitiesB0.GetRange(1), other.AbilitiesB0.GetTargets(1)));
        Assert.Equal([$"{0x8A}", $"{0x86}", $"{0x86}"], rig.Said);
        Ability(world, 1)->Targets.Property.TypeTag = targets;
        Skill(world, 1)->Level.Property.TypeTag = tag;
        Ability(world, 1)->Range.Property.TypeTag = range;
        other.ReleaseRef();
        rig.Said.Clear();
    });

    private static bool Has(EnbSkillRender render, EnbRenderObjClass? part) => part!.GetContainer() == render.Container18;
    private static (bool Dark, bool Wrong, bool Timer) Shown(EnbSkillRender render) => (Has(render, render.Dark3C), Has(render, render.Wrong40), Has(render, render.Timer44));

    // The skill with several abilities that are used, and those.
    private static (int Skill, EnbSkillAbility[] Abilities) FindSkill()
    {
        for (int i = 0; ; i++)
        {
            var used = EnbSkillAbilities.OfSkill(i).Abilities.ToArray().Where(a => a.IsActivated1C).ToArray();
            if (used.Length >= 3 && used[0].MinLevel18 == 1 && used[^1].MinLevel18 > used[1].MinLevel18) return (i, used);
        }
    }

    private static void Prepare(EnbItemsTestWorld world)
    {
        EnbItemsTestWorld.Set(&world.Rpg->SkillPowerupAbilityNumber, -1);
        for (int i = 0; i < 64; i++) EnbItemsTestWorld.Set(&Skill(world, i)->Availability, new EnbSkillAvailability { Value0 = 2 });
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        world.Now = 100000;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ASkillInTheShortcutBarShowsWhatItsAbilityCanDoNow() => With((rig, world) =>
    {
        Prepare(world);
        var data = new EnbSkillData(world);
        data.Step();
        var (skill, all) = FindSkill();
        rig.Said.Clear();
        EnbItemsTestWorld.Set(&Skill(world, skill)->Level, (int)all[1].MinLevel18);
        var render = new EnbSkillRender();
        Assert.True(render.Init(data, null));
        Assert.Equal((-1, 0, (false, false, false), "item_dark"), (render.Ability34, render.Place38, Shown(render), render.Dark3C!.GetName()!.ToLowerInvariant()));
        // An empty place: nothing is being prepared, which is not its ability.
        render.Step(false);
        Assert.Null(render.Powerup2C!.GetContainer());
        rig.Said.Clear();
        // Without an ability the best one of his level.
        render.SetSlot(skill);
        Assert.Equal((skill, all.Last(a => a.MinLevel18 <= all[1].MinLevel18).Id10), (render.Slot20, render.Ability34));
        Vector3 colour = default;
        Assert.True(render.GetColour(ref colour));
        Assert.Equal(EnbSkillAbilities.Get(render.Ability34).Colour20, colour);
        Assert.Equal(TextureOf(EnbSkillNames.GetIcon(skill)), TextureOn(render.Mesh0C));
        Assert.Equal((false, false, false), Shown(render));
        Assert.True(render.Gauge48!.Ring00!.IsHidden() && render.Powerup2C!.GetContainer() is null);
        Assert.Empty(rig.Said);
        // One his level is too low for is dark.
        render.SetAbility(all[^1].Id10, true);
        render.GetColour(ref colour);
        Assert.Equal(new Vector3(0.2f), colour);
        int ability = all[0].Id10;
        render.SetAbility(ability, false);
        render.SetSlot(skill);
        Assert.Equal(ability, render.Ability34);

        // Why it cannot be used: some of the reasons are the target's.
        void Validity(uint bits)
        {
            EnbItemsTestWorld.Set(&Ability(world, ability)->Validity, (EnbAbilityValidity)bits);
            render.Step(false);
        }
        for (int i = 0; i < 12; i++)
        {
            Validity(1u << i);
            Assert.Equal((true, (0x170 >> i & 1) != 0, false), Shown(render));
            Assert.Equal(1u << i, render.Validity54);
        }
        Validity(0);
        Assert.Equal((false, false, false), Shown(render));

        // Not ready until the time after the last use is over.
        Skill(world, skill)->LastActivation.Value = 90000;
        EnbItemsTestWorld.Set(&Skill(world, skill)->RecycleTime, 10001);
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        render.Step(false);
        Assert.Equal(((true, false, true), false), (Shown(render), render.Ready58));
        world.Now = 100001;
        render.Step(false);
        Assert.Equal(((false, false, false), true), (Shown(render), render.Ready58));
        Skill(world, skill)->LastActivation.Value = 0x1_0000_0000;
        render.Step(false);
        Assert.True(Shown(render).Timer);
        Skill(world, skill)->LastActivation.Value = -0x1_0000_0000;
        render.Step(false);
        Assert.False(Shown(render).Timer);

        // The ring of the range: with a target, for an ability that works on one, and not when one of its reasons is the target.
        EnbItemsTestWorld.Set(&Ability(world, ability)->Range, 4000);
        var target = new Placed(world, 0);
        world.Target = target;
        render.Step(false);
        Assert.Equal(-1f, render.Distance4C);
        world.Player = world.Ship;
        float far = EnbClientDistance.BetweenSurfaces(world.Target, world.Ship);
        render.Step(false);
        Assert.Equal((far, 4000f, true), (render.Distance4C, render.Range50, render.Gauge48.Ring00.IsHidden()));
        foreach (uint bits in (uint[])[4, 0x10, 0x20])
        {
            EnbItemsTestWorld.Set(&Ability(world, ability)->Targets, (EnbAbilityTargets)bits);
            render.Step(false);
            Assert.False(render.Gauge48.Ring00.IsHidden());
            EnbItemsTestWorld.Set(&Ability(world, ability)->Targets, (EnbAbilityTargets)(0x3FF & ~0x34));
            render.Step(false);
            Assert.True(render.Gauge48.Ring00.IsHidden());
        }
        EnbItemsTestWorld.Set(&Ability(world, ability)->Targets, (EnbAbilityTargets)4);
        for (int i = 0; i < 12; i++)
        {
            Validity(1u << i);
            Assert.Equal((0x3F8 >> i & 1) != 0, render.Gauge48.Ring00.IsHidden());
        }
        Validity(0);
        target.Place = new Vector3(9000f, 0f, 0f);
        render.Step(false);
        Assert.Equal(0, render.Gauge48.Picture08);
        target.Place = new Vector3(3000f, 0f, 0f);
        render.Step(false);
        Assert.Equal(15, render.Gauge48.Picture08);
        // Told when it first came into the range; without a sound that plays not again.
        Assert.Equal(["weapon_range_green_1.wav 1"], s_sounds);

        // What is being prepared fills up over it.
        world.Rpg->SkillPowerupStart.Value = 100000;
        world.Rpg->SkillPowerupEnd.Value = 100004;
        world.Rpg->SkillPowerupStart.Property.State = world.Rpg->SkillPowerupEnd.Property.State = 1;
        EnbItemsTestWorld.Set(&world.Rpg->SkillPowerupAbilityNumber, all[1].Id10);
        render.Step(false);
        Assert.Null(render.Powerup2C!.GetContainer());
        EnbItemsTestWorld.Set(&world.Rpg->SkillPowerupAbilityNumber, ability);
        render.Step(false);
        Assert.True(Has(render, render.Powerup2C));
        var values = new List<float>();
        for (uint now = 100001; now < 100005; now++)
        {
            world.Now = now;
            render.Step(false);
            values.Add(render.Progress30!.Value68);
        }
        Assert.Equal([0.25f, 0.5f, 0.75f, 0f], values);
        EnbItemsTestWorld.Set(&world.Rpg->SkillPowerupAbilityNumber, -1);
        render.Step(false);
        Assert.Null(render.Powerup2C.GetContainer());

        // Its level and all that is new of the skill are seen at once, without anybody asking for it.
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        render.SetAbility(all[^1].Id10, true);
        EnbItemsTestWorld.Set(&Skill(world, skill)->Level, 9);
        render.Step(false);
        Assert.True(EmissiveOf(render) is var shown && Vector3.Distance(shown, all[^1].Colour20) < 0.001f, $"{EmissiveOf(render)}");
        Assert.Empty(rig.Said);

        // In a frame in which nothing comes: nothing is made.
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        render.Step(false);
        EnbAllocations.None(300, () =>
        {
            world.Now++;
            render.Step(false);
            data.Step();
        });
        render.ReleaseRef();
        data.ReleaseRef();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AmongTheAbilitiesOfTheSkillsWindowNothingSaysWhetherItIsReady() => With((rig, world) =>
    {
        Prepare(world);
        var data = new EnbSkillData(world);
        data.Step();
        // The first ability of all: 0 is a number like every other.
        var ability = EnbSkillAbilities.Get(0);
        Assert.True(ability is { Id10: 0, IsActivated1C: true });
        int skill = ability.Skill14;
        EnbItemsTestWorld.Set(&Skill(world, skill)->Level, 9);
        var render = new EnbSkillRender();
        Assert.True(render.Init(data, null));
        rig.Said.Clear();
        render.SetAbility(0, false);
        render.SetSlot(skill);
        Assert.Equal(0, render.Ability34);
        Vector3 colour = default;
        Assert.True(render.GetColour(ref colour));
        Assert.Equal(ability.Colour20, colour);
        Assert.NotEqual(new Vector3(0.2f), colour);
        Skill(world, skill)->LastActivation.Value = 90000;
        EnbItemsTestWorld.Set(&Skill(world, skill)->RecycleTime, 10001);
        EnbItemsTestWorld.Set(&Ability(world, 0)->Validity, (EnbAbilityValidity)0x10);
        render.Step(false);
        Assert.Equal((true, true, true), Shown(render));
        render.Place38 = EnbSkillRender.InSkillList;
        render.Step(true);
        Assert.Equal((false, false, false), Shown(render));
        render.ReleaseRef();
        data.ReleaseRef();
        Assert.Empty(rig.Said);
    });

    private static Vector3 EmissiveOf(EnbSlotRenderBase render)
    {
        var info = render.Mesh0C!.GetMaterialInfo();
        var emissive = info.VertexMaterials[0]!.GetEmissive();
        info.ReleaseRef();
        return emissive;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ASkillKnowsItselfAgainFromTheOptions() => With((rig, world) =>
    {
        Prepare(world);
        var data = new EnbSkillData(world);
        data.Step();
        var (skill, all) = FindSkill();
        rig.Said.Clear();
        EnbItemsTestWorld.Set(&Skill(world, skill)->Level, 9);
        var render = new EnbSkillRender();
        render.Init(data, null);
        render.SetAbility(all[1].Id10, false);
        render.SetSlot(skill);
        EnbHeapString text = default;
        text.Construct();
        render.Save(ref text);
        string saved = Text(text.Span);
        Assert.Equal($"<{skill}/><{Text(EnbSkillNames.GetName(skill))}/><{Text(all[1].Name00.CStr())}/>", saved);
        var other = new EnbSkillRender();
        other.Init(data, null);
        string Load(string from)
        {
            fixed (byte* p = Encoding.Latin1.GetBytes(from + "\0"))
            {
                byte* rest = other.Load(p);
                return rest == null ? "-" : Text(rest);
            }
        }
        Assert.Equal(("more", skill, all[1].Id10), (Load(saved + "more"), other.Slot20, other.Ability34));
        // The name counts, not the number; an ability that is none becomes the best one.
        Assert.Equal(("", skill, all[^1].Id10), (Load($"<3/><{Text(EnbSkillNames.GetName(skill)).ToUpperInvariant()}/><Nothing/>"), other.Slot20, other.Ability34));
        Assert.Empty(rig.Said);
        foreach (var (from, says) in ((string, int[])[])[("<3/>", [0x213, 0x121]), ("<3/></><x/>", [0x121]), ("<3/><Nothing/><x/>", [0x124]), ("<3/><" + Text(EnbSkillNames.GetName(skill)) + "/></>", [0x12C])])
        {
            Assert.Equal("-", Load(from));
            Assert.Equal(says.Select(l => l.ToString()), rig.Said);
            rig.Said.Clear();
        }
        Assert.True(other.Load(null) == null);
        Assert.Equal([$"{0xC4}", $"{0x11A}"], rig.Said);
        rig.Said.Clear();

        // As another one.
        other.SetSlot(-1);
        Assert.Equal((-1, -1), (other.Slot20, other.Ability34));
        rig.Said.Clear();
        other.SetSlotOf(render);
        Assert.Equal((skill, all[1].Id10), (other.Slot20, other.Ability34));
        other.SetSlotOf(null);
        var plain = new EnbSlotRenderBase();
        other.SetSlotOf(plain);
        plain.ReleaseRef();
        Assert.Equal([$"{0x150}", $"{0x153}"], rig.Said);
        rig.Said.Clear();
        // A skill nobody uses.
        int passive = Enumerable.Range(0, EnbSkillNames.Count).First(i => EnbSkillAbilities.OfSkill(i).ActivatedCount10 == 0);
        other.SetSlot(-1);
        rig.Said.Clear();
        other.SetSlot(passive);
        Assert.Equal((-1, -1), (other.Slot20, other.Ability34));
        Assert.Equal([$"{0x163}"], rig.Said);
        rig.Said.Clear();

        // Of every skill that has one, the last ability that is used and that his level is enough for.
        for (int i = 0; i < Math.Min(64, EnbSkillNames.Count); i++)
        {
            var some = EnbSkillAbilities.OfSkill(i).Abilities.ToArray();
            if (!some.Any(a => a.IsActivated1C)) continue;
            foreach (int level in (int[])[1, 5, 9])
            {
                EnbItemsTestWorld.Set(&Skill(world, i)->Level, level);
                other.SetSlot(-1);
                other.SetSlot(i);
                Assert.Equal((i, level, some.LastOrDefault(a => a.IsActivated1C && a.MinLevel18 <= level)?.Id10 ?? -1), (i, level, other.Ability34));
            }
        }
        rig.Said.Clear();

        // The tooltips.
        string Tooltip(int place, int ability, int level)
        {
            EnbItemsTestWorld.Set(&Skill(world, skill)->Level, level);
            render.Place38 = place;
            render.Ability34 = ability;
            string which = Text(render.GetTooltip(ref text));
            return which + " " + (Text(text.Span) is var says && says.Contains("Requires Level", StringComparison.Ordinal) ? "needs" : says == "" ? "nothing" : says.StartsWith(Text(EnbSkillAbilities.Get(ability).Name00.CStr()) + "\n", StringComparison.Ordinal) ? "says" : "?");
        }
        int last = (int)all[^1].MinLevel18;
        Assert.Equal(["LOC_SHORTCUT says", "LOC_SHORTCUT needs", "LOC_SHORTCUT_OPEN nothing", "LOC_SKILL_LIST says", "LOC_SKILL_LIST_NA needs"], [Tooltip(0, all[^1].Id10, last), Tooltip(0, all[^1].Id10, last - 1), Tooltip(1, all[^1].Id10, last),
            Tooltip(2, all[^1].Id10, last), Tooltip(2, all[^1].Id10, last - 1)]);
        Assert.Empty(rig.Said);
        Assert.Equal("LOC_SKILL_LIST_NA says", Tooltip(3, all[^1].Id10, last));
        Assert.Equal([$"{0x196}"], rig.Said);
        rig.Said.Clear();

        // Among the abilities of the skills window nothing is said of whether it can be used.
        EnbItemsTestWorld.Set(&Ability(world, all[^1].Id10)->Validity, (EnbAbilityValidity)0x108);
        render.Place38 = EnbSkillRender.InShortcutBar;
        render.Step(true);
        Assert.Equal((true, true, false), Shown(render));
        render.Place38 = EnbSkillRender.InSkillList;
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
        render.Step(false);
        Assert.Equal((true, true, false), Shown(render));
        render.Step(true);
        Assert.Equal((false, false, false), Shown(render));
        Assert.Empty(rig.Said);
        render.Place38 = 3;
        render.Step(true);
        Assert.Equal([$"{0xC5}"], rig.Said);
        text.Destruct();
        render.ReleaseRef();
        other.ReleaseRef();
        data.ReleaseRef();
        rig.Said.Clear();

        // With a list of items, or none, nothing is drawn; without a client no more than the picture.
        var items = new EnbInventoryData(EnbInventoryKind.Cargo, world);
        var wrong = new EnbSkillRender();
        wrong.Init(items, null);
        rig.Said.Clear();
        wrong.Step(true);
        Assert.Equal([$"{0x1B0}", $"{0x8E}"], rig.Said);
        wrong.ReleaseRef();
        items.ReleaseRef();
        rig.Said.Clear();
        var alone = new EnbSkillRender();
        alone.Step(true);
        Assert.Equal([$"{0x1AD}", $"{0x8E}"], rig.Said);
        alone.ReleaseRef();
        rig.Said.Clear();
        var nobody = new EnbSkillData(null);
        var idle = new EnbSkillRender();
        idle.Init(nobody, null);
        rig.Said.Clear();
        idle.Step(true);
        Assert.Contains($"{0xCC}", rig.Said);
        idle.ReleaseRef();
        nobody.ReleaseRef();
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredSkillsLeaveNothingBehind() => With((rig, world) =>
    {
        Prepare(world);
        var (skill, all) = FindSkill();
        var meter = 0L;
        uint used = 0;
        int handles = 0;
        for (int i = 0; i < 102; i++)
        {
            if (i == 2) (used, handles) = (Used, EnbRuntimeHeap.LiveOfThread);
            var data = new EnbSkillData(world);
            data.Step();
            // As the options have it, and back.
            var again = new EnbSkillRender();
            Assert.True(again.Init(data, null));
            again.SetSlot(skill);
            EnbHeapString saved = default;
            saved.Construct();
            again.Save(ref saved);
            Assert.True(again.Load(saved.CStr()) != null);
            saved.Destruct();
            again.ReleaseRef();
            long before = GC.GetAllocatedBytesForCurrentThread();
            var render = new EnbSkillRender();
            render.Init(data, null);
            render.SetSlot(skill);
            render.Step(false);
            render.ReleaseRef();
            meter = GC.GetAllocatedBytesForCurrentThread() - before;
            data.ReleaseRef();
        }
        Assert.Equal((used, handles), (Used, EnbRuntimeHeap.LiveOfThread));
        Assert.InRange(meter, 1, 12000); // 9672 for the drawing of one skill
        rig.Said.Clear();
    });
}
