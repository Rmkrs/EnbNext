using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>What the player has found, in the cockpit (ui_cpit_inv.cpp), with the installed model PSI09A.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbMountWindowTests
{
    private const uint Left = 1, LeftUp = 1;

    private sealed class Cockpit : IEnbCockpitItemsOwner
    {
        public readonly List<EnbCockpitItemsWindow> Pressed = [];
        public void OnItemsButton(EnbCockpitItemsWindow window) => Pressed.Add(window);
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    // A rock with so many slots that can be used, every third of them empty.
    private static void With(int slots, Action<Rig, EnbItemsTestWorld, EnbSlotWindowTests.View> body) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        EnbSlotWindowTests.Fill(world, 1);
        world.Gadgets1278 = view.Gadgets2C;
        world.Target = new EnbClientGameObject(world.World, 0x26, 11);
        for (int i = 0; i < 40; i++)
        {
            EnbItemsTestWorld.Set(&Mineral(world, i)->ItemTemplateID, i >= slots ? -2 : i % 3 == 2 ? -1 : 70);
            EnbItemsTestWorld.Set(&Mineral(world, i)->StackCount, i + 1);
        }
        rig.Said.Clear();
        body(rig, world, view);
    });

    private static EnbItemAuxData* Mineral(EnbItemsTestWorld world, int slot) => (EnbItemAuxData*)((EnbHarvestableAuxData*)world.Target!.AuxDataTree)->HarvestableResources.Begin[slot];

    private static EnbCockpitItemsWindow Make(EnbItemsTestWorld world, EnbUiView? view, Cockpit? cockpit = null)
    {
        var window = new EnbCockpitItemsWindow(cockpit, world, EnbInventoryWindowKind.HarvestCargo);
        window.Load();
        window.SetView(view, false);
        return window;
    }

    private static void Close(EnbInterfaceWindow window)
    {
        window.SetView(null, false);
        window.Release();
    }

    private static void Frame(Rig rig, EnbUiView view, uint milliseconds = 20)
    {
        rig.Pass(milliseconds);
        view.UpdateView();
    }

    private static int[] Slots(EnbSlotWindow window) => [.. Enumerable.Range(0, window.GadgetCount).Select(i => window.GetGadget(i)!.GetSlot())];

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsPartsAreThoseOfTheInstalledModel() => With(12, (rig, world, view) =>
    {
        var window = Make(world, view);
        Assert.Empty(rig.Said);
        var model = window.MeshD4!.Model1C!;
        Assert.Equal((8, 8, 0x12, false, false), (window.GadgetCount, window.VisibleAC, window.InventoryC0, window.UnfoldedE0, window.FoldsE1));
        for (int i = 0; i < 8; i++)
        {
            var part = model.GetSubObjectByName($"PSI09A.s{i:00}");
            Assert.NotNull(part);
            part.ReleaseRef();
        }
        var button = window.ButtonD8!;
        var special = model.GetSubObjectByName("PSI09A.X_SPECIALS") ?? model.GetSubObjectByName("X_SPECIALS");
        Assert.NotNull(special);
        Assert.Same(special, button.Object30);
        special.ReleaseRef();
        Assert.Equal((0x55u, 3u), (button.EventMask10, button.Looks60));
        Assert.NotEmpty(Encoding.Latin1.GetString(EnbGadget.TextOf(button.GetTooltip())));
        // Two columns of four: a notch is a column.
        var slider = window.SliderDC!;
        Assert.Equal((true, 4, 2), (slider.Horizontal84, slider.SlotsPerNotch130, slider.VisibleNotches134));
        Assert.Same(model, slider.Slider60);
        Assert.Same(window, slider.Window128);
        window.Open();
        var gadgets = new List<EnbGadget>();
        for (var all = new EnbGadgetIterator(view.Gadgets2C); all.Current() is { } gadget; all.Next()) if (gadget.Group08 == window.Key) gadgets.Add(gadget);
        Assert.Equal(11, gadgets.Count);
        Assert.Same(model, Assert.Single(gadgets.OfType<EnbWindowBackGadget>()).Object30);
        Close(window);
        Assert.Empty(rig.Said);

        // The wreck's hold is another inventory.
        window = new EnbCockpitItemsWindow(null, world, EnbInventoryWindowKind.HulkCargo);
        window.Load();
        Assert.Equal(6, window.InventoryC0);
        window.Release();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItFoldsOutAndIsGoneAtOnce() => With(12, (rig, world, view) =>
    {
        var other = Make(world, view);
        var window = Make(world, view);
        other.Open();
        Assert.Equal(other.Key, new EnbGadgetIterator(view.Gadgets2C).Current()!.Group08);
        window.Open();
        Assert.Equal(window.Key, new EnbGadgetIterator(view.Gadgets2C).Current()!.Group08);
        other.Open();
        Assert.Equal(other.Key, new EnbGadgetIterator(view.Gadgets2C).Current()!.Group08);
        window.Open();
        Assert.Equal(window.Key, new EnbGadgetIterator(view.Gadgets2C).Current()!.Group08);
        var model = window.MeshD4!.Model1C!;
        Assert.Equal((true, true, true, true), (window.Open7C, window.UnfoldedE0, window.FoldsE1, window.ButtonD8!.IsEnabled()));
        Assert.Same(view.GetScene(), model.PeekScene());
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7], Slots(window));

        // It moves: the bones of its slots go somewhere else, and rest after a while.
        Frame(rig, view);
        var places = new HashSet<(float, float, float)>();
        int frames = 0;
        for (; window.FoldsE1 && frames < 500; frames++)
        {
            Frame(rig, view);
            var at = PlaceOf(window);
            places.Add(at);
        }
        Assert.InRange(frames, 2, 499);
        Assert.True(places.Count > 2, $"{places.Count} places in {frames} frames");
        var rest = PlaceOf(window);
        Frame(rig, view);
        Frame(rig, view);
        Assert.Equal(rest, PlaceOf(window));
        // Then its scroll bar has its place.
        float left = window.SliderDC!.Left_A4;
        Assert.False(window.SliderDC.Layout(false));
        Assert.Equal(left, window.SliderDC.Left_A4);
        Assert.True(window.SliderDC.WayLength_BC > 0f);

        // Open once more: nothing is folded.
        window.Open();
        Assert.Equal((true, false), (window.UnfoldedE0, window.FoldsE1));

        window.Close();
        Assert.Equal((false, false, true, false), (window.Open7C, window.UnfoldedE0, window.FoldsE1, window.ButtonD8.IsEnabled()));
        Assert.Null(model.PeekScene());
        window.Close();
        Assert.False(window.UnfoldedE0);
        // Again out, from where it is.
        window.Open();
        Assert.Equal((true, true, true), (window.UnfoldedE0, window.FoldsE1, window.ButtonD8.IsEnabled()));
        // Only this way is waiting, none of those before.
        int ways = 0;
        for (var item = window.MeshD4.Entries4C.Vector![0]!.Head.Next!; item.Next is not null; item = item.Next) ways++;
        Assert.Equal(1, ways);
        // It has each of its references to the model once.
        model.AddRef();
        Close(window);
        Assert.Equal(1, model.RefCount);
        model.ReleaseRef();
        Close(other);
        Assert.Empty(rig.Said);

        // In no view.
        window = Make(world, null);
        window.Open();
        Assert.Equal([$"{0x4C}"], rig.Said);
        Assert.Equal((false, false), (window.UnfoldedE0, window.FoldsE1));
        rig.Said.Clear();
        window.Release();
    });

    private static (float, float, float) PlaceOf(EnbCockpitItemsWindow window)
    {
        var place = window.GetGadget(0)!.GetTransform();
        return (place.M14, place.M24, place.M34);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ItGivesWhatIsPressed() => With(14, (rig, world, view) =>
    {
        var cockpit = new Cockpit();
        var window = Make(world, view, cockpit);
        window.Open();
        // The event of the button, as the view gives it to the window.
        EnbInputEvent press = new() { Key = (ushort)window.ButtonD8!.GetNumber() };
        Assert.True(view.Dispatcher04.Dispatch(ref press));
        Assert.Same(window, Assert.Single(cockpit.Pressed));
        Assert.True(window.OnAction(EnbCockpitItemsWindow.SliderNumber) && window.OnAction(3) && window.OnAction(0xFFF));
        Assert.Single(cockpit.Pressed);
        // Four columns of four, two are seen: two notches further is the end.
        window.SliderDC!.HitTest(0f, 0f);
        window.SliderDC.SetValue(1f, false);
        Assert.Equal((4, 4), (window.FirstA8, Slots(window)[0]));
        window.SliderDC.SetValue(9f, false);
        Assert.Equal((8, 13), (window.FirstA8, Slots(window)[5]));
        // The mineral of that slot is asked for, all of it.
        var gadget = window.GetGadget(1)!;
        EnbInputEvent up = new() { Flags = 0x1000 };
        ((IEnbSlotListener)window).OnSlotEvent(gadget, ref up, LeftUp);
        Assert.Equal([(0x12, 9, 0, -1, -1)], world.SentMoves);
        Close(window);

        // Nobody hears of the button.
        window = Make(world, view);
        Assert.True(window.OnAction(EnbCockpitItemsWindow.ButtonNumber));
        Close(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothingAndItsFramesCostNothing() => With(12, (rig, world, view) =>
    {
        void Once()
        {
            var window = Make(world, view);
            window.Open();
            Frame(rig, view);
            window.Close();
            Close(window);
        }
        Once();
        Once();
        uint used = Used;
        for (int i = 0; i < 100; i++) Once();
        Assert.Equal(used, Used);

        var open = Make(world, view);
        open.Open();
        for (int i = 0; i < 100; i++) Frame(rig, view);
        EnbAllocations.None(300, () => Frame(rig, view));
        Close(open);
        Assert.Empty(rig.Said);
    });
}
