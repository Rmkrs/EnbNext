using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Presentation;
using static EnbNext.Net7.Tests.EnbOptionPagesTests;
using Panels = EnbNext.Net7.Tests.EnbChatPanelTests;

namespace EnbNext.Net7.Tests;

/// <summary>The colors of the chat in the options of the Modern UI: the page with its rows, the wheel, and the chat beside it, over the ported client's options.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextModernChatColoursTests : IDisposable
{
    private readonly NextModernChatTests _around = new();
    private readonly EnbOptionPagesTests _files = new();

    public void Dispose()
    {
        _files.Dispose();
        _around.Dispose();
    }

    private sealed class Each : IEnbOwnScopes
    {
        public bool? IsForAll(string section) => null;
        public void SetForAll(string section, bool all) { }
    }

    internal sealed class Both : IDisposable
    {
        public readonly Panels.Stage S;
        public readonly EnbOwnDesk Desk;
        public readonly EnbModernChatStore Store = new();
        public readonly EnbOwnChat Chat;
        public readonly EnbOwnOptionPages Pages;
        public readonly EnbOwnOptions Window;
        internal readonly Disk Disk = new();
        private readonly NextModernChatTests.Mouse _mouse = new();

        public Both(Panels.Stage s, double scale)
        {
            S = s;
            s.Client.ReadChatColours();
            EnbInputHandlers.Host = new NextModernWindowsTests.Host();
            EnbInputHandlers.Mouse = _mouse;
            Desk = new(s.Rig.Assets.Dx8!) { Scale = scale };
            Store.SetCharacter(555, "Me");
            Store.StartSession();
            Chat = new(Desk, Store, s.Client) { Character = static () => 555 };
            Pages = new(s.Client, static () => true, null, static () => { }, new Each());
            Window = new(Desk, Pages);
            Chat.Open();
        }

        public void Dispose()
        {
            Pages.Leave();
            Window.Leave();
            Chat.Dispose();
            Desk.Dispose();
            Store.Dispose();
        }

        public Vector3 this[int kind] => S.Client.ChatColours13CC[kind];

        public void Open()
        {
            Page<EnbOptionsMenuWindow>(S, 1);
            Frame();
            Assert.True(Window.IsOpen);
            Pages.Select("chatcolors");
            Frame();
        }

        public void Frame()
        {
            for (int i = 0; i < 2; i++)
            {
                Pages.Step();
                Window.Follow();
                Chat.Step();
                Desk.Step();
                EnbOwnInterface.Draw(null!);
                NextModernChatTests.NoFault();
            }
        }

        public void Point(EnbUiPoint at)
        {
            (_mouse.X, _mouse.Y) = ((float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));
            Frame();
        }

        public bool Put(ushort key, ushort flags = 0)
        {
            bool taken = EnbOwnInterface.Take(new EnbInputEvent { Key = key, Flags = flags, X = _mouse.X, Y = _mouse.Y });
            Frame();
            return taken;
        }

        public EnbUiRect Of(int part, int index = 0) => Window.Hits.Last(h => (h.Part, h.Index) == (part, index)).Bounds;
        public bool Has(int part) => Window.Hits.Any(h => h.Part == part);

        public void ClickAt(EnbUiPoint at, int part, int index = 0)
        {
            Point(new(1, 1)); // after a press the light comes back when the mouse moves
            Point(at);
            Assert.Equal((part, index), Window.Hover);
            Assert.True(Put(1) && Put(1, 0x1000));
        }

        public void Click(int part, int index = 0) => ClickAt(Of(part, index).Center, part, index);
        public int Row(string name) => Pages.Rows.Select(static (r, i) => (r.Label, i)).Single(r => r.Label == name).i - Window.First;

        public void Say(string command)
        {
            fixed (byte* line = Encoding.ASCII.GetBytes(command + "\0")) Assert.True(S.Client.RunCommand34(line));
            Frame();
        }
    }

    internal static void With(Action<Both> body, double scale = 1) => EnbOptionPagesTests.With(s =>
    {
        using var both = new Both(s, scale);
        body(both);
    });

    private static void Near(Vector3 wanted, Vector3 is_) => Assert.True(Vector3.Distance(wanted, is_) < .01f, $"{wanted} {is_}");

    /// <summary>A click on a name opens the wheel; what is pointed at there is the color of those lines at once. Cancel there takes it back, OK keeps it until the page is left: with OK it is in his file, with Cancel it is as before.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void AColourIsChosenOnTheWheel(double scale) => With(both =>
    {
        both.Open();
        var first = both[8];
        int row = both.Row("Guild");
        Assert.False(both.Pages.Rows[0].Enabled || both.Has(EnbOwnOptions.Side) || both.Has(EnbOwnOptions.Wheels));
        void Red()
        {
            both.Click(EnbOwnOptions.Colour, row);
            var wheel = both.Of(EnbOwnOptions.Wheels);
            both.ClickAt(new(wheel.Right - 1, wheel.Center.Y), EnbOwnOptions.Wheels);
            Assert.Equal((new Vector3(1, 0, 0), new EnbRgb(1, 0, 0)), (both[8], both.Chat.ColourOf(8)));
        }

        Red();
        // Darker, also with the mouse far beside the track, and with the wheel of the mouse.
        var bar = both.Of(EnbOwnOptions.Brightness);
        both.ClickAt(bar.Center, EnbOwnOptions.Brightness);
        Near(new(.5f, 0, 0), both[8]);
        both.Put(0x101);
        Near(new(.52f, 0, 0), both[8]);
        Assert.True(both.Put(1));
        both.Point(new(bar.X - 60, bar.Y - 90));
        Assert.Equal(default, both[8]);
        both.Point(new(bar.Right + 60, bar.Y));
        both.Put(1, 0x1000);
        Assert.Equal(new(1, 0, 0), both[8]); // black forgets neither hue nor strength
        // Between: half of the way to the middle, and straight down.
        var disc = both.Of(EnbOwnOptions.Wheels);
        both.ClickAt(new(disc.Center.X, disc.Center.Y + disc.Height / 4), EnbOwnOptions.Wheels);
        Near(new(.75f, 1, .5f), both[8]);
        both.Click(EnbOwnOptions.PaintCancel);
        Assert.Equal((first, false), (both[8], both.Has(EnbOwnOptions.Wheels)));

        // Nothing of the page can be pressed behind the wheel.
        Red();
        both.Point(both.Window.Hits.First(static h => h.Part == EnbOwnOptions.Ok).Bounds.Center);
        Assert.Equal(EnbOwnOptions.Ask, both.Window.Hover.Part);
        both.Click(EnbOwnOptions.PaintOk);
        Assert.Equal((new Vector3(1, 0, 0), true, true), (both[8], both.Has(EnbOwnOptions.Side), both.Pages.Rows[0].Enabled));
        both.Click(EnbOwnOptions.Cancel);
        Assert.Equal((first, 0), (both[8], both.Disk.Text.Split("1.000000,0.000000,0.000000").Length - 1));

        both.Open();
        Red();
        both.Click(EnbOwnOptions.PaintOk);
        both.Click(EnbOwnOptions.Ok);
        Assert.Equal(1, both.Disk.Text.Split("1.000000,0.000000,0.000000").Length - 1);
        Assert.Equal(new(1, 0, 0), both.S.Client.Options!.GetVector("Color_Guild"u8));
        both.Open();
        both.Click(EnbOwnOptions.Side, row);
        Assert.Equal((first, false), (both[8], both.Has(EnbOwnOptions.Side)));
        both.Click(EnbOwnOptions.Cancel);
        Assert.Equal(new(1, 0, 0), both[8]);
    }, scale);

    /// <summary>A code can be typed: with its # or without, and behind the one that stands there. Enter leaves the line and what is no color goes; then Enter keeps the color, and Escape takes it back and leaves the window open.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ACodeIsTyped() => With(both =>
    {
        both.Open();
        var first = both[4];
        both.Click(EnbOwnOptions.Colour, both.Row("Group"));
        Assert.Equal("#CC33CC", both.Window.Code.Text);
        void Type(string text)
        {
            foreach (char letter in text) Assert.True(both.Put(letter));
        }

        both.Click(EnbOwnWindow.Line);
        Type("8040FF");
        Assert.Equal((new Vector3(128, 64, 255) / 255, "#8040FF"), (both[4], both.Window.Code.Text));
        both.Click(EnbOwnWindow.ClearLine);
        Type("00F");
        Assert.Equal(new Vector3(128, 64, 255) / 255, both[4]);
        both.Put(0xD);
        Assert.Equal(("#8040FF", false, true), (both.Window.Code.Text, both.Window.Code.IsTyping, both.Has(EnbOwnOptions.Wheels)));
        both.Put(0xD);
        Assert.Equal((new Vector3(128, 64, 255) / 255, false, true), (both[4], both.Has(EnbOwnOptions.Wheels), both.Window.IsOpen));
        var kept = both[4];
        both.Click(EnbOwnOptions.Colour, both.Row("Group"));
        both.Click(EnbOwnWindow.Line);
        both.Click(EnbOwnWindow.ClearLine);
        Type("00FF00");
        Assert.Equal(new(0, 1, 0), both[4]);
        both.Put(0x1B);
        both.Put(0x1B);
        Assert.Equal((kept, false, true), (both[4], both.Has(EnbOwnOptions.Wheels), both.Window.IsOpen));
        both.Put(0x1B);
        Assert.Equal((first, false), (both[4], both.Window.IsOpen));
    });

    /// <summary>The commands of the chat while the page is open: it shows what they chose, on the wheel too, and Cancel leaves that.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ACommandIsFollowed() => With(both =>
    {
        both.Open();
        var (first, tell) = (both[8], both[3]);
        both.Click(EnbOwnOptions.Colour, both.Row("Tell & Reply"));
        var wheel = both.Of(EnbOwnOptions.Wheels);
        both.ClickAt(wheel.Center, EnbOwnOptions.Wheels);
        both.Say("/setcolor guild 0 0 1");
        Assert.Equal(new EnbRgb(0, 0, 1), both.Pages.Rows[both.Row("Guild") + both.Window.First].Colour);
        Near(new(.99f), both[3]); // the one on the wheel stays
        both.Say("/setcolor tell 0 1 0");
        Assert.Equal("#00FF00", both.Window.Code.Text);
        both.ClickAt(wheel.Center, EnbOwnOptions.Wheels);
        both.Click(EnbOwnOptions.PaintCancel);
        Assert.Equal(new(0, 1, 0), both[3]);
        both.Click(EnbOwnOptions.Colour, both.Row("Local"));
        both.ClickAt(wheel.Center, EnbOwnOptions.Wheels);
        both.Click(EnbOwnOptions.PaintOk);
        both.Click(EnbOwnOptions.Cancel);
        Assert.Equal((new Vector3(0, 0, 1), new Vector3(0, 1, 0), EnbTestChatColours.Defaults[7]), (both[8], both[3], both[7]));
        Assert.Equal(EnbTestChatColours.Defaults[7], both.S.Client.Options!.GetVector("Color_Local"u8));
        both.Open();
        both.Say("/resetcolor");
        Assert.Equal((first, tell, false), (both[8], both[3], both.Pages.Rows[0].Enabled));
    });

    /// <summary>Each name is the kind of lines that /setcolor means with its word; "Default for all" gives back every one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachNameIsItsKind() => With(both =>
    {
        both.Open();
        (string Name, string Word)[] all =
        [
            ("Guild", "guild"), ("Group", "group"), ("Tell & Reply", "tell"), ("Local", "local"), ("Broadcast", "broadcast"), ("Market", "market"), ("General Channel", "general"), ("New Players", "new_player"), ("Private Channel", "private"), ("Race Channel", "race"),
            ("Class Channel", "class"), ("OOC Channel", "ooc_channel"), ("Say (in character)", "context"), ("Out of character", "ooc"), ("Combat", "combat"), ("NPC", "npc"), ("Tip", "tip"), ("Warning", "warning"), ("System Error", "error_system"), ("Say (in character) error", "error_context"),
            ("Out of character error", "error_ooc"), ("Echo", "echo"),
        ];
        Assert.Equal(all.Select(static a => a.Name), both.Pages.Rows.Skip(1).Select(static r => r.Label));
        foreach (var (name, word) in all)
        {
            both.Say($"/setcolor {word} 0 0.2 0.4");
            Assert.Equal([name], both.Pages.Rows.Where(static r => r.SideEnabled).Select(static r => r.Label));
            both.Pages.Paint(both.Pages.Rows.Single(r => r.Label == name).Id, new(.6f, .8f, 1));
            Assert.Equal(new Vector3(.6f, .8f, 1), Assert.Single(both.S.Client.ChatColours13CC.Except(EnbTestChatColours.Defaults)));
            both.Pages.Press(both.Pages.Rows[0].Id);
            Assert.Equal(EnbTestChatColours.Defaults, both.S.Client.ChatColours13CC);
        }
    });

    /// <summary>A color, as it stands on the wheel, as its code, and back.</summary>
    [Fact]
    public void AColourIsItsPlaceAndItsCode()
    {
        for (int i = 0; i < 1 << 24; i += 997)
        {
            EnbRgb rgb = new((i >> 16) / 255f, (i >> 8 & 0xFF) / 255f, (i & 0xFF) / 255f);
            Assert.Equal(rgb, new EnbOwnColour(.3f, .4f, .5f).At(rgb).Rgb);
            Assert.Equal(rgb, EnbOwnColour.Read(EnbOwnColour.Code(rgb)));
        }

        Assert.Equal(new EnbOwnColour(.3f, .4f, 0), new EnbOwnColour(.3f, .4f, .5f).At(default));
        Assert.Equal(new EnbOwnColour(.3f, 0, 1), new EnbOwnColour(.3f, .4f, .5f).At(new(1, 1, 1)));
        Assert.All(["", "#12345", "1234567", "#GG0000", "+12345", "red"], static code => Assert.Null(EnbOwnColour.Read(code)));
    }
}
