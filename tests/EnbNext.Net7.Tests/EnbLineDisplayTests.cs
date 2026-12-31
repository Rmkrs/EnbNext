using System.Numerics;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The lines of text over the picture (ui_line_display.cpp), with the installed ephemeral.ini and fc_line_display.ini.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLineDisplayTests
{
    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private sealed class Chat : IEnbChatPanel
    {
        public void RebuildDestinations() { }
        public void NextDestination(bool back) { }
        public bool SelectLastChannel() => false;
        public bool SelectChannel(int channel) => false;
        public void SelectPlayer(byte* name) { }
        public void OpenReplyMenu(bool on) { }
        public float? Edge;
        public float? LowerEdge138 => Edge;
        public uint Target118 => 0;
        public void SetTarget(uint id, bool isPlayer) { }
    }

    /// <summary>The player's keys: which names the window asks for.</summary>
    private sealed class PlayerKeys : IEnbControlKeys, IEnbClientKeys
    {
        public readonly List<string> Has = [];
        public nuint SignalKey { get; } = EnbSignalMap.NewKey(0x10);
        public bool SetKeyId(ref readonly EnbHeapString module, ref readonly EnbHeapString name, int id) => false;
        public int FindKeyId(IEnbInterfaceClient of, ref readonly EnbHeapString module, ref EnbInputEvent e) => -1;
        public IEnbClientKeys? GetClientKeys(IEnbInterfaceClient? of) => this;
        public int AddKeys(EnbWindowKeys list, ReadOnlySpan<byte> name, int id, ushort flags = 0)
        {
            Has.Add(Encoding.ASCII.GetString(name) + "|" + id);
            return 1;
        }
        public int RemoveKeys(EnbWindowKeys list, ReadOnlySpan<byte> name, ushort flags = 0)
        {
            string start = Encoding.ASCII.GetString(name) + "|";
            int at = Has.FindIndex(line => line.StartsWith(start));
            Assert.True(at >= 0);
            Has.RemoveAt(at);
            return 1;
        }
    }

    private sealed class Stage(Rig rig, EnbItemsTestWorld world, EnbSlotWindowTests.View view)
    {
        public readonly Rig Rig = rig;
        public readonly EnbItemsTestWorld World = world;
        public readonly EnbSlotWindowTests.View View = view;
        public readonly List<string> Sounds = [];
        public EnbLineDisplay Window = null!;
        public readonly PlayerKeys Keys = new();

        public void Show(string text, int time, string font = "MessageLine", int priority = 7)
        {
            fixed (byte* t = Encoding.Latin1.GetBytes(text + "\0"), f = Encoding.Latin1.GetBytes(font + "\0")) Window.Show(t, time, f, priority);
        }
        public void ShowOne(string name)
        {
            for (int i = 0; Waiting.Length == 0; i++)
            {
                Assert.True(i < 1000);
                ShowSuperLine(name);
            }
        }
        public void ShowSuperLine(string name)
        {
            fixed (byte* t = Encoding.Latin1.GetBytes(name + "\0")) Window.ShowSuperLine(t);
        }
        public void Frame(uint time)
        {
            Rig.Pass(time);
            Window.Step();
        }
        public EnbInterfaceTextElementRenderObj Font(string name)
        {
            fixed (byte* f = Encoding.Latin1.GetBytes(name + "\0")) return Window.GetFont(f)!;
        }
        public static string TextOf(nint line) => ((EnbLineDisplay.Line*)line)->Text00.ToString();
        public string[] Waiting => [.. Window.Waiting88.Entries.ToArray().Select(TextOf)];
        public string[] Kept => [.. Window.Kept98.Entries.ToArray().Select(TextOf)];
        /// <summary>What is in the scene: the font and its text.</summary>
        public string Shown
        {
            get
            {
                var all = new List<string>();
                for (var font = Window.FontsD4.First(); font != null; font = Window.FontsD4.Next(font))
                {
                    var element = Font(font->Name.ToString());
                    if (element.PeekScene() is null) continue;
                    Assert.Same(View.GetScene(), element.PeekScene());
                    all.Add(font->Name + ": " + Rig.TextOf(element));
                }
                return string.Join(" | ", all);
            }
        }
        public EnbMissionAuxData* Mission(int i) => (EnbMissionAuxData*)((EnbLocalPlayerAuxData*)World.Tree)->Missions.Begin[i];
        public void Seen() => World.Tree->Property.Vt->NormalizeUpdatedState(&World.Tree->Property);
    }

    private static void On(Action<Stage> body) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        var before = EnbRslSoundSystem.LoadAudioResource;
        var stage = new Stage(rig, world, view);
        EnbRslSoundSystem.LoadAudioResource = (name, kind) =>
        {
            stage.Sounds.Add(EnbRslSoundSystem.Text(name) + " " + kind);
            return null;
        };
        world.MainView = view;
        var keys = EnbChatGadget.Keys;
        EnbChatGadget.Keys = stage.Keys;
        try
        {
            stage.Seen();
            stage.Window = new EnbLineDisplay(world);
            stage.Window.Load();
            stage.Window.SetView(view, true);
            Assert.Empty(rig.Said);
            body(stage);
            Assert.Empty(rig.Said);
            stage.Window.SetView(null, false);
            Assert.Empty(stage.Keys.Has);
            stage.Window.Release();
            rig.Said.Clear();
        }
        finally
        {
            EnbRslSoundSystem.LoadAudioResource = before;
            EnbChatGadget.Keys = keys;
            world.MainView = null;
            world.ChatPanel127C = null;
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void EveryKindAndEveryFontIsInTheInstalledFiles() => On(s =>
    {
        using var layout = new EnbIniClass();
        var ini = layout;
        Assert.True(ini.LoadFile(s.Rig.Files, "fc_line_display.ini"));
        int fonts = 0;
        string Value(string section, string entry) => ini.FindEntry(Encoding.Latin1.GetBytes(section), Encoding.Latin1.GetBytes(entry)) is { } found ? Encoding.Latin1.GetString(found.Value) : "-";
        while (ini.FindSection(Encoding.Latin1.GetBytes("STR-" + (fonts + 1))) is not null)
        {
            var element = s.Font(Value("STR-" + ++fonts, "StringID"));
            Assert.Equal(1, element.GetStaticSortLevel());
            Assert.NotNull(element.Font);
            Assert.Equal(new Vector3(0f, -161f, 0f), Place(element));
        }
        Assert.True(fonts > 3 && fonts == s.Window.FontsD4.Count, $"{fonts} {s.Window.FontsD4.Count}");
        Assert.NotNull(s.Font("Simple"));
        Assert.NotNull(s.Font("MessageLine"));

        using var all = new EnbIniClass();
        ini = all;
        Assert.True(ini.LoadFile(s.Rig.Files, "ephemeral.ini"));
        int kinds = 0, several = 0;
        for (; ini.FindSection(Encoding.Latin1.GetBytes($"Ephemeral-{kinds:00}")) is not null; kinds++)
        {
            string section = $"Ephemeral-{kinds:00}";
            nint* found = s.Window.KindsBC.Find(Encoding.Latin1.GetBytes(Value(section, "Type")));
            Assert.True(found != null);
            var kind = (EnbLineDisplay.Ephemeral*)*found;
            Assert.Equal((Value(section, "Type"), Value(section, "Text")), (kind->Type00.ToString(), kind->Text10.ToString()));
            float chance = 0f;
            int count = 0;
            for (; Value(section, $"FontType{count:00}") != "-"; count++)
            {
                chance += ini.GetFloat(Encoding.Latin1.GetBytes(section), Encoding.Latin1.GetBytes($"FontChance{count:00}"), 0f);
                string font = Value(section, $"FontType{count:00}");
                Assert.Equal((font, (int)chance), (kind->Fonts20[count].ToString(), kind->Chances70[count]));
                Assert.NotNull(s.Font(font));
            }
            Assert.InRange(count, 1, 5);
            Assert.Equal((int)chance, kind->All84);
            if (count > 1) several++;
        }
        Assert.True(kinds >= 3 && several > 0 && kinds == s.Window.KindsBC.Count, $"{kinds} {s.Window.KindsBC.Count} {several}");
        Assert.Equal(["Prev Ephemeral History|1", "Next Ephemeral History|2"], s.Keys.Has);
        using var keys = new EnbIniClass();
        ini = keys;
        Assert.True(ini.LoadFile(s.Rig.Files, "control_keys.ini"));
        Assert.NotNull(ini.FindSection("Prev Ephemeral History"u8));
        Assert.NotNull(ini.FindSection("Next Ephemeral History"u8));
        // A client without keys.
        s.Window.Close();
        EnbChatGadget.Keys = null;
        s.Window.Open();
        s.Window.Close();
        Assert.Equal([$"{0x11B}", $"{0x122}"], s.Rig.Said);
        s.Rig.Said.Clear();
        EnbChatGadget.Keys = s.Keys;
        s.Window.Open();
        Assert.Equal((-1, false, false, false), (s.Window.KeptAtA8, s.Window.IsAgainAC, s.Window.IsStationAD, s.Window.EndsWithFontFC));
    });

    private static Vector3 Place(EnbRenderObjClass robj)
    {
        robj.ValidateTransform();
        return new Vector3(robj.Transform.M14, robj.Transform.M24, robj.Transform.M34);
    }

    /// <summary>Not in the original client: another size of the window cuts what waits and what was shown as if it had come at that size.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherSizeCutsTheLinesAnew() => On(s =>
    {
        string words = string.Join(" ", Enumerable.Range(100, 90));
        int others = 0;
        foreach (var (width, height) in new[] { (2560, 1440), (640, 480), (1280, 720), (1024, 768) })
        {
            s.Show("short", 100);
            s.Show(words, 100);
            s.Show("...and one with dots...", 100);
            string[] before = s.Waiting;
            s.Frame(16);
            Assert.Equal("MessageLine: short", s.Shown);
            EnbRetailHost.Resize(width, height);
            string[] now = s.Waiting;
            if (!now.SequenceEqual(before)) others++;
            s.Frame(16);
            Assert.Equal("MessageLine: short", s.Shown);
            s.Window.Clear();
            Assert.Equal(now, s.Kept[^now.Length..]);
            s.Show("short", 100);
            s.Show(words, 100);
            s.Show("...and one with dots...", 100);
            Assert.Equal(s.Waiting, now);
            s.Window.Clear();
        }

        Assert.True(others > 0);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSoonerLineComesFirstAndEachHasItsTime() => On(s =>
    {
        s.Show("one", 1000);
        s.Show("two", 500);
        s.Show("before", 200, "Simple", 3);
        s.Show("nothing", 200, "no such font");
        s.Window.Show(null, 5, null, 1);
        Assert.Equal(["before", "one", "two"], s.Waiting);
        Assert.Equal("", s.Shown);
        s.Font("Simple").Field440 = 1;
        s.Frame(16);
        Assert.Equal("Simple: before", s.Shown);
        Assert.Equal(0, s.Font("Simple").Field440); // from its beginning
        s.Frame(199);
        Assert.Equal(("Simple: before", 0), (s.Shown, s.Kept.Length));
        s.Frame(1); // the last millisecond
        Assert.Equal("MessageLine: one", s.Shown);
        Assert.Equal(["before"], s.Kept);
        Assert.Equal(["one", "two"], s.Waiting);
        Assert.Equal(0, s.Font("MessageLine").Field44C);
        // One that is sooner takes the place of the one that is shown, which has the rest of its time later.
        s.Frame(400);
        s.Show("news", 100, "Simple", 3);
        s.Frame(10);
        Assert.Equal("Simple: news", s.Shown);
        s.Frame(100);
        Assert.Equal("MessageLine: one", s.Shown);
        s.Frame(599);
        Assert.Equal("MessageLine: one", s.Shown);
        s.Frame(1);
        Assert.Equal("MessageLine: two", s.Shown);
        Assert.Equal(["before", "news", "one"], s.Kept);
        // All at their end: they count as shown.
        s.Show("three", 100);
        s.Window.Clear();
        Assert.Equal(("", 0), (s.Shown, s.Waiting.Length));
        Assert.Equal(["before", "news", "one", "two", "three"], s.Kept);
        s.Frame(10);
        Assert.Equal("", s.Shown);

        // A long one is cut where its font is 575 units wide.
        string words = string.Join(" ", Enumerable.Range(100, 90));
        s.Show("behind", 100);
        s.Show(words, 100);
        var lines = s.Waiting[1..];
        Assert.True(lines.Length > 2);
        Assert.True(lines[0].EndsWith("...") && !lines[0].StartsWith("...") && lines[^1].StartsWith("...") && !lines[^1].EndsWith("..."));
        Assert.All(lines[1..^1], line => Assert.True(line.StartsWith("...") && line.EndsWith("...")));
        Assert.Equal(words, string.Join(" ", lines.Select(line => line.Replace("...", "").Trim())));
        var font = s.Font("MessageLine").Font!;
        Assert.All(lines, line => Assert.InRange(font.ScreenTextWidth(Encoding.Latin1.GetBytes(line.Replace("...", "") + "\0"), 640f), 1f, 575f));
        s.Window.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatWasShownCanBeLookedAtAgain() => On(s =>
    {
        // Without any there is nothing to look at.
        Assert.True(s.Window.OnAction(1));
        Assert.True(s.Window.OnAction(2));
        Assert.True(s.Window.OnAction(7));
        Assert.Equal(-1, s.Window.KeptAtA8);
        for (int i = 0; i < 33; i++)
        {
            s.Show("line " + i, 10);
            s.Frame(1);
            s.Frame(10);
        }
        Assert.Equal(Enumerable.Range(3, 30).Select(i => "line " + i), s.Kept);
        // The one that goes for a new one is gone.
        uint used = Used;
        for (int i = 3; i < 33; i++)
        {
            s.Show("line " + i, 10);
            s.Frame(1);
            s.Frame(10);
        }
        Assert.Equal((used, 30), (Used, s.Kept.Length));
        Assert.Equal("", s.Shown);
        s.Window.OnAction(1);
        s.Frame(1);
        Assert.Equal((29, "MessageLine: (1) line 32", true), (s.Window.KeptAtA8, s.Shown, s.Window.IsAgainAC));
        Assert.Equal(1, s.Font("MessageLine").Field44C);
        s.Window.OnAction(1);
        Assert.Equal("", s.Shown);
        s.Frame(1);
        Assert.Equal((28, "MessageLine: (2) line 31"), (s.Window.KeptAtA8, s.Shown));
        s.Window.OnAction(2);
        s.Frame(1);
        Assert.Equal((29, "MessageLine: (1) line 32"), (s.Window.KeptAtA8, s.Shown));
        // It comes as a line that is over: its font closes it.
        s.Font("MessageLine").Effects.AsSpan().Fill(new EnbTextEffect());
        s.Window.OnAction(1);
        s.Frame(1);
        s.Window.OnAction(2);
        s.Frame(1);
        Assert.Equal(("MessageLine: (1) line 32", 2), (s.Shown, s.Font("MessageLine").Field440));
        s.Font("MessageLine").Effects.AsSpan().Clear();
        // It stays five seconds.
        s.Frame(4999);
        Assert.Equal("MessageLine: (1) line 32", s.Shown);
        s.Frame(1);
        Assert.Equal((-1, "", false, 30), (s.Window.KeptAtA8, s.Shown, s.Window.IsAgainAC, s.Kept.Length));
        // Behind the last one, and before the first one, it is over.
        s.Window.OnAction(1);
        s.Frame(1);
        s.Window.OnAction(2);
        Assert.Equal((-1, ""), (s.Window.KeptAtA8, s.Shown));
        for (int i = 0; i < 30; i++) s.Window.OnAction(1);
        s.Frame(1);
        Assert.Equal((0, "MessageLine: (30) line 3"), (s.Window.KeptAtA8, s.Shown));
        s.Window.OnAction(1);
        Assert.Equal((-1, ""), (s.Window.KeptAtA8, s.Shown));

        // While another one is shown: the first key takes it away, and it comes back; the second one ends it.
        s.Show("now", 100);
        s.Frame(1);
        s.Window.OnAction(1);
        Assert.Equal("", s.Shown);
        s.Frame(1);
        Assert.Equal("MessageLine: (1) line 32", s.Shown);
        s.Frame(10); // the one that waits does not take its place, nor begin its time anew
        Assert.Equal("MessageLine: (1) line 32", s.Shown);
        s.Frame(4990);
        Assert.Equal("MessageLine: now", s.Shown);
        s.Frame(99);
        Assert.Equal("MessageLine: now", s.Shown);
        s.Window.OnAction(2);
        s.Frame(1);
        Assert.Equal(("", "now", 30), (s.Shown, s.Kept[^1], s.Kept.Length));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ASuperLineStaysUntilItsFontHasDoneWithIt() => On(s =>
    {
        // One with several fonts, if there is one: each of them comes.
        EnbLineDisplay.Ephemeral* kind = null;
        for (var node = s.Window.KindsBC.First(); node != null; node = s.Window.KindsBC.Next(node))
        {
            var found = (EnbLineDisplay.Ephemeral*)node->Value;
            if (kind == null || found->Fonts20[1].Length != 0 && kind->Fonts20[1].Length == 0) kind = found;
        }
        string name = kind->Type00.ToString();
        var fonts = new HashSet<string>();
        for (int i = 0; i < 1000; i++)
        {
            var lot = EnbGameRandom.Bdbb84;
            int drawn = lot.Pick(0, kind->All84), which = 0;
            while (which < 5 && (drawn >= kind->Chances70[which] || kind->Fonts20[which].Length == 0)) which++;
            s.ShowSuperLine(name);
            Assert.Equal(which < 5 ? kind->Fonts20[which].ToString() : "", s.Waiting.Length == 0 ? "" : ((EnbLineDisplay.Line*)s.Window.Waiting88[0])->Font10.ToString());
            if (s.Waiting.Length == 0) continue; // the number of all was drawn, for which there is no font
            var line = (EnbLineDisplay.Line*)s.Window.Waiting88[0];
            fonts.Add(line->Font10.ToString());
            Assert.Equal((0u, 2u), (line->TimeMs20, line->Priority24));
            s.Window.Clear();
        }
        int count = 0, last = 0;
        for (int i = 0; i < 5; i++)
        {
            if (kind->Fonts20[i].Length == 0 || kind->Chances70[i] == last) continue;
            last = kind->Chances70[i];
            count++;
            Assert.Contains(kind->Fonts20[i].ToString(), fonts);
        }
        Assert.Equal(count, fonts.Count);
        s.ShowSuperLine("no such kind");
        s.Window.ShowSuperLine(null);
        Assert.Empty(s.Waiting);

        // Before the others, and as long as it needs.
        s.ShowOne(name);
        string text = s.Waiting[0], font = ((EnbLineDisplay.Line*)s.Window.Waiting88[0])->Font10.ToString();
        var element = s.Font(font);
        element.Effects.AsSpan().Fill(new EnbTextEffect());
        s.Show("then", 100, font == "MessageLine" ? "Simple" : "MessageLine");
        s.Window.OnAction(1); // and before one that is looked at again
        s.Frame(1);
        Assert.Equal((font + ": " + text, true), (s.Shown, s.Window.EndsWithFontFC));
        s.Frame(100000);
        Assert.Equal(font + ": " + text, s.Shown);
        // While it is shown the first key leaves it there.
        s.Window.OnAction(2);
        s.Window.OnAction(1);
        Assert.Equal(font + ": " + text, s.Shown);
        s.Window.OnAction(2);
        Assert.Equal(-1, s.Window.KeptAtA8);
        s.Window.OnAction(2); // a line without a time is not ended by the key
        s.Frame(1);
        s.Frame(1);
        Assert.Equal(font + ": " + text, s.Shown);
        // Closed, but not yet complete.
        element.Field440 = 2;
        element.Byte404 = 0;
        s.Frame(1);
        Assert.Equal(font + ": " + text, s.Shown);
        element.Byte404 = 1;
        int kept = s.Kept.Length;
        s.Frame(1);
        Assert.Contains(": then", s.Shown);
        Assert.Equal((kept + 1, text), (s.Kept.Length, s.Kept[^1]));
        s.Window.Clear();

        // The other ways to be done: the state 3, and a state without an effect.
        foreach (int way in (int[])[0, 1, 2, 3])
        {
            s.ShowOne(name);
            element = s.Font(((EnbLineDisplay.Line*)s.Window.Waiting88[0])->Font10.ToString());
            element.Effects.AsSpan().Fill(new EnbTextEffect());
            s.Frame(1);
            Assert.NotEqual("", s.Shown);
            element.Field440 = way;
            element.Byte404 = 0;
            if (way != 3)
            {
                for (int i = 0; i < 3; i++)
                {
                    s.Frame(1);
                    Assert.NotEqual("", s.Shown);
                    element.Effects[way * 4 + i] = null;
                }
            }
            s.Frame(1);
            Assert.Equal("", s.Shown);
        }
        foreach (string f in fonts) s.Font(f).Effects.AsSpan().Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheNewsOfTheMissionsAreSaid() => On(s =>
    {
        s.World.ChatPanel127C = new Chat { Edge = -100f };
        static void Text(EnbAuxDataString* value, string text)
        {
            EnbRuntimeHeap.Free(value->Value);
            fixed (byte* p = Encoding.Latin1.GetBytes(text + "\0")) value->Value = EnbRuntimeHeap.StrDup(p);
            value->Property.Vt->FinalizeIncomingUpdate(&value->Property, &value->Property);
        }
        static void Flag(EnbAuxDataValue<byte>* value) => EnbItemsTestWorld.Set(value, (byte)1);
        var mission = s.Mission(3);
        // Missions that came with an update before that one are not taken note of.
        EnbItemsTestWorld.Set(&mission->Stage, 1);
        s.Seen();
        s.Frame(1);
        Assert.False(s.Window.KnowsMissionsB8);
        Text(&mission->Name, "Fetch");
        EnbItemsTestWorld.Set(&mission->StageCount, 3);
        EnbItemsTestWorld.Set(&mission->Stage, 1);
        string[] stages = ["Go <b>there</b>", "Look", "Come back"];
        for (int i = 0; i < 3; i++) Text(&((EnbMissionStageAuxData*)mission->Stages.Begin[i])->Text, stages[i]);
        // The first time they are only taken note of.
        s.Frame(1);
        Assert.True(s.Window.KnowsMissionsB8);
        Assert.Empty(s.Waiting);
        s.Seen();
        s.Frame(1);
        Assert.Empty(s.Waiting);

        void Says(string sound, params string[] lines)
        {
            s.Frame(1);
            s.Seen();
            Assert.Equal(lines, s.Window.Waiting88.Entries.ToArray().Select(l => ((EnbLineDisplay.Line*)l)->Priority24 + " " + ((EnbLineDisplay.Line*)l)->Font10 + " " + Stage.TextOf(l)));
            Assert.All(s.Window.Waiting88.Entries.ToArray(), l => Assert.Equal(5000u, ((EnbLineDisplay.Line*)l)->TimeMs20));
            Assert.Equal(sound == "" ? [] : [sound + " 2"], s.Sounds);
            s.Sounds.Clear();
            s.Window.Clear();
            s.Frame(1);
            Assert.Empty(s.Waiting);
        }
        EnbItemsTestWorld.Set(&mission->Stage, 1);
        Says("Mission_New", "7 MessageLine (1/3) Go there");
        EnbItemsTestWorld.Set(&mission->Stage, 1);
        mission->HasGivenNewMissionMessage.Value = 1;
        Says("Mission_Updated", "7 MessageLine (1/3) Go there");
        EnbItemsTestWorld.Set(&mission->Stage, 2);
        Says("Mission_Updated", "3 MessageLine Completed Stage 1 of Fetch.", "7 MessageLine (2/3) Look");
        EnbItemsTestWorld.Set(&mission->Stage, 3);
        mission->StageCount.Value = 0;
        Says("Mission_Updated", "3 MessageLine Completed Stage 2 of Fetch.", "7 MessageLine (3) Come back");
        // Something else of it is new: nothing is said.
        EnbItemsTestWorld.Set(&mission->IsTimed, (byte)1);
        Says("");
        // At its end the stage is not told; the first of the three ends counts.
        Flag(&mission->IsFailed);
        Says("Mission_Failed", "3 MessageLine Fetch Failed!");
        Flag(&mission->IsFailed);
        Flag(&mission->IsExpired);
        Says("Mission_Failed", "3 MessageLine Fetch Time Expired!");
        Flag(&mission->IsExpired);
        Flag(&mission->IsComplete);
        EnbItemsTestWorld.Set(&mission->Stage, 3);
        Says("Mission_Accomplished", "3 MessageLine Completed Stage 2 of Fetch.", "3 MessageLine Fetch Completed!");
        EnbItemsTestWorld.Set(&mission->IsComplete, (byte)0);
        EnbItemsTestWorld.Set(&mission->Stage, 1);
        mission->HasGivenNewMissionMessage.Value = 0;
        Flag(&mission->IsFailed);
        Says("Mission_New", "3 MessageLine Fetch Failed!");
        // The last stage of the list, one that is not in it, and one below 1.
        mission->IsFailed.Value = 0;
        Text(&((EnbMissionStageAuxData*)mission->Stages.Begin[19])->Text, "The end");
        EnbItemsTestWorld.Set(&mission->Stage, 20);
        Says("Mission_Updated", "3 MessageLine Completed Stage 19 of Fetch.", "7 MessageLine (20) The end");
        EnbItemsTestWorld.Set(&mission->Stage, 21);
        Says("Mission_Updated", "3 MessageLine Completed Stage 20 of Fetch.", "7 MessageLine (21)");
        EnbItemsTestWorld.Set(&mission->Stage, 0);
        s.Frame(1);
        Assert.Equal([$"{0x2DF}"], s.Rig.Said);
        s.Rig.Said.Clear();
        s.Seen();
        s.Window.Clear();
        s.Sounds.Clear();
        // One without a name is none.
        Text(&mission->Name, "");
        EnbItemsTestWorld.Set(&mission->Stage, 2);
        Says("");
        // Opened anew it knows nothing again.
        Text(&mission->Name, "Fetch");
        s.Window.Close();
        s.Window.Open();
        Assert.False(s.Window.KnowsMissionsB8);
        Says("");
        Assert.True(s.Window.KnowsMissionsB8);

        // The line stands on the chat.
        EnbItemsTestWorld.Set(&mission->Stage, 2);
        s.Frame(1);
        Assert.Equal(new Vector3(0f, -100f, 0f), Place(s.Font("MessageLine")));
        Assert.Equal(new Vector3(0f, -161f, 0f), Place(s.Font("Simple")));
        s.Seen();
        s.Window.Clear();
        s.Show("x", 10, "Simple");
        s.Frame(1);
        Assert.Equal(new Vector3(0f, -100f, 0f), Place(s.Font("Simple")));

        // Without a mission in the list, a tree and a sclient.
        ((EnbLocalPlayerAuxData*)s.World.Tree)->Missions.Begin[3] = null;
        EnbItemsTestWorld.Set(&s.Mission(2)->Stage, 1);
        s.Frame(1);
        var tree = s.World.Tree;
        s.World.Tree = null;
        s.Frame(1);
        s.World.Tree = tree;
        ((EnbLocalPlayerAuxData*)tree)->Missions.Begin[3] = (EnbAuxDataProperty*)mission;
        Assert.Equal([$"{0x29F}", $"{0x295}"], s.Rig.Said);
        s.Rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItIsInTheMainViewAndInThatOfTheStation() => On(s =>
    {
        s.Show("a", 1000);
        s.Frame(1);
        Assert.NotEqual("", s.Shown);
        // Told of its view once more, and closed: the line is gone, and comes again.
        s.Window.SetView(s.View, true);
        Assert.Equal("", s.Shown);
        s.Frame(1);
        Assert.NotEqual("", s.Shown);
        s.Window.Close();
        Assert.Equal("", s.Shown);
        s.Window.Open();
        s.Frame(1);
        Assert.NotEqual("", s.Shown);
        // Out of a view the line is gone, and in no other than the two.
        s.World.MainView = null;
        s.Window.SetView(s.View, true);
        Assert.Equal((null, "", false), (s.Window.View48, s.Shown, s.Window.IsStationAD));
        Assert.Equal(Vector3.Zero, Place(s.Font("Simple")));
        s.Frame(1);
        Assert.Equal("", s.Shown);
        s.World.StationView = s.View;
        s.Window.SetView(s.View, true);
        Assert.Equal((s.View, true), (s.Window.View48, s.Window.IsStationAD));
        Assert.Equal(new Vector3(0f, -161f, 0f), Place(s.Font("Simple")));
        s.Frame(1);
        Assert.Equal("MessageLine: a", s.Shown);
        s.World.StationView = null;
        s.World.MainView = s.View;
        s.Window.SetView(s.View, true);
        Assert.False(s.Window.IsStationAD);

        // Nobody it could belong to.
        s.Window.Client40 = null;
        s.Window.SetView(s.View, true);
        s.Frame(1);
        Assert.Equal([$"{0x253}", $"{0x292}"], s.Rig.Said);
        Assert.Null(s.Window.View48);
        s.Rig.Said.Clear();
        s.Window.Client40 = s.World;
        new EnbLineDisplay(null).Release();
        Assert.Equal([$"{0xAC}"], s.Rig.Said);
        s.Rig.Said.Clear();
    });

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("a <b>c</b> d", "a c d")]
    [InlineData("a < b", "a < b")]
    [InlineData("a > b", "a > b")]
    [InlineData("a <b> c < d", "a  c ")]
    [InlineData("<b>", "")]
    [InlineData("", "")]
    public void TagsAreTakenOut(string from, string to)
    {
        uint used = Used;
        EnbHeapString text = default;
        text.Construct();
        fixed (byte* p = Encoding.Latin1.GetBytes(from + "\0")) text.Assign(p);
        EnbLineDisplay.RemoveTags(ref text);
        Assert.Equal(to, text.ToString());
        text.Destruct();
        Assert.Equal(used, Used);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothingBehindAndAFrameMakesNothing() => On(s =>
    {
        s.Show("a", 100000000);
        s.Frame(1);
        s.Frame(1);
        EnbAllocations.None(300, () => s.Frame(1));
        s.Show("b", 1000, "Simple", 3);
        long before = GC.GetAllocatedBytesForCurrentThread();
        s.Frame(1);
        long change = GC.GetAllocatedBytesForCurrentThread() - before, made = 0;
        Assert.Contains("b", s.Shown);
        uint used = 0;
        int handles = 0;
        for (int i = 0; i < 103; i++)
        {
            if (i == 3) (used, handles) = (Used, EnbRuntimeHeap.LiveOfThread);
            before = GC.GetAllocatedBytesForCurrentThread();
            var window = new EnbLineDisplay(s.World);
            window.Load();
            made = GC.GetAllocatedBytesForCurrentThread() - before;
            window.SetView(s.View, true);
            fixed (byte* text = "a line\0"u8, font = "Simple\0"u8)
            {
                window.Show(text, 10, font, 5);
                window.Show(text, 1000, font, 5);
            }
            for (int k = 0; k < 3; k++)
            {
                s.Rig.Pass(10);
                window.Step();
            }
            Assert.Equal((1, 1), (window.Kept98.Count, window.Waiting88.Count));
            window.SetView(null, false);
            window.Release();
        }
        Assert.Equal((used, handles), (Used, EnbRuntimeHeap.LiveOfThread));
        Assert.True(made is > 0 and < 46000 && change is > 0 and < 160, $"{made} {change}");
    });
}
