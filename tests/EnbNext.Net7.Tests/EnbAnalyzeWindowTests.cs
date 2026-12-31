using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The terminal where things are analysed and dismantled (ui_analyze.cpp), with the installed model TSM02A, its texts and styles.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAnalyzeWindowTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public EnbAnalyzeWindowTests()
    {
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, kind) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name));
            return null;
        };
    }

    public void Dispose() => EnbRslSoundSystem.LoadAudioResource = _soundsBefore;

    /// <summary>The view of a station.</summary>
    internal sealed class Station : EnbClientView, IEnbStationTerminals
    {
        public readonly List<string> Calls = [];
        public void GoToTerminal(int kind, string camera) => Calls.Add("to " + kind + " " + camera);
        public void LeaveTerminal(int kind) => Calls.Add("from " + kind);
        public void AskToLeave() => Calls.Add("leave");
    }

    internal sealed class Windows : IEnbPlayerWindows
    {
        public readonly List<string> Calls = [];
        public bool Opens = true, AnyOpen;
        public void Toggle(int window) { }
        public bool Open(int window)
        {
            Calls.Add("open " + window);
            return Opens;
        }
        public void Close(int window, bool bridge) => Calls.Add("close " + window + (bridge ? " bridge" : ""));
        public void ChooseInHold(bool on) { }
        public EnbInventoryWindow? Hold => null;
        public bool IsAnyOpen => AnyOpen;
    }

    private static EnbManufacturingLabAuxData* Lab(EnbItemsTestWorld world) => (EnbManufacturingLabAuxData*)world.Lab!.AuxDataTree;

    internal static void With(Action<Rig, EnbItemsTestWorld, Station, Windows> body) => EnbSlotWindowTests.With((rig, world, _) =>
    {
        var station = new Station { Client4C = world };
        station.InitializeClientViewRenderResources();
        world.View1350 = station;
        world.Gadgets1278 = station.Gadgets2C;
        world.Lab = new EnbClientGameObject(world.World, 0x27, 5);
        var windows = new Windows();
        world.PlayerWindows1284 = windows;
        rig.Said.Clear();
        s_sounds.Clear();
        try { body(rig, world, station, windows); }
        finally { station.ReleaseClientViewRenderResources(); }
    });

    private static EnbAnalyzeWindow Make(Station station)
    {
        var layer = new EnbRenderLayer();
        layer.SetScene(station.GetScene());
        layer.SetCamera(station.GetUiCamera());
        var window = new EnbAnalyzeWindow(station, in layer);
        layer.Release();
        window.Load();
        station.Attach(window);
        return window;
    }

    private static void Free(EnbAnalyzeWindow window)
    {
        window.SetView(null, false);
        window.Release();
    }

    private static void Frame(Rig rig, EnbUiView view, uint milliseconds = 20)
    {
        rig.Pass(milliseconds);
        view.UpdateView();
    }

    private static void SetUInt64(EnbAuxDataUInt64* to, ulong value)
    {
        to->Value = value;
        to->Property.Vt->FinalizeIncomingUpdate(&to->Property, &to->Property);
    }

    private static void SetFailure(EnbItemsTestWorld world, string text)
    {
        SetText(&Lab(world)->FailureMessage, text);
    }

    /// <summary>A text as the server brings it: a block of its own, which the tree frees.</summary>
    internal static void SetText(EnbAuxDataString* to, string text)
    {
        EnbRuntimeHeap.Free(to->Value);
        fixed (byte* p = Encoding.Latin1.GetBytes(text + "\0")) to->Value = EnbRuntimeHeap.StrDup(p);
        to->Property.Vt->FinalizeIncomingUpdate(&to->Property, &to->Property);
    }

    private static void Say(EnbItemsTestWorld world, int mode, int validity)
    {
        EnbItemsTestWorld.Set(&Lab(world)->Mode, (EnbManufactureMode)mode);
        EnbItemsTestWorld.Set(&Lab(world)->Validity, (EnbManufactureValidity)validity);
    }

    // What the server said is known.
    private static void Known(EnbItemsTestWorld world) => world.Lab!.NormalizeAuxData();

    private static string Text(EnbAnalyzeWindow window, string name) => Rig.TextOf(EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "_tsm02a\0"), window.Mesh84.Model1C!)).TrimEnd();
    private static string Tooltip(EnbGadget gadget) => Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.GetTooltip()));
    private static string Pictures(EnbAnalyzeWindow window) => string.Concat(Enumerable.Range(0, 3).Select(i =>
    {
        bool hidden = window.GetButton(1 + i)!.Object30!.IsHidden();
        Assert.Equal(hidden, window.GetFrame(i)!.IsHidden());
        return hidden ? '-' : window.GetButton(1 + i)!.IsEnabled() ? 'x' : 'o';
    }));

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPartsAreInTheInstalledModel() => With((rig, world, station, windows) =>
    {
        var window = Make(station);
        Assert.Empty(rig.Said);
        var model = window.Mesh84.Model1C!;
        string[] parts = ["exit", "item00", "cat00", "sub00", "go", "inv"];
        for (int i = 0; i < 6; i++)
        {
            var part = model.GetSubObjectByName(parts[i]);
            Assert.NotNull(part);
            Assert.Same(part, window.GetButton(i)!.Object30);
            Assert.Equal((0x55u, 3u), (window.GetButton(i)!.EventMask10, window.GetButton(i)!.Looks60));
            part.ReleaseRef();
        }
        Assert.True(Tooltip(window.GetButton(4)!).Length > 0 && Tooltip(window.GetButton(5)!).Length > 0);
        for (int i = 0; i < 3; i++) Assert.True(window.GetFrame(i)!.IsHidden());
        Assert.Equal((6, 1, 1), (window.ComponentsD4!.GadgetCount, window.TargetD8!.GadgetCount, window.OverrideDC!.GadgetCount));
        Assert.Equal((0xD, 0xC, 0xE), (window.ComponentsD4.InventoryC0, window.TargetD8.InventoryC0, window.OverrideDC.InventoryC0));
        Assert.Same(station, window.TargetD8.View48);
        Assert.Equal((false, 1), (window.TargetD8.Open7C, window.Keys4C.Count));
        var tutorial = model.GetSubObjectByName("tutorial")!;
        Assert.True(tutorial.IsHidden());
        tutorial.ReleaseRef();

        // Opened and closed: the server, the camera, the hold.
        windows.Calls.Clear();
        window.Open();
        Assert.Equal((2, true, true, true, true), (window.State108, window.Open7C, window.ComponentsD4.Open7C, window.TargetD8.Open7C, window.OverrideDC.Open7C));
        Assert.Equal(["mode 2"], world.LabCalls);
        Assert.Equal(["to 2 FE_COMP1"], station.Calls);
        Assert.Equal(["open 0"], windows.Calls);
        Assert.Equal([0x19], world.Triggers);
        Assert.False(window.GetButton(1)!.IsEnabled() || window.GetButton(4)!.IsEnabled());
        Assert.Equal(("0", "0%", "0%", ""), (Text(window, "Cost"), Text(window, "Chance"), Text(window, "Critical"), Text(window, "Go")));
        window.Open();
        Assert.Equal(["mode 2", "mode 2"], world.LabCalls);
        Assert.Single(world.Triggers);
        Assert.True(window.OnAction(1));
        Assert.Equal("leave", station.Calls[^1]);
        world.LabCalls.Clear();
        window.Close();
        Assert.Equal((0, false, false, false, false), (window.State108, window.Open7C, window.ComponentsD4.Open7C, window.TargetD8.Open7C, window.OverrideDC.Open7C));
        Assert.Equal(["action 0", "mode 0"], world.LabCalls);
        Assert.Equal("from 2", station.Calls[^1]);
        Assert.Equal(["open 0", "close 0 bridge"], windows.Calls);
        Assert.Equal([0x19, 0x1A], world.Triggers);
        window.Close();
        Assert.Equal(2, world.Triggers.Count);
        windows.Opens = false;
        window.Open();
        window.Close();
        Assert.Equal(["open 0", "close 0 bridge", "open 0"], windows.Calls);
        Assert.NotNull(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_tsm02a.ini"));
        Free(window);
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_tsm02a.ini"));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheLabSaysIsShown() => With((rig, world, station, windows) =>
    {
        var window = Make(station);
        window.Open();
        Frame(rig, station);
        SetUInt64(&Lab(world)->NegotiatedCost, 12345);
        EnbItemsTestWorld.Set(&Lab(world)->SuccessProbability, 0.256f);
        EnbItemsTestWorld.Set(&Lab(world)->CriticalSuccessProbability, 0.05f);
        Say(world, 2, 0xD);
        Frame(rig, station);
        Assert.Equal(("12345", "26%", "5%"), (Text(window, "Cost"), Text(window, "Chance"), Text(window, "Critical")));
        Assert.Equal(("Analyze", "Success:", "Critical:", true), (Text(window, "Go"), Text(window, "Succ"), Text(window, "Crit"), window.GetButton(4)!.IsEnabled()));
        Say(world, 3, 0xD);
        Frame(rig, station);
        Assert.Equal(("Dismantle", "Recover One:", "Recover All:", true), (Text(window, "Go"), Text(window, "Succ"), Text(window, "Crit"), window.GetButton(4)!.IsEnabled()));
        Say(world, 3, 0xF);
        Frame(rig, station);
        Assert.Equal(("Retry", false), (Text(window, "Go"), window.GetButton(4)!.IsEnabled()));
        Assert.Empty(world.Chat);
        // Why it cannot be done, once for each time the server says it.
        foreach (int why in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 0xC })
        {
            Say(world, 3, why);
            Frame(rig, station);
            Assert.Equal(("", false), (Text(window, "Go"), window.GetButton(4)!.IsEnabled()));
            Known(world);
            Frame(rig, station);
        }
        Assert.Equal(["17 Item may not be analyzed, dismantled or manufactured.", "17 Item may not be dismantled.", "17 Insufficient credits to analyze or dismantle item.",
            "17 More empty cargo space required to dismantle item.", "17 Not qualified to analyze or dismantle this item.", "17 Item too difficult to analyze or dismantle.", "17 Dismantling may result in a duplicate unique item."], world.Chat);
        // No words: nothing is shown, and all can be moved.
        SetFailure(world, "");
        Say(world, 3, 1);
        Frame(rig, station);
        Assert.Equal((0f, true), (window.Time114, window.TargetD8!.GetGadget(0)!.Tells68));
        // What went wrong in words, for two seconds without dragging.
        SetFailure(world, "The lab is closed.");
        Say(world, 3, 1);
        Frame(rig, station);
        Assert.Equal(("The lab is closed.", false, false, 2f), (Text(window, "Result"), window.TargetD8!.GetGadget(0)!.Tells68, window.OverrideDC!.GetGadget(0)!.Tells68, window.Time114));
        Known(world);
        Frame(rig, station, 1900);
        Assert.Equal("The lab is closed.", Text(window, "Result"));
        Frame(rig, station, 200);
        Assert.Equal(("", true, true, 0f), (Text(window, "Result"), window.TargetD8.GetGadget(0)!.Tells68, window.OverrideDC.GetGadget(0)!.Tells68, window.Time114));
        // Opened again it still knows the lab.
        window.Close();
        window.Open();
        Assert.Equal("12345", Text(window, "Cost"));
        // The lab is gone: out of the list of the client first, then freed.
        var lab = world.Lab!;
        world.Lab = null;
        lab.Destroy();
        rig.Said.Clear(); // a lab without a model has no bones for its parts (0072CC10)
        Frame(rig, station);
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AThingIsAnalysedOrDismantled() => With((rig, world, station, windows) =>
    {
        // The kinds the lab knows: the thing is of the kind 77, the second of the first of the second.
        var firsts = &Lab(world)->PrimaryCategories;
        firsts->Property.State = 1;
        var second = &((EnbPrimaryCategoryAuxData*)firsts->Begin[1])->Categories;
        var third = &((EnbCategoryAuxData*)second->Begin[0])->Subcategories;
        EnbItemsTestWorld.Set(&((EnbSubcategoryAuxData*)third->Begin[1])->ID, (EnbItemCategory)77);
        EnbItemsTestWorld.Set(&Lab(world)->CurrentItemCategory, (EnbItemCategory)77);
        var window = Make(station);
        window.Open();
        Say(world, 2, 0xD);
        Frame(rig, station);
        Known(world);
        world.LabCalls.Clear();
        s_sounds.Clear();
        Assert.True(window.OnAction(5));
        Assert.Equal(["analyze_1.wav"], s_sounds);
        Assert.Equal(["action 2"], world.LabCalls);
        Assert.Equal((true, 2f, "Analyzing Target", "Success:", "Critical:", "", false), (window.Works110, window.Time114, Text(window, "Attempt"), Text(window, "Succ"), Text(window, "Crit"), Text(window, "Go"), window.GetButton(4)!.IsEnabled()));
        Assert.False(window.TargetD8!.GetGadget(0)!.Tells68 || window.OverrideDC!.GetGadget(0)!.Tells68);
        // The server has not answered when the two seconds are over: it is waited for.
        Frame(rig, station, 2100);
        for (int i = 0; i < 3; i++) Frame(rig, station);
        Assert.Equal((true, 0f), (window.Works110, window.Time114));
        // Nothing can be pressed until the answer comes, and that is looked at when the two seconds are over.
        foreach (int id in new[] { 1, 5, 6 }) Assert.False(window.OnAction(id));
        Assert.False(window.TargetD8.GetGadget(0)!.Tells68);
        Say(world, 2, 0x10);
        Known(world);
        Frame(rig, station);
        Assert.Equal((false, 2f, "Attempt Succeeded", "Formula Added", "success_1.wav"), (window.Works110, window.Time114, Text(window, "Attempt"), Text(window, "Result"), s_sounds[^1]));
        Assert.Equal("xxx", Pictures(window));
        var texture = rig.Assets.GetTexture("IM_101.tga", 0, 0, true)!;
        Assert.Same(texture, EnbRenderObjFunctions.GetTexture(window.GetButton(3)!.Object30, 0));
        int refs = texture.RefCount;
        texture.ReleaseRef();
        foreach (var (button, name) in new[] { (1, "IM_1.tga"), (2, "IM_10.tga") })
        {
            var picture = rig.Assets.GetTexture(name, 0, 0, true)!;
            Assert.Same(picture, EnbRenderObjFunctions.GetTexture(window.GetButton(button)!.Object30, 0));
            picture.ReleaseRef();
        }
        // The model of another window has its own picture still.
        var other = Make(station);
        Assert.NotSame(texture, EnbRenderObjFunctions.GetTexture(other.GetButton(3)!.Object30, 0));
        Free(other);
        Assert.Equal(3, Enumerable.Range(1, 3).Select(i => Tooltip(window.GetButton(i)!)).Where(t => t.Length > 0).Distinct().Count());
        Frame(rig, station, 2100);
        Assert.Equal(("", "", true), (Text(window, "Attempt"), Text(window, "Result"), window.TargetD8.GetGadget(0)!.Tells68));
        // The next thing: the pictures go.
        Say(world, 2, 0xD);
        Frame(rig, station);
        Assert.Equal("---", Pictures(window));
        Known(world);
        // All away.
        Assert.True(window.OnAction(6));
        Assert.Equal(("---", "action 0"), (Pictures(window), world.LabCalls[^1]));

        // Dismantled; damaged; failed; very well; and an answer that is none.
        void Try(int mode, int answer)
        {
            Say(world, mode, 0xD);
            Frame(rig, station);
            window.OnAction(5);
            Assert.Equal(mode == 2 ? "Analyzing Target" : "Dismantling Target", Text(window, "Attempt"));
            Say(world, mode, answer);
            Known(world);
            Frame(rig, station, 2100);
            world.LabCalls.Clear();
            s_sounds.Clear();
            Frame(rig, station);
        }
        Try(3, 0x10);
        Assert.Equal(("Attempt Succeeded", "Target Dismantled", "success_1.wav", "---"), (Text(window, "Attempt"), Text(window, "Result"), Assert.Single(s_sounds), Pictures(window)));
        Frame(rig, station, 2100);
        Assert.Empty(world.LabCalls);
        Try(2, 0x11);
        Assert.Equal(("Critical Success!", "Formula Added", "xxx"), (Text(window, "Attempt"), Text(window, "Result"), Pictures(window)));
        var again = rig.Assets.GetTexture("IM_101.tga", 0, 0, true)!;
        Assert.Equal((texture, refs), (again, again.RefCount));
        again.ReleaseRef();
        Frame(rig, station, 2100);
        Try(2, 0xE);
        Assert.Equal(("Attempt Failed", "", "failure_1.wav", "---"), (Text(window, "Attempt"), Text(window, "Result"), Assert.Single(s_sounds), Pictures(window)));
        Frame(rig, station, 2100);
        Assert.Empty(world.LabCalls);
        Try(3, 0xF);
        Assert.Equal(("Attempt Failed.  Item Damaged", "Retry"), (Text(window, "Attempt"), Text(window, "Go")));
        Frame(rig, station, 2100);
        Assert.Equal(["action 1"], world.LabCalls);
        Assert.Empty(rig.Said);
        Try(3, 5);
        Assert.Equal([$"{0x17D}"], rig.Said);
        Assert.Equal((false, "", 0), (window.Works110, Text(window, "Attempt"), s_sounds.Count));
        rig.Said.Clear();

        // A kind the lab does not know, and one without a picture.
        EnbItemsTestWorld.Set(&Lab(world)->CurrentItemCategory, (EnbItemCategory)78);
        Frame(rig, station, 2100);
        Try(2, 0x10);
        Assert.Equal("---", Pictures(window));
        Frame(rig, station, 2100);
        // Known, but the server has not said which kind it is.
        EnbItemsTestWorld.Set(&Lab(world)->CurrentItemCategory, (EnbItemCategory)77);
        Lab(world)->CurrentItemCategory.Property.State = 0;
        Try(2, 0x10);
        Assert.Equal("---", Pictures(window));
        Frame(rig, station, 2100);
        // The first kind in the lab whose picture is not installed: only the ones above it are shown.
        int count = (int)(third->End - third->Begin), without = Enumerable.Range(0, count).First(c =>
        {
            var one = rig.Assets.GetTexture($"IM_10{c}.tga", 0, 0, true)!;
            if (!one.Loaded) one.LoadForeground();
            bool missing = ReferenceEquals(one.Surface, one.Dx8.MissingTexture);
            one.ReleaseRef();
            return missing;
        });
        rig.Assets.ReleaseUnusedTextures(); // so that the window has to load it itself
        EnbItemsTestWorld.Set(&((EnbSubcategoryAuxData*)third->Begin[without])->ID, (EnbItemCategory)80);
        EnbItemsTestWorld.Set(&Lab(world)->CurrentItemCategory, (EnbItemCategory)80);
        Try(2, 0x10);
        Assert.Equal("xx-", Pictures(window));
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItLeavesNothingBehindAndAFrameMakesNoGarbage() => With((rig, world, station, windows) =>
    {
        void Round(int i)
        {
            var window = Make(station);
            window.Open();
            Say(world, 2 + i % 2, 0xD);
            Frame(rig, station);
            if (i % 3 == 0) window.OnAction(5);
            Frame(rig, station);
            Free(window);
            windows.Calls.Clear();
            station.Calls.Clear();
            world.LabCalls.Clear();
            world.Triggers.Clear();
            s_sounds.Clear();
        }
        uint Used() => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        for (int i = 0; i < 30; i++) Round(i);
        var before = (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C!.GroupCount, ((EnbRefCountClass)station.GetScene()!).RefCount);
        for (int i = 0; i < 60; i++) Round(i);
        Assert.Equal(before, (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C.GroupCount, ((EnbRefCountClass)station.GetScene()!).RefCount));

        var open = Make(station);
        open.Open();
        Say(world, 2, 0xD);
        for (int i = 0; i < 6; i++) Frame(rig, station);
        // As it stands in play: the server says the same in each frame, or nothing.
        EnbAllocations.None(300, () => Frame(rig, station));
        Known(world);
        EnbAllocations.None(300, () => Frame(rig, station));
        Free(open);
        Assert.Empty(rig.Said);
    });
}
