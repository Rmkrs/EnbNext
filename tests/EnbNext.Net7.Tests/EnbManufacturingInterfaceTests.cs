using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Station = EnbNext.Net7.Tests.EnbAnalyzeWindowTests.Station;

namespace EnbNext.Net7.Tests;

/// <summary>The terminal of the manufacturing (ui_manu.cpp, ui_manu_util.cpp) and the check box, with the installed model TSM01A, its texts and styles.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbManufacturingInterfaceTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    public EnbManufacturingInterfaceTests()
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

    // Nothing can be made yet; the subcategory 123 is the fourth of the third of the second kind (from 0 on).
    private static void With(Action<Rig, EnbItemsTestWorld, Station, EnbAnalyzeWindowTests.Windows> body) => EnbAnalyzeWindowTests.With((rig, world, station, windows) =>
    {
        world.AddItem(70, 0, -1, "Ore");
        for (int i = 0; i < 50; i++)
        {
            EnbItemsTestWorld.Set(&Third(world, i)->ID, (EnbItemCategory)(i / 25 * 100 + i / 5 % 5 * 10 + i % 5));
            EnbItemsTestWorld.Set(&Third(world, i)->Visible, (byte)0);
        }
        Known(world);
        s_sounds.Clear();
        body(rig, world, station, windows);
    });

    private static EnbSubcategoryAuxData* Third(EnbItemsTestWorld world, int number)
    {
        var first = (EnbPrimaryCategoryAuxData*)Lab(world)->PrimaryCategories.Begin[number / 25];
        return (EnbSubcategoryAuxData*)((EnbCategoryAuxData*)first->Categories.Begin[number / 5 % 5])->Subcategories.Begin[number % 5];
    }

    // What the player knows formulas of: three digits each.
    private static void Can(EnbItemsTestWorld world, params int[] what)
    {
        for (int i = 0; i < 50; i++) EnbItemsTestWorld.Set(&Third(world, i)->Visible, (byte)(what.Contains((int)Third(world, i)->ID.Value) ? 1 : 0));
    }

    private static void SetUInt64(EnbAuxDataUInt64* to, ulong value)
    {
        to->Value = value;
        to->Property.Vt->FinalizeIncomingUpdate(&to->Property, &to->Property);
    }

    // So many formulas: "Part 00" of the kind 300 and on.
    private static void SetFormulas(EnbAuxDataObject* list, int count, int kind = 300, string name = "Part")
    {
        for (int i = 0; i <= count && i < list->End - list->Begin; i++)
        {
            var formula = (EnbFormulaAuxData*)list->Begin[i];
            EnbAnalyzeWindowTests.SetText(&formula->ItemName, i == count ? "" : $"{name} {i:00}");
            EnbItemsTestWorld.Set(&formula->ItemID, kind + i);
        }
    }

    private static void Say(EnbItemsTestWorld world, int validity) => EnbItemsTestWorld.Set(&Lab(world)->Validity, (EnbManufactureValidity)validity);
    private static void Components(EnbItemsTestWorld world) => EnbItemsTestWorld.Set(&((EnbItemAuxData*)Lab(world)->ManufactureComponents.Begin[0])->ItemTemplateID, 70);
    private static void Known(EnbItemsTestWorld world) => world.Lab!.NormalizeAuxData();

    private static EnbManufacturingWindow Make(Station station)
    {
        var layer = new EnbRenderLayer();
        layer.SetScene(station.GetScene());
        layer.SetCamera(station.GetUiCamera());
        var window = new EnbManufacturingWindow(station, in layer);
        layer.Release();
        window.Load();
        station.Attach(window);
        return window;
    }

    private static void Free(EnbManufacturingWindow window)
    {
        window.SetView(null, false);
        window.Release();
    }

    private static void Frame(Rig rig, EnbUiView view, uint milliseconds = 20)
    {
        rig.Pass(milliseconds);
        view.UpdateView();
    }

    private static EnbInterfaceTextElementRenderObj Element(EnbManufacturingWindow window, string name) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "_tsm01a\0"), window.Mesh84.Model1C!);
    private static string Text(EnbManufacturingWindow window, string name) => Rig.TextOf(Element(window, name)).TrimEnd();
    private static string All<T>(IEnumerable<T> all) => string.Join("|", all);
    private static string Tooltip(EnbGadget gadget) => Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.GetTooltip()));
    // The lines from the first to the last; * the chosen one.
    private static string List(EnbManufacturingWindow window) => string.Join(' ', Enumerable.Range(0, 10).Select(i => Text(window, $"desc{i:00}").Replace("Part ", "") + (Element(window, $"desc{i:00}").Field44C != 0 ? "*" : ""))).Trim();
    private static string Chosen(EnbManufacturingWindow window) => $"{window.StepB98}: {window.GetChosen(0)} {window.GetChosen(1)} {window.GetChosen(2)} {window.ChosenB8C}";
    // The pictures of the three steps: x there, f and it flashes.
    private static string Pictures(EnbManufacturingWindow window) => string.Concat(Enumerable.Range(0, 3).Select(i =>
    {
        var button = window.GetButton(1 + i)!;
        bool hidden = button.Object30!.IsHidden();
        Assert.Equal((hidden, !hidden), (window.GetFrame(i)!.IsHidden(), button.IsEnabled()));
        Assert.Equal(button.Flash20.Present, (button.Flags2C & 0x800) != 0);
        return hidden ? button.Flash20.Present ? '!' : '-' : button.Flash20.Present ? 'f' : 'x';
    }));
    // The choices that are to be seen; o one that cannot be pressed.
    private static string Choices(EnbManufacturingWindow window, int step) => string.Concat(Enumerable.Range(0, 5).Select(i =>
    {
        if (window.GetChoices(step)!.GetButton(i) is not { } button) return '-'; // two kinds only
        Assert.Equal(button.Object30!.IsHidden(), window.GetChoices(step)!.GetFrame(i)!.IsHidden());
        return button.Object30.IsHidden() ? '-' : button.IsEnabled() ? 'x' : 'o';
    }));
    private static string ChoicesOf(EnbManufacturingWindow window, int step) => string.Join(' ', Enumerable.Range(0, 5).Select(i => window.GetChoices(step)!.GetChoice(i)));
    private static bool Go(EnbManufacturingWindow window)
    {
        bool on = window.GetButton(5)!.IsEnabled();
        Assert.Equal(on ? 1f : 0.33f, Element(window, "Go").Field2FC);
        return on;
    }
    // The boxes that are on; none when they are not shown.
    private static string Levels(EnbManufacturingWindow window)
    {
        bool shown = window.GetLevel(1)!.IsEnabled();
        for (int i = 1; i <= 10; i++)
        {
            var box = window.GetLevel(i)!;
            Assert.Equal((shown, !shown), (box.IsEnabled(), box.Object30!.IsHidden()));
            Assert.Equal(box.On64 ? "if_check_on.tga" : "if_check_off.tga", PictureOf(box));
            Assert.True(window.GetTwin(i)!.Object30!.IsHidden() && !window.GetTwin(i)!.IsEnabled() && !window.GetTwin(i)!.On64);
        }
        return (shown ? "" : "hidden ") + string.Concat(Enumerable.Range(1, 10).Select(i => window.GetLevel(i)!.On64 ? 'x' : '-'));
    }
    private static string PictureOf(EnbRenderObjectGadget gadget)
    {
        var info = gadget.Object30!.GetMaterialInfo();
        string name = info.Textures[0]!.Name!.ToLowerInvariant();
        info.ReleaseRef();
        return name;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPartsAreInTheInstalledModel() => With((rig, world, station, windows) =>
    {
        var window = Make(station);
        Assert.Empty(rig.Said);
        var model = window.Mesh84.Model1C!;
        void Same(string name, EnbButtonGadget? gadget, uint events, uint looks, int sort)
        {
            var part = model.GetSubObjectByName(name);
            Assert.True(part is not null && gadget is not null, name);
            Assert.Same(part, gadget.Object30);
            Assert.Equal((name, events, looks, sort), (name, gadget.EventMask10, gadget.Looks60, gadget.Sort0C));
            part.ReleaseRef();
        }
        string[] parts = ["exit", "item00", "cat00", "sub00", "recent00", "go"], groups = ["item", "cat", "sub"];
        for (int i = 0; i < 6; i++) Same(parts[i], window.GetButton(i), 0x55, 3, 0);
        for (int i = 0; i < 10; i++)
        {
            Same($"desc{i:00}", window.GetLine(i), 0x55, 3, 0);
            Same($"T_LEV_ON_{i + 1:00}", window.GetLevel(i + 1), 0x11, 0x55, -1);
            Same($"T_LEV_OFF_{i + 1:00}", window.GetTwin(i + 1), 0x11, 0, -1);
        }
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 5; j++)
            {
                if (i == 0 && j > 1)
                {
                    // There are two kinds only.
                    Assert.True(window.GetChoices(i)!.GetButton(j) is null && window.GetChoices(i)!.GetFrame(j) is null);
                    continue;
                }
                Same($"{groups[i]}{j + 1:00}", window.GetChoices(i)!.GetButton(j), 0x55, 3, -1);
                var frame = model.GetSubObjectByName($"{groups[i]}{j + 1:00}f");
                Assert.Same(frame, window.GetChoices(i)!.GetFrame(j));
                frame!.ReleaseRef();
            }
            var own = model.GetSubObjectByName(groups[i] + "00f");
            Assert.Same(own, window.GetFrame(i));
            Assert.True(own!.IsHidden());
            own.ReleaseRef();
            Assert.Equal(("-----", "-1 -1 -1 -1 -1"), (Choices(window, i), ChoicesOf(window, i)));
        }
        Assert.Equal("im_recent.tga", PictureOf(window.GetButton(4)!));
        Assert.True(Tooltip(window.GetButton(4)!).Length > 0 && Tooltip(window.GetButton(5)!).Length > 0);
        Assert.Same(model, window.SliderB0!.Slider60);
        Assert.False(window.SliderB0.Horizontal84);
        Assert.Equal((6, 1, 1), (window.ComponentsB4!.GadgetCount, window.TargetB8!.GadgetCount, window.OverrideBC!.GadgetCount));
        Assert.Equal((0xD, 0xC, 0xE, 1), (window.ComponentsB4.InventoryC0, window.TargetB8.InventoryC0, window.OverrideBC.InventoryC0, window.Keys4C.Count));
        Assert.Null(model.GetSubObjectByName("tutorial")); // only the other two terminals have one

        window.Open();
        Assert.Equal((2, true, true, true, true), (window.StateB9C, window.Open7C, window.ComponentsB4.Open7C, window.TargetB8.Open7C, window.OverrideBC.Open7C));
        Assert.Equal(("mode 1", "to 2 FE_COMP1", "open 0", "23"), (All(world.LabCalls), All(station.Calls), All(windows.Calls), All(world.Triggers)));
        Assert.Equal(("0", "", "", "Result", false), (Text(window, "Cost"), Text(window, "Quality_Range"), Text(window, "Expected_Quality"), Text(window, "Result"), Element(window, "Result").IsHidden()));
        for (int i = 0; i < 10; i++) Assert.Equal(window.GetLine(i)!.Object30!.GetStaticSortLevel() + 1, Element(window, $"desc{i:00}").GetStaticSortLevel());
        var plate = model.GetSubObjectByName("name")!;
        Assert.Equal(plate.GetStaticSortLevel() - 1, Element(window, "Name").GetStaticSortLevel());
        plate.ReleaseRef();
        window.Open();
        Assert.Equal((2, 1), (world.LabCalls.Count, world.Triggers.Count));
        Assert.True(window.OnAction(1));
        Assert.Equal(("leave", "Roll_Select02b.wav"), (station.Calls[^1], s_sounds[^1]));
        world.LabCalls.Clear();
        window.Close();
        Assert.Equal(("action 0|mode 0", "from 2", "open 0|close 0 bridge", "23|24"), (All(world.LabCalls), station.Calls[^1], All(windows.Calls), All(world.Triggers)));
        Assert.False(window.Open7C || window.ComponentsB4.Open7C || window.TargetB8.Open7C || window.OverrideBC.Open7C);
        window.Close();
        Assert.Equal(2, world.Triggers.Count);
        windows.Opens = false;
        window.Open();
        Assert.NotNull(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_tsm01a.ini"));
        Free(window);
        Assert.Equal(["open 0", "close 0 bridge", "open 0"], windows.Calls);
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fa_tsm01a.ini"));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhereThereIsOneChoiceItIsMade() => With((rig, world, station, windows) =>
    {
        string Opened(params int[] what)
        {
            Can(world, what);
            Known(world);
            var window = Make(station);
            world.LabCalls.Clear();
            window.Open();
            string all = Chosen(window) + " " + Pictures(window) + " " + All(world.LabCalls);
            Free(window);
            return all;
        }
        Assert.Equal("-1: -2 -1 -1 -1 --- mode 1", Opened());
        Assert.Equal("3: 1 2 3 -1 xxx mode 1|category 123", Opened(123));
        Assert.Equal("2: 0 2 -1 -1 xxf mode 1", Opened(20, 22));
        Assert.Equal("1: 0 -1 -1 -1 xf- mode 1", Opened(0, 20, 22));
        Assert.Equal("-1: -1 -1 -1 -1 x-- mode 1", Opened(0, 123));
        Lab(world)->PrimaryCategories.Property.State = 0;
        var none = Make(station);
        none.Open();
        Assert.Equal("-1: -1 -1 -1 -1 x--", Chosen(none) + " " + Pictures(none));
        Free(none);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AThingIsChosenInThreeStepsAndMade() => With((rig, world, station, windows) =>
    {
        Can(world, 1, 101, 120, 122, 123);
        Known(world);
        var window = Make(station);
        window.Open();
        Assert.True(window.OnAction(2));
        Assert.Equal(("0: -1 -1 -1 -1", "f--", "0 1 -1 -1 -1", "-----"), (Chosen(window), Pictures(window), ChoicesOf(window, 0), Choices(window, 0)));
        // They come one after another, a tenth of a second each.
        string way = "";
        for (int i = 0; i < 8; i++)
        {
            Frame(rig, station, 60);
            way += Choices(window, 0) + " ";
        }
        Assert.Equal("----- x---- x---- xx--- xx--- xx--- xx--- xx--- ", way);
        Assert.Equal(0, window.GetChoices(0)!.Way3C);
        s_sounds.Clear();
        world.LabCalls.Clear();
        Assert.True(window.OnAction(0x12 + 2)); // not there
        Assert.Equal(("0: -1 -1 -1 -1", "fontclick.wav", ""), (Chosen(window), All(s_sounds), All(world.LabCalls)));
        for (int i = 0; i < 8; i++) Frame(rig, station, 60);
        Assert.True(window.OnAction(0x12 + 1));
        Assert.Equal(("1: 1 -1 -1 -1", "xf-", "0 2 -1 -1 -1"), (Chosen(window), Pictures(window), ChoicesOf(window, 1)));
        for (int i = 0; i < 12; i++) Frame(rig, station, 60);
        Assert.Equal(("-----", "xx---"), (Choices(window, 0), Choices(window, 1)));
        Assert.True(window.OnAction(0x17 + 1));
        Assert.Equal(("2: 1 2 -1 -1", "xxf", "0 2 3 -1 -1"), (Chosen(window), Pictures(window), ChoicesOf(window, 2)));
        Assert.Equal("hidden ", Levels(window)[..7]);
        for (int i = 0; i < 12; i++) Frame(rig, station, 60);
        Assert.Equal("xxx--", Choices(window, 2));
        Assert.True(window.OnAction(0x1C + 2));
        Assert.Equal(("3: 1 2 3 -1", "xxx", "category 123"), (Chosen(window), Pictures(window), All(world.LabCalls)));
        Assert.NotEqual("hidden ", Levels(window)[..7]);

        // The formulas come.
        SetFormulas(&Lab(world)->KnownFormula, 14);
        SetUInt64(&Lab(world)->NegotiatedCost, 77);
        Frame(rig, station);
        Known(world);
        Assert.Equal((14, "00 01 02 03 04 05 06 07 08 09", "77", 14f), (window.CountB94, List(window), Text(window, "Cost"), window.SliderB0!.Count_C0));
        window.SliderB0.SetValue(3f, false);
        Frame(rig, station);
        Assert.Equal("03 04 05 06 07 08 09 10 11 12", List(window));
        world.LabCalls.Clear();
        s_sounds.Clear();
        Assert.True(window.OnAction(8 + 2));
        Assert.Equal(("make 305", "3: 1 2 3 5", "03 04 05* 06 07 08 09 10 11 12", 1, "fontclick.wav", false), (All(world.LabCalls), Chosen(window), List(window), window.WaitsBA4, All(s_sounds), Go(window)));

        // The components come, and the lab says yes.
        Assert.False(window.OverrideBC!.GetGadget(0)!.Tells68 && window.WaitsBA4 == 0);
        Components(world);
        Say(world, 0xD);
        Frame(rig, station);
        Known(world);
        Assert.Equal((0, true, true), (window.WaitsBA4, Go(window), window.OverrideBC.GetGadget(0)!.Tells68));
        world.LabCalls.Clear();
        s_sounds.Clear();
        Assert.True(window.OnAction(6));
        Assert.Equal(("action 2", "manufacture_1.wav", 2, 1f, false, false), (All(world.LabCalls), s_sounds[0], window.WaitsBA4, window.TimeBA8, Go(window), window.OverrideBC.GetGadget(0)!.Tells68));
        // For a second nothing moves, whatever the lab says.
        Say(world, 0x10);
        Known(world);
        Assert.True(window.OnAction(1) && window.OnAction(999));
        Assert.DoesNotContain("leave", station.Calls);
        for (int i = 0; i < 9; i++) Frame(rig, station, 100);
        Assert.Equal((2, "action 2"), (window.WaitsBA4, All(world.LabCalls)));
        for (int i = 0; i < 3; i++) Frame(rig, station, 100);
        Assert.Equal(("action 2|make 305", "Attempt Succeeded", "success_1.wav", 1, 0f, false), (All(world.LabCalls), Text(window, "Result"), s_sounds[^1], window.WaitsBA4, window.TimeBA8, Go(window)));
        // Another list: the one that was asked for is still chosen, and seen.
        window.SliderB0.SetValue(0f, false);
        Frame(rig, station);
        SetFormulas(&Lab(world)->KnownFormula, 20, 290);
        Frame(rig, station);
        Known(world);
        Assert.Equal((15, "06 07 08 09 10 11 12 13 14 15*"), (window.ChosenB8C, List(window)));
        SetFormulas(&Lab(world)->KnownFormula, 20, 303);
        Frame(rig, station);
        Known(world);
        Assert.Equal((2, "02* 03 04 05 06 07 08 09 10 11"), (window.ChosenB8C, List(window)));
        // A short list: a line behind its end is none.
        SetFormulas(&Lab(world)->KnownFormula, 3);
        Frame(rig, station);
        Known(world);
        world.LabCalls.Clear();
        Assert.True(window.OnAction(8 + 3));
        Assert.Equal((3, -1, 0), (window.CountB94, window.ChosenB8C, world.LabCalls.Count));
        Assert.True(window.OnAction(6)); // none is chosen
        Assert.Empty(world.LabCalls);
        Assert.False(window.OnAction(7) || window.OnAction(0x21) || window.OnAction(0x35));

        // Back to a step, and to the list by a second press.
        Assert.True(window.OnAction(3));
        Assert.Equal(("1: 1 2 3 -1", "xfx", "", "action 0", 0), (Chosen(window), Pictures(window), List(window), All(world.LabCalls), window.CountB94));
        Assert.True(window.OnAction(8)); // no lines here
        Assert.Equal(-1, window.ChosenB8C);
        Assert.True(window.OnAction(3));
        Assert.Equal(("3: 1 2 3 -1", "xxx", "00 01 02"), (Chosen(window), Pictures(window), List(window)));
        Assert.True(window.OnAction(2));
        for (int i = 0; i < 12; i++) Frame(rig, station, 60);
        Assert.True(window.OnAction(0x12));
        Assert.Equal(("1: 0 -1 -1 -1", "xf-", "0 -1 -1 -1 -1"), (Chosen(window), Pictures(window), ChoicesOf(window, 1)));
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheLastOnesAreMadeAgain() => With((rig, world, station, windows) =>
    {
        Can(world, 123);
        SetFormulas(&Lab(world)->KnownFormula, 4);
        SetFormulas(&Lab(world)->PreviousAttempts, 12, 500, "Old");
        Known(world);
        var window = Make(station);
        window.Open();
        world.LabCalls.Clear();
        s_sounds.Clear();
        Assert.True(window.OnAction(5));
        Assert.Equal(("3: -1 -1 -1 -1", true, 12, "action 0", "fontclick.wav"), (Chosen(window), window.RecentBAD, window.CountB94, All(world.LabCalls), All(s_sounds)));
        Assert.Equal(("Old 00", "x--", "hidden "), (Text(window, "desc00"), Pictures(window), Levels(window)[..7]));
        Assert.True(window.OnAction(5));
        Assert.Equal("action 0", All(world.LabCalls));
        // One of them: the lab says of which kind it is.
        Assert.True(window.OnAction(8 + 1));
        EnbItemsTestWorld.Set(&Lab(world)->CurrentItemCategory, (EnbItemCategory)123);
        Components(world);
        Say(world, 0xD);
        Frame(rig, station);
        Known(world);
        Assert.Equal(("3: 1 2 3 1", "xxx", "action 0|make 501", true), (Chosen(window), Pictures(window), All(world.LabCalls), Go(window)));
        world.LabCalls.Clear();
        window.OnAction(6);
        Say(world, 0xE);
        Known(world);
        for (int i = 0; i < 12; i++) Frame(rig, station, 100);
        Assert.Equal(("action 2|action 0|make 501", "3: 1 2 3 1", 1), (All(world.LabCalls), Chosen(window), window.WaitsBA4));
        // The list comes anew: only this one is looked at.
        SetFormulas(&Lab(world)->KnownFormula, 9);
        Frame(rig, station);
        Assert.Equal(12, window.CountB94);
        SetFormulas(&Lab(world)->PreviousAttempts, 13, 500, "New");
        Frame(rig, station);
        Assert.Equal((13, "New 00"), (window.CountB94, Text(window, "desc00")));
        // Back to the steps.
        Known(world);
        Assert.True(window.OnAction(4));
        Assert.Equal((false, "2: 1 2 3 1"), (window.RecentBAD, Chosen(window)));
        Free(window);
        Assert.Empty(rig.Said);
    });

    private static void Press(EnbCheckGadget box, uint events = 1)
    {
        var e = new EnbInputEvent();
        box.OnEvent(ref e, 0f, 0f, events);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheTechLevelsAreHeldBack() => With((rig, world, station, windows) =>
    {
        Can(world, 123);
        EnbItemsTestWorld.Set(&Lab(world)->TechLevelFilterBitfield, 0x105u);
        Known(world);
        world.Now = 100;
        var window = Make(station);
        window.Open();
        world.LabCalls.Clear();
        Assert.Equal("x-x-----x-", Levels(window));
        // A press of either button, and nothing else.
        Press(window.GetLevel(2)!);
        Press(window.GetLevel(1)!, 0x10);
        Press(window.GetLevel(4)!, 4);
        Press(window.GetTwin(4)!);
        Assert.Equal(("-xx-----x-", "levels on 2|levels off 1", 2u), (Levels(window), All(world.LabCalls), window.RequestsBC0));
        // The server says all but the last; then the last by the player.
        EnbItemsTestWorld.Set(&Lab(world)->TechLevelFilterBitfield, 0xFFu);
        Frame(rig, station);
        Known(world);
        Assert.Equal(("xxxxxxxx--", 2), (Levels(window), world.LabCalls.Count));
        Press(window.GetLevel(9)!);
        Assert.Equal("xxxxxxxxxx", Levels(window));
        Press(window.GetLevel(5)!);
        Assert.Equal("xxxx-xxxx-", Levels(window));
        world.LabCalls.Clear();
        Press(window.GetLevel(10)!);
        Assert.Equal(("xxxxxxxxxx", "levels on 1FF"), (Levels(window), All(world.LabCalls)));
        Press(window.GetLevel(10)!);
        Assert.Equal(("----------", "levels on 1FF|levels off 1FF"), (Levels(window), All(world.LabCalls)));
        Free(window);

        // Nine changes; one more each five seconds.
        window = Make(station);
        window.Open();
        for (int i = 1; i <= 9; i++) Press(window.GetLevel(i)!);
        Assert.Equal((9u, 0), (window.RequestsBC0, world.Chat.Count));
        Assert.DoesNotContain("hidden", Levels(window));
        Press(window.GetLevel(1)!);
        Assert.Equal((10u, "17 Warning: Exceeded filter request count.  Please wait."), (window.RequestsBC0, All(world.Chat)));
        Assert.Contains("hidden", Levels(window));
        Frame(rig, station);
        Assert.Equal(9u, window.RequestsBC0);
        Assert.Contains("hidden", Levels(window)); // retail: only below nine
        world.Now = 5100;
        Frame(rig, station);
        Assert.Equal(9u, window.RequestsBC0);
        world.Now = 5101;
        Frame(rig, station);
        Assert.Equal(8u, window.RequestsBC0);
        Assert.DoesNotContain("hidden", Levels(window));
        for (int i = 0; i < 20; i++)
        {
            world.Now += 5001;
            Frame(rig, station);
        }
        Assert.Equal(0u, window.RequestsBC0);
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsDoneThereGoesToTheServer() => With((rig, world, station, windows) =>
    {
        using var frames = new EnbSentFrames();
        using var sending = world.SendTo(frames.Client);
        Can(world, 123);
        EnbItemsTestWorld.Set(&Lab(world)->TechLevelFilterBitfield, 0x105u);
        Known(world);
        var window = Make(station);
        window.Open(); // there is one choice in each step: its formulas are asked for
        Assert.Equal(["79 1112131400000001", "7A 111213140000007B"], frames.Take());
        Press(window.GetLevel(2)!);
        Press(window.GetLevel(1)!);
        Press(window.GetLevel(10)!);
        Assert.Equal(["80 111213140100000002", "80 111213140000000001", "80 1112131401000001FF"], frames.Take());
        SetFormulas(&Lab(world)->KnownFormula, 14);
        Frame(rig, station);
        Assert.True(window.OnAction(8 + 2));
        Assert.Equal(["7B 111213140000012E"], frames.Take());
        Components(world);
        Say(world, 0xD);
        Frame(rig, station);
        Known(world);
        Assert.True(window.OnAction(6));
        Assert.Equal(["7E 1112131400000002"], frames.Take());
        window.Close();
        Assert.Equal(["7E 1112131400000000", "79 1112131400000000"], frames.Take());
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheQualityAndTheReasonsAreSaid() => With((rig, world, station, windows) =>
    {
        Can(world, 123);
        world.AddItem(301, 0, -1, "Part 01");
        var window = Make(station);
        string Opened(float least, float most, float expected)
        {
            EnbItemsTestWorld.Set(&Lab(world)->MinimumQuality, least);
            EnbItemsTestWorld.Set(&Lab(world)->MaximumQuality, most);
            EnbItemsTestWorld.Set(&Lab(world)->ExpectedQuality, expected);
            Say(world, 0xD);
            Known(world);
            window.Open();
            string text = Text(window, "Quality_Range") + "|" + Text(window, "Expected_Quality") + " " + All(rig.Said);
            rig.Said.Clear();
            window.Close();
            return text;
        }
        Assert.Equal("80%-120%|100 ", Opened(0.8f, 1.2f, 1f));
        Assert.Equal("90|N/A ", Opened(0.9f, 0.9f, -1f));
        Assert.Equal("N/A|300 1495", Opened(-1f, 0.9f, 3.5f));
        Assert.Equal("N/A| 0 1494", Opened(0.5f, -1f, -2f));
        Assert.Equal(" 0%-300%|100 1473|1474", Opened(-0.5f, 3.5f, 1f));
        Assert.Equal("50|100 1475", Opened(0.9f, 0.5f, 1f));
        window.Open();
        rig.Said.Clear();
        string Told(float least, float most, float expected)
        {
            EnbItemsTestWorld.Set(&Lab(world)->MinimumQuality, least);
            EnbItemsTestWorld.Set(&Lab(world)->MaximumQuality, most);
            EnbItemsTestWorld.Set(&Lab(world)->ExpectedQuality, expected);
            Frame(rig, station);
            Known(world);
            string text = Text(window, "Quality_Range") + "|" + Text(window, "Expected_Quality") + " " + All(rig.Said);
            rig.Said.Clear();
            return text;
        }
        Assert.Equal("80% to 120%|100% ", Told(0.8f, 1.2f, 1f));
        Assert.Equal("90%|N/A ", Told(0.9f, 0.9f, -1f));
        Assert.Equal(" 0% to 300%|300% 1625|1626|1646", Told(-0.5f, 3.5f, 3.5f));
        Assert.Equal("50%| 0% 1627|1645", Told(0.9f, 0.5f, -2f));
        Assert.Equal("N/A|100% ", Told(-1f, 1f, 1f));

        // Why not: in the chat, but not after the player has begun.
        var target = (EnbItemAuxData*)Lab(world)->ManufactureTarget.Begin[0];
        EnbItemsTestWorld.Set(&target->ItemTemplateID, 301);
        string[] why = ["Unexpected error.", "Missing sufficient credits", "Missing required component(s)", "Missing sufficient cargo room", "Missing required skill level", "Too difficult", "Unique item already owned"];
        foreach (int validity in new[] { 0, 1, 4, 5, 6, 7, 8, 0xC, 0xD, 0xE, 0x11 })
        {
            Say(world, validity);
            Frame(rig, station);
            Known(world);
            Frame(rig, station);
        }
        Assert.Equal(why.Select(w => "17 Unable to create Part 01. " + w + "."), world.Chat);
        // While nothing is waited for the buttons are looked at in every frame (raw 005B12B4, JZ to the call at 005B14B0), so with a lab that says no the quality is gone, and is not there again before it is told anew.
        Assert.Equal(("", ""), (Text(window, "Quality_Range"), Text(window, "Expected_Quality")));
        Assert.False(window.GetButton(5)!.IsEnabled());
        Say(world, 0xD);
        Frame(rig, station);
        Assert.True(window.GetButton(5)!.IsEnabled());
        Known(world);
        window.OnAction(2);
        Assert.Equal(("", ""), (Text(window, "Quality_Range"), Text(window, "Expected_Quality")));
        world.Chat.Clear();
        window.OnAction(6);
        Say(world, 7);
        Frame(rig, station);
        Assert.Empty(world.Chat);
        window.OnAction(999);
        foreach (var (id, line) in new[] { (999, 0x5F9), (-1, 0x5F6) })
        {
            EnbItemsTestWorld.Set(&target->ItemTemplateID, id);
            Say(world, 7);
            Frame(rig, station);
            Assert.Equal($"{line}", rig.Said[^1]);
            Assert.Equal("17 Unable to create Unknown Item. Missing required skill level.", world.Chat[^1]);
            rig.Said.Clear();
        }
        // The lab goes: out of the list of the client first, then freed.
        var lab = world.Lab!;
        world.Lab = null;
        lab.Destroy();
        rig.Said.Clear(); // a lab without a model has no bones for its parts (0072CC10)
        Frame(rig, station);
        for (int i = 2; i < 0x21; i++) window.OnAction(i);
        Frame(rig, station);
        Free(window);
        Assert.Empty(rig.Said);
    });

    // A button pressed and let go: the gadget puts its number into the event, by which the view finds the window.
    private static void Click(Station station, EnbButtonGadget button)
    {
        var e = new EnbInputEvent();
        Assert.True(button.OnEvent(ref e, 0f, 0f, 1));
        Assert.True(station.Dispatcher04.Dispatch(in e));
        button.OnEvent(ref e, 0f, 0f, 4);
    }

    private static void Wait(Rig rig, Station station, int frames = 12)
    {
        for (int i = 0; i < frames; i++) Frame(rig, station, 60);
    }

    private static byte[] Marks(EnbManufacturingWindow window) => [.. Enumerable.Range(0, 10).Select(i => (byte)Element(window, $"desc{i:00}").Byte4E4)];

    // Where all the parts of the model are.
    private static float[] Pose(EnbManufacturingWindow window)
    {
        var model = window.Mesh84.Model1C!;
        return [.. Enumerable.Range(0, model.GetNumBones()).SelectMany(i =>
        {
            var at = model.GetBoneTransform(i);
            return new[] { at.M11, at.M12, at.M13, at.M14, at.M22, at.M23, at.M24, at.M33, at.M34 };
        })];
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsLeftWhenItOpensAgain() => With((rig, world, station, windows) =>
    {
        Can(world, 20, 22);
        SetFormulas(&Lab(world)->KnownFormula, 14);
        SetUInt64(&Lab(world)->NegotiatedCost, 55);
        Known(world);
        var window = Make(station);
        for (int i = 0; i < 3; i++) for (int j = 0; j < 5; j++) Assert.False(window.GetChoices(i)!.GetButton(j) is { } button && button.IsEnabled());
        window.Open();
        Assert.Equal(("2: 0 2 -1 -1", "55", "0 2 -1 -1 -1"), (Chosen(window), Text(window, "Cost"), ChoicesOf(window, 2)));
        Wait(rig, station);
        // The whole way by the mouse: the choice, a line, and make it.
        world.LabCalls.Clear();
        Click(station, window.GetChoices(2)!.GetButton(1)!);
        Assert.Equal(("3: 0 2 2 -1", "category 22"), (Chosen(window), All(world.LabCalls)));
        Wait(rig, station);
        Assert.Equal("-----", Choices(window, 2));
        SetFormulas(&Lab(world)->KnownFormula, 14);
        Frame(rig, station);
        Known(world);
        window.SliderB0!.SetValue(3f, false);
        Frame(rig, station);
        world.LabCalls.Clear();
        Click(station, window.GetLine(2)!);
        Assert.Equal(("make 305", new string('1', 10)), (All(world.LabCalls), string.Concat(Marks(window))));
        Assert.DoesNotContain("hidden", Levels(window));
        // The way for the components opens, once.
        var shut = Pose(window);
        void Come()
        {
            Components(world);
            Say(world, 0xD);
            Frame(rig, station);
            Known(world);
        }
        Come();
        for (int i = 0; i < 100; i++) Frame(rig, station, 40);
        var open = Pose(window);
        Assert.NotEqual(shut, open);
        Assert.True(Go(window));
        // Another line: it cannot begin until its components are there.
        window.OnAction(8 + 3);
        Assert.False(Go(window));
        Come();
        for (int i = 0; i < 10; i++)
        {
            Frame(rig, station, 10);
            Assert.Equal(open, Pose(window)); // it stays open
        }
        // Closed and opened again: nothing chosen, the boxes away, the bar where it was (retail), and the way opens anew.
        window.Close();
        Can(world, 0, 20, 123);
        Known(world);
        window.Open();
        Assert.Equal(("-1: -1 -1 -1 -1", 3, 0f), (Chosen(window), window.FirstB90, window.SliderB0.Count_C0));
        Assert.Contains("hidden", Levels(window));
        window.OnAction(2);
        Wait(rig, station);
        window.OnAction(0x12 + 1);
        window.OnAction(0x17);
        window.OnAction(0x1C);
        Assert.Equal("3: 1 2 3 -1", Chosen(window));
        SetFormulas(&Lab(world)->KnownFormula, 14);
        Frame(rig, station);
        window.OnAction(8);
        Frame(rig, station);
        var before = Pose(window);
        Come();
        bool moved = false;
        for (int i = 0; i < 12; i++)
        {
            moved |= !Pose(window).AsSpan().SequenceEqual(before);
            Frame(rig, station);
        }
        Assert.True(moved);
        window.Close();
        // Without a lab.
        var lab = world.Lab;
        world.Lab = null;
        window.Open();
        for (int i = 2; i < 0x21; i++) if (i != 7) window.OnAction(i);
        Frame(rig, station);
        Assert.Equal("0", Text(window, "Cost"));
        window.Close();
        world.Lab = lab;
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ThePicturesAndWhatIsNewInAStep() => With((rig, world, station, windows) =>
    {
        SetFormulas(&Lab(world)->KnownFormula, 3);
        Can(world, 1, 101, 120, 122, 123);
        Known(world);
        var window = Make(station);
        window.Open();
        window.OnAction(2);
        Assert.Equal(("im_default.tga", "im_0.tga", "im_1.tga"), (PictureOf(window.GetButton(1)!), PictureOf(window.GetChoices(0)!.GetButton(0)!), PictureOf(window.GetChoices(0)!.GetButton(1)!)));
        string open = Tooltip(window.GetButton(1)!), kind0 = Tooltip(window.GetChoices(0)!.GetButton(0)!);
        Wait(rig, station);
        s_sounds.Clear();
        window.OnAction(2 + 1); // no kind yet: a second step without a first one is asserted
        Assert.Equal("fontclick.wav", s_sounds[^1]);
        Assert.All(rig.Said, said => Assert.Equal($"{0x6B}", said));
        rig.Said.Clear();
        window.OnAction(2);
        Wait(rig, station);
        window.OnAction(0x12 + 1);
        Assert.Equal(("im_1.tga", "im_default.tga", "im_10.tga", "im_12.tga"), (PictureOf(window.GetButton(1)!), PictureOf(window.GetButton(2)!), PictureOf(window.GetChoices(1)!.GetButton(0)!), PictureOf(window.GetChoices(1)!.GetButton(1)!)));
        Wait(rig, station);
        Assert.Equal(("xx---", new string('0', 10), 0f), (Choices(window, 1), string.Concat(Marks(window)), window.SliderB0!.Count_C0));
        window.OnAction(0x17 + 3); // one that is not there
        Assert.Equal("1: 1 -1 -1 -1", Chosen(window));
        // The player has learnt something, and forgotten more: from the beginning, and what is left over is off.
        Can(world, 120);
        Frame(rig, station, 1);
        Known(world);
        Assert.Equal(("-----", "2 -1 -1 -1 -1", false), (Choices(window, 1), ChoicesOf(window, 1), window.GetChoices(1)!.GetButton(1)!.IsEnabled()));
        Wait(rig, station);
        Assert.Equal("x----", Choices(window, 1));
        Can(world, 1, 101, 120, 122, 123);
        Frame(rig, station);
        Known(world);
        Wait(rig, station);
        window.OnAction(0x17 + 1);
        Assert.Equal(("im_120.tga", "im_122.tga", "im_123.tga"), (PictureOf(window.GetChoices(2)!.GetButton(0)!), PictureOf(window.GetChoices(2)!.GetButton(1)!), PictureOf(window.GetChoices(2)!.GetButton(2)!)));
        window.OnAction(0x1C + 2);
        Assert.Equal(("im_1.tga", "im_12.tga", "im_123.tga"), (PictureOf(window.GetButton(1)!), PictureOf(window.GetButton(2)!), PictureOf(window.GetButton(3)!)));
        string[] tooltips = [open, kind0, Tooltip(window.GetButton(1)!), Tooltip(window.GetButton(2)!), Tooltip(window.GetButton(3)!), Tooltip(window.GetChoices(2)!.GetButton(0)!)];
        Assert.DoesNotContain("", tooltips);
        Assert.Equal(6, tooltips.Distinct().Count());
        // Each picture is let go again.
        var info = window.GetButton(3)!.Object30!.GetMaterialInfo();
        var picture = info.Textures[0]!;
        info.ReleaseRef();
        int counted = picture.RefCount;
        for (int i = 0; i < 6; i++) window.OnAction(4);
        Assert.Equal(("3: 1 2 3 -1", counted), (Chosen(window), picture.RefCount));
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheListAtItsEdges() => With((rig, world, station, windows) =>
    {
        Can(world, 123);
        Known(world);
        var window = Make(station);
        window.Open();
        var known = &Lab(world)->KnownFormula;
        SetFormulas(known, 20);
        EnbAnalyzeWindowTests.SetText(&((EnbFormulaAuxData*)known->Begin[1])->ItemName, new string('i', 100));
        EnbItemsTestWorld.Set(&((EnbFormulaAuxData*)known->Begin[1])->ItemID, -1);
        Frame(rig, station);
        Known(world);
        Assert.Equal((new string('i', 63), -1), (Text(window, "desc01"), window.ChosenB8C)); // a formula without a kind is not the one that was asked for
        world.LabCalls.Clear();
        window.OnAction(8 + 1);
        Assert.Equal((1, 0, 0), (window.ChosenB8C, world.LabCalls.Count, window.WaitsBA4));
        // The one that was asked for just below the last line that is seen: one line further. One that is seen: the list stays.
        window.OnAction(8 + 5);
        SetFormulas(known, 20, 295);
        Frame(rig, station);
        Known(world);
        Assert.Equal((10, 1), (window.ChosenB8C, window.FirstB90));
        SetFormulas(known, 20, 299);
        Frame(rig, station);
        Known(world);
        Assert.Equal((6, 1), (window.ChosenB8C, window.FirstB90));
        // The list is there but not valid: nothing is asked for.
        known->Property.State = 0;
        world.LabCalls.Clear();
        window.OnAction(8 + 2);
        Assert.Equal((3, 0), (window.ChosenB8C, world.LabCalls.Count));
        // Back to a step and to the list, which is not there: asserted.
        window.OnAction(4);
        Assert.Equal((2, 0), (window.StepB98, window.CountB94));
        Assert.Contains("hidden", Levels(window));
        window.OnAction(4);
        Assert.Equal((3, 0, $"{0x2AD}"), (window.StepB98, window.CountB94, All(rig.Said)));
        rig.Said.Clear();
        known->Property.State = 1;
        // What was asked for of the formulas is not chosen among the last ones.
        SetFormulas(&Lab(world)->PreviousAttempts, 6, 303, "Old");
        Known(world);
        window.OnAction(5);
        Assert.Equal((6, -1), (window.CountB94, window.ChosenB8C));
        // From a chosen line back to a step, and another choice: none is chosen.
        window.OnAction(8 + 2);
        window.OnAction(2);
        for (int i = 0; i < 3; i++) window.OnAction(0x12);
        Assert.Equal("3: 1 2 3 -1", Chosen(window));

        // Only one of the lab's kinds counts, for the last ones; and each of the four ends is a success.
        SetFormulas(known, 5);
        Frame(rig, station);
        Known(world);
        EnbItemsTestWorld.Set(&Lab(world)->CurrentItemCategory, (EnbItemCategory)1);
        window.OnAction(8 + 2);
        foreach (int end in new[] { 0xE, 0xF, 0x10, 0x11 })
        {
            Components(world);
            Say(world, 0xD);
            Frame(rig, station);
            Known(world);
            Assert.Equal((end, "3: 1 2 3 2", true, true), (end, Chosen(window), Go(window), window.OverrideBC!.GetGadget(0)!.Tells68));
            window.OnAction(6);
            Assert.False(window.OverrideBC.GetGadget(0)!.Tells68);
            for (int i = 0; i < 12; i++) Frame(rig, station, 100);
            Assert.Equal((end, 2, ""), (end, window.WaitsBA4, Text(window, "Result")));
            Say(world, end);
            Known(world);
            Frame(rig, station);
            Assert.Equal((end, 1, "Attempt Succeeded"), (end, window.WaitsBA4, Text(window, "Result")));
        }
        // Only the least quality is new: the text stays.
        string range = Text(window, "Quality_Range");
        EnbItemsTestWorld.Set(&Lab(world)->MinimumQuality, 0.1f);
        Frame(rig, station);
        Assert.Equal(range, Text(window, "Quality_Range"));
        // Nothing is to come out.
        Known(world);
        Lab(world)->ManufactureTarget.Property.State = 0;
        window.OnAction(999);
        Say(world, 7);
        Frame(rig, station);
        Assert.Equal(($"{0x5F1}", "17 Unable to create Unknown Item. Missing required skill level."), (All(rig.Said), All(world.Chat)));
        rig.Said.Clear();
        Known(world);

        // The changes of the tech levels: at nine a new list leaves the boxes there, at ten not. The box for all counts as one.
        for (int i = 0; i < 9; i++) Press(window.GetLevel(10)!);
        SetFormulas(known, 6);
        Frame(rig, station);
        Assert.Equal(9u, window.RequestsBC0);
        Assert.DoesNotContain("hidden", Levels(window));
        Press(window.GetLevel(10)!);
        SetFormulas(known, 8);
        Frame(rig, station);
        Assert.Equal(10u, window.RequestsBC0);
        Assert.Contains("hidden", Levels(window));
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItLeavesNothingBehindAndAFrameMakesNoGarbage() => With((rig, world, station, windows) =>
    {
        SetFormulas(&Lab(world)->KnownFormula, 12);
        SetFormulas(&Lab(world)->PreviousAttempts, 5);
        void Round(int i)
        {
            Can(world, i % 2 == 0 ? [123] : [0, 20, 122, 123]);
            var window = Make(station);
            window.Open();
            Say(world, 0xD);
            for (int j = 0; j < 10; j++) Frame(rig, station, 60);
            window.OnAction(2);
            for (int j = 0; j < 10; j++) Frame(rig, station, 60);
            window.OnAction(0x12);
            window.OnAction(5);
            window.OnAction(8 + i % 4);
            Components(world);
            Frame(rig, station);
            window.Close();
            window.Open();
            Free(window);
            Known(world);
            windows.Calls.Clear();
            station.Calls.Clear();
            world.LabCalls.Clear();
            world.Triggers.Clear();
            world.Chat.Clear();
            s_sounds.Clear();
        }
        uint Used() => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        for (int i = 0; i < 20; i++) Round(i);
        var before = (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C!.GroupCount);
        for (int i = 0; i < 40; i++) Round(i);
        Assert.Equal(before, (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C.GroupCount));

        Can(world, 1, 101, 120, 122, 123);
        Known(world);
        var open = Make(station);
        open.Open();
        open.OnAction(2);
        for (int i = 0; i < 6; i++) Frame(rig, station);
        EnbAllocations.None(300, () => Frame(rig, station)); // the choices come
        open.OnAction(5);
        for (int i = 0; i < 6; i++) Frame(rig, station);
        EnbAllocations.None(300, () => Frame(rig, station));
        Free(open);
        Assert.Empty(rig.Said);
    });

    /// <summary>What goes with a step, and what an empty list of the last ones leaves.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatGoesWithAStep() => With((rig, world, station, windows) =>
    {
        static int Refs(string name)
        {
            var texture = EnbW3DAssetManager.Instance!.GetTexture(name, 0, 0, true)!;
            int count = texture.RefCount;
            texture.ReleaseRef();
            return count;
        }
        void Quality()
        {
            EnbItemsTestWorld.Set(&Lab(world)->MinimumQuality, 0.8f);
            EnbItemsTestWorld.Set(&Lab(world)->MaximumQuality, 1.2f);
            EnbItemsTestWorld.Set(&Lab(world)->ExpectedQuality, 1f);
        }
        Can(world, 1, 101, 120, 122, 123);
        SetFormulas(&Lab(world)->KnownFormula, 3, 900, "Old");
        Quality();
        Known(world);
        var window = Make(station);
        window.Open();
        window.OnAction(2);
        foreach (int id in new[] { 0x12 + 1, 0x17 + 1, 0x1C + 2 })
        {
            Wait(rig, station);
            window.OnAction(id);
        }
        Assert.Equal(("", 0), (List(window), window.CountB94)); // until the server has answered
        Frame(rig, station);
        Assert.Equal(("", 0), (List(window), window.CountB94));
        SetFormulas(&Lab(world)->KnownFormula, 14);
        Frame(rig, station);
        Known(world);
        window.OnAction(8 + 2);
        Components(world);
        Say(world, 0xD);
        Quality();
        Frame(rig, station);
        Known(world);
        (bool, string, string, float, int) Shown() => (Go(window), Text(window, "Quality_Range"), Text(window, "Expected_Quality"), window.SliderB0!.Count_C0, window.StepB98);
        Assert.Equal((true, "80% to 120%", "100%", 14f, 3), Shown());
        // Back to the first step: nothing can be made, and nothing is said of it.
        Element(window, "Go").Byte4C5 = 1;
        window.OnAction(2);
        Assert.Equal((false, "", "", 0f, 0), Shown());
        Assert.Equal(0, Element(window, "Go").Byte4C5); // drawn anew
        Frame(rig, station);
        window.OnAction(2);
        Frame(rig, station);

        // The last ones, where the server has never said any.
        Lab(world)->PreviousAttempts.Property.State = 0;
        window.OnAction(5);
        Assert.Equal((true, -1), (window.RecentBAD, window.ChosenB8C));
        Frame(rig, station);
        window.OnAction(2);
        Wait(rig, station);
        window.OnAction(5);
        window.OnAction(0x12 + 1);
        Wait(rig, station);
        Assert.Equal((true, "0 1 -1 -1 -1"), (window.RecentBAD, ChoicesOf(window, 1))); // the kinds are not looked for
        window.OnAction(0x17 + 1);
        Wait(rig, station);
        Assert.Equal((true, "0 1 -1 -1 -1"), (window.RecentBAD, ChoicesOf(window, 2)));
        window.OnAction(0x1C + 2);
        SetFormulas(&Lab(world)->KnownFormula, 6);
        Frame(rig, station);
        Known(world);
        // They come, but are not new when they are asked for.
        SetFormulas(&Lab(world)->PreviousAttempts, 14, 500, "Old");
        Known(world);
        Lab(world)->CurrentItemCategory.Property.State = 0;
        window.OnAction(5);
        window.OnAction(8 + 1);
        Components(world);
        Frame(rig, station);
        Known(world);
        Assert.Equal((0f, 2), (window.SliderB0!.Count_C0, window.StepB98));

        // The pictures of a box and of the last ones are not kept.
        var box = window.GetLevel(1)!;
        for (int i = 0; i < 2; i++) box.SetOn(i == 0);
        var before = (Refs("if_check_on.tga"), Refs("if_check_off.tga"));
        for (int i = 0; i < 20; i++) box.SetOn(i % 2 == 0);
        Assert.Equal(before, (Refs("if_check_on.tga"), Refs("if_check_off.tga")));
        window.Close();
        Free(window);
        int recent = Refs("IM_recent.tga");
        for (int i = 0; i < 5; i++) Free(Make(station));
        Assert.Equal(recent, Refs("IM_recent.tga"));
        rig.Said.Clear();
    });
}
