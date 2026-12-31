using System.Reflection;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbChatPanelTests;

namespace EnbNext.Net7.Tests;

/// <summary>The way out of the game in the Modern UI on the ported client, over the client's window of it, beside the earlier client's (EnbInventoryUi.ModernQuit).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernQuitTests : IDisposable
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly EnbOptionPagesTests _around = new();
    private readonly NextModernChatTests _globals = new(); // the font, the faults
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;

    public void Dispose()
    {
        EnbInputHandlers.Mouse = _mouse;
        _globals.Dispose();
        _around.Dispose();
        EnbOwnWords.Forget();
    }

    private sealed class Both : IDisposable
    {
        public readonly Stage Stage;
        public readonly EnbOwnDesk Desk;
        public readonly EnbOwnQuit Here;
        public readonly NextModernChatTests.Mouse Mouse = new();
        public int Compared;

        public Both(Stage stage, double scale)
        {
            Stage = stage;
            EnbInputHandlers.Mouse = Mouse;
            Desk = new(stage.Rig.Assets.Dx8!) { Scale = scale };
            Here = new(Desk, stage.Client);
        }

        public void Dispose()
        {
            Here.Leave();
            Desk.Dispose();
        }

        public EnbQuitWindow? Page => Stage.Panel.Page104 as EnbQuitWindow;

        public void Frame()
        {
            Stage.Frame();
            Here.Follow();
            for (int i = 0; i < 2; i++) EnbOwnInterface.Draw(null!);
            NextModernChatTests.NoFault();
        }

        public void Open(bool docked)
        {
            Stage.Dock(docked);
            Stage.Panel.SetNextOptionsPage(2);
            Point(new(1, 1));
            Frame();
            NextFixed.Is(Here.IsOpen);
            Stage.Sounds.Clear();
        }

        public static string? IdOf(EnbOwnWindow window, int part, int index) => part switch
        {
            EnbOwnWindow.Nothing => null,
            EnbOwnQuit.Behind => "mquit/block",
            EnbOwnQuit.ToOptions => "mquit/OPTIONS",
            EnbOwnQuit.ToEdit => "mquit/EDIT",
            EnbOwnQuit.Ground => "mquit/frame",
            _ => index switch { EnbQuitWindow.Quit => "mquit/BTTN00", EnbQuitWindow.Characters => "mquit/BTTN01", EnbQuitWindow.Login => "mquit/BTTN02", _ => "mquit/BTTN03" },
        };

        public void Same(string what) => Compared += NextModernSame.Compare(Desk, [Here], what);

        public void Point(EnbNext.Presentation.EnbUiPoint at) => (Mouse.X, Mouse.Y) = ((float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));

        public void Over(int part, int index)
        {
            Point(new(1, 1));
            Frame();
            Point(Here.Hits.Single(h => (h.Part, h.Index) == (part, index)).Bounds.Center);
            Frame();
            Assert.Equal((part, index), Here.Hover);
        }

        public bool Put(ushort key, ushort flags = 0) => EnbOwnInterface.Take(new EnbInputEvent { Key = key, Flags = flags, X = Mouse.X, Y = Mouse.Y });

        public void Click(int part, int index, ushort button = 1)
        {
            Over(part, index);
            Assert.True(Put(button));
            Assert.True(Put(button, 0x1000));
            NextModernChatTests.NoFault();
        }
    }

    private static void With(Action<Both> body, double scale = 1) => EnbOptionPagesTests.With(s =>
    {
        _ = new EnbOptionPagesTests.Disk(); // what the client writes when it is left
        using var both = new Both(s, scale);
        body(both);
    });

    /// <summary>Place for place, in space with the note and in a station without it, with the mouse on each place.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(1.25, false)]
    public void ItIsAsToday(double scale, bool docked) => With(both =>
    {
        both.Open(docked);
        Assert.True(both.Here.Replaces(both.Page!.Key));
        both.Same("open");
        foreach (var (part, index) in both.Here.Hits.Where(h => h.Part is not (EnbOwnQuit.Behind or EnbOwnQuit.Ground)).Select(h => (h.Part, h.Index)).ToArray())
        {
            both.Over(part, index);
            both.Same($"over {part}/{index}");
        }

        Assert.Equal(docked ? 78 : 90, both.Compared); // six looks; the note has two lines
    }, scale);

    /// <summary>Each button leads where the earlier client's leads, with the same sound; the client does it. Beside them the menu waits, and the right button does nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachButtonLeadsThere() => With(both =>
    {
        both.Open(false);
        both.Click(EnbOwnQuit.Press, EnbQuitWindow.Quit, 2);
        both.Point(new(3, 3));
        both.Frame();
        Assert.True(both.Put(1));
        Assert.True(both.Put(1, 0x1000));
        both.Frame();
        Assert.True(both.Here.IsOpen);
        Assert.Equal(0, both.Stage.Client.LogoffKind138C);
        // The kinds of the client (0074BB50): 1 the desktop, 2 the login, 3 the characters.
        foreach (var (id, kind) in new[] { (EnbQuitWindow.Quit, 1), (EnbQuitWindow.Characters, 3), (EnbQuitWindow.Login, 2), (EnbQuitWindow.Stay, 0) })
        {
            if (!both.Here.IsOpen) both.Open(false);
            both.Stage.Client.LogoffKind138C = 0;
            both.Click(EnbOwnQuit.Press, id);
            Assert.Equal((id, kind), (id, both.Stage.Client.LogoffKind138C));
            NextFixed.Is((object)both.Stage.Sounds);
            both.Frame();
            NextFixed.Is(both.Here.IsOpen);
            Assert.Null(both.Stage.Panel.Page104);
        }

        // The options: the client's own menu of them comes, until Next has a window for them.
        both.Open(false);
        both.Stage.Sounds.Clear();
        both.Click(EnbOwnQuit.ToOptions, 0);
        Assert.Equal(["Roll_Select02b.wav"], both.Stage.Sounds);
        both.Frame();
        both.Frame();
        Assert.False(both.Here.IsOpen);
        Assert.IsType<EnbOptionsMenuWindow>(both.Stage.Panel.Page104);
    });

    /// <summary>Where the parts of the interface can be moved, there is a button for it: the menu closes, and then Edit mode begins.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void EditMode(bool docked) => With(both =>
    {
        var layout = new EnbUiLayoutProfiles(null);
        using var today = new EnbOwnLayoutEditor(both.Desk, layout, () => both.Stage.Client, static () => new());
        int began = 0;
        both.Here.Edit = () =>
        {
            began++;
            Assert.False(both.Page!.Open7C);
        };
        both.Open(docked);
        both.Same("open");
        both.Over(EnbOwnQuit.ToEdit, 0);
        both.Same("over Edit mode");
        both.Click(EnbOwnQuit.ToEdit, 0, 2);
        Assert.Equal(0, began);
        both.Click(EnbOwnQuit.ToEdit, 0);
        Assert.Equal(1, began);
        NextFixed.Is((object)both.Stage.Sounds);
        both.Frame();
        NextFixed.Is(both.Here.IsOpen);
        Assert.Null(both.Stage.Panel.Page104);
    });

    /// <summary>A window over the whole screen.</summary>
    private sealed class Whole(EnbOwnDesk desk) : EnbOwnWindow(desk)
    {
        public override string Name => "Whole";
        protected override void Build() => Place(Body, 0, Bounds = new(0, 0, Desk.Size.Width, Desk.Size.Height));
    }

    /// <summary>It lies over the windows that are opened later; in a station that is reached meanwhile nothing is said of the ship; and once the client's window has done its work it is gone at once.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItLiesOverTheOthers() => With(both =>
    {
        both.Open(false);
        var other = new Whole(both.Desk);
        Assert.True(other.Open());
        both.Frame();
        var middle = both.Here.Hits.Single(static h => (h.Part, h.Index) == (EnbOwnQuit.ToOptions, 0)).Bounds.Center;
        Assert.True(other.IsOpen && other.Bounds.Contains(middle));
        both.Over(EnbOwnQuit.ToOptions, 0);
        Assert.Same(both.Here, both.Desk.Hovered);
        other.Close();
        both.Frame();
        int lines = both.Here.Elements.Count();
        both.Stage.Dock(true);
        both.Frame();
        Assert.Equal(lines - 2, both.Here.Elements.Count());
        both.Click(EnbOwnQuit.Press, EnbQuitWindow.Stay);
        Assert.NotNull(both.Page);
        both.Here.Follow();
        Assert.False(both.Here.IsOpen);
    });

    /// <summary>Escape closes it, once and with one sound; the other keys go to the client's window, which has them.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItsKeys() => With(both =>
    {
        both.Open(false);
        foreach (char key in "QCL") Assert.False(both.Put(key, 0x400));
        Assert.True(both.Put(0x1B));
        Assert.Equal(["Roll_Select02b.wav"], both.Stage.Sounds);
        both.Frame();
        Assert.False(both.Here.IsOpen);
        Assert.Null(both.Stage.Panel.Page104);
        Assert.Equal(0, both.Stage.Client.LogoffKind138C);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItRestsAndNothingIsLeft() => With(both =>
    {
        both.Open(false);
        for (int i = 0; i < 40; i++) Quiet();
        EnbAllocations.None(300, Quiet);
        (uint, int) before = default;
        for (int round = 0; round < 12; round++)
        {
            both.Click(EnbOwnQuit.Press, EnbQuitWindow.Stay);
            both.Frame();
            both.Frame();
            (uint, int) now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live);
            if (round == 3) before = now;
            else if (round > 3) Assert.Equal(before, now);
            both.Open(false);
        }

        // The Modern UI goes while it is open: the client's own window is there still.
        both.Here.Leave();
        Assert.False(both.Here.IsOpen);
        Assert.True(both.Page is { Open7C: true });

        void Quiet()
        {
            both.Here.Follow();
            EnbOwnInterface.Draw(null!);
        }
    });
}
