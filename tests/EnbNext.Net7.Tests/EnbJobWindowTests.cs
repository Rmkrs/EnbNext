using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Station = EnbNext.Net7.Tests.EnbAnalyzeWindowTests.Station;

namespace EnbNext.Net7.Tests;

/// <summary>The terminal of the jobs (ui_jobs.cpp), with the installed model JNEWS00, its texts and styles. The view of the station makes it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbJobWindowTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public EnbJobWindowTests()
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
        s_sounds.Clear();
        body(rig, world, station);
    });

    private static EnbJobWindow Make(EnbItemsTestWorld world, Station station)
    {
        var window = new EnbJobWindow(world);
        window.Load();
        window.SetView(station, false);
        return window;
    }

    private static void Free(EnbJobWindow window)
    {
        window.Close();
        window.SetView(null, false);
        window.Release();
    }

    private static void Give(EnbJobWindow window, params (int Id, int Category, int Level, string Type, string Sponsor, string Reward)[] jobs)
    {
        var body = new EnbPacketTestFrame().Int(jobs.Length);
        foreach (var (id, category, level, type, sponsor, reward) in jobs) body.Int(id, category, 77, level).Text(type).Text(sponsor).Text(reward);
        var packet = body.Make(0x93);
        window.Add((EnbJobListPacket*)packet);
        EnbPacket.Delete(packet);
    }

    private static void Describe(EnbJobWindow window, bool there, string? title, string? text)
    {
        fixed (byte* a = title is null ? null : Encoding.ASCII.GetBytes(title + "\0"), b = text is null ? null : Encoding.ASCII.GetBytes(text + "\0"))
        {
            var packet = new EnbJobDescriptionPacket { StillAvail = (byte)(there ? 1 : 0), Title = a, Description = b };
            window.Describe(&packet);
        }
    }

    private static void Answer(EnbJobWindow window, int status, int seconds = 0)
    {
        var packet = new EnbJobAcceptReplyPacket { AcceptStatus = status, SecondsRemaining = seconds };
        window.Answer(&packet);
    }

    private static void Frame(Rig rig, EnbUiView view)
    {
        rig.Pass(20);
        view.UpdateView();
    }

    private static EnbInterfaceTextElementRenderObj Element(EnbJobWindow window, string name) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "_JNEWS00\0"), window.Mesh84.Model1C);
    private static string Text(EnbJobWindow window, string name) => Rig.TextOf(Element(window, name)).TrimEnd();
    private static string Detail(EnbJobWindow window)
    {
        var set = EnbAttachedTexts.Instance!.Peek(window.Mesh84.Model1C)!;
        var lines = new List<string>();
        while (set.Find(Encoding.ASCII.GetBytes($"WRAP_DETAIL_JNEWS00_{lines.Count}\0")) is { } line) lines.Add(Rig.TextOf(line).TrimEnd());
        return $"{Text(window, "JOB_TITLE")}: {string.Join(" ", lines).Trim()}; {Text(window, "ITEM_NAME")}";
    }
    // The rows with a job; the button of each goes with it.
    private static string Rows(EnbJobWindow window) => string.Join(" / ", Enumerable.Range(1, 10).Select(i =>
    {
        string row = string.Join(" ", new[] { "Type", "Level", "Sponsor", "Reward" }.Select(name => Text(window, $"{name}{i:00}"))).Trim();
        Assert.Equal(row.Length != 0, window.GetRow(i - 1)!.IsEnabled());
        return row;
    }).Where(static row => row.Length != 0));

    private static readonly (int, int, int, string, string, string)[] s_jobs =
    [
        (11, 0, 10, "Hunt", "Sol", "500 credits"), (12, 1, 1, "Haul", "Sol", "5"), (13, 0, 9, "Hunt", "Beta", "1500"), (14, 0, 9, "Guard", "Sol", "70"), (15, 2, 3, "Scan", "Sol", "x"), (16, 0, 9, "Hunt", "Beta", "20"),
    ];

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPartsAreInTheInstalledModel() => With((rig, world, station) =>
    {
        var window = Make(world, station);
        Assert.Empty(rig.Said);
        var model = window.Mesh84.Model1C!;
        string[] parts = ["exit", "exit_button", "button00", "button01", "button02", "name", "Level", "Sponsor", "Reward", "accept"];
        var missing = new List<string>();
        for (int i = 0; i < parts.Length; i++)
        {
            var part = model.GetSubObjectByName(parts[i]);
            if (part is null) missing.Add(parts[i]);
            else
            {
                Assert.Same(part, window.GetButton(i + 1)!.Object30);
                Assert.Equal((0x55u, 3u), (window.GetButton(i + 1)!.EventMask10, window.GetButton(i + 1)!.Looks60));
            }
            part?.ReleaseRef();
        }
        Assert.Equal("", string.Join(",", missing));
        Assert.Equal((false, true), (window.GetButton(1)!.IsEnabled(), window.GetButton(1)!.Object30!.IsHidden()));
        Assert.Same(Element(window, "Accept"), window.GetButton(10)!.Text34);
        for (int i = 1; i <= 10; i++)
        {
            var part = model.GetSubObjectByName($"name{i:00}");
            Assert.True(part is not null, $"name{i:00}");
            Assert.Same(part, window.GetRow(i - 1)!.Object30);
            part.ReleaseRef();
        }
        Assert.Equal((1, true, ": ; "), (window.Keys4C.Count, window.SliderAC!.Slider60 is not null, Detail(window)));
        int inMesh = 0;
        for (var node = window.Mesh84.Chain20.Head4; node is not null; node = node.Next0) inMesh++;
        Assert.Equal((21, 21), (window.Gadgets64.Count, inMesh)); // ten buttons, ten rows and the bar
        var other = Make(world, station);
        for (int i = 1; i <= 10; i++)
        {
            var (mine, its) = (window.GetButton(i)!.Object30!.GetMaterialInfo(), other.GetButton(i)!.Object30!.GetMaterialInfo());
            if (mine.VertexMaterials.Count > 0) Assert.NotSame(mine.VertexMaterials[0], its.VertexMaterials[0]);
            mine.ReleaseRef();
            its.ReleaseRef();
        }
        Free(other);
        var slot = model.GetSubObjectByName("JNEWS00.C00");
        Assert.NotNull(slot);
        slot.ReleaseRef();
        Assert.NotNull(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_jnews00.ini"));
        EnbRenderObjClass[] held = [.. new[] { "Type", "Level", "Sponsor", "Reward" }.SelectMany(name => Enumerable.Range(1, 10).Select(i => (EnbRenderObjClass)Element(window, $"{name}{i:00}")))];
        Free(window);
        Assert.All(held, text => Assert.Equal(0, text.RefCount));
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_jnews00.ini"));
        Assert.Empty(rig.Said);
        Assert.Empty(world.StationActions);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheJobsAreInTheOrderThePlayerWants() => With((rig, world, station) =>
    {
        var window = Make(world, station);
        Give(window, (1, 0, 1, "Old", "x", "1"));
        Assert.Equal((1, 0), (window.JobCount, window.ShownCount)); // nothing is shown before it is open
        window.Open();
        window.Open();
        Assert.Equal((true, 0, 0, "COMBAT JOBS"), (window.Open7C, window.CategoryD4, window.JobCount, Text(window, "TITLE")));
        Assert.Equal(("to 2 FE_COMP1", "", true, false), (string.Join(",", station.Calls), Rows(window), window.GetButton(2)!.IsEnabled(), window.GetButton(10)!.IsEnabled()));
        Assert.Equal([0x1B], world.Triggers);
        Assert.Equal([(6, 0)], world.StationActions);
        Assert.True(window.RewardB0!.Open7C);
        world.StationActions.Clear();
        uint Flash(int id) => window.GetButton(id)!.Flags2C & 0x800;
        Assert.Equal((0x800u, 0u, 0u), (Flash(3), Flash(4), Flash(5)));
        bool Flashes(int id) => window.GetButton(id)!.Flash20.Present;
        Assert.Equal((true, false, false), (Flashes(3), Flashes(4), Flashes(5)));
        Give(window, s_jobs);
        // By the kind, then the level, the shorter number first, then the sponsor; those that are the same as they came.
        Assert.Equal("Guard 9 Sol 70 / Hunt 9 Beta 1500 / Hunt 9 Beta 20 / Hunt 10 Sol 500 credits", Rows(window));
        Assert.True(window.OnAction(6)); // the other way round
        Assert.Equal("Hunt 10 Sol 500 credits / Hunt 9 Beta 1500 / Hunt 9 Beta 20 / Guard 9 Sol 70", Rows(window));
        window.OnAction(6);
        window.OnAction(9); // the reward
        Assert.Equal("Hunt 9 Beta 20 / Guard 9 Sol 70 / Hunt 10 Sol 500 credits / Hunt 9 Beta 1500", Rows(window));
        window.OnAction(8); // the sponsor, and then the reward
        Assert.Equal("Hunt 9 Beta 20 / Hunt 9 Beta 1500 / Guard 9 Sol 70 / Hunt 10 Sol 500 credits", Rows(window));
        window.OnAction(7); // the level, the sponsor, the reward
        Assert.Equal("Hunt 9 Beta 20 / Hunt 9 Beta 1500 / Guard 9 Sol 70 / Hunt 10 Sol 500 credits", Rows(window));
        window.OnAction(4);
        Assert.Equal(("TRADE JOBS", "Haul 1 Sol 5", 0u, 0x800u), (Text(window, "TITLE"), Rows(window), Flash(3), Flash(4)));
        Assert.Equal((false, true, false), (Flashes(3), Flashes(4), Flashes(5)));
        window.OnAction(5);
        Assert.Equal(("EXPLORE JOBS", "Scan 3 Sol x"), (Text(window, "TITLE"), Rows(window)));
        Assert.Equal((false, false, true), (Flashes(3), Flashes(4), Flashes(5)));
        window.OnAction(3);

        // More than ten.
        Give(window, [.. Enumerable.Range(0, 10).Select(i => (100 + i, 0, 20 + i, "Z", "S", "1"))]);
        Assert.Equal((14, 14f, 10f), (window.ShownCount, window.SliderAC!.Count_C0, window.SliderAC.Seen_C8));
        window.SliderAC.SetValue(4f, false);
        Frame(rig, station);
        Assert.Equal(4, window.FirstB4);
        Assert.StartsWith("Z 20 S 1", Rows(window));
        // While the bar stands still the rows are not written again.
        Element(window, "Type01").SetTextWidgetText("?\0"u8, 0);
        Frame(rig, station);
        Assert.Equal("?", Text(window, "Type01"));
        Element(window, "Type01").SetTextWidgetText("Z\0"u8, 0);
        Assert.EndsWith("Z 29 S 1", Rows(window));
        window.Remove(100);
        Assert.Equal((3, 13), (window.FirstB4, window.ShownCount));
        window.Remove(100);
        Assert.Equal(13, window.ShownCount);
        window.OnAction(4);
        Assert.Equal(0, window.FirstB4);
        window.OnAction(3);
        window.SliderAC.SetValue(3f, false);
        Frame(rig, station);
        Assert.Equal(3, window.FirstB4);
        window.OnAction(7); // the other way round, until it is opened again
        window.Close();
        window.Open();
        Assert.Equal((3, 3f), (window.FirstB4, window.SliderAC.Value_D4)); // the bar stays where it was, as in retail
        Give(window, s_jobs);
        Assert.Equal((0, 0f), (window.FirstB4, window.SliderAC.Value_D4)); // until there are too few
        Assert.StartsWith("Hunt 9 Beta 20 /", Rows(window));
        world.StationActions.Clear();
        s_sounds.Clear();
        station.Calls.Clear();
        window.OnAction(2);
        Assert.Equal(("leave", "INTERFACE_MenuSlide01C.wav", true), (string.Join(",", station.Calls), string.Join(",", s_sounds), window.Open7C));
        world.Triggers.Clear();
        station.Calls.Clear();
        window.Close();
        window.Close();
        Assert.Equal((false, "from 2", false), (window.Open7C, string.Join(",", station.Calls), window.RewardB0.Open7C));
        Assert.Equal([0x1C], world.Triggers);
        Assert.Equal([(9, 0)], world.StationActions);
        Assert.Empty(rig.Said);
        Free(window);
    });

    /// <summary>The list that is shown holds copies: all of a job is in one, also its kind, which nobody reads there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ACopyOfAJobIsTheWholeJob() => With((rig, world, station) =>
    {
        static string Said(in EnbHeapString text) => Encoding.ASCII.GetString(EnbGadget.TextOf(text.CStr()));
        EnbJobInfo job = default, copy;
        job.Category = 2;
        job.Id = 77;
        job.Type.Construct();
        job.Type.AssignManaged("Scan");
        job.Level.Construct();
        job.Level.AssignManaged("12");
        job.Sponsor.Construct();
        job.Sponsor.AssignManaged("Sol");
        job.Reward.Construct();
        job.Reward.AssignManaged("500 credits");
        EnbJobInfo.Copy(&copy, &job);
        EnbJobInfo.Destruct(&job); // its texts are its own
        Assert.Equal((2, 77, "Scan", "12", "Sol", "500 credits"), (copy.Category, copy.Id, Said(in copy.Type), Said(in copy.Level), Said(in copy.Sponsor), Said(in copy.Reward)));
        EnbJobInfo.Destruct(&copy);
    });

    // The emulator's 0x96 has the number of the job and nothing else; its 0x95 comes behind it.
    [InstalledRetailFact(windowsOnly: true)]
    public void AnAnswerThatDoesNotSayWhichIsNone() => With((rig, world, station) =>
    {
        var window = Make(world, station);
        window.Open();
        Give(window, s_jobs);
        foreach (int before in new[] { 0, 1, 2, 3 })
        {
            window.OnAction(12);
            Describe(window, true, "The Hunt", "Hunt him down.");
            window.OnAction(10);
            Assert.Equal(3, window.WaitsC4);
            string told = Detail(window);
            int id = window.ChosenIdD0, shown = window.ShownCount;
            // What the last user of such a block left there.
            var block = (int*)EnbRetailHeap.AllocateMemory((uint)sizeof(EnbJobAcceptReplyPacket));
            new Span<int>(block, sizeof(EnbJobAcceptReplyPacket) / 4).Fill(before);
            EnbRetailHeap.FreeMemory(block);
            var packet = new EnbPacketTestFrame().Int(id).Make<EnbJobAcceptReplyPacket>(0x96);
            window.Answer(packet);
            EnbPacket.Delete(&packet->Base);
            Assert.Equal((told, 0, id, shown, false), (Detail(window), window.WaitsC4, window.ChosenIdD0, window.ShownCount, window.GetButton(10)!.IsEnabled()));
            if (before % 2 == 0) continue;      // he can take the same or another one
            window.Remove(id);
            Assert.Equal((-1, 0, shown - 1), (window.ChosenCC, window.ChosenIdD0, window.ShownCount));
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AJobIsChosenAndTaken() => With((rig, world, station) =>
    {
        var window = Make(world, station);
        window.Open();
        Give(window, s_jobs);
        world.StationActions.Clear();
        bool Active(int row) => Element(window, $"Type{row + 1:00}").Field44C != 0;
        window.OnAction(12 + 1);
        Assert.Equal([(7, 13)], world.StationActions);
        Assert.Equal((1, 13, 2, true, false), (window.ChosenCC, window.ChosenIdD0, window.WaitsC4, Active(1), Active(0)));
        // Until the server says what it is about the terminal does not listen.
        foreach (int id in new[] { 2, 3, 6, 10, 12, 4 }) Assert.False(window.OnAction(id));
        Assert.Single(world.StationActions);
        Describe(window, true, "The Hunt", "Hunt him down.");
        Assert.Equal((0, "The Hunt: Hunt him down.; 1500", true), (window.WaitsC4, Detail(window), window.GetButton(10)!.IsEnabled()));
        // Another order: the same job stays the chosen one.
        window.OnAction(9);
        Assert.Equal((3, 13, true), (window.ChosenCC, window.ChosenIdD0, Active(3)));
        world.StationActions.Clear();
        window.OnAction(10);
        Assert.Equal([(8, 13)], world.StationActions);
        Assert.Equal((3, false), (window.WaitsC4, window.OnAction(12)));

        Answer(window, 2);
        Assert.Equal((0, 4, 3, false), (window.WaitsC4, window.ShownCount, window.ChosenCC, window.GetButton(10)!.IsEnabled()));
        Assert.StartsWith("Cannot Accept another mission: You already have the maximum", Detail(window));
        foreach (var (seconds, says) in new[] { (1, "1 second before"), (60, "60 seconds before"), (61, "1 minute before"), (150, "2 minutes before") })
        {
            Answer(window, 3, seconds);
            Assert.Equal($"Cannot Accept another mission now.: You have to wait another {says} your computer is ready to accept another mission.; ", Detail(window));
        }
        Describe(window, true, "The Hunt", null);
        Answer(window, 0);
        Assert.Equal(("Job Accepted: The Hunt mission added to journal.; ", 3, -1, 0), (Detail(window), window.ShownCount, window.ChosenCC, window.ChosenIdD0));
        Assert.DoesNotContain("1500", Rows(window));
        // One that is gone.
        window.OnAction(12);
        Describe(window, false, null, null);
        Assert.Equal(("Job no longer available: Sorry, this job has either just been taken by another player or has been retracted by the sponsor; ", 3, true), (Detail(window), window.ShownCount, window.GetButton(10)!.IsEnabled()));
        Describe(window, true, new string('n', 60), "x");
        Answer(window, 1);
        string told = Detail(window);
        Assert.Equal(("Job no longer available", 2), (told[..told.IndexOf(':')], window.ShownCount));
        Assert.StartsWith("Job no longer available: The (nnn", told);
        Assert.Contains(new string('n', 60) + ") mission has either just been taken by another player or has", told); // cut
        Assert.DoesNotContain("sponsor", told);
        // A trade job.
        window.OnAction(4);
        window.OnAction(12);
        Describe(window, true, "Haul", "x");
        Answer(window, 0);
        Assert.Equal("Acquiring Trade Job: Haul mission will be added to your journal if you satisfy the cargo requirements of this mission.; ", Detail(window));
        Assert.Equal("", Rows(window));
        // An answer nobody knows.
        Answer(window, 9);
        Assert.StartsWith("Acquiring", Detail(window));

        // Somebody else takes the chosen one, and then the server says what it was about.
        window.OnAction(3);
        window.OnAction(12);
        window.Remove(window.ChosenIdD0);
        Assert.Equal((-1, 0, 1), (window.ChosenCC, window.ChosenIdD0, window.ShownCount));
        Describe(window, true, "a", "b");
        Assert.Equal("a: b; ", Detail(window));
        world.StationActions.Clear();
        window.OnAction(10); // none is chosen
        Assert.Empty(world.StationActions);
        Assert.Empty(rig.Said);
        window.OnAction(12 + 5);
        Assert.Equal([$"{0x166}"], rig.Said);
        rig.Said.Clear();
        // Escape is the exit.
        station.Calls.Clear();
        var e = new EnbInputEvent { Key = 0x1B };
        station.Dispatcher04.Dispatch(ref e);
        Assert.Equal(["leave"], station.Calls);
        // Another kind: none is chosen, and none when it comes back; none when it is opened again.
        window.OnAction(12);
        Describe(window, true, "a", "b");
        Assert.Equal((0, true), (window.ChosenCC, window.ChosenIdD0 > 0));
        window.OnAction(3); // the kind that is shown
        Assert.Equal((0, "a: b; "), (window.ChosenCC, Detail(window)[..6]));
        window.OnAction(4);
        Assert.Equal((-1, 0), (window.ChosenCC, window.ChosenIdD0));
        window.OnAction(3);
        Assert.Equal((-1, 0), (window.ChosenCC, window.ChosenIdD0));
        window.OnAction(12);
        Describe(window, true, "a", "b");
        window.Close();
        window.Open();
        Assert.Equal((-1, 0, 0, ": ; "), (window.ChosenCC, window.ChosenIdD0, window.ShownCount, Detail(window)));
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItLeavesNothingBehindAndAFrameMakesNoGarbage() => With((rig, world, station) =>
    {
        void Round(int i)
        {
            var window = Make(world, station);
            window.Open();
            Give(window, s_jobs);
            window.OnAction(12 + i % 3);
            Describe(window, true, "The Hunt", "Hunt him down.");
            window.OnAction(6 + i % 4);
            Frame(rig, station);
            window.OnAction(10);
            Answer(window, i % 4, 5);
            Frame(rig, station);
            if (i % 2 == 0) window.Remove(14);
            Free(window);
            s_sounds.Clear();
            station.Calls.Clear();
            world.Triggers.Clear();
            world.StationActions.Clear();
        }
        uint Used() => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        for (int i = 0; i < 24; i++) Round(i);
        var before = (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C!.GroupCount);
        for (int i = 0; i < 48; i++) Round(i);
        Assert.Equal(before, (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C.GroupCount));

        var open = Make(world, station);
        open.Open();
        Give(open, s_jobs);
        for (int i = 0; i < 60; i++) Frame(rig, station);
        EnbAllocations.None(300, () => Frame(rig, station));
        Free(open);
    });
}
