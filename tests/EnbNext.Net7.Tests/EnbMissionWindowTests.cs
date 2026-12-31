using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Station = EnbNext.Net7.Tests.EnbAnalyzeWindowTests.Station;

namespace EnbNext.Net7.Tests;

/// <summary>The player's missions (ui_missn.cpp), with the installed models TSI22A and tsi23a, their texts and styles, and the question of the installed dialogbox.ini. The client has the window with that of the character (16b).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbMissionWindowTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public EnbMissionWindowTests()
    {
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, kind) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name));
            return null;
        };
    }

    public void Dispose() => EnbRslSoundSystem.LoadAudioResource = _soundsBefore;

    private static void With(Action<Rig, EnbItemsTestWorld, Station> body) => EnbAnalyzeWindowTests.With((rig, world, station, windows) =>
    {
        world.AddPlayer();
        world.Now = 1000;
        s_sounds.Clear();
        body(rig, world, station);
    });

    private static EnbMissionWindow Make(EnbItemsTestWorld world, Station station)
    {
        var window = new EnbMissionWindow(world);
        window.Load();
        window.SetView(station, false);
        return window;
    }

    private static void Free(EnbMissionWindow window)
    {
        window.SetView(null, false);
        window.Release();
    }

    private static EnbMissionAuxData* Mission(EnbItemsTestWorld world, int place) => (EnbMissionAuxData*)((EnbLocalPlayerAuxData*)world.Tree)->Missions.Begin[place];

    // A mission as the server brings it.
    private static void Give(EnbItemsTestWorld world, int place, string name, int began, params string[] steps)
    {
        var mission = Mission(world, place);
        EnbItemsTestWorld.Set(&mission->ID, 500 + place);
        EnbAnalyzeWindowTests.SetText(&mission->Name, name);
        EnbItemsTestWorld.Set(&mission->StartTime, began);
        EnbItemsTestWorld.Set(&mission->StageCount, steps.Length);
        EnbItemsTestWorld.Set(&mission->Stage, 1);
        EnbItemsTestWorld.Set(&mission->IsTimed, (byte)0);
        EnbItemsTestWorld.Set(&mission->IsForfeitable, (byte)1);
        for (int i = 0; i < steps.Length; i++) EnbAnalyzeWindowTests.SetText(&((EnbMissionStageAuxData*)mission->Stages.Begin[i])->Text, steps[i]);
    }

    private static void Known(EnbItemsTestWorld world) => world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);

    private static void Frame(Rig rig, EnbItemsTestWorld world, EnbUiView view, uint milliseconds = 20)
    {
        rig.Pass(milliseconds);
        world.Now += milliseconds;
        view.UpdateView();
    }

    private static string Text(EnbRenderObjClass? model, string name) => Rig.TextOf(EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), model)).TrimEnd();
    // The lines of a text that is cut.
    private static string Lines(EnbRenderObjClass? model, string name)
    {
        var set = EnbAttachedTexts.Instance!.Peek(model)!;
        var lines = new List<string>();
        while (set.Find(Encoding.ASCII.GetBytes($"{name}_{lines.Count}\0")) is { } line) lines.Add(Rig.TextOf(line).TrimEnd());
        return string.Join("|", lines);
    }
    private static string Row(EnbMissionWindow window, int row)
    {
        var model = window.Mesh84.Model1C;
        return $"{Text(model, $"{row + 1}_TSI22A")} {Lines(model, $"WRAP_Title{row:00}_TSI22A")}: {Lines(model, $"WRAP_DESC{row:00}_TSI22A")}; {Text(model, $"Time{row:00}_TSI22A")}";
    }
    private static string Rows(EnbMissionWindow window) => string.Join(" / ", Enumerable.Range(0, 3).Select(i => Row(window, i)));
    private const string None = " : ; ";
    private static (bool, string) Button(EnbMissionWindow window)
    {
        var text = EnbAttachedTexts.Instance!.Get("Forfeit_TSI22A\0"u8, window.PanelAC);
        Assert.Equal(window.GiveUpE8!.IsEnabled(), !text.IsHidden());
        return (window.GiveUpE8.IsEnabled(), Rig.TextOf(text));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPartsAreInTheInstalledModels() => With((rig, world, station) =>
    {
        var window = Make(world, station);
        Assert.Empty(rig.Said);
        var model = window.Mesh84.Model1C!;
        for (int i = 0; i < 3; i++)
        {
            var part = model.GetSubObjectByName($"HIGHLIGHT{i:00}");
            Assert.NotNull(part);
            Assert.Same(part, window.GetRow(i)!.Object30);
            Assert.Equal((0x55u, 3u), (window.GetRow(i)!.EventMask10, window.GetRow(i)!.Looks60));
            part.ReleaseRef();
            foreach (string name in new[] { $"{i + 1}_TSI22A", $"WRAP_Title{i:00}_TSI22A", $"WRAP_DESC{i:00}_TSI22A", $"Time{i:00}_TSI22A" })
                Assert.True(EnbAttachedTexts.Instance!.Peek(model)!.Find(Encoding.ASCII.GetBytes(name + "\0")) is not null, name);
        }
        foreach (string name in new[] { "WRAP_DESC_DETAIL_TSI22A", "WRAP_Title_Detail_TSI22A", "Forfeit_TSI22A" })
            Assert.True(EnbAttachedTexts.Instance!.Peek(window.PanelAC)!.Find(Encoding.ASCII.GetBytes(name + "\0")) is not null, name);
        var forfeit = window.PanelAC!.GetSubObjectByName("FORFEIT");
        Assert.Same(forfeit, window.GiveUpE8!.Object30);
        forfeit!.ReleaseRef();
        Assert.Equal((0x55u, 5u, false), (window.GiveUpE8.EventMask10, window.GiveUpE8.Looks60, Button(window).Item1));
        Assert.True(window.PanelAC.IsHidden());
        Assert.NotNull(window.SliderB8!.Slider60);
        Assert.Same(station, window.QuestionC4!.View48);
        Assert.Equal((false, true), (window.OnAction(6), window.OnAction(7)));
        Assert.False(window.OnAction(5));
        Assert.NotNull(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_tsi22a.ini"));
        int inMesh = 0;
        for (var node = window.Mesh84.Chain20.Head4; node is not null; node = node.Next0) inMesh++;
        Assert.Equal((7, 4), (window.Gadgets64.Count, inMesh)); // three rows, the button, the bar and the backs of both
        var panel = window.PanelAC;
        int Refs(string name)
        {
            var texture = EnbW3DAssetManager.Instance!.GetTexture(name, 1, 0, true)!;
            int count = texture.RefCount;
            texture.ReleaseRef();
            return count;
        }
        var before = (Refs("I_blank_SEL.tga"), window.GetRow(0)!.GetTexture() is { } plain ? plain.RefCount : 0);
        Free(window);
        Assert.Equal(0, panel.RefCount);
        for (int i = 0; i < 4; i++) Free(Make(world, station));
        window = Make(world, station);
        Assert.Equal(before, (Refs("I_blank_SEL.tga"), window.GetRow(0)!.GetTexture() is { } again ? again.RefCount : 0));
        Free(window);
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_tsi22a.ini"));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheNewestAreFirst() => With((rig, world, station) =>
    {
        var window = Make(world, station);
        // The server has told of none yet.
        window.Open();
        Assert.Equal([$"{0x13F}"], rig.Said);
        Assert.Equal($"{None} / {None} / {None}", Rows(window));
        rig.Said.Clear();
        Give(world, 0, "Old", 10, "Go", "Come");
        Give(world, 3, "New", 30, "Find <b>him</b>");
        Give(world, 4, "", 99, "x");
        Give(world, 7, "Same", 10, "a < b", "c", "d");
        Give(world, 11, "Last", 5);
        Frame(rig, world, station);
        Assert.Equal("1 New: (1/1) Find him;  / 2 Old: (1/2) Go;  / 3 Same: (1/3) a < b; ", Rows(window));
        Assert.Equal((4f, 3f, 0f), (window.SliderB8!.Count_C0, window.SliderB8.Seen_C8, window.SliderB8.Value_D4));
        Known(world);
        Frame(rig, world, station);

        // The scroll bar.
        window.SliderB8.SetValue(1f, false);
        window.OnAction(6);
        Assert.Equal(1, window.FirstBC);
        Assert.Equal("2 Old: (1/2) Go;  / 3 Same: (1/3) a < b;  / 4 Last: (1); ", Rows(window));
        // One is through, and another one changes.
        EnbItemsTestWorld.Set(&Mission(world, 0)->Stage, 2);
        EnbItemsTestWorld.Set(&Mission(world, 7)->IsComplete, (byte)1);
        EnbItemsTestWorld.Set(&Mission(world, 11)->IsFailed, (byte)1);
        Frame(rig, world, station);
        Assert.Equal("2 Old: (2/2) Come;  / 3 Same: Mission Complete!;  / 4 Last: Mission Failed!; ", Rows(window));
        EnbItemsTestWorld.Set(&Mission(world, 7)->IsComplete, (byte)0);
        EnbItemsTestWorld.Set(&Mission(world, 7)->IsExpired, (byte)1);
        Known(world);
        Frame(rig, world, station);
        Assert.Contains("Complete", Row(window, 1)); // nobody said that it is new
        EnbItemsTestWorld.Set(&Mission(world, 7)->IsExpired, (byte)1);
        Frame(rig, world, station);
        Assert.Equal("3 Same: Mission Expired!; ", Row(window, 1));
        // The first goes: the list moves up.
        EnbAnalyzeWindowTests.SetText(&Mission(world, 3)->Name, "");
        Frame(rig, world, station);
        Assert.Equal((0, 0f, 3f), (window.FirstBC, window.SliderB8.Value_D4, window.SliderB8.Count_C0));
        Assert.StartsWith("1 Old: (2/2) Come", Rows(window));
        EnbAnalyzeWindowTests.SetText(&Mission(world, 11)->Name, "");
        Frame(rig, world, station);
        Assert.Equal(None, Row(window, 2));
        Assert.Empty(rig.Said);
        // A stage that is none.
        EnbItemsTestWorld.Set(&Mission(world, 0)->Stage, 0);
        Frame(rig, world, station);
        Assert.Equal("1 Old: (0/2); ", Row(window, 0));
        Assert.Equal([$"{0x1E9}", $"{0x1C2}"], rig.Said);
        rig.Said.Clear();
        EnbItemsTestWorld.Set(&Mission(world, 0)->Stage, 21);
        Frame(rig, world, station);
        Assert.Equal("1 Old: (21/2); ", Row(window, 0));
        Assert.Empty(rig.Said);
        Free(window);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WithoutAPlayerOrAClientItIsReported() => With((rig, world, station) =>
    {
        var window = Make(world, station);
        var tree = world.Tree;
        world.Tree = null;
        rig.Said.Clear();
        window.Step();
        window.Open();
        Assert.Equal([$"{0xD9}", $"{0x13C}"], rig.Said);
        world.Tree = tree;
        window.Close();
        rig.Said.Clear();
        window.OnAction(4); // nothing is chosen
        Assert.Equal([$"{0x2B0}"], rig.Said);
        Free(window);
        // Without a view, which would give it its client.
        window = new EnbMissionWindow(null);
        window.Load();
        rig.Said.Clear();
        window.Step();
        window.OnAction(1);
        Assert.Equal([$"{0xD6}", $"{0x21A}"], rig.Said);
        window.Release();
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void OpenedAgainItBeginsWithTheFirst() => With((rig, world, station) =>
    {
        var window = Make(world, station);
        for (int i = 0; i < 5; i++) Give(world, i, "M" + i, 10 - i, "Go");
        window.Open();
        window.SliderB8!.SetValue(2f, false);
        window.OnAction(6);
        Assert.Equal((2, "3 M2: (1/1) Go; "), (window.FirstBC, Row(window, 0)));
        window.Close();
        window.Open();
        Assert.Equal((0, 0f, "1 M0: (1/1) Go; "), (window.FirstBC, window.SliderB8.Value_D4, Row(window, 0)));
        // The time of one runs on in the frame in which another one changes.
        var timed = Mission(world, 0);
        timed->ExpirationTime.Value = world.Now + 50_000;
        EnbItemsTestWorld.Set(&timed->IsTimed, (byte)1);
        Frame(rig, world, station, 1000);
        Assert.Equal("49 secs", Text(window.Mesh84.Model1C, "Time00_TSI22A"));
        Known(world);
        EnbItemsTestWorld.Set(&Mission(world, 1)->Stage, 0);
        EnbItemsTestWorld.Set(&Mission(world, 1)->Stage, 1);
        Frame(rig, world, station, 2000);
        Assert.Equal("47 secs", Text(window.Mesh84.Model1C, "Time00_TSI22A"));
        window.Close();
        Free(window);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheTimeRunsDown() => With((rig, world, station) =>
    {
        var window = Make(world, station);
        Give(world, 0, "A", 3, "Go", "Come");
        Give(world, 1, "B", 2, "Go");
        Give(world, 2, "C", 1, "Go");
        var a = Mission(world, 0);
        a->ExpirationTime.Value = world.Now + 125_020;
        a->StageExpirationTime.Value = world.Now + 59_020;
        EnbItemsTestWorld.Set(&a->IsTimed, (byte)1);
        var second = (EnbMissionStageAuxData*)a->Stages.Begin[1];
        EnbItemsTestWorld.Set(&second->IsTimed, (byte)1);
        var b = Mission(world, 1);
        b->ExpirationTime.Value = long.MaxValue;
        EnbItemsTestWorld.Set(&b->IsTimed, (byte)1);
        var c = Mission(world, 2);
        c->ExpirationTime.Value = long.MinValue;
        EnbItemsTestWorld.Set(&c->IsTimed, (byte)1);
        string Time(int row) => Text(window.Mesh84.Model1C, $"Time{row:00}_TSI22A");
        window.Open();
        Assert.Equal($"{0xBE}", rig.Said[0]);
        Assert.Equal(("0:02", "596:31", "596:31"), (Time(0), Time(1), Time(2))); // hours and minutes: 005C5C5E to 005C5CC0, raw
        // the last one goes round below the lowest number, as in retail
        EnbItemsTestWorld.Set(&b->IsTimed, (byte)0);
        EnbItemsTestWorld.Set(&c->IsTimed, (byte)0);
        Frame(rig, world, station);
        Known(world);
        rig.Said.Clear();
        Frame(rig, world, station, 1000);
        Assert.Equal(("0:02", ""), (Time(0), Time(1)));
        // The stage has a time of its own.
        EnbItemsTestWorld.Set(&a->Stage, 2);
        Frame(rig, world, station);
        Assert.Equal("57 secs", Time(0));
        Known(world);
        Frame(rig, world, station, 57_000);
        EnbItemsTestWorld.Set(&second->IsTimed, (byte)1);
        a->StageExpirationTime.Value = world.Now + 1000;
        Frame(rig, world, station, 1);
        Assert.Equal("0 secs", Time(0));
        a->StageExpirationTime.Value = world.Now + 1;
        Frame(rig, world, station, 1); // over with its last thousandth
        Assert.Equal("", Time(0));
        Frame(rig, world, station, 1000);
        Assert.Equal("", Time(0));
        Assert.Empty(rig.Said);
        Free(window);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void OneIsChosenAndGivenUp() => With((rig, world, station) =>
    {
        var window = Make(world, station);
        Give(world, 0, "Old", 10, "Go", "Come");
        Give(world, 1, "New", 30, "Find him", "Kill him", "", "Never");
        EnbAnalyzeWindowTests.SetText(&Mission(world, 1)->Reward, "Money");
        EnbAnalyzeWindowTests.SetText(&Mission(world, 1)->FailureConsequence, "None");
        EnbAnalyzeWindowTests.SetText(&Mission(world, 1)->Summary, "Do <i>it</i>");
        window.Open();
        var plain = window.GetRow(0)!.GetTexture();
        Assert.True(window.OnAction(1));
        Assert.Equal((0, false, "TextClick03.wav"), (window.ChosenC8, window.PanelAC!.IsHidden(), string.Join(",", s_sounds)));
        Assert.Same(station.GetScene(), window.PanelAC.PeekScene());
        window.Open(); // it is
        Assert.Equal(0, window.ChosenC8);
        Assert.Equal([8], world.Triggers);
        Assert.Equal((true, "Forfeit"), Button(window));
        string Detail() => Lines(window.PanelAC, "WRAP_DESC_DETAIL_TSI22A");
        Assert.Equal(("New", "Reward: Money||Failure: None||Do it||Mission Steps:|1. Find him|2. Kill him"), (Lines(window.PanelAC, "WRAP_Title_Detail_TSI22A"), Detail().TrimEnd('|')));
        Assert.NotSame(plain, window.GetRow(0)!.GetTexture());
        Assert.NotNull(window.GetRow(0)!.GetTexture());
        // Another one; it has no reward.
        world.Triggers.Clear();
        window.OnAction(2);
        Assert.Equal([9, 8], world.Triggers);
        Assert.Same(plain, window.GetRow(0)!.GetTexture());
        Assert.NotSame(plain, window.GetRow(1)!.GetTexture());
        Assert.Equal(("Old", "Mission Steps:|1. Go|2. Come"), (Lines(window.PanelAC, "WRAP_Title_Detail_TSI22A"), Detail().TrimEnd('|')));
        // Once more: none. An empty row: none either.
        world.Triggers.Clear();
        s_sounds.Clear();
        window.OnAction(2);
        Assert.Equal((-1, true, false, 0), (window.ChosenC8, window.PanelAC.IsHidden(), Button(window).Item1, s_sounds.Count));
        window.OnAction(3);
        Assert.Equal((-1, true), (window.ChosenC8, window.PanelAC.IsHidden()));
        Assert.Equal([9, 9], world.Triggers);
        Assert.Same(plain, window.GetRow(2)!.GetTexture());

        // Given up: it is asked.
        Known(world);
        window.OnAction(1);
        Frame(rig, world, station);
        s_sounds.Clear();
        window.OnAction(4);
        Assert.Equal("TextClick03.wav", s_sounds[0]);
        for (int i = 0; i < 3; i++) Frame(rig, world, station); // until he answers
        var question = window.QuestionC4!;
        Assert.True(question.Gadgets64.Count >= 2); // yes and no
        Assert.Equal((true, "UI_MISSN", 0), (question.Open7C, Encoding.Latin1.GetString(question.Name18C).TrimEnd('\0'), world.MissionsLeft.Count));
        question.OnAction(2);
        Frame(rig, world, station);
        Assert.Equal((false, 0, 0), (question.Open7C, window.ChosenC8, world.MissionsLeft.Count));
        window.OnAction(4);
        s_sounds.Clear();
        question.OnAction(1);
        Frame(rig, world, station);
        Assert.Equal((false, -1), (question.Open7C, window.ChosenC8));
        Assert.Equal([(501, true)], world.MissionsLeft);
        Assert.Contains("Mission_Forfeited", s_sounds);
        world.MissionsLeft.Clear();

        // While somebody talks to the player nothing can be given up, and the question goes.
        window.OnAction(1);
        window.OnAction(4);
        Assert.True(question.Open7C);
        world.IsTalkOpen1298 = true;
        Frame(rig, world, station);
        Assert.Equal((false, false), (question.Open7C, Button(window).Item1));
        window.OnAction(2);
        Assert.Equal((false, "Forfeit"), Button(window));
        Frame(rig, world, station);
        Assert.False(Button(window).Item1);
        // One that is over can go at any time, and without a question.
        EnbItemsTestWorld.Set(&Mission(world, 0)->IsComplete, (byte)1);
        EnbItemsTestWorld.Set(&Mission(world, 0)->IsForfeitable, (byte)0);
        Frame(rig, world, station);
        Assert.Equal((true, "Clear"), Button(window));
        Frame(rig, world, station);
        Assert.True(Button(window).Item1);
        world.IsTalkOpen1298 = false;
        window.OnAction(4);
        Assert.False(question.Open7C);
        Assert.Equal([(500, false)], world.MissionsLeft);
        world.MissionsLeft.Clear();
        // One that has to be done.
        EnbItemsTestWorld.Set(&Mission(world, 1)->IsForfeitable, (byte)0);
        window.OnAction(1);
        Assert.False(Button(window).Item1); // at once
        Frame(rig, world, station);
        Assert.False(Button(window).Item1);

        // Closed: nothing is chosen, and no question is left.
        window.OnAction(1);
        window.OnAction(2);
        EnbItemsTestWorld.Set(&Mission(world, 0)->IsForfeitable, (byte)1);
        EnbItemsTestWorld.Set(&Mission(world, 0)->IsComplete, (byte)0);
        Frame(rig, world, station);
        window.OnAction(4);
        Assert.True(question.Open7C);
        window.Close();
        Assert.Equal((false, -1, true), (question.Open7C, window.ChosenC8, window.PanelAC.IsHidden()));
        world.Triggers.Clear();
        window.Close();
        Assert.Empty(world.Triggers);
        Assert.Empty(rig.Said);
        window.OnAction(4); // the question's place is taken by "it is over": there is none
        Free(window);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AMissionOfManySteps() => With((rig, world, station) =>
    {
        var window = Make(world, station);
        Give(world, 0, "Long", 10, [.. Enumerable.Range(1, 20).Select(i => "s" + i)]);
        EnbItemsTestWorld.Set(&Mission(world, 0)->StageCount, 22);
        window.Open();
        window.OnAction(1);
        string detail = Lines(window.PanelAC, "WRAP_DESC_DETAIL_TSI22A");
        Assert.Contains("|20. s20|21. Error: Designer exceeded", detail);
        Assert.Contains("22. Error:", detail);
        Free(window);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItLeavesNothingBehindAndAFrameMakesNoGarbage() => With((rig, world, station) =>
    {
        Give(world, 0, "Old", 10, "Go", "Come");
        Give(world, 1, "New", 30, "Find him", "Kill him");
        void Round(int i)
        {
            var window = Make(world, station);
            window.Open();
            window.OnAction(1 + i % 3);
            Frame(rig, world, station);
            window.OnAction(1);
            window.OnAction(4);
            Frame(rig, world, station);
            window.QuestionC4?.OnAction(1);
            Frame(rig, world, station);
            if (i % 2 == 0) window.Close();
            Free(window);
            s_sounds.Clear();
            rig.Said.Clear();
            world.Triggers.Clear();
            world.MissionsLeft.Clear();
        }
        uint Used() => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        for (int i = 0; i < 24; i++) Round(i);
        var before = (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C!.GroupCount);
        for (int i = 0; i < 60; i++) Round(i);
        Assert.Equal(before, (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C.GroupCount));

        var open = Make(world, station);
        Mission(world, 0)->ExpirationTime.Value = world.Now + 600_000;
        EnbItemsTestWorld.Set(&Mission(world, 0)->IsTimed, (byte)1);
        open.Open();
        open.OnAction(1);
        Known(world);
        for (int i = 0; i < 60; i++) Frame(rig, world, station);
        EnbAllocations.None(300, () => Frame(rig, world, station));
        Free(open);
    });
}
