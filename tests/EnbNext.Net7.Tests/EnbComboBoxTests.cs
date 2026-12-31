using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The combo box (ui_combobox.cpp), hung on the installed model of the hold as the window of the hold has it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbComboBoxTests
{
    private const int Choice = 0x15, List = 0x14;

    /// <summary>The window that has the box: it writes down what it hears.</summary>
    private sealed class Owner(IEnbInterfaceClient client) : EnbInterfaceWindow(client, 0x84)
    {
        public readonly List<string> Heard = [];
        public EnbComboBox? Box;
        public override bool OnAction(int id)
        {
            Heard.Add($"{id}:{Box?.StateC8}:{Box?.SelectedE0}");
            return true;
        }
    }

    /// <summary>The mouse, in parts of the screen, and its buttons.</summary>
    private sealed class Mouse : EnbMouseHandler
    {
        public float X = 0.99f, Y = 0.99f;
        public override void GetPosition(out float x, out float y) => (x, y) = (X, Y);
    }

    private sealed class Buttons : EnbKeyboardHandler
    {
        public int Down;
        public override bool Query(int key, int modifiers) => key == Down;
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private static void With(Action<Rig, EnbSlotWindowTests.View, Owner, EnbRenderObjClass> body) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        var model = rig.Assets.CreateRenderObj("TSI04A")!;
        var owner = new Owner(world);
        owner.SetView(view, true);
        rig.Said.Clear();
        model.AddToScene(view.GetScene()!);
        rig.Said.Clear(); // the model stands in no window's layer here
        body(rig, view, owner, model);
        Assert.Null(EnbComboBox.Active);
        owner.SetView(null, false);
        owner.Release();
        model.RemoveFromScene();
        model.ReleaseRef();
    });

    private static EnbComboBox Make(Owner owner, EnbUiView view, EnbRenderObjClass model, int texts, string? name = "Combo01", int lines = 12)
    {
        var box = new EnbComboBox(owner, owner.Client40, model, "filter", Choice, List, 0x19, lines, name);
        owner.Box = box;
        box.JoinWindow(owner);
        for (int i = 0; i < texts; i++) box.Add(Encoding.ASCII.GetBytes($"Text {i:00}\0"));
        box.SetView(view, true);
        return box;
    }

    private static void Free(EnbComboBox box)
    {
        box.SetView(null, false);
        box.Release();
    }

    private static void Frame(Rig rig, EnbComboBox box, uint milliseconds = 20)
    {
        rig.Pass(milliseconds);
        var sort = new EnbLocalInterfaceSort(box);
        box.Step();
        sort.Close();
    }

    // How far it is out, in lines.
    private static float Out(EnbComboBox box) => MathF.Round(box.OutCC, 3);

    private static bool Act(EnbComboBox box, int id)
    {
        var sort = new EnbLocalInterfaceSort(box);
        bool used = box.OnAction(id);
        sort.Close();
        return used;
    }

    private static string TextOf(EnbComboLineGadget line) => Rig.TextOf(line.Text68);

    // The lines: '-' hidden and off, 'x' there, '*' there and the chosen one.
    private static string Lines(EnbComboBox box) => string.Concat(Enumerable.Range(0, 12).Select(i =>
    {
        var line = box.GetLine(i);
        Assert.Equal(line.Text68.IsHidden(), !line.IsEnabled());
        return line.Text68.IsHidden() ? '-' : line.Chosen61 ? '*' : 'x';
    }));

    private static bool ListShown(EnbComboBox box)
    {
        var list = box.Mesh84.FindSubObject("DROP_DOWN00")!;
        bool shown = !list.IsHidden();
        list.ReleaseRef();
        return shown;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPartsAreThoseOfTheInstalledModels() => With((rig, view, owner, model) =>
    {
        foreach (string? name in new[] { "Combo01", null })
        {
            int parts = model.GetNumSubObjects();
            var box = Make(owner, view, model, 0, name);
            Assert.Empty(rig.Said);
            var robj = box.Mesh84.Model1C!;
            Assert.Equal(name ?? "Combo00", robj.GetName(), ignoreCase: true);
            Assert.Equal(parts + 1, model.GetNumSubObjects());
            string[] bones = [.. Enumerable.Range(1, 12).Select(i => $"TBONE{i:00}"), "TEXTFIELD00", "TEXTFIELD01", "TEXTFIELD02", "slider_00_min", "slider_00_max"];
            Assert.DoesNotContain(0, bones.Select(bone => robj.GetBoneIndex(bone)));
            // The model is as wide as it was told, and each line as wide as its room.
            for (int i = 0; i < 12; i++)
            {
                var line = box.GetLine(i);
                Assert.Equal((robj.GetBoneIndex($"TBONE{i + 1:00}"), -3), (line.Bone74, line.Sort0C));
                Assert.Equal((int)robj.GetBoneTransform("TEXTFIELD01").M14 - (int)robj.GetBoneTransform($"TBONE{i + 1:00}").M14, line.Width70);
                Assert.InRange(line.Width70, 20, 640);
            }
            Assert.Equal((int)robj.GetBoneTransform("TEXTFIELD02").M14 - (int)robj.GetBoneTransform("TEXTFIELD00").M14, box.TitleD4.Width70);
            Assert.InRange(box.TitleD4.Width70, 20, 640);
            Assert.Equal((-1, -2, -2, 5), (box.TitleD4.Sort0C, box.ArrowD0.Sort0C, box.SliderD8.Sort0C, box.TitleD4.Text68.GetStaticSortLevel()));
            Assert.Same(robj, box.TitleD4.Text68.GetContainer());
            Assert.False(ListShown(box));
            Assert.Equal((EnbComboBox.Way.Shut, 0f, 0, 0, 0, "------------"), (box.StateC8, box.OutCC, box.Count, box.LinesB8, box.SelectedE0, Lines(box)));
            // The text is cut to its room.
            var place = box.TitleD4.Text68;
            place.ValidateTransform();
            float half = place.GetBoundingBox().Extent.Y;
            Assert.Equal(((int)place.Transform.M14, (int)(place.Transform.M14 + box.TitleD4.Width70), (int)(half + place.Transform.M24), (int)(place.Transform.M24 - half)), (place.Field430, place.Field434, place.Field438, place.Field43C));
            Assert.Equal((0, 0x400u), (place.Byte4E4, box.TitleD4.Flags2C & 0x400));
            // Nothing to choose from: it does not open.
            Assert.False(Act(box, 1));
            Frame(rig, box);
            Assert.Equal(EnbComboBox.Way.Shut, box.StateC8);
            Free(box);
            Assert.Equal(parts, model.GetNumSubObjects());
            Assert.Empty(owner.Heard);
        }
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find("fc_combobox.ini"));
        // The width is the frame of the first movement, four for each with the narrow one.
        var wide = Make(owner, view, model, 0);
        var narrow = new EnbComboBox(owner, owner.Client40, model, "filter", Choice, List, 0x10, 1, "Combo01");
        // The text's room is part of the model that does not move.
        Assert.Equal((36, 0), (wide.GetLine(0).Width70 - narrow.GetLine(0).Width70, wide.TitleD4.Width70 - narrow.TitleD4.Width70));
        narrow.Release();
        Free(wide);
        Assert.Empty(rig.Said);
        // A bone the owner's model does not have.
        new EnbComboBox(owner, owner.Client40, model, "no such bone", Choice, List, 0x19, 1, "Combo01").Release();
        Assert.Equal([$"{0x136}"], rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheListSlidesOutAndAChoiceShutsIt() => With((rig, view, owner, model) =>
    {
        var box = Make(owner, view, model, 5);
        Assert.Equal(("Text 00", 5, 5, "------------"), (TextOf(box.TitleD4), box.Count, box.LinesB8, Lines(box)));
        box.SelectText("Text 03"u8);
        Assert.Empty(owner.Heard);
        Assert.Equal("Text 03", TextOf(box.TitleD4));
        Assert.False(Act(box, 1));
        Assert.Equal((EnbComboBox.Way.Opens, "------------", false), (box.StateC8, Lines(box), ListShown(box)));
        // The list is there from the first frame on, its lines when it moves.
        Frame(rig, box, 0);
        Assert.Equal((0f, "------------", true), (Out(box), Lines(box), ListShown(box)));
        Frame(rig, box);
        Assert.Equal(["20:Opens:3"], owner.Heard);
        Assert.Equal((1f, "xx----------", true), (Out(box), Lines(box), ListShown(box)));
        Assert.Same(box, EnbComboBox.Active);
        Assert.True(box.Open7C);
        Assert.Null(box.SliderD8.Object30);
        Frame(rig, box, 30);
        Assert.Equal((2.5f, "xxx---------"), (Out(box), Lines(box)));
        // Asked again on its way: back, and out once more.
        Act(box, 1);
        Assert.Equal(EnbComboBox.Way.Shuts, box.StateC8);
        Frame(rig, box, 10);
        Assert.Equal(2f, Out(box));
        Act(box, 1);
        Frame(rig, box, 40);
        Assert.Equal((4f, "xxx*x-------", EnbComboBox.Way.Opens), (Out(box), Lines(box), box.StateC8));
        Frame(rig, box);
        Assert.Equal((5f, "xxx*x-------", EnbComboBox.Way.Open), (Out(box), Lines(box), box.StateC8));
        Assert.Equal(["Text 00", "Text 01", "Text 02", "Text 03", "Text 04"], Enumerable.Range(0, 5).Select(i => TextOf(box.GetLine(i))));
        Frame(rig, box, 500);
        Assert.Equal((5f, 0, 1), (box.OutCC, box.FirstDC, owner.Heard.Count));
        // The second line: chosen, told, and the list goes.
        Assert.False(Act(box, 4));
        Assert.Equal(["20:Opens:3", "21:Open:1"], owner.Heard);
        Assert.Equal(("Text 01", EnbComboBox.Way.Shuts), (TextOf(box.TitleD4), box.StateC8));
        Frame(rig, box, 78);
        Assert.Equal((1.1f, "x*----------", true), (Out(box), Lines(box), ListShown(box)));
        Frame(rig, box);
        Assert.Equal((0.1f, "x-----------", EnbComboBox.Way.Shuts, true), (Out(box), Lines(box), box.StateC8, ListShown(box)));
        Frame(rig, box, 3);
        Assert.Equal((0f, EnbComboBox.Way.Shut, false), (box.OutCC, box.StateC8, ListShown(box)));
        Assert.Equal(["20:Opens:3", "21:Open:1", "20:Shut:1"], owner.Heard);
        Assert.Null(EnbComboBox.Active);
        // Not used up, and no line of that number.
        Assert.False(Act(box, 0));
        Assert.False(Act(box, -1));
        Assert.Equal((EnbComboBox.Way.Shut, 3), (box.StateC8, owner.Heard.Count));
        Free(box);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AListThatIsLongerHasAScrollBar() => With((rig, view, owner, model) =>
    {
        var box = Make(owner, view, model, 20);
        Assert.Equal((20, 12), (box.Count, box.LinesB8));
        box.SelectText("Text 15"u8);
        Act(box, 1);
        // As far as the list goes: the last twelve.
        Assert.Equal(8, box.FirstDC);
        Frame(rig, box);
        Assert.True(box.SliderD8.IsEnabled());
        Assert.Equal((9f, 1f, 8f, 8, 8f), (box.SliderD8.Count_C0, box.SliderD8.Seen_C8, box.SliderD8.Largest_C4, box.FirstDC, box.SliderD8.Value_D4));
        Assert.Same(box.Mesh84.Model1C, box.SliderD8.Slider60);
        Frame(rig, box, 1000);
        Assert.Equal((EnbComboBox.Way.Open, 12f, 8, 8f, "xxxxxxx*xxxx"), (box.StateC8, box.OutCC, box.FirstDC, box.SliderD8.Value_D4, Lines(box)));
        Assert.Equal(("Text 08", "Text 19"), (TextOf(box.GetLine(0)), TextOf(box.GetLine(11))));
        // The bar moves: other lines, no other choice.
        box.SliderD8.SetValue(2.75f, false);
        owner.Heard.Clear();
        Assert.False(Act(box, 2));
        Assert.Equal((2, "xxxxxxxxxxxx", "Text 02", 15), (box.FirstDC, Lines(box), TextOf(box.GetLine(0)), box.SelectedE0));
        Assert.Empty(owner.Heard);
        Act(box, 3 + 11);
        Assert.Equal((13, "Text 13"), (box.SelectedE0, TextOf(box.TitleD4)));
        Frame(rig, box, 1000);
        Assert.Equal((EnbComboBox.Way.Shut, false), (box.StateC8, box.SliderD8.IsEnabled()));
        Assert.Null(box.SliderD8.Slider60);
        Assert.True(box.Open7C);
        // In the middle of the list the chosen one is the first line.
        box.SelectText("Text 05"u8);
        Act(box, 1);
        Assert.Equal(0, box.FirstDC); // the bar is off until the list is there
        Frame(rig, box, 1000);
        Assert.Equal((5, 5f, "*xxxxxxxxxxx"), (box.FirstDC, box.SliderD8.Value_D4, Lines(box)));
        box.Shut();
        Assert.Equal((EnbComboBox.Way.Shut, 0f, "------------"), (box.StateC8, box.OutCC, Lines(box)));
        Free(box);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AMenuShutsWithAClickBesideIt() => With((rig, view, owner, model) =>
    {
        var mouse = new Mouse();
        var buttons = new Buttons();
        EnbInputHandlers.Mouse = mouse; // the rig puts the others back
        EnbInputHandlers.Keyboard = buttons;
        var box = Make(owner, view, model, 4);
        var line = box.GetLine(1);
        void PutOn(EnbComboLineGadget gadget)
        {
            gadget.Text68.ValidateTransform();
            mouse.X = (gadget.Text68.Transform.M14 + 5f + 320f) / 640f;
            mouse.Y = (240f - gadget.Text68.Transform.M24) / 480f;
        }
        buttons.Down = 1;
        Act(box, 1);
        Frame(rig, box, 1000);
        Frame(rig, box);
        Assert.Equal(EnbComboBox.Way.Open, box.StateC8); // no menu
        Assert.False(box.ArrowD0.Object30!.IsHidden());
        box.SetMenu(true);
        Assert.True(box.ArrowD0.Object30.IsHidden());
        Assert.False(box.ArrowD0.IsEnabled());
        PutOn(line);
        Frame(rig, box);
        Assert.Equal(EnbComboBox.Way.Open, box.StateC8);
        PutOn(box.TitleD4);
        Frame(rig, box);
        Assert.Equal(EnbComboBox.Way.Open, box.StateC8);
        (mouse.X, mouse.Y) = (0.99f, 0.99f);
        buttons.Down = 0;
        Frame(rig, box);
        Assert.Equal(EnbComboBox.Way.Open, box.StateC8);
        foreach (int button in new[] { 1, 2 })
        {
            buttons.Down = button;
            Frame(rig, box);
            Assert.Equal(EnbComboBox.Way.Shuts, box.StateC8);
            Act(box, 1);
            Frame(rig, box, 1000);
            // The frame in which it is all there looks at the mouse too.
            Assert.Equal(EnbComboBox.Way.Shuts, box.StateC8);
            buttons.Down = 0;
            Act(box, 1);
            Frame(rig, box, 1000);
            Assert.Equal(EnbComboBox.Way.Open, box.StateC8);
        }
        box.SetMenu(false);
        Assert.False(box.ArrowD0.Object30.IsHidden());
        Assert.True(box.ArrowD0.IsEnabled());
        box.Shut();

        // One at a time: a second one that is used shuts the first at once.
        var other = Make(owner, view, model, 4);
        Act(box, 1);
        Frame(rig, box);
        owner.Heard.Clear();
        Act(other, 1);
        Assert.Equal((EnbComboBox.Way.Shut, EnbComboBox.Way.Opens), (box.StateC8, other.StateC8));
        Assert.Equal(["20:Opens:0"], owner.Heard.Select(x => x.Replace("Shut", "Opens"))); // box told it, the owner looks at the other one
        Assert.Null(EnbComboBox.Active);
        Frame(rig, other);
        Assert.Same(other, EnbComboBox.Active);
        // One that goes while its list is there is not looked at again.
        Free(other);
        Assert.Null(EnbComboBox.Active);
        // Off: shut at once, and on again.
        Act(box, 1);
        Frame(rig, box);
        box.SetEnabled(false);
        Assert.Equal((EnbComboBox.Way.Shut, false, false), (box.StateC8, box.ArrowD0.IsEnabled(), box.TitleD4.IsEnabled()));
        box.SetEnabled(true);
        Assert.Equal((true, true), (box.ArrowD0.IsEnabled(), box.TitleD4.IsEnabled()));
        Free(box);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsChosenAndWhatStandsThere() => With((rig, view, owner, model) =>
    {
        var box = Make(owner, view, model, 0);
        box.SelectText("Text"u8);
        Assert.Equal((0, ""), (box.SelectedE0, TextOf(box.TitleD4).TrimEnd()));
        box.Select(0); // of nothing
        Assert.Equal((-1, ""), (box.SelectedE0, TextOf(box.TitleD4).TrimEnd()));
        box.AddAll("Weapons\0Devices\0Dev\0Components"u8);
        Assert.Equal((4, 4, 0, "Weapons"), (box.Count, box.LinesB8, box.SelectedE0, TextOf(box.TitleD4)));
        Assert.Equal("Components\0", Encoding.ASCII.GetString(box.GetText(3)));
        Assert.Equal("\0", Encoding.ASCII.GetString(box.GetText(4)));
        Assert.Equal("\0", Encoding.ASCII.GetString(box.GetText(-1)));
        // The first one that begins so; the text need not be all of it.
        box.SelectText("Dev\0 and more"u8);
        Assert.Equal((1, "Devices"), (box.SelectedE0, TextOf(box.TitleD4)));
        box.SelectText("Devices!"u8);
        Assert.Equal((0, "Weapons"), (box.SelectedE0, TextOf(box.TitleD4)));
        Assert.Single(owner.Heard);
        box.Select(2);
        Assert.Equal((2, "Dev"), (box.SelectedE0, TextOf(box.TitleD4)));
        box.Select(9);
        Assert.Equal((3, "Components"), (box.SelectedE0, TextOf(box.TitleD4)));
        Assert.Equal(["21:Shut:-1", "21:Shut:2", "21:Shut:3"], owner.Heard);
        // A text of its own stays, whatever is chosen.
        box.SetTitle("Filter\0"u8);
        Assert.Equal("Filter", TextOf(box.TitleD4));
        box.Select(1);
        box.SelectText("Dev"u8);
        Assert.Equal("Filter", TextOf(box.TitleD4));
        Assert.True(box.TitleD4.GetTooltip() != null);
        Assert.NotEqual("Filter", Encoding.Latin1.GetString(EnbGadget.TextOf(box.TitleD4.GetTooltip())));
        // Emptied while it is open: no lines; what comes later is chosen first.
        Act(box, 1);
        Frame(rig, box, 1000);
        Assert.Equal("x*xx--------", Lines(box));
        box.Clear();
        Assert.Equal((0, 0, 0, "------------"), (box.Count, box.LinesB8, box.SelectedE0, Lines(box)));
        box.Shut();
        box.Add("Later\0"u8);
        box.Add("Last\0"u8);
        Assert.Equal((2, 2, 0), (box.Count, box.LinesB8, box.SelectedE0));
        // A box of one line holds two texts.
        var one = Make(owner, view, model, 2, lines: 1);
        Assert.Equal((2, 1), (one.Count, one.LinesB8));
        Free(one);
        Free(box);
        Assert.Empty(rig.Said);
    });

    /// <summary>The bit 0x10000 of every mesh of a model, and the two movements of a box.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheModelLosesItsPatchesAndHasTwoMovements() => With((rig, view, owner, model) =>
    {
        static List<bool> Patched(EnbRenderObjClass robj)
        {
            List<bool> found = [];
            if (robj is EnbMeshClass mesh) found.Add(((uint)mesh.Model!.Bits & 0x10000) != 0);
            for (int i = 0; i < robj.GetNumSubObjects(); i++)
            {
                var part = robj.GetSubObject(i)!;
                found.AddRange(Patched(part));
                part.ReleaseRef();
            }
            return found;
        }
        var some = rig.Assets.CreateRenderObj("Combo00")!;
        EnbRenderObjFunctions.SetPatched(null, true);
        EnbRenderObjFunctions.SetPatched(some, true);
        Assert.True(Patched(some).Count > 1);
        Assert.DoesNotContain(false, Patched(some));
        var box = Make(owner, view, model, 1, null, 1); // the same model data
        Assert.DoesNotContain(true, Patched(some));
        some.ReleaseRef();
        Free(box);

        var movements = new EnbHAnimComboClass(2);
        movements.SetFrame(1, 3f);
        movements.SetFrame(1, 4f);
        movements.SetWeight(0, 0.5f);
        Assert.Equal((4f, 3f, 0f, 0.5f, 1f), (movements.GetFrame(1), movements.GetPrevFrame(1), movements.GetFrame(0), movements.GetWeight(0), movements.GetWeight(1)));
        movements.Destroy();
        Assert.Empty(rig.Said);

        // A model without its list: reported by that name, and the rest works.
        box = Make(owner, view, model, 3);
        var list = box.Mesh84.FindSubObject("DROP_DOWN00")!;
        box.Mesh84.Model1C!.RemoveSubObject(list);
        list.ReleaseRef();
        Act(box, 1);
        Frame(rig, box, 1000);
        Assert.Equal(["0"], rig.Said);
        Assert.Equal((EnbComboBox.Way.Open, "*xx---------"), (box.StateC8, Lines(box)));
        box.Shut();
        Free(box);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ALineIsBrightUnderTheMouse() => With((rig, view, owner, model) =>
    {
        var box = Make(owner, view, model, 0);
        box.AddAll("One\0Two\0Three\0-send to:-\0"u8);
        var line = box.GetLine(1);
        Assert.False(line.HitTest(0.5f, 0.5f)); // hidden
        Act(box, 1);
        Frame(rig, box, 1000);
        line.Text68.ValidateTransform();
        float left = line.Text68.Transform.M14, middle = line.Text68.Transform.M24, half = line.Text68.GetBoundingBox().Extent.Y * 0.9f;
        bool At(EnbComboLineGadget gadget, float x, float y)
        {
            bool hit = gadget.HitTest((x + 320f) / 640f, (240f - y) / 480f);
            Assert.Equal(hit, gadget.UnderMouse60);
            return hit;
        }
        Assert.True(At(line, left + 5f, middle));
        Assert.Equal(1, line.Text68.Field44C);
        Assert.False(At(line, left - 5f, middle));
        Assert.Equal(0, line.Text68.Field44C);
        Assert.True(At(line, left + line.Width70 - 2f, middle));
        Assert.False(At(line, left + line.Width70 + 3f, middle));
        Assert.True(At(line, left + 5f, middle + half - 2f));
        Assert.False(At(line, left + 5f, middle + half + 2f));
        Assert.True(At(line, left + 5f, middle - half + 2f));
        Assert.False(At(line, left + 5f, middle - half - 2f));
        // The chosen one is bright away from the mouse too, unless it is a command; the head of the channels always is.
        var first = box.GetLine(0);
        Assert.False(At(first, 319f, 239f));
        Assert.Equal((true, 1), (first.Chosen61, first.Text68.Field44C));
        box.SetCommands(-3, 1);
        Assert.False(At(first, 319f, 239f));
        Assert.Equal(0, first.Text68.Field44C);
        Assert.Equal([true, false, false, false], Enumerable.Range(0, 4).Select(i => box.GetLine(i).IsCommand78));
        box.SetCommands(2, 99);
        Assert.Equal([true, false, true, true, false], Enumerable.Range(0, 5).Select(i => box.GetLine(i).IsCommand78));
        Assert.False(At(box.GetLine(2), 319f, 239f));
        Assert.False(At(box.GetLine(3), 319f, 239f));
        Assert.Equal((0, 1), (box.GetLine(2).Text68.Field44C, box.GetLine(3).Text68.Field44C));
        // Off, or in no scene: not hit.
        line.SetEnabled(false);
        Assert.False(line.HitTest((left + 325f) / 640f, (240f - middle) / 480f));
        line.SetEnabled(true);
        Assert.True(line.HitTest((left + 325f) / 640f, (240f - middle) / 480f));
        box.Shut();
        Free(box);
        Assert.Empty(rig.Said);
    });

    private static int References(EnbComboBox box, string part)
    {
        var robj = box.Mesh84.FindSubObject(part)!;
        int count = robj.RefCount - 1;
        robj.ReleaseRef();
        return count;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatItMovesAndWhatItLetsGo() => With((rig, view, owner, model) =>
    {
        var wide = rig.Assets.GetHAnim("Combo01.Combo01-1")!;
        var sliding = rig.Assets.GetHAnim("Combo01.Combo01-2")!;
        var animations = (wide.RefCount, sliding.RefCount);
        var fresh = rig.Assets.CreateRenderObj("Combo01")!;
        var part = fresh.GetSubObjectByName("DROP_DOWN00")!;
        part.SetStaticSortLevel(9); // which all models of that name share
        var box = Make(owner, view, model, 20);
        Assert.True(wide.RefCount > animations.Item1 && sliding.RefCount > animations.Item2);
        var robj = box.Mesh84.Model1C!;
        // The list is drawn at the level 4, and the model alone holds it; the arrow has materials of its own.
        var list = box.Mesh84.FindSubObject("DROP_DOWN00")!;
        Assert.Equal(4, list.GetStaticSortLevel());
        list.ReleaseRef();
        int references = References(box, "DROP_DOWN00");
        Assert.Equal(part.RefCount - 1, references);
        part.ReleaseRef();
        part = fresh.GetSubObjectByName("ARROWBOX00")!;
        Assert.NotSame(Assert.IsAssignableFrom<EnbMeshClass>(part).Model, Assert.IsAssignableFrom<EnbMeshClass>(box.ArrowD0.Object30).Model);
        part.ReleaseRef();
        fresh.ReleaseRef();

        // Another window comes in front of it. With its first frame the box closes and opens, so its gadgets are the first ones again; and once more when the list is all there.
        var before = new Owner(owner.Client40!);
        before.SetView(view, true);
        var other = new EnbComboBox(before, before.Client40, model, "filter", Choice, List, 0x19, 12, "Combo01");
        before.Box = other;
        other.SetView(view, true);
        nuint Front()
        {
            var gadgets = new EnbGadgetIterator(view.Gadgets2C);
            return gadgets.Current()!.Group08;
        }
        view.Gadgets2C!.BringToFront(other.Key);
        Assert.Equal(other.Key, Front());
        box.SelectText("Text 05"u8);
        Act(box, 1);
        Frame(rig, box);
        Assert.Equal(owner.Key, Front());
        // The bar works from now on: the chosen one is the first line.
        Assert.Equal((1f, 5), (Out(box), box.FirstDC));
        view.Gadgets2C.BringToFront(other.Key);
        // The list slides out by the model, eleven for a line, and the bar grows with it.
        float end = robj.GetBoneTransform("slider_00_max").M24, bar = box.SliderD8.WayLength_BC;
        Frame(rig, box, 100);
        Assert.Equal(6f, Out(box));
        Assert.Equal(end - 55f, robj.GetBoneTransform("slider_00_max").M24, 0.01f);
        Assert.Equal(bar + 55f, box.SliderD8.WayLength_BC, 0.01f);
        // Moved by the player while it slides: at the end the chosen one is the first again.
        box.SliderD8.SetValue(2f, false);
        Act(box, 2);
        Assert.Equal((2, other.Key), (box.FirstDC, Front()));
        Frame(rig, box, 1000);
        Assert.Equal((EnbComboBox.Way.Open, 5, owner.Key), (box.StateC8, box.FirstDC, Front()));
        Assert.Equal(references, References(box, "DROP_DOWN00"));
        // A line that is hidden has no text, and one whose text is hidden is not hit.
        Assert.Equal("Text 06", TextOf(box.GetLine(1)));
        var line = box.GetLine(1).Text68;
        line.ValidateTransform();
        float x = (line.Transform.M14 + 325f) / 640f, y = (240f - line.Transform.M24) / 480f;
        Assert.True(box.GetLine(1).HitTest(x, y));
        line.SetHidden(true);
        Assert.False(box.GetLine(1).HitTest(x, y));
        line.SetHidden(false);
        box.Shut();
        Assert.Equal("", TextOf(box.GetLine(1)).TrimEnd());
        // What is added later leaves the choice.
        box.Select(3);
        box.Add("Later\0"u8);
        Assert.Equal((3, "Text 03"), (box.SelectedE0, TextOf(box.TitleD4)));

        // Opened again: the bar is off until the list is there, so for that moment the first texts stand there.
        Act(box, 1);
        Assert.Equal(0, box.FirstDC);
        Frame(rig, box);
        Assert.Equal((1f, 3), (Out(box), box.FirstDC));
        box.Shut();

        // A menu that is on its way does not look at the mouse.
        EnbInputHandlers.Mouse = new Mouse { X = 0.99f, Y = 0.99f };
        EnbInputHandlers.Keyboard = new Buttons { Down = 1 };
        box.SetMenu(true);
        Act(box, 1);
        Frame(rig, box);
        Assert.Equal(EnbComboBox.Way.Opens, box.StateC8);
        box.Shut();

        // It goes with all that hangs on its bone, another box too.
        Assert.Same(model, robj.GetContainer());
        Free(other);
        Assert.Null(robj.GetContainer());
        before.SetView(null, false);
        before.Release();
        int parts = model.GetNumSubObjects();
        var more = rig.Assets.CreateRenderObj("Combo00")!;
        model.AddSubObjectToBone(more, model.GetBoneIndex("filter"));
        Assert.Equal(parts + 1, model.GetNumSubObjects());
        Free(box);
        Assert.Equal(parts, model.GetNumSubObjects());
        Assert.Null(more.GetContainer());
        more.ReleaseRef();
        Assert.Equal(animations, (wide.RefCount, sliding.RefCount));
        wide.ReleaseRef();
        sliding.ReleaseRef();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredBoxesLeaveNothingBehindAndAFrameMakesNoGarbage() => With((rig, view, owner, model) =>
    {
        int refs = model.RefCount;
        void Round(int i)
        {
            var box = Make(owner, view, model, i % 3 * 9 + 2, i % 2 == 0 ? "Combo01" : null);
            box.SetTitle("Filter\0"u8);
            Act(box, 1);
            for (int j = 0; j < i % 4; j++) Frame(rig, box, 130);
            if (i % 5 == 0) box.Clear();
            Free(box);
            owner.Heard.Clear();
        }
        for (int i = 0; i < 60; i++) Round(i);
        var before = (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C!.GroupCount);
        for (int i = 0; i < 120; i++) Round(i);
        Assert.Equal(before, (Used, EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, view.Gadgets2C.GroupCount));
        Assert.Equal(refs, model.RefCount);

        // The one that is made in a view, with its layer, is open at once.
        var layer = new EnbRenderLayer();
        layer.SetScene(view.GetScene());
        layer.SetCamera(view.GetUiCamera());
        var made = new EnbComboBox(owner, in layer, model, "filter", Choice, List, 0x19, 12, "Combo01");
        owner.Box = made;
        Assert.True(made.Open7C);
        Assert.Same(view, made.View48);
        Assert.Same(layer.Scene1C, made.GetLine(0).Layer38.Scene1C);
        view.Attach(made);
        for (int i = 0; i < 6; i++) made.Add("Some text\0"u8);
        owner.Heard.Capacity = 100;
        EnbAllocations.None(300, () => Frame(rig, made));
        Act(made, 1);
        Frame(rig, made);
        Frame(rig, made, 1);
        Frame(rig, made, 1000);
        made.Shut();
        Act(made, 1);
        Frame(rig, made);
        Frame(rig, made, 1);
        EnbAllocations.None(60, () => Frame(rig, made, 1)); // while it slides; the first text of each line made its picture before
        Assert.Equal(EnbComboBox.Way.Opens, made.StateC8);
        Frame(rig, made, 1000);
        Assert.Equal(EnbComboBox.Way.Open, made.StateC8);
        EnbAllocations.None(300, () => Frame(rig, made));
        EnbAllocations.None(300, () => made.GetLine(2).HitTest(0.4f, 0.4f));
        Free(made);
        layer.Release();
        Assert.Empty(rig.Said);
    });
}
