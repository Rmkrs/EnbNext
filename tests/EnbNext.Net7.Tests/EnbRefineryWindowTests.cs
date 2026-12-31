using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Station = EnbNext.Net7.Tests.EnbAnalyzeWindowTests.Station;

namespace EnbNext.Net7.Tests;

/// <summary>The terminal of the refinery (ui_refinery.cpp), with the installed model TSM03A, its texts and styles.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbRefineryWindowTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public EnbRefineryWindowTests()
    {
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, kind) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name));
            return null;
        };
    }

    public void Dispose() => EnbRslSoundSystem.LoadAudioResource = _soundsBefore;

    private static EnbManufacturingLabAuxData* Lab(EnbItemsTestWorld world) => (EnbManufacturingLabAuxData*)world.Lab!.AuxDataTree;

    private static void With(Action<Rig, EnbItemsTestWorld, Station, EnbAnalyzeWindowTests.Windows> body) => EnbAnalyzeWindowTests.With((rig, world, station, windows) =>
    {
        SetMoney(world, 5000);
        world.AddItem(70, 0, -1, "Ore");
        s_sounds.Clear();
        body(rig, world, station, windows);
    });

    private static void SetUInt64(EnbAuxDataUInt64* to, ulong value)
    {
        to->Value = value;
        to->Property.Vt->FinalizeIncomingUpdate(&to->Property, &to->Property);
    }

    private static void SetMoney(EnbItemsTestWorld world, ulong value) => SetUInt64(&((EnbLocalPlayerAuxData*)world.Tree)->Money, value);

    // So many formulas: "Alloy 00" of the kind 300 and on.
    private static void SetFormulas(EnbItemsTestWorld world, int count)
    {
        for (int i = 0; i <= count; i++)
        {
            var formula = (EnbFormulaAuxData*)Lab(world)->KnownFormula.Begin[i];
            EnbAnalyzeWindowTests.SetText(&formula->ItemName, i == count ? "" : $"Alloy {i:00}");
            EnbItemsTestWorld.Set(&formula->ItemID, 300 + i);
        }
    }

    private static void Say(EnbItemsTestWorld world, int validity) => EnbItemsTestWorld.Set(&Lab(world)->Validity, (EnbManufactureValidity)validity);

    private static void Components(EnbItemsTestWorld world) => EnbItemsTestWorld.Set(&((EnbItemAuxData*)Lab(world)->ManufactureComponents.Begin[0])->ItemTemplateID, 70);

    private static void Known(EnbItemsTestWorld world)
    {
        world.Lab!.NormalizeAuxData();
        world.Tree->Property.Vt->NormalizeUpdatedState(&world.Tree->Property);
    }

    private static EnbRefineryWindow Make(Station station)
    {
        var layer = new EnbRenderLayer();
        layer.SetScene(station.GetScene());
        layer.SetCamera(station.GetUiCamera());
        var window = new EnbRefineryWindow(station, in layer);
        layer.Release();
        window.Load();
        station.Attach(window);
        return window;
    }

    private static void Free(EnbRefineryWindow window)
    {
        window.SetView(null, false);
        window.Release();
    }

    private static void Frame(Rig rig, EnbUiView view, uint milliseconds = 20)
    {
        rig.Pass(milliseconds);
        view.UpdateView();
    }

    private static EnbInterfaceTextElementRenderObj Element(EnbRefineryWindow window, string name) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "_TSM03a\0"), window.Mesh84.Model1C!);
    private static string Text(EnbRefineryWindow window, string name) => Rig.TextOf(Element(window, name)).TrimEnd();
    private static string All<T>(IEnumerable<T> all) => string.Join("|", all);
    private static string Tooltip(EnbGadget gadget) => Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.GetTooltip()));
    // The lines from the first to the last; * the chosen one.
    private static string List(EnbRefineryWindow window) => string.Join(' ', Enumerable.Range(0, 10).Select(i => Text(window, $"desc{i:00}").Replace("Alloy ", "") + (Element(window, $"desc{i:00}").Field44C != 0 ? "*" : "")));
    private static string On(EnbRefineryWindow window)
    {
        Assert.Equal(window.GetButton(1)!.IsEnabled() ? 1f : 0.33f, Element(window, "Go").Field2FC);
        Assert.Equal(window.GetButton(2)!.IsEnabled() ? 1f : 0.33f, Element(window, "Stack").Field2FC);
        return string.Concat(Enumerable.Range(0, 3).Select(i => window.GetButton(i)!.IsEnabled() ? 'x' : '-'));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPartsAreInTheInstalledModel() => With((rig, world, station, windows) =>
    {
        var window = Make(station);
        Assert.Empty(rig.Said);
        var model = window.Mesh84.Model1C!;
        string[] parts = ["exit", "go", "r_stack"];
        for (int i = 0; i < 13; i++)
        {
            var part = model.GetSubObjectByName(i < 3 ? parts[i] : $"desc{i - 3:00}");
            var button = i < 3 ? window.GetButton(i)! : window.GetLine(i - 3)!;
            Assert.NotNull(part);
            Assert.Same(part, button.Object30);
            Assert.Equal((0x55u, 3u), (button.EventMask10, button.Looks60));
            part.ReleaseRef();
        }
        Assert.True(Tooltip(window.GetButton(1)!).Length > 0 && Tooltip(window.GetButton(2)!).Length > 0);
        Assert.Same(model, window.SliderB0!.Slider60);
        Assert.False(window.SliderB0.Horizontal84);
        Assert.Equal((6, 0xD, 1, 0xC, 1), (window.ComponentsB4!.GadgetCount, window.ComponentsB4.InventoryC0, window.TargetB8!.GadgetCount, window.TargetB8.InventoryC0, window.Keys4C.Count));
        window.Open();
        Assert.Equal((2, true, true, true), (window.StateAE8, window.Open7C, window.ComponentsB4.Open7C, window.TargetB8.Open7C));
        Assert.Equal(("mode 4", "to 2 FE_COMP1", "open 0", "29"), (All(world.LabCalls), All(station.Calls), All(windows.Calls), All(world.Triggers)));
        Assert.Equal(("5000", "0", "Refine Stack", "x--"), (Text(window, "Credits"), Text(window, "Cost"), Text(window, "Stack"), On(window)));
        for (int i = 0; i < 10; i++) Assert.Equal(window.GetLine(i)!.Object30!.GetStaticSortLevel() - 1, Element(window, $"desc{i:00}").GetStaticSortLevel());
        window.Open();
        Assert.Equal(2, world.LabCalls.Count);
        Assert.True(window.OnAction(1));
        Assert.Equal(("leave", "Roll_Select02b.wav"), (station.Calls[^1], s_sounds[^1]));
        world.LabCalls.Clear();
        window.Close();
        Assert.Equal(("action 0|mode 0", "from 2", "open 0|close 0 bridge", "29|30"), (All(world.LabCalls), station.Calls[^1], All(windows.Calls), All(world.Triggers)));
        Assert.False(window.Open7C || window.ComponentsB4.Open7C || window.TargetB8.Open7C);
        window.Close();
        Assert.Equal(2, world.Triggers.Count);
        windows.Opens = false;
        window.Open();
        Assert.NotNull(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_tsm03a.ini"));
        Free(window);
        Assert.Equal(["open 0", "close 0 bridge", "open 0"], windows.Calls);
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_tsm03a.ini"));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AFormulaIsChosenAndRefined() => With((rig, world, station, windows) =>
    {
        var window = Make(station);
        window.Open();
        SetFormulas(world, 14);
        SetUInt64(&Lab(world)->NegotiatedCost, 77);
        Frame(rig, station);
        Assert.Equal((14, "00 01 02 03 04 05 06 07 08 09", "77", 14f, 10f), (window.CountAE4, List(window), Text(window, "Cost"), window.SliderB0!.Count_C0, window.SliderB0.Seen_C8));
        Known(world);
        Frame(rig, station);
        // Further down.
        window.SliderB0.SetValue(3f, false);
        Frame(rig, station);
        Assert.Equal("03 04 05 06 07 08 09 10 11 12", List(window));
        world.LabCalls.Clear();
        s_sounds.Clear();
        Assert.True(window.OnAction(5 + 2));
        Assert.Equal(("item 305", 5, "03 04 05* 06 07 08 09 10 11 12", EnbRefineryState.Components), (All(world.LabCalls), window.ChosenAF8, List(window), (EnbRefineryState)window.WaitsAF0));
        Assert.Contains("fontclick.wav", s_sounds);
        Assert.Equal("x--", On(window));
        // The components come, and the lab says yes: once, or fourteen times.
        Components(world);
        Say(world, 0xD);
        EnbItemsTestWorld.Set(&Lab(world)->AdditionalIterations, 13u);
        Frame(rig, station);
        Assert.Equal(("xxx", "Refine 14", 0), (On(window), Text(window, "Stack"), window.WaitsAF0));
        EnbItemsTestWorld.Set(&Lab(world)->AdditionalIterations, 0u);
        Frame(rig, station);
        Assert.Equal(("xx-", "Refine Stack"), (On(window), Text(window, "Stack")));
        EnbItemsTestWorld.Set(&Lab(world)->AdditionalIterations, 1u);
        Known(world);
        world.LabCalls.Clear();
        foreach (var (id, action) in new[] { (2, "action 2"), (3, "action 3") })
        {
            Frame(rig, station);
            s_sounds.Clear();
            Assert.True(window.OnAction(id));
            Assert.Equal((action, "x--", "Refine Stack", "manufacture_1.wav", 3), (All(world.LabCalls), On(window), Text(window, "Stack"), s_sounds[0], window.WaitsAF0));
            Frame(rig, station);
            Assert.Equal(3, window.WaitsAF0);
            Say(world, 0x10);
            Known(world);
            Frame(rig, station);
            // Done, and the same is asked for again.
            Assert.Equal((action + "|item 305", "Attempt Succeeded", "success_1.wav", 1, "x--"), (All(world.LabCalls), Text(window, "Result"), s_sounds[^1], window.WaitsAF0, On(window)));
            Components(world);
            Say(world, 0xD);
            Frame(rig, station);
            Known(world);
            Assert.Equal("xxx", On(window));
            world.LabCalls.Clear();
        }
        // The list comes anew, longer: the chosen one stays, and is seen.
        window.SliderB0.SetValue(0f, false);
        Frame(rig, station);
        window.OnAction(5);
        Assert.Equal(0, window.ChosenAF8);
        window.SliderB0.SetValue(4f, false);
        Frame(rig, station);
        SetFormulas(world, 16);
        Frame(rig, station);
        Assert.Equal((0, "00* 01 02 03 04 05 06 07 08 09"), (window.ChosenAF8, List(window)));
        Known(world); // while the list is new the chosen one is moved into sight
        window.SliderB0.SetValue(6f, false);
        Frame(rig, station);
        window.OnAction(5 + 9);
        Assert.Equal(15, window.ChosenAF8);
        window.SliderB0.SetValue(0f, false);
        Frame(rig, station);
        SetFormulas(world, 17);
        Frame(rig, station);
        Assert.Equal("06 07 08 09 10 11 12 13 14 15*", List(window));
        // A short list: a line behind its end is none.
        SetFormulas(world, 3);
        Frame(rig, station);
        Assert.Equal((3, -1), (window.CountAE4, window.ChosenAF8));
        world.LabCalls.Clear();
        Assert.True(window.OnAction(5 + 3));
        Assert.Equal((-1, 0), (window.ChosenAF8, world.LabCalls.Count));
        Assert.True(window.OnAction(2)); // none is chosen
        Assert.Empty(world.LabCalls);
        Assert.False(window.OnAction(4) || window.OnAction(15));
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsDoneThereGoesToTheServer() => With((rig, world, station, windows) =>
    {
        using var frames = new EnbSentFrames();
        using var sending = world.SendTo(frames.Client);
        var window = Make(station);
        window.Open();
        SetFormulas(world, 14);
        Frame(rig, station);
        Assert.Equal(["79 1112131400000004"], frames.Take());
        Assert.True(window.OnAction(5 + 2));                                    // a line of the list: its components
        Assert.Equal(["7C 141312112E010000"], frames.Take());
        Components(world);
        Say(world, 0xD);
        EnbItemsTestWorld.Set(&Lab(world)->AdditionalIterations, 1u);
        Frame(rig, station);
        Assert.True(window.OnAction(3));                                        // all of it
        Assert.Equal(["7E 1112131400000003"], frames.Take());
        window.Close();
        Assert.Equal(["7E 1112131400000000", "79 1112131400000000"], frames.Take());
        Free(window);
    });

    // Where all the parts of the model are.
    private static float[] Pose(EnbRefineryWindow window)
    {
        var model = window.Mesh84.Model1C!;
        return [.. Enumerable.Range(0, model.GetNumBones()).SelectMany(i =>
        {
            var at = model.GetBoneTransform(i);
            return new[] { at.M11, at.M12, at.M13, at.M14, at.M22, at.M23, at.M24, at.M33, at.M34 };
        })];
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatItWaitsForAndWhatIsLeftWhenItOpensAgain() => With((rig, world, station, windows) =>
    {
        var window = Make(station);
        SetFormulas(world, 14);
        Say(world, 0xD);
        EnbItemsTestWorld.Set(&Lab(world)->AdditionalIterations, 3u);
        SetUInt64(&Lab(world)->NegotiatedCost, 77);
        window.Open();
        // The lab could begin, but nothing is chosen.
        Assert.Equal((2, "x--"), (window.WaitsAF0, On(window)));
        Frame(rig, station);
        Known(world);
        Frame(rig, station);
        Assert.Equal("x--", On(window));
        Assert.Equal((byte)1, (byte)Element(window, "desc00").Byte4E4);
        // The components are waited for, whatever the lab says before they come; the way for them opens once.
        window.OnAction(5 + 2);
        for (int i = 0; i < 3; i++) Frame(rig, station);
        Assert.Equal((1, "x--"), (window.WaitsAF0, On(window)));
        var shut = Pose(window);
        Components(world);
        Frame(rig, station);
        Known(world);
        for (int i = 0; i < 100; i++) Frame(rig, station, 40);
        Assert.Equal((0, "xxx"), (window.WaitsAF0, On(window)));
        var open = Pose(window);
        Assert.NotEqual(shut, open);
        // Another line: at once off again.
        window.OnAction(5 + 3);
        Assert.Equal("x--", On(window));
        Components(world);
        Frame(rig, station);
        Known(world);
        for (int i = 0; i < 20; i++)
        {
            Frame(rig, station, 10);
            Assert.Equal(open, Pose(window)); // it stays open
        }
        Assert.Equal((0, "xxx"), (window.WaitsAF0, On(window)));
        // The number of times is not told.
        Lab(world)->AdditionalIterations.Property.State = 0;
        Say(world, 0xD);
        Frame(rig, station);
        Assert.Equal(("xx-", "Refine Stack"), (On(window), Text(window, "Stack")));
        Known(world);
        // Each of the four ends is a success.
        foreach (int end in new[] { 0xE, 0xF, 0x10, 0x11 })
        {
            Components(world);
            Say(world, 0xD);
            Frame(rig, station);
            Assert.True(window.OnAction(2));
            Say(world, end);
            Frame(rig, station);
            Assert.Equal((end, 1), (end, window.WaitsAF0));
        }
        // Opened again: the bar where it was, none chosen, the names of before; the price only when the lab says another one. As in retail.
        Components(world);
        window.SliderB0!.SetValue(3f, false);
        Known(world);
        Frame(rig, station);
        Assert.Equal((3, 3), (window.FirstAE0, window.ChosenAF8));
        window.Close();
        window.Open();
        Assert.Equal((3, -1, 3f, "03 04 05 06 07 08 09 10 11 12", "0"), (window.FirstAE0, window.ChosenAF8, window.SliderB0.Value_D4, List(window), Text(window, "Cost")));
        window.Close();
        // Without a lab nothing of the old one is left.
        var lab = world.Lab;
        world.Lab = null;
        window.Open();
        Assert.Equal(("0", ""), (Text(window, "Cost"), List(window).Trim()));
        window.Close();
        world.Lab = lab;

        // The list is there but not valid: the line is chosen, nothing is asked for.
        window.Open();
        Lab(world)->KnownFormula.Property.State = 0;
        world.LabCalls.Clear();
        window.OnAction(5 + 1);
        Assert.Equal((3 + 1, 0), (window.ChosenAF8, world.LabCalls.Count));
        window.Close();
        Free(window);

        // A formula without a kind is not the one that was asked for, and is not asked for. A long name is cut.
        window = Make(station);
        window.Open();
        SetFormulas(world, 3);
        EnbAnalyzeWindowTests.SetText(&((EnbFormulaAuxData*)Lab(world)->KnownFormula.Begin[1])->ItemName, new string('i', 100));
        EnbItemsTestWorld.Set(&((EnbFormulaAuxData*)Lab(world)->KnownFormula.Begin[1])->ItemID, -1);
        Frame(rig, station);
        Assert.Equal((3, -1, new string('i', 63)), (window.CountAE4, window.ChosenAF8, Text(window, "desc01")));
        Known(world);
        world.LabCalls.Clear();
        window.OnAction(5 + 1);
        Assert.Equal((1, 0, 2), (window.ChosenAF8, world.LabCalls.Count, window.WaitsAF0));
        Free(window);
        Assert.Empty(rig.Said);
    });

    private enum EnbRefineryState { None, Components, Choice, Result }

    [InstalledRetailFact(windowsOnly: true)]
    public void WhyItCannotBeDoneIsSaid() => With((rig, world, station, windows) =>
    {
        world.AddItem(301, 0, -1, "Alloy 01");
        var window = Make(station);
        window.Open();
        SetFormulas(world, 5);
        Frame(rig, station);
        Known(world);
        window.OnAction(6);
        var target = (EnbItemAuxData*)Lab(world)->ManufactureTarget.Begin[0];
        EnbItemsTestWorld.Set(&target->ItemTemplateID, 301);
        string[] why = ["Unexpected error.", "Insufficient credits to refine item.", "Missing required component(s)", "More empty cargo space required to refine item.", "Not qualified to refine item.", "Item too difficult to refine.", "You cannot refine an unique resource you already possess."];
        foreach (int validity in new[] { 0, 1, 4, 5, 6, 7, 8, 0xC, 0xD, 0xE, 0x11 })
        {
            Say(world, validity);
            Frame(rig, station);
            Known(world);
            Frame(rig, station);
        }
        Assert.Equal(why.Select(w => "17 Unable to create Alloy 01. " + w + "."), world.Chat);
        Assert.Equal(1, window.ChosenAF8);
        world.Chat.Clear();
        // After a try none is chosen, and nothing is said.
        window.OnAction(2);
        Say(world, 7);
        Frame(rig, station);
        Assert.Equal((-1, 0), (window.ChosenAF8, world.Chat.Count));
        // A thing nobody knows.
        window.OnAction(6);
        foreach (var (id, line) in new[] { (999, 0x2BF), (-1, 0x2BC) })
        {
            EnbItemsTestWorld.Set(&target->ItemTemplateID, id);
            Say(world, 7);
            Frame(rig, station);
            // Before it the slot says that it does not know the thing.
            Assert.Equal($"{line}", rig.Said[^1]);
            Assert.All(rig.Said.SkipLast(1), said => Assert.Equal($"{0x122}", said));
            Assert.Equal("17 Unable to create Unknown Item. Not qualified to refine item..", world.Chat[^1]);
            rig.Said.Clear();
        }
        Known(world);
        SetMoney(world, 12);
        Frame(rig, station);
        Assert.Equal("12", Text(window, "Credits"));
        // The lab goes: out of the list of the client first, then freed.
        var lab = world.Lab!;
        world.Lab = null;
        lab.Destroy();
        rig.Said.Clear(); // a lab without a model has no bones for its parts (0072CC10)
        Frame(rig, station);
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItLeavesNothingBehindAndAFrameMakesNoGarbage() => With((rig, world, station, windows) =>
    {
        SetFormulas(world, 12);
        void Round(int i)
        {
            var window = Make(station);
            window.Open();
            Say(world, 0xD);
            Frame(rig, station);
            window.OnAction(5 + i % 10);
            Components(world);
            Frame(rig, station);
            // Closed and opened again, and told why it cannot be done.
            window.Close();
            window.Open();
            EnbItemsTestWorld.Set(&((EnbItemAuxData*)Lab(world)->ManufactureTarget.Begin[0])->ItemTemplateID, 70);
            Say(world, 7);
            Frame(rig, station);
            Assert.Single(world.Chat);
            Free(window);
            windows.Calls.Clear();
            station.Calls.Clear();
            world.LabCalls.Clear();
            world.Triggers.Clear();
            world.Chat.Clear();
            s_sounds.Clear();
        }
        uint Used() => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        for (int i = 0; i < 30; i++) Round(i);
        var before = (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C!.GroupCount);
        for (int i = 0; i < 60; i++) Round(i);
        Assert.Equal(before, (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C.GroupCount));

        var open = Make(station);
        open.Open();
        Say(world, 0xD);
        for (int i = 0; i < 6; i++) Frame(rig, station);
        EnbAllocations.None(300, () => Frame(rig, station)); // the lab is new in each frame
        Known(world);
        EnbAllocations.None(300, () => Frame(rig, station));
        Free(open);
        Assert.Empty(rig.Said);
    });
}
