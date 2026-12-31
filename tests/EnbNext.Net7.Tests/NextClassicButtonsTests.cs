using System.Text;
using EnbNext.Presentation;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>Next's buttons in the original row of small buttons and in the original way out, beside the earlier client's.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextClassicButtonsTests : IDisposable
{
    private readonly EnbPlayerWindowsTests _around = new();
    public void Dispose() => _around.Dispose();

    private sealed class Menu : IEnbOwnMultibox
    {
        public Func<EnbUiRect>? Over;
        public int Toggled;
        public bool HasButton { get; set; }
        public bool IsShown { get; set; }
        public void Toggle(Func<EnbUiRect> button) => (Over, Toggled, IsShown) = (button, Toggled + 1, !IsShown);
    }
    private static EnbUiRect RectOf(in EnbAABoxClass box) => new(320 + box.Center.X - box.Extent.X, 240 - box.Center.Y - box.Extent.Y, 2 * box.Extent.X, 2 * box.Extent.Y);

    // The earlier client's stand on whole pixels of the screen.
    private static void Same(EnbUiRect today, EnbUiRect here, string what, double by = 1.05)
        => Assert.True(Math.Abs(today.X - here.X) < by && Math.Abs(today.Y - here.Y) < by && Math.Abs(today.Right - here.Right) < by && Math.Abs(today.Bottom - here.Bottom) < by, $"{what}: today {today}, here {here}");

    [InstalledRetailFact(windowsOnly: true)]
    public void MultiboxHasTheFifthButtonWhereTodayHasIt() => EnbPlayerWindowsTests.With((rig, world, view) =>
    {
        world.MainView = view;
        var windows = EnbPlayerWindowsTests.Make(world, view);
        EnbPlayerWindowsTests.Frame(rig, view);
        rig.Said.Clear();
        var model = windows.Model94!;
        string[] bars = ["BARS_BOTTOM", "COMBAT_BAR", "EXPLORE_BAR", "TRADE_BAR"];
        EnbUiRect[] Bars() => [.. bars.Select(b => RectOf(EnbOwnParts.BoxOf(model, b)))];
        var retail = Bars();
        int gadgets = windows.Gadgets64.Count;
        var menu = new Menu();
        windows.OwnMultibox = menu;
        EnbPlayerWindowsTests.Frame(rig, view);
        Assert.True(windows.Multibox is null && gadgets == windows.Gadgets64.Count && retail.SequenceEqual(Bars())); // one client: as in retail

        menu.HasButton = true;
        EnbPlayerWindowsTests.Frame(rig, view);
        var button = windows.Multibox!;
        var here = RectOf(button.Object30!.GetBoundingBox());
        NextFixed.Is(here);
        Assert.False(button.Object30.IsHidden());
        Assert.Same(view.GetScene(), button.Object30.PeekScene());
        Assert.Equal(gadgets + 1, windows.Gadgets64.Count);
        bool found = false;
        for (var all = new EnbGadgetIterator(view.Gadgets2C); all.Current() is { } gadget; all.Next()) found |= gadget == button && gadget.Group08 == windows.Key;
        Assert.True(found && windows.Open7C); // the mouse finds it
        // The two persons are the earlier client's last two.
        var persons = (EnbRenderObjClass?[])typeof(EnbPlayerWindows).GetField("_persons", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(windows)!;
        for (int i = 0; i < 2; i++)
        {
            NextFixed.Is(RectOf(persons[i]!.GetBoundingBox()));
            Assert.True(!persons[i]!.IsHidden() && persons[i]!.PeekScene() == view.GetScene());
        }
        for (int i = 0; i < bars.Length; i++)
        {
            NextFixed.Is(Bars()[i]);
            Assert.Equal(retail[i].X, Bars()[i].X, 0.01);
            Assert.True(Bars()[i].Width > retail[i].Width + 10);
        }

        // A press opens the menu over it, and it looks pressed while that is open.
        Assert.True(windows.OnAction(0x20));
        Assert.Equal(1, menu.Toggled);
        Same(here, menu.Over!(), "where it opens", 0.01);
        Assert.Equal(0, button.Flags5C & 1);
        EnbPlayerWindowsTests.Frame(rig, view);
        Assert.NotEqual(0, button.Flags5C & 1);
        windows.SetWorks(false);
        Assert.True(windows.OnAction(0x20));
        Assert.Equal(1, menu.Toggled);
        windows.SetWorks(true);
        Assert.True(windows.OnAction(0x20));
        EnbPlayerWindowsTests.Frame(rig, view);
        Assert.Equal((2, 0), (menu.Toggled, button.Flags5C & 1));
        EnbAllocations.None(100, windows.Step);

        // It goes with the option, and comes back.
        menu.HasButton = false;
        EnbPlayerWindowsTests.Frame(rig, view);
        Assert.True(button.Object30.IsHidden() && !button.IsEnabled() && persons.All(p => p!.IsHidden()));
        Assert.Equal(default, menu.Over());
        for (int i = 0; i < bars.Length; i++) Same(retail[i], Bars()[i], bars[i] + " again", 0.01);
        menu.HasButton = true;
        EnbPlayerWindowsTests.Frame(rig, view);
        Assert.True(!button.Object30.IsHidden() && button.IsEnabled() && Bars()[0].Width > retail[0].Width + 10);
        windows.OwnMultibox = null;
        EnbPlayerWindowsTests.Frame(rig, view);
        Assert.True(button.Object30.IsHidden());
        Assert.Empty(rig.Said);
        EnbPlayerWindowsTests.End(windows);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheWayOutHasEditModeWhereTodayHasIt() => EnbOptionPagesTests.With(s =>
    {
        var quit = EnbOptionPagesTests.Page<EnbQuitWindow>(s, 2);
        EnbUiRect Part(string name) => RectOf(EnbOwnParts.BoxOf(quit.Model84!, name));
        float Note() => EnbAttachedTexts.Instance!.Get("Note_opt02a\0"u8, quit.Model84).Transform.M24;
        float retail = Note();
        int gadgets = quit.Gadgets64.Count;
        Assert.True(quit.OwnEdit is null && !quit.OnAction(EnbQuitWindow.Edit));

        int asked = 0;
        bool closed = false;
        s.Client.EditLayout = () => (asked, closed) = (asked + 1, !quit.Open7C);
        quit = EnbOptionPagesTests.Page<EnbQuitWindow>(s, 2);
        Assert.Equal(gadgets + 1, quit.Gadgets64.Count);
        for (int i = 0; i < 4; i++) NextFixed.Is(Part($"bttn{i:00}"));
        NextFixed.Is(Part("frame"));
        var button = quit.OwnEdit!;
        var face = RectOf(button.Object30!.GetBoundingBox());
        NextFixed.Is(face);
        NextFixed.Is(retail, Note());
        Assert.Equal("Edit mode", EnbInstalledInterfaceRig.TextOf(button.Text34!));
        Assert.Equal("Move and resize interface panels. Create or choose a layout profile.", Encoding.Latin1.GetString(EnbGadget.TextOf(button.GetTooltip())));
        var word = default(EnbAABoxClass);
        button.Text34!.GetObjectBox(ref word);
        Assert.InRange(button.Text34.Transform.M14 + word.Center.X + 320 - face.Center.X, -1.1, 1.1);
        Assert.InRange(240 - button.Text34.Transform.M24 - word.Center.Y - face.Center.Y, -1.1, 1.1);
        Assert.True(button.IsEnabled() && button.Object30.PeekScene() is not null && button.Text34.PeekScene() is not null);

        s.Sounds.Clear();
        Assert.True(quit.OnAction(EnbQuitWindow.Edit));
        Assert.Equal((1, true), (asked, closed)); // the page is closed before
        EnbOptionPagesTests.Done(s, quit, 0);
        Assert.Equal(1, asked);
        s.Client.EditLayout = null;
    });
}
