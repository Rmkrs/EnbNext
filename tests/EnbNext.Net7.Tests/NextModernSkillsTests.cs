using System.Buffers.Binary;
using System.Text;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The skills and the missions of the Modern UI on the ported client beside the earlier client's (EnbInventoryUi.ModernSkills, .ModernMissions): what the server says is written into both trees, the same hand is on both, and both show, say, send and play
/// the same.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernSkillsTests : IDisposable
{
    private readonly NextModernChatTests _globals = new(); // the font, the host of the keys, the faults
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public NextModernSkillsTests() => EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;

    public void Dispose()
    {
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        _globals.Dispose();
    }

    private sealed class Tracked : IEnbOwnTrackedMissions
    {
        public readonly HashSet<int> All = [];
        public readonly List<int> Toggled = [];
        public bool IsTracked(int mission) => All.Contains(mission);
        public void Toggle(int mission)
        {
            Toggled.Add(mission);
            if (!All.Remove(mission)) All.Add(mission);
        }
    }

    /// <summary>Both clients with the same player.</summary>
    internal sealed class Both : IDisposable
    {
        public readonly NextModernInventoryTests.Pair Pair;
        public readonly EnbOwnCharacter Person;
        public readonly List<string> Wiki = [];
        private readonly Tracked _here = new();
        public int Compared;

        public EnbItemsTestWorld World => Pair.World;
        public EnbOwnSkills Skills => Person.Skills;
        public EnbOwnMissions Missions => Person.Missions;
        public EnbOwnFactions Factions => Person.Factions;

        public Both(NextModernInventoryTests.Pair pair, bool levels = false)
        {
            Pair = pair;
            Person = new(pair.Desk, World) { Tracked = _here, OpenWiki = Wiki.Add };
            if (!levels) Person.Skills.ShowsPerson = false; // the earlier client's window does not have them
            Person.Follow();
            pair.Desk.Followers.Add(Person.Skills);
            pair.Desk.Followers.Add(Person.Missions);
            pair.Desk.Followers.Add(Person.Factions);
            Kind(0, 0);
            for (int i = 0; i < 64; i++) Say(i, 0, 0, 0);
            Points(0);
            for (int i = 0; i < 32; i++) Faction(i, "", 0, 99);
            World.Now = 1000;
        }

        public void Dispose()
        {
            Pair.Desk.Followers.Remove(Person.Skills);
            Pair.Desk.Followers.Remove(Person.Missions);
            Pair.Desk.Followers.Remove(Person.Factions);
            Person.Leave();
            Assert.Null(Pair.Windows.OwnCharacter);
        }

        private Task<bool> Ask()
        {
            return Task.FromResult(true);
        }

        private void Set(EnbAuxDataValue<int>* here, string path, int value)
        {
            EnbItemsTestWorld.Set(here, value);
        }

        private void Set(EnbAuxDataValue<byte>* here, string path, bool value)
        {
            EnbItemsTestWorld.Set(here, (byte)(value ? 1 : 0));
        }

        private void Set(EnbAuxDataString* here, string path, string value)
        {
            EnbAnalyzeWindowTests.SetText(here, value);
        }

        private void Set(EnbAuxDataTime* here, string path, long value)
        {
            here->Value = value;
            here->Property.Vt->FinalizeIncomingUpdate(&here->Property, &here->Property);
        }

        public void Kind(int race, int profession)
        {
            EnbItemsTestWorld.Set(&World.Rpg->Race, (EnbPlayerRace)race);
            EnbItemsTestWorld.Set(&World.Rpg->Profession, (EnbPlayerProfession)profession);
        }

        public void Points(int points) => Set(&World.Rpg->SkillPoints, "RPGInfo.SkillPoints", points);

        public void Say(int skill, uint can, int level, int most, uint needs = 0, uint much = 0, uint costs = 0, int quest = 99, string only = "")
        {
            var here = (EnbSkillAuxData*)World.Rpg->Skills.Begin[skill];
            string path = $"RPGInfo.Skills.{skill}.";
            EnbItemsTestWorld.Set(&here->Availability, new EnbSkillAvailability { Value0 = can, Value4 = needs, Value8 = much, ValueC = costs });
            byte[] raw = new byte[16];
            for (int i = 0; i < 4; i++) BinaryPrimitives.WriteUInt32LittleEndian(raw.AsSpan(i * 4), i switch { 0 => can, 1 => needs, 2 => much, _ => costs });
            Set(&here->Level, path + "Level", level);
            Set(&here->MaxSkillLevels, path + "MaxSkillLevels", most);
            Set(&here->QuestOnlyLevels, path + "QuestOnlyLevels", quest);
            Set(&here->Affiliations, path + "Affiliations", only);
        }

        public EnbMissionAuxData* Place(int place) => (EnbMissionAuxData*)((EnbLocalPlayerAuxData*)World.Tree)->Missions.Begin[place];

        public void Give(int place, int id, string name, int began, int stage = 1, bool canGiveUp = true, string reward = "", string failure = "", string summary = "", int? count = null, params string[] steps)
        {
            var here = Place(place);
            string path = $"Missions.{place}.";
            Set(&here->ID, path + "ID", id);
            Set(&here->Name, path + "Name", name);
            Set(&here->StartTime, path + "StartTime", began);
            Set(&here->Stage, path + "Stage", stage);
            Set(&here->StageCount, path + "StageCount", count ?? steps.Length);
            Set(&here->IsForfeitable, path + "IsForfeitable", canGiveUp);
            Set(&here->Reward, path + "Reward", reward);
            Set(&here->FailureConsequence, path + "FailureConsequence", failure);
            Set(&here->Summary, path + "Summary", summary);
            End(place, 0);
            Time(place, null, null);
            for (int i = 0; i < 20; i++) Set(&((EnbMissionStageAuxData*)here->Stages.Begin[i])->Text, $"{path}Stages.{i}.Text", i < steps.Length ? steps[i] : "");
        }

        /// <summary>1 it is done, 2 it failed, 3 its time is over.</summary>
        public void End(int place, int how)
        {
            var here = Place(place);
            Set(&here->IsComplete, $"Missions.{place}.IsComplete", how == 1);
            Set(&here->IsFailed, $"Missions.{place}.IsFailed", how == 2);
            Set(&here->IsExpired, $"Missions.{place}.IsExpired", how == 3);
        }

        /// <summary>When the mission ends, and the stage it is in.</summary>
        public void Time(int place, long? mission, long? stage)
        {
            var here = Place(place);
            string path = $"Missions.{place}.";
            Set(&here->IsTimed, path + "IsTimed", mission is not null);
            Set(&here->ExpirationTime, path + "ExpirationTime", mission ?? 0);
            for (int i = 0; i < 20; i++) Set(&((EnbMissionStageAuxData*)here->Stages.Begin[i])->IsTimed, $"{path}Stages.{i}.IsTimed", stage is not null && i == here->Stage.Value - 1);
            Set(&here->StageExpirationTime, path + "StageExpirationTime", stage ?? 0);
        }

        private EnbReputationAuxData* Reputation => &((EnbLocalPlayerAuxData*)World.Tree)->Reputation;

        public void Faction(int place, string key, float standing, int order)
        {
            var here = (EnbFactionAuxData*)Reputation->Faction.Begin[place];
            string path = $"Reputation.Faction.{place}.";
            Set(&here->Name, path + "Name", key);
            Set(&here->Order, path + "Order", order);
            EnbItemsTestWorld.Set(&here->Reaction, standing);
        }

        public string FactionAt(int place) => Encoding.Latin1.GetString(EnbGadget.TextOf(((EnbFactionAuxData*)Reputation->Faction.Begin[place])->Name.Value));

        public void Belong(string to) => Set(&Reputation->Affiliation, "Reputation.Affiliation", to);

        public void Take(int place) => Give(place, -1, "", 0);

        public void Track(int mission)
        {
            _here.All.Add(mission);
        }

        // ---- a frame

        public void Frame()
        {
            Pair.Frame();
        }

        public void OpenSkills()
        {
            Assert.True(Pair.Windows.OnAction(0xA)); // the key "Character"
            Frame();
            Assert.True(Skills.IsOpen);
            SameDeeds("opened");
        }

        public void OpenFactions()
        {
            Person.Toggle(Factions); // the button of the row, and Next's own key
            Frame();
            Assert.True(Factions.IsOpen);
            SameDeeds("opened");
        }

        public void OpenMissions()
        {
            Assert.True(Pair.Windows.OnAction(0xB)); // the key "Missions"
            Frame();
            Assert.True(Missions.IsOpen);
            SameDeeds("opened");
        }

        // ---- how both look

        private EnbOwnWindow[] Windows => [.. ((EnbOwnWindow[])[Skills, Missions, Factions]).Where(w => w.IsOpen)];

        public static string IdOf(EnbOwnWindow window, int part, int index) => window is EnbOwnSkills ? part switch
        {
            EnbOwnWindow.Body => "mskill/frame",
            EnbOwnWindow.CloseButton => "mskill/close",
            EnbOwnCharacterPage.Pane => "mskill/detail",
            EnbOwnCharacterPage.PaneCross => "mskill/detail/close",
            EnbOwnSkills.Row => "mskill/row/" + index,
            EnbOwnSkills.Rank => $"mskill/row/{index / 16}/rank/{index % 16 + 1}",
            EnbOwnSkills.Up => $"mskill/row/{index}/up",
            EnbOwnSkills.Ability => "ability/" + index,
            EnbOwnSkills.Locked => $"mskill/row/{EnbSkillAbilities.Get(index).Skill14}/locked/{index}",
            EnbOwnSkills.Upgrade => "mskill/upgrade",
            _ => $"?{part}/{index}",
        }
        : window is EnbOwnFactions factions ? part switch
        {
            EnbOwnWindow.Body => "mfaction/frame",
            EnbOwnWindow.CloseButton => "mfaction/close",
            EnbOwnWindow.ScrollTrack => "mfaction/detail/text/scrollTrack",
            EnbOwnWindow.ScrollThumb => "mfaction/detail/text/scrollThumb",
            EnbOwnCharacterPage.Pane => "mfaction/detail",
            EnbOwnCharacterPage.PaneCross => "mfaction/detail/close",
            EnbOwnFactions.Row => "mfaction/row/" + factions.KeyAt(index),
            EnbOwnFactions.Word => index switch { 0 => "mfaction/hated", 1 => "mfaction/neutral", _ => "mfaction/loved" },
            EnbOwnFactions.Words_ => "mfaction/detail/text",
            _ => $"?{part}/{index}",
        }
        : part switch
        {
            EnbOwnWindow.Body => "mmission/frame",
            EnbOwnWindow.CloseButton => "mmission/close",
            EnbOwnWindow.ScrollTrack => "mmission/detail/text/scrollTrack",
            EnbOwnWindow.ScrollThumb => "mmission/detail/text/scrollThumb",
            EnbOwnCharacterPage.Pane => "mmission/detail",
            EnbOwnCharacterPage.PaneCross => "mmission/detail/close",
            EnbOwnMissions.Row => "mmission/row/" + index,
            EnbOwnMissions.Words_ => "mmission/detail/text",
            EnbOwnMissions.Track => "mmission/track",
            EnbOwnMissions.Wiki => "mmission/wiki",
            EnbOwnMissions.GiveUp => "mmission/forfeit",
            EnbOwnMissions.Yes => "mmission/forfeit/yes",
            EnbOwnMissions.No => "mmission/forfeit/no",
            _ => $"?{part}/{index}",
        };

        /// <summary>Both show the same, find the same places and say the same about each.</summary>
        public void Compare(string what)
        {
            var windows = Windows;
            Compared += NextModernSame.Compare(Pair.Desk, windows, what);
        }

        // ---- the same hand on both

        public void Point(EnbOwnWindow window, int part, int index = 0)
        {
            Pair.Point(new(1, 1)); // after a press the light comes back when the mouse moves
            To(window, part, index);
        }

        /// <summary>The mouse goes there from where it is.</summary>
        public void To(EnbOwnWindow window, int part, int index)
        {
            var hit = window.Hits.Last(h => (h.Part, h.Index) == (part, index));
            // On a small screen what stands beside the factions lies over the left part of their lines.
            Pair.Point(new(window is EnbOwnFactions && part == EnbOwnFactions.Row ? hit.Bounds.Right - 3 : hit.Bounds.X + Math.Min(3, hit.Bounds.Width / 2), hit.Bounds.Y + Math.Min(3, hit.Bounds.Height / 2)));
        }

        public void Click(byte button = 1)
        {
            Pair.Press(button);
            Pair.Release();
            Frame();
        }

        public void On(EnbOwnWindow window, int part, int index = 0, byte button = 1)
        {
            Point(window, part, index);
            Click(button);
        }

        /// <summary>The mouse on each place, one after the other.</summary>
        public void Everywhere(string what)
        {
            Pair.Point(new(1, 1));
            foreach (var window in Windows)
                foreach (var hit in window.Hits.ToArray())
                {
                    Point(window, hit.Part, hit.Index);
                    Compare($"{what}, mouse on {IdOf(window, hit.Part, hit.Index)}");
                }
        }

        /// <summary>What both have sent, and what was heard.</summary>
        public void SameDeeds(string what)
        {
            var here = World.SkillsTrained.Select(s => "train " + s).Concat(World.MissionsLeft.Select(m => (m.GivenUp ? "give up " : "clear ") + m.Mission));
            NextFixed.Is(what, here.ToArray(), _here.Toggled.ToArray(), Pair.Sounds.ToArray());
            World.SkillsTrained.Clear();
            World.MissionsLeft.Clear();
            Pair.Sounds.Clear();
        }
    }

    internal static void With(Action<Both> body, double scale = 1, bool levels = false) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var pair = new NextModernInventoryTests.Pair(rig, world, view, scale);
        _ = EnbSkillAbilities.Count; // read now: the installed file leaves numbers out, which is reported
        rig.Said.Clear();
        using (var both = new Both(pair, levels)) body(both);
        Assert.Empty(rig.Said);
    });

    // Those a player of that kind can have, with every state the server can say.
    private static void Learn(Both both, Random random, uint kind)
    {
        for (int i = 0; i < EnbSkillNames.Count; i++) Learn(both, random, i, EnbSkillNames.GetMostLevel(i, kind));
        both.Points(random.Next(30));
    }

    private static readonly uint[] s_needs = [0, 0, 0, 0, 1, 2, 8, 0x10, 0x20, 0x40, 0x80, 0x41, 0x82, 3];

    private static void Learn(Both both, Random random, int skill, int most)
    {
        // At the ninth level the server says that there is no higher one.
        int level = random.Next(most + 1);
        both.Say(skill, most == 0 ? (uint)random.Next(2) : (uint)random.Next(2, 6), level, most, s_needs[random.Next(s_needs.Length)] | (level == 9 ? 0x40u : 0), (uint)random.Next(150), (uint)random.Next(4), random.Next(4) == 0 ? random.Next(most + 1) : 99, random.Next(2) == 0 ? "" : "Progen");
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 0, 0)]
    [InlineData(1.25, 1, 1)]
    [InlineData(1, 1, 2)]
    [InlineData(1.5, 2, 0)]
    [InlineData(1, 2, 2)]
    public void TheSkillsLookAsTodays(double scale, int race, int profession) => With(both =>
    {
        both.Kind(race, profession);
        both.OpenSkills();
        both.Compare("none");
        Learn(both, new Random(race * 3 + profession), (uint)(race * 3 + profession));
        both.Frame();
        both.Everywhere("the list");
        // What each brings.
        foreach (int skill in both.Skills.Hits.Where(h => h.Part == EnbOwnSkills.Row).Select(h => h.Index).ToArray())
        {
            if (both.Skills.Chosen != -1) both.On(both.Skills, EnbOwnCharacterPage.PaneCross);
            both.On(both.Skills, EnbOwnSkills.Row, skill);
            Assert.Equal(skill, both.Skills.Chosen);
            both.Compare("beside: " + skill);
            foreach (int part in new[] { EnbOwnCharacterPage.Pane, EnbOwnCharacterPage.PaneCross, EnbOwnSkills.Upgrade })
            {
                if (!both.Skills.Hits.Any(h => h.Part == part)) continue;
                both.Point(both.Skills, part, part == EnbOwnSkills.Upgrade ? skill : 0);
                both.Compare($"beside: {skill}, mouse on {part}");
            }
        }
        both.SameDeeds("looked at all");
        Assert.True(both.Compared > 5000, both.Compared.ToString());
    }, scale);

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSameClicksOnTheSkillsDoTheSame() => With(both =>
    {
        var random = new Random(298);
        Learn(both, random, 0);
        both.OpenSkills();
        int trained = 0, chosen = 0;
        for (int step = 0; step < 400; step++)
        {
            string what = "step " + step;
            void Update()
            {
                int skill = random.Next(EnbSkillNames.Count);
                Learn(both, random, skill, EnbSkillNames.GetMostLevel(skill, 0));
                if (random.Next(3) == 0) both.Points(random.Next(30));
                both.Frame();
            }

            if (random.Next(4) == 0) Update();
            var hits = both.Skills.Hits.Where(h => h.Part != EnbOwnWindow.CloseButton && h.Part != EnbOwnWindow.Gear && h.Part != EnbOwnWindow.Body).ToArray();
            // The button more often than one of some hundred places.
            var hit = random.Next(3) == 0 && hits.Any(h => h.Part == EnbOwnSkills.Upgrade) ? hits.Single(h => h.Part == EnbOwnSkills.Upgrade) : hits[random.Next(hits.Length)];
            both.Point(both.Skills, hit.Part, hit.Index);
            both.Compare(what);
            both.Pair.Press((byte)(random.Next(5) == 0 ? 2 : 1));
            both.Compare(what + " pressed");
            both.Pair.Release();
            both.Frame();
            trained += both.World.SkillsTrained.Count;
            if (both.Skills.Chosen >= 0) chosen++;
            both.SameDeeds(what);
            both.Compare(what + " let go");
        }
        Assert.True(trained > 10 && chosen > 100, $"{trained} {chosen}");
    });

    /// <summary>Edit mode scales any part. So the whole window lies where the player's layout puts it and as large, its icons too; the mouse finds each place there, and it goes with the mouse when it is moved.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1.5, .08, .05)]
    [InlineData(.6, .3, .2)]
    public void EditModeScalesTheWindowWithItsIcons(double larger, double x, double y) => With(both =>
    {
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-scaled-" + Guid.NewGuid().ToString("N"));
        var layout = new EnbUiLayoutProfiles(Path.Combine(folder, "layouts.json"));
        try
        {
            var desk = both.Pair.Desk;
            layout.SetContext(false, desk.Size);
            layout.Begin();
            layout.Create("Mine", false);
            var placement = new EnbUiPlacement(x, y, larger);
            foreach (var group in new[] { EnbUiGroup.ModernSkills, EnbUiGroup.ModernMissions, EnbUiGroup.ModernFactions, EnbUiGroup.ModernInventory, EnbUiGroup.ModernCommands }) layout.Set(group, placement);
            Assert.True(layout.Save(), layout.Error);
            Learn(both, new Random(5), 0);
            for (int i = 0; i < 40; i++) both.Give(i % 12, 700 + i % 12, "Mission " + i % 12, 5, steps: "Go");
            var skills = both.Skills;
            both.OpenSkills();
            both.Pair.Frame();
            int things = skills.Elements.Count(), icons = skills.Elements.OfType<EnbOwnIcon>().Count();
            Assert.True(icons > 3);
            desk.Layout = layout;
            var commands = (EnbOwnCommands)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(EnbOwnCommands));
            var hold = both.Pair.Here;
            Assert.Equal([EnbUiGroup.ModernSkills, EnbUiGroup.ModernMissions, EnbUiGroup.ModernFactions, EnbUiGroup.ModernInventory, EnbUiGroup.ModernCommands], new EnbOwnWindow[] { skills, both.Missions, both.Factions, hold, commands }.Select(static w => w.AsAWhole));
            skills.Dirty();
            both.Pair.Frame();
            Assert.Equal((things, icons), (skills.Elements.Count(), skills.Elements.OfType<EnbOwnIcon>().Count()));
            // All that is drawn and all that is hit goes by the layout.
            var items = (System.Collections.IList)typeof(EnbOwnWindow).GetField("_items", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(skills)!;
            foreach (object item in items) Assert.Equal(EnbUiGroup.ModernSkills, item.GetType().GetProperty("Group")!.GetValue(item));
            Assert.All(skills.Hits, static h => Assert.Equal(EnbUiGroup.ModernSkills, h.Group));
            var row = skills.Hits.First(static h => h.Part == EnbOwnSkills.Row);
            var there = placement.Apply(row.Bounds, desk.Size);
            both.Pair.Point(new(there.X + 3, there.Center.Y));
            Assert.Equal((EnbOwnSkills.Row, row.Index), skills.Hover);
            both.Pair.Point(new(there.X + 3, there.Y - 1));
            Assert.NotEqual((EnbOwnSkills.Row, row.Index), skills.Hover);

            // Moved by its title: what the hand holds stays under it.
            var title = placement.Apply(new EnbUiPoint(skills.Bounds.X + 30, skills.Bounds.Y + 8), desk.Size);
            var before = placement.Apply(skills.Bounds, desk.Size);
            both.Pair.Point(title);
            Assert.Same(skills, desk.WindowAt(title));
            both.Pair.Press(1);
            both.Pair.Point(new(title.X + 24, title.Y + 30));
            both.Pair.Release();
            both.Pair.Frame();
            var after = placement.Apply(skills.Bounds, desk.Size);
            Assert.True(Math.Abs(after.X - before.X - 24) <= larger && Math.Abs(after.Y - before.Y - 30) <= larger, $"{before} {after}");
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    });

    /// <summary>The level of the player and what it is made of stand at the top, each once, and follow the server; at the bottom are his points alone.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.5)]
    public void TheLevelOfThePlayerStandsThereToo(double scale) => With(both =>
    {
        both.Say(1, 4, 1, 9, costs: 2);
        both.Points(12);
        both.OpenSkills();
        const System.Reflection.BindingFlags Own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        (string Text, EnbUiRect At, float Size, EnbRgb Colour)[] Texts() => [.. both.Skills.Elements.OfType<EnbInterfaceTextElement>().Where(e => e.TextStorage.Texture is { } own && ReferenceEquals(own, e.Texture)).Select(e => (new string((char[])typeof(EnbModernTextSlot).GetField("_text", Own)!.GetValue(e.TextStorage)!, 0, (int)typeof(EnbModernTextSlot).GetField("_length", Own)!.GetValue(e.TextStorage)!), e.Bounds, e.TextStorage.Size, e.TextStorage.Color))];
        // A new player is at level 0, and sees that.
        var rpg = both.World.Rpg;
        foreach (var (combat, explore, trade) in new[] { (0, 0, 0), (0, 3, 0), (12, 10, 9), (12, 10, 10), (50, 50, 50) })
        {
            EnbItemsTestWorld.Set(&rpg->CombatLevel, combat);
            EnbItemsTestWorld.Set(&rpg->ExploreLevel, explore);
            EnbItemsTestWorld.Set(&rpg->TradeLevel, trade);
            both.Pair.Frame();
            var all = Texts();
            double row = both.Skills.Hits.First(static h => h.Part == EnbOwnSkills.Row).Bounds.Y;
            string[] words = [$"Level {combat + explore + trade}", $"Combat {combat}", $"Exploration {explore}", $"Trade {trade}"];
            var line = words.Select(w => Assert.Single(all, e => e.Text == w)).ToArray();
            Assert.All(line, e => Assert.True(e.At.Bottom < row && e.At.X > both.Skills.Bounds.X && e.At.Right < both.Skills.Bounds.Right, $"{e.Text} {e.At}"));
            Assert.Equal(EnbOwnExperience.Colours, line[1..].Select(static e => e.Colour));
            Assert.Equal(["Skill points available: ", "12"], all[^2..].Select(static e => e.Text));
            Assert.NotEqual(all[^2].Colour, all[^1].Colour);
        }

        for (int i = 0; i < 5; i++) both.Pair.Frame();
        int laidOut = both.Skills.Layouts;
        for (int i = 0; i < 5; i++) both.Pair.Frame();
        Assert.Equal(laidOut, both.Skills.Layouts);
    }, scale, levels: true);

    /// <summary>Where he is registered stands on a line of its own under the head, as the server says it, and not at all before it has; what is too long is cut, and the tooltip has all of it. The window is one line higher for it and no wider.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.5)]
    public void WhereHeIsRegistered(double scale) => With(both =>
    {
        both.Say(1, 4, 1, 9, costs: 2);
        both.Points(12);
        both.OpenSkills();
        const System.Reflection.BindingFlags Own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        (string Text, EnbUiRect At)[] Texts() => [.. both.Skills.Elements.OfType<EnbInterfaceTextElement>().Where(e => e.TextStorage.Texture is { } own && ReferenceEquals(own, e.Texture)).Select(e => (new string((char[])typeof(EnbModernTextSlot).GetField("_text", Own)!.GetValue(e.TextStorage)!, 0, (int)typeof(EnbModernTextSlot).GetField("_length", Own)!.GetValue(e.TextStorage)!), e.Bounds))];
        Assert.DoesNotContain(Texts(), static t => t.Text.StartsWith("Registered", StringComparison.Ordinal));
        var tree = (EnbLocalPlayerAuxData*)both.World.Tree;
        var before = both.Skills.Bounds;
        foreach (var (station, sector, said) in new[] { ("Friendship 7", "Glenn", "Friendship 7, Glenn"), ("Net-7 SOL", "", "Net-7 SOL"), ("A station with a name that is longer than any other station", "A sector with a name that is as long as that", "A station with a name that is longer than any other station, A sector with a name that is as long as that") })
        {
            EnbAnalyzeWindowTests.SetText(&tree->RegistrationStarbase, station);
            EnbAnalyzeWindowTests.SetText(&tree->RegistrationStarbaseSector, sector);
            both.Pair.Frame();
            var all = Texts();
            var label = Assert.Single(all, static t => t.Text == "Registered at: ");
            var line = Assert.Single(all, t => t != label && Math.Abs(t.At.Center.Y - label.At.Center.Y) < 3);
            bool isCut = line.Text != said;
            Assert.Equal(station.Length > 20, isCut);
            Assert.True(!isCut || line.Text[^1] == '\u2026' && said.StartsWith(line.Text[..^1], StringComparison.Ordinal), line.Text);
            var (rows, window) = (both.Skills.Hits.First(static h => h.Part == EnbOwnSkills.Row).Bounds, both.Skills.Bounds);
            var bars = both.Skills.Hits.Where(static h => h.Part == EnbOwnSkills.Learning).ToArray();
            Assert.True(line.At.X > label.At.X && line.At.Right < window.Right && label.At.Bottom <= rows.Y + 2 && bars.All(b => b.Bounds.Bottom <= label.At.Y + 4), $"{line} {label} {rows} {window}");
            Assert.Equal((before.Width, 22 * both.Pair.Desk.Unit), (window.Width, Math.Round(window.Height - before.Height, 6)));
            Assert.Equal(isCut ? [said] : [], both.Skills.Hits.Where(static h => h.Part == EnbOwnSkills.Station).Select(static h => h.Tip));
        }

        int laidOut = both.Skills.Layouts;
        for (int i = 0; i < 5; i++) both.Pair.Frame();
        Assert.Equal(laidOut, both.Skills.Layouts);
        EnbAnalyzeWindowTests.SetText(&tree->RegistrationStarbase, "");
        EnbAnalyzeWindowTests.SetText(&tree->RegistrationStarbaseSector, "");
    }, scale, levels: true);

    /// <summary>At the top stand his face, his name, race and profession and level, and the three bars, which say what those at the bottom of the screen say. It is there only while the window is, and a quiet frame lays nothing out.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.5)]
    public void TheTopSaysWhoHeIs(double scale) => With(both =>
    {
        both.World.PlayerId112C = 7;
        var person = both.World.People[7] = EnbSkillPageTests.Person(1, 2, "Jenna");
        both.Kind(1, 2);
        both.Say(1, 4, 1, 9, costs: 2);
        EnbItemsTestWorld.Set(&both.World.Rpg->ExploreLevel, 37);
        EnbItemsTestWorld.Set(&both.World.Rpg->ExploreExp, .31f);
        int held = person.RefCount;
        both.OpenSkills();
        var skills = both.Skills;
        var face = Assert.Single(skills.Elements.OfType<EnbOwnView>());
        var bars = skills.Elements.OfType<EnbOwnModel>().ToArray();
        Assert.Equal([0f, .31f, 0f], bars.Select(static b => b.Filled));
        double rows = skills.Hits.First(static h => h.Part == EnbOwnSkills.Row).Bounds.Y;
        Assert.All(bars.Select(static b => b.Bounds).Append(face.Bounds), at => Assert.True(at.Y > skills.Bounds.Y && at.Bottom < rows && at.X > skills.Bounds.X && at.Right < skills.Bounds.Right, $"{at} in {skills.Bounds}"));
        var row = new EnbOwnExperience(both.Pair.Desk, () => both.World);
        Assert.True(row.Open());
        both.Frame();
        for (int i = 0; i < 3; i++)
        {
            both.Point(skills, EnbOwnSkills.Learning, i);
            string? here = skills.Tip;
            Assert.StartsWith(i == 1 ? "Exploration level 37\n" : i == 0 ? "Combat level 0\n" : "Trade level 0\n", here);
            both.Point(row, EnbOwnExperience.Kind, i);
            Assert.Equal(here, row.Tip);
        }

        row.Close();
        both.Pair.Point(new(1, 1));
        for (int i = 0; i < 5; i++) both.Pair.Frame();
        int laidOut = skills.Layouts;
        for (int i = 0; i < 5; i++) both.Pair.Frame();
        Assert.Equal(laidOut, skills.Layouts);
        skills.Close();
        Assert.Equal(held, person.RefCount);
        both.World.People.Clear();
        both.World.PlayerId112C = 0;
        person.ReleaseRef();
    }, scale, levels: true);

    /// <summary>On the smallest screen, with the most skills a player can have, the window is whole: the room around the top gives way, and nothing of it gets smaller.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OnTheSmallestScreenItIsWhole() => With(both =>
    {
        const uint Kind = 5;
        both.Kind((int)Kind / 3, (int)Kind % 3);
        for (int i = 0; i < EnbSkillNames.Count; i++) if (EnbSkillNames.GetMostLevel(i, Kind) is > 0 and var most) both.Say(i, 4, 1, most, costs: 2);
        both.World.PlayerId112C = 7;
        var person = both.World.People[7] = EnbSkillPageTests.Person(1, 2, "Jenna");
        both.Person.Toggle(both.Skills);
        both.Frame();
        var skills = both.Skills;
        Assert.Equal(480, both.Pair.Desk.Size.Height);
        Assert.Equal(19, skills.Hits.Count(static h => h.Part == EnbOwnSkills.Row));
        Assert.True(skills.Bounds.Y >= 0 && skills.Bounds.Bottom <= 480, skills.Bounds.ToString());
        double unit = both.Pair.Desk.Unit;
        Assert.Equal(56 * unit, Assert.Single(skills.Elements.OfType<EnbOwnView>()).Bounds.Height, 1);
        // There is no line for the station: it stands beside the points.
        var tree = (EnbLocalPlayerAuxData*)both.World.Tree;
        var without = skills.Bounds;
        EnbAnalyzeWindowTests.SetText(&tree->RegistrationStarbase, "A station with a name that is longer than any other station");
        both.Frame();
        Assert.Equal(without, skills.Bounds);
        var station = Assert.Single(skills.Hits, static h => h.Part == EnbOwnSkills.Station);
        Assert.True(station.Bounds.Y >= skills.Hits.Last(static h => h.Part == EnbOwnSkills.Row).Bounds.Bottom && station.Bounds.Right <= without.Right, station.ToString());
        EnbAnalyzeWindowTests.SetText(&tree->RegistrationStarbase, "");
        both.Frame();
        var rows = skills.Hits.Where(static h => h.Part == EnbOwnSkills.Row).Select(static h => h.Bounds).ToArray();
        Assert.All(rows, r => Assert.Equal(Math.Round(26 * unit), r.Height));
        Assert.All(skills.Hits.Where(static h => h.Part == EnbOwnSkills.Learning), h => Assert.True(h.Bounds.Bottom <= rows[0].Y + 1, $"{h.Bounds} {rows[0]}"));
        skills.Close();
        both.World.People.Clear();
        both.World.PlayerId112C = 0;
        person.ReleaseRef();
    }, 1.6, levels: true);

    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherSkillUnderAHeldButtonIsNotTrained() => With(both =>
    {
        both.Say(1, 4, 1, 9, costs: 2);
        both.OpenSkills();
        both.On(both.Skills, EnbOwnSkills.Row, 1);
        both.Point(both.Skills, EnbOwnSkills.Upgrade, 1);
        both.Pair.Press(1);
        // The points were spent elsewhere, and the frame with that is not drawn yet.
        both.Say(1, 4, 1, 9, needs: 2, costs: 2);
        both.Pair.Put(1, 0x1000);
        Assert.Empty(both.World.SkillsTrained);
        both.Frame();
        both.Compare("not any more");
        // Taken away altogether: what stood beside the list goes with it.
        both.Say(1, 0, 0, 0);
        both.Frame();
        Assert.Equal(-1, both.Skills.Chosen);
        both.Compare("gone");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsSaidFollowsTheServerWhileTheMouseRests() => With(both =>
    {
        int ability = Enumerable.Range(0, EnbSkillAbilities.Count).First(i => EnbSkillAbilities.Get(i) is { IsActivated1C: true, MinLevel18: 3 } a && EnbSkillNames.GetMostLevel(a.Skill14, 0) >= 5), skill = EnbSkillAbilities.Get(ability).Skill14;
        both.Say(skill, 4, 2, 5, costs: 1);
        both.OpenSkills();
        foreach (var (part, index) in new[] { (EnbOwnSkills.Row, skill), (EnbOwnSkills.Locked, ability), (EnbOwnSkills.Up, skill), (EnbOwnSkills.Rank, EnbOwnSkills.RankOf(skill, 1)) })
        {
            both.Say(skill, 4, 2, 5, costs: 1);
            both.Frame();
            both.Point(both.Skills, part, index);
            both.Compare("before");
            // Another price, another level, and a highest one that is not that of his kind.
            both.Say(skill, 4, 2, 5, costs: 7);
            both.Frame();
            both.Compare("the price");
            both.Say(skill, 4, 1, 4, costs: 7);
            both.Frame();
            both.Compare("the level");
            both.Points(3);
            both.Frame();
            both.Compare("the points");
        }
    });

    private static readonly string[] s_names = ["A Short One", "The Longest Way Round the Whole of the Galaxy and Back Again", "Plague", "The <b>Marked</b> One", "One > Two"];
    private static readonly string[] s_steps =
    [
        "Go there.", "Speak with <Player> Loki on the <i>Bridge</i> of the station and tell him that nothing at all has happened since the last time you met.", "Only a > stands here", "Two lines\\nof a text\nthat go on", "Bring 12/20 pieces (all of them)",
        "Wait", "A word thatisverylongandhasnoplacewhereitcouldbebrokenintotwobecausenobodythoughtofthatwhenitwaswritten and more",
    ];

    private static void Give(Both both, Random random, int place)
    {
        if (random.Next(5) == 0)
        {
            both.Take(place);
            return;
        }
        int count = 1 + random.Next(random.Next(3) == 0 ? 20 : 4);
        string Some(string text) => random.Next(2) == 0 ? "" : text;
        both.Give(place, 500 + random.Next(20) * 20 + place, s_names[random.Next(s_names.Length)], random.Next(4) * 100, 1 + random.Next(count), random.Next(3) != 0, Some("100 credits"), Some("Lost <x>reputation</x>"), Some(string.Join(" ", Enumerable.Repeat(s_steps[random.Next(s_steps.Length)], 1 + random.Next(6)))),
            random.Next(8) == 0 ? 0 : null, [.. Enumerable.Range(0, count).Select(_ => s_steps[random.Next(s_steps.Length)])]);
        if (random.Next(3) == 0) both.End(place, 1 + random.Next(3));
        both.Time(place, random.Next(3) == 0 ? both.World.Now + random.Next(8_000_000) : null, random.Next(4) == 0 ? both.World.Now + random.Next(200_000) : null);
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1)]
    [InlineData(1.25, 2)]
    [InlineData(1.5, 3)]
    public void TheMissionsLookAsTodays(double scale, int seed) => With(both =>
    {
        both.OpenMissions();
        both.Compare("none");
        var random = new Random(seed);
        for (int round = 0; round < 3; round++)
        {
            for (int i = 0; i < 12; i++) Give(both, random, i);
            both.Frame();
            both.Everywhere("the list " + round);
            foreach (int mission in both.Missions.Hits.Where(h => h.Part == EnbOwnMissions.Row).Select(h => h.Index).ToArray())
            {
                // What stands beside the list lies over it on a small screen.
                if (both.Missions.Chosen != -1) both.On(both.Missions, EnbOwnCharacterPage.PaneCross);
                both.On(both.Missions, EnbOwnMissions.Row, mission);
                Assert.Equal(mission, both.Missions.Chosen);
                both.Compare("beside: " + mission);
                foreach (var hit in both.Missions.Hits.Where(h => h.Part is not (EnbOwnMissions.Row or EnbOwnWindow.Body)).ToArray())
                {
                    both.Point(both.Missions, hit.Part, hit.Index);
                    both.Compare($"beside: {mission}, mouse on {Both.IdOf(both.Missions, hit.Part, hit.Index)}");
                }
            }
            both.SameDeeds("looked at all");
        }
        Assert.True(both.Compared > 5000, both.Compared.ToString());
    }, scale);

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSameClicksOnTheMissionsDoTheSame() => With(both =>
    {
        var random = new Random(41);
        for (int i = 0; i < 6; i++) Give(both, random, i);
        both.OpenMissions();
        int left = 0, asked = 0, turned = 0;
        for (int step = 0; step < 900; step++)
        {
            string what = "step " + step;
            both.World.Now += (uint)random.Next(3000);
            if (random.Next(4) == 0) Give(both, random, random.Next(8));
            both.Frame();
            var hits = both.Missions.Hits.Where(h => h.Part is not (EnbOwnWindow.CloseButton or EnbOwnWindow.Gear or EnbOwnWindow.Body or EnbOwnMissions.Wiki)).ToArray();
            if (hits.Length == 0) continue;
            var others = hits.Where(h => h.Part != EnbOwnMissions.Row).ToArray();
            var hit = others.Length > 0 && random.Next(4) != 0 ? others[random.Next(others.Length)] : hits[random.Next(hits.Length)];
            both.Point(both.Missions, hit.Part, hit.Index);
            both.Compare(what);
            if (random.Next(3) == 0)
            {
                int by = random.Next(2) * 2 - 1;
                both.Pair.Put((ushort)(by > 0 ? 0x101 : 0x102));
                both.Frame();
                turned++;
            }
            else both.Click((byte)(random.Next(6) == 0 ? 2 : 1));
            left += both.World.MissionsLeft.Count;
            if (both.Missions.Asks) asked++;
            both.SameDeeds(what);
            both.Compare(what + " done");
        }
        Assert.True(left > 20 && asked > 20 && turned > 50, $"{left} {asked} {turned}");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheTextBeginsAtItsTopAndTheTimeRuns() => With(both =>
    {
        for (int i = 0; i < 3; i++) both.Give(i, 700 + i, "Mission " + i, 5 - i, summary: string.Join(" ", Enumerable.Repeat(s_steps[1], 40)), steps: ["Go", "Come"]);
        both.Time(2, both.World.Now + 200_000, null);
        both.OpenMissions();
        both.On(both.Missions, EnbOwnMissions.Row, 700);
        void Turn(int part, int index, string what)
        {
            both.Point(both.Missions, part, index);
            both.Pair.Put(0x102);
            both.Frame();
            both.Compare(what);
        }

        both.SameDeeds("opened");
        Turn(EnbOwnMissions.Words_, 0, "turned");
        Turn(EnbOwnMissions.Row, 702, "turned over the list");
        // A page of the text with either button.
        foreach (byte button in new byte[] { 1, 2 })
        {
            both.Pair.Point(new(1, 1));
            var track = both.Missions.Hits.Last(h => h.Part == EnbOwnWindow.ScrollTrack).Bounds;
            both.Pair.Point(new(track.Center.X, track.Bottom - 2));
            both.Click(button);
            both.SameDeeds("a page with " + button);
            both.Compare("a page with " + button);
        }
        both.On(both.Missions, EnbOwnMissions.Row, 701);
        both.Compare("another one");
        both.Point(both.Missions, EnbOwnMissions.Row, 702);
        for (int i = 0; i < 6; i++)
        {
            both.World.Now += 47_000;
            both.Frame();
            both.Compare("later " + i);
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientOpensThem() => With(both =>
    {
        both.Say(1, 4, 1, 9, costs: 2);
        both.Give(0, 700, "One", 5, steps: "Go");
        both.Give(1, 701, "Two", 4, steps: "Come");
        both.Frame();
        var windows = both.Pair.Windows;
        var triggers = both.World.Triggers;
        triggers.Clear();
        // By its key and by its button, each opens and closes it; the client's own window is never open.
        foreach (int id in new[] { 0xA, 2 })
        {
            Assert.True(windows.OnAction(id));
            both.Frame();
            Assert.True(both.Skills.IsOpen && !both.Missions.IsOpen && windows.CharacterA4 is not { Open7C: true });
            Assert.True(windows.OnAction(id));
            both.Frame();
            Assert.False(both.Skills.IsOpen);
            Assert.Equal([2, 4, 3], triggers); // as the client's window tells it (00695780, 00573E80, 00695A00)
            triggers.Clear();
        }
        // Both at once; the server hears that all is closed with the last one.
        windows.OnAction(0xA);
        windows.OnAction(0xB);
        both.Frame();
        Assert.True(both.Skills.IsOpen && both.Missions.IsOpen);
        both.On(both.Missions, EnbOwnMissions.Row, 700);
        both.On(both.Missions, EnbOwnMissions.Row, 701);
        both.On(both.Missions, EnbOwnMissions.Row, 701);
        Assert.Equal([2, 4, 5, 8, 9, 8, 9], triggers); // the text of a mission: 005C5DB0
        triggers.Clear();
        both.On(both.Skills, EnbOwnWindow.CloseButton, 0, 2); // the right button too
        Assert.False(both.Skills.IsOpen);
        Assert.Empty(triggers);
        both.On(both.Missions, EnbOwnWindow.CloseButton, 0, 2);
        Assert.True(both.Missions.IsOpen); // but not here
        both.On(both.Missions, EnbOwnWindow.CloseButton);
        Assert.False(both.Missions.IsOpen);
        Assert.Equal([3], triggers);
        // What was chosen is not there when it is opened again.
        windows.OnAction(0xB);
        both.Frame();
        both.On(both.Missions, EnbOwnMissions.Row, 700);
        Assert.Equal(700, both.Missions.Chosen);
        windows.OnAction(0xB);
        windows.OnAction(0xB);
        both.Frame();
        Assert.Equal((true, -1), (both.Missions.IsOpen, both.Missions.Chosen));
        windows.OnAction(0xB);
        both.Frame();
        // Another sector closes them.
        windows.OnAction(0xA);
        windows.OnAction(0xB);
        both.Frame();
        windows.CloseAll();
        both.Frame();
        Assert.False(both.Skills.IsOpen || both.Missions.IsOpen || both.Skills.IsWanted || both.Missions.IsWanted);
        // The mission that somebody asks for (the tracker): opened with it, or in front.
        both.Pair.Sounds.Clear();
        Assert.False(both.Person.ShowMission(9));
        Assert.True(both.Person.ShowMission(701));
        both.Frame();
        Assert.Equal((true, 701), (both.Missions.IsOpen, both.Missions.Chosen));
        Assert.True(both.Person.ShowMission(700));
        Assert.Equal(700, both.Missions.Chosen);
        Assert.Equal(["TextClick03.wav", "TextClick03.wav"], both.Pair.Sounds);
        both.On(both.Missions, EnbOwnMissions.Wiki, 700);
        Assert.Equal(["One"], both.Wiki);
        // Without what they need there are no such buttons.
        (both.Person.OpenWiki, both.Person.Tracked) = (null, null);
        both.Frame();
        Assert.DoesNotContain(both.Missions.Hits, h => h.Part is EnbOwnMissions.Wiki or EnbOwnMissions.Track);
        // The Modern UI goes: the client's own window opens again.
        both.Person.Leave();
        Assert.Null(windows.OwnCharacter);
        Assert.False(both.Missions.IsOpen);
        both.Person.Follow();
    });

    /// <summary>The right button on a line of the missions does what "Track" and "Untrack" do, and the line shows it; the text beside the list stays as it is. Nothing of a mission that is over, and nothing at all without the tracker.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ARightClickTracksAMission() => With(both =>
    {
        for (int i = 0; i < 3; i++) both.Give(i, 700 + i, "Mission " + i, 5 - i, steps: "Go");
        both.End(2, 1);
        both.OpenMissions();
        var tracked = both.Person.Tracked!;
        string TipOf(int mission) => both.Missions.Hits.Single(h => h.Part == EnbOwnMissions.Row && h.Index == mission).Tip!;
        int Things()
        {
            both.Pair.Point(new(1, 1)); // no light on a line
            both.Frame();
            return both.Missions.Elements.Count();
        }

        both.Point(both.Missions, EnbOwnMissions.Row, 700);
        both.Frame();
        int plain = Things();
        Assert.EndsWith("\nRight-click to track", TipOf(700));
        both.Pair.Sounds.Clear();
        both.On(both.Missions, EnbOwnMissions.Row, 700, 2);
        both.Frame();
        Assert.Equal((true, false, -1), (tracked.IsTracked(700), tracked.IsTracked(701), both.Missions.Chosen));
        Assert.Equal(["TextClick03.wav"], both.Pair.Sounds);
        Assert.EndsWith("\nRight-click to stop tracking", TipOf(700));
        Assert.Equal(plain + 1, Things()); // its sign
        both.On(both.Missions, EnbOwnMissions.Row, 700, 2);
        both.Frame();
        Assert.False(tracked.IsTracked(700));
        Assert.Equal(plain, Things());

        // Another one while the first is read, and tracked from elsewhere.
        both.On(both.Missions, EnbOwnMissions.Row, 700);
        both.On(both.Missions, EnbOwnMissions.Row, 701, 2);
        Assert.Equal((700, true), (both.Missions.Chosen, tracked.IsTracked(701)));
        tracked.Toggle(701);
        both.Frame();
        Assert.EndsWith("\nRight-click to track", TipOf(701));

        both.Pair.Sounds.Clear();
        both.On(both.Missions, EnbOwnMissions.Row, 702, 2);
        Assert.False(tracked.IsTracked(702));
        Assert.EndsWith("\nClick for details", TipOf(702));
        both.Person.Tracked = null;
        both.Frame();
        both.On(both.Missions, EnbOwnMissions.Row, 700, 2);
        Assert.False(tracked.IsTracked(700));
        Assert.EndsWith("\nClick for details", TipOf(700));
        Assert.Empty(both.Pair.Sounds);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void EscapeGoesOneStepBack() => With(both =>
    {
        both.Say(1, 4, 1, 9);
        both.Give(0, 700, "One", 5, steps: "Go");
        both.OpenSkills();
        both.On(both.Skills, EnbOwnSkills.Row, 1);
        Assert.True(both.Pair.Put(0x1B));
        Assert.Equal((-1, true), (both.Skills.Chosen, both.Skills.IsOpen));
        Assert.True(both.Pair.Put(0x1B));
        Assert.False(both.Skills.IsOpen);
        both.Frame();
        both.OpenMissions();
        both.On(both.Missions, EnbOwnMissions.Row, 700);
        both.On(both.Missions, EnbOwnMissions.GiveUp, 700);
        Assert.True(both.Missions.Asks);
        for (int step = 0; step < 3; step++)
        {
            Assert.True(both.Pair.Put(0x1B));
            both.Frame();
            both.Compare("Escape " + step);
        }
        Assert.False(both.Missions.IsOpen);
        Assert.Empty(both.World.MissionsLeft);
        both.SameDeeds("Escape");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void NothingIsGivenUpWhileSomebodyTalks() => With(both =>
    {
        both.Give(0, 700, "One", 5, steps: "Go");
        both.Give(1, 701, "Two", 4, steps: "Go");
        both.End(1, 1);
        both.OpenMissions();
        both.On(both.Missions, EnbOwnMissions.Row, 700);
        // Somebody begins to talk while the button is held.
        both.Point(both.Missions, EnbOwnMissions.GiveUp, 700);
        both.Pair.Press(1);
        both.Pair.Sounds.Clear();
        both.World.IsTalkOpen1298 = true;
        both.Pair.Release();
        Assert.False(both.Missions.Asks);
        Assert.Empty(both.Pair.Sounds);
        both.World.IsTalkOpen1298 = false;
        both.Pair.Frame();
        both.On(both.Missions, EnbOwnMissions.GiveUp, 700);
        Assert.True(both.Missions.Asks);
        both.World.IsTalkOpen1298 = true;
        both.Pair.Frame();
        Assert.False(both.Missions.Asks);
        both.On(both.Missions, EnbOwnMissions.GiveUp, 700);
        Assert.False(both.Missions.Asks);
        // One that is over can go.
        both.On(both.Missions, EnbOwnMissions.Row, 701);
        both.On(both.Missions, EnbOwnMissions.GiveUp, 701);
        Assert.Equal([(701, false)], both.World.MissionsLeft);
        both.World.IsTalkOpen1298 = false;
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothingAndNothingIsLeft() => With(both =>
    {
        var random = new Random(5);
        Learn(both, random, 0);
        for (int i = 0; i < 12; i++) both.Give(i, 700 + i, s_names[i % s_names.Length], i, summary: string.Join(" ", Enumerable.Repeat(s_steps[1], 9)), steps: ["Go", "Come"]);
        both.Time(3, both.World.Now + 50_000_000, null);
        both.OpenSkills();
        both.OpenMissions();
        void Quiet()
        {
            both.Pair.Desk.Step();
            EnbOwnInterface.Draw(both.Pair.View);
        }

        void None(EnbOwnWindow window, string what)
        {
            for (int i = 0; i < 300; i++) Quiet();
            int layouts = window.Layouts;
            EnbAllocations.None(300, Quiet);
            Assert.True(layouts == window.Layouts, what);
            NextModernChatTests.NoFault();
        }

        both.On(both.Missions, EnbOwnMissions.Row, 703);
        both.Point(both.Missions, EnbOwnMissions.Row, 704);
        None(both.Missions, "a mission");
        both.On(both.Missions, EnbOwnWindow.CloseButton);
        int skill = both.Skills.Hits.First(h => h.Part == EnbOwnSkills.Row).Index;
        both.On(both.Skills, EnbOwnSkills.Row, skill);
        int shown = EnbSkillAbilities.Get(both.Skills.Hits.First(h => h.Part == EnbOwnSkills.Ability).Index).Skill14;
        foreach (int part in new[] { EnbOwnSkills.Row, EnbOwnSkills.Ability, EnbOwnSkills.Rank })
        {
            both.Point(both.Skills, part, both.Skills.Hits.First(h => h.Part == part).Index);
            None(both.Skills, "part " + part);
        }
        both.On(both.Skills, EnbOwnWindow.CloseButton);

        uint heap = 0;
        var icon = EnbSkillNames.GetIcon(shown)!;
        // The card of a skill has its picture as long as the window is open.
        both.Pair.Desk.Cards.Pictures.Begin(); // those of the cards before
        int before = icon.RefCount;
        both.Pair.Windows.OnAction(0xA);
        both.Pair.Frame();
        both.Point(both.Skills, EnbOwnSkills.Row, shown);
        Assert.NotNull(both.Skills.CardNow);
        Assert.True(icon.RefCount > before);
        both.Pair.Windows.OnAction(0xA);
        both.Pair.Frame();
        Assert.Equal(before, icon.RefCount);
        int references = 0;
        for (int i = 0; i < 100; i++)
        {
            both.Pair.Windows.OnAction(0xA);
            both.Pair.Windows.OnAction(0xB);
            both.Pair.Frame();
            Assert.True(both.Skills.IsOpen && both.Missions.IsOpen && both.Skills.Elements.Any(e => e is EnbOwnIcon));
            both.Missions.Choose(703);
            both.Pair.Frame();
            both.Pair.Windows.OnAction(0xA);
            both.Pair.Windows.OnAction(0xB);
            both.Pair.Frame();
            Assert.False(both.Skills.IsOpen || both.Missions.IsOpen);
            if (i == 5) (heap, references) = (EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal, icon.RefCount);
        }
        Assert.Equal(heap, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
        Assert.Equal(references, icon.RefCount);
        icon.ReleaseRef();
    });
}
