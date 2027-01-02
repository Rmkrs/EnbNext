using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailRender;
using Hands = EnbNext.Net7.Tests.NextTypingTests.Hands;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>What of Next's always stands on the screen (the arrow, the bars, the meter, the tracker) lies under the windows that the player opens in the original interface: they are drawn over it, and have the mouse there.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextUnderWindowsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-under-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    // One that takes the whole screen.
    private sealed class Part(EnbOwnDesk desk, string name, int layer, List<string> order) : EnbOwnWindow(desk)
    {
        public int Clicks;
        public bool Fails;
        public override string Name => name;
        protected internal override int Layer => layer;
        protected override void Build() => Place(Body, 0, new(0, 0, Desk.Size.Width, Desk.Size.Height));
        internal override void Pressed(ushort button, EnbUiPoint point, ushort flags) { Clicks++; base.Pressed(button, point, flags); }

        internal override void Draw()
        {
            order.Add(name);
            if (Fails) throw new InvalidOperationException(name);
            base.Draw();
        }
    }

    /// <summary>In space and in a station.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AWindowOfTheClientsLiesOverIt(bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = NextTypingTests.Enters(client, station);
        var hands = new Hands(client);
        var desk = client.Own.Things!.Desk;
        var chat = (EnbChatPanel)session.ChatPanel!;
        List<string> order = [];
        var placed = EnbUiLayeredSortList.Placed;
        // Each window has its place in this row, the closed ones too.
        Func<object, (float X, float Y, float Scale)?> row = ui =>
        {
            order.Add(ui is EnbInterfaceWindow window ? (EnbOwnClassicLayout.IsOnTheScreen(window) ? "- " : "+ ") + window.GetType().Name : "?");
            return placed?.Invoke(ui);
        };
        try
        {
            string[] Picture()
            {
                hands.Heard();
                EnbUiLayeredSortList.Placed = row; // the layout sets it anew when it changes
                for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed < TimeSpan.FromSeconds(20);)
                {
                    order.Clear(); // a turn draws one picture or none
                    Assert.True(client.Host.Turn());
                    if (order.Count > 0) break;
                }

                return [.. order];
            }

            Part part = new(desk, "part", 0, order), over = new(desk, "over", 1, order);
            Assert.True(part.Open());

            // Nothing is open: over the cockpit and the chat, and it has the mouse.
            string[] picture = Picture();
            Assert.Contains(picture, static x => x.StartsWith("- "));
            Assert.Single(picture, "part");
            Assert.True(picture[^1] == "part", string.Join(" ", picture[(Array.IndexOf(picture, "part") - 1)..]));
            hands.Move(.5f, .5f);
            Assert.True(((IEnbOwnWindow)part).HasMouse);

            // The client's menu of the options: over the part, once in each picture; its button hears the click, and the part none.
            chat.SetNextOptionsPage(1);
            client.Until(() => chat.Page104 is EnbOptionsMenuWindow { Value98: 0 }, "the menu");
            Assert.True(over.Open());
            picture = Picture();
            int at = Array.IndexOf(picture, "part"), menu = Array.IndexOf(picture, "+ EnbOptionsMenuWindow");
            Assert.True(at >= 0 && menu > at, string.Join(" ", picture));
            Assert.True(picture[..at].Contains(station ? "- EnbPlayerWindows" : "- EnbCockpitWindow"), string.Join(" ", picture));
            Assert.Single(picture, "part");
            Assert.Single(picture, "over");
            Assert.Equal("over", picture[^1]);

            // A window of Next's over both has the mouse.
            var button = ((EnbOptionsMenuWindow)chat.Page104!).Own(EnbOptionNextWindow.Navigation)!;
            hands.MoveTo(button, "Navigation");
            Assert.True(((IEnbOwnWindow)over).HasMouse);
            hands.Button(true);
            hands.Button(false);
            Assert.Equal((0, 1), (part.Clicks, over.Clicks));
            Assert.IsType<EnbOptionsMenuWindow>(chat.Page104);
            over.Close();
            hands.MoveTo(button, "Navigation");
            Assert.False(((IEnbOwnWindow)part).HasMouse);
            hands.Button(true);
            hands.Button(false);
            Assert.Equal(0, part.Clicks);
            client.Until(() => chat.Page104 is EnbOptionNextWindow, "the page");

            // Beside the window the part has the mouse still.
            hands.Move(.02f, .98f);
            Assert.True(((IEnbOwnWindow)part).HasMouse);
            hands.Button(true);
            hands.Button(false);
            Assert.Equal(1, part.Clicks);

            // One that fails there costs itself, and the client's window stays.
            part.Fails = true;
            picture = Picture();
            picture = Picture();
            Assert.False(part.IsOpen);
            Assert.DoesNotContain("part", picture);
            Assert.Contains(picture, static x => x.StartsWith("+ "));
        }
        finally { EnbUiLayeredSortList.Placed = placed; }
    });

    private sealed class Number(List<string> order) : EnbRenderObjClass
    {
        public override int GetClassId() => 0x17;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override bool IsForceVisible() => true;
        public override void Render(ref EnbRenderInfoClass rinfo) => order.Add("number");
    }

    /// <summary>The numbers of the damage lie over what always stands on the screen, and under every window, the client's and Next's; not at all in a picture of space alone.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheNumbersOfTheDamageLieUnderTheWindows() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = NextTypingTests.Enters(client, false);
        var desk = client.Own.Things!.Desk;
        List<string> order = [];
        string[] Picture()
        {
            order.Clear();
            int shown = client.Surface.Presented;
            client.Until(() => client.Surface.Presented > shown, "a picture");
            return [.. order];
        }

        var numbers = session.MainView1354!.NumbersUnderWindows;
        var number = new Number(order);
        Part part = new(desk, "part", 0, order), over = new(desk, "over", 1, order);
        numbers.AddRenderObject(number);
        Assert.Equal(["number"], Picture());
        // The one that was opened later is the one behind.
        Assert.True(over.Open());
        Assert.True(part.Open());
        Assert.Equal(["part", "number", "over"], Picture());

        var placed = EnbUiLayeredSortList.Placed;
        ((EnbChatPanel)session.ChatPanel!).SetNextOptionsPage(1);
        client.Until(() => ((EnbChatPanel)session.ChatPanel!).Page104 is EnbOptionsMenuWindow { Value98: 0 }, "the menu");
        try
        {
            EnbUiLayeredSortList.Placed = ui =>
            {
                if (ui is EnbOptionsMenuWindow) order.Add("menu");
                return placed?.Invoke(ui);
            };
            Assert.Equal(["part", "number", "menu", "over"], Picture());
        }
        finally { EnbUiLayeredSortList.Placed = placed; }

        EnbOwnInterface.IsHidden = true;
        try { Assert.Empty(Picture()); }
        finally { EnbOwnInterface.IsHidden = false; }
        Assert.Contains("number", Picture());
        numbers.RemoveRenderObject(number);
        number.ReleaseRef();
        Assert.DoesNotContain("number", Picture());
    });

    /// <summary>What lies between the buttons of a window is the window too: no tooltip of the panel beneath comes over the open hold.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void BetweenItsButtonsAWindowIsThereToo() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        Part part = new(client.Own.Things!.Desk, "part", 0, []);
        Assert.True(part.Open());
        var windows = (EnbPlayerWindows)session.Player1284!;
        bool HasMouse(int x, int y)
        {
            hands.Move(x / 640f, y / 480f);
            return ((IEnbOwnWindow)part).HasMouse;
        }

        Assert.True(HasMouse(60, 240));
        Assert.True(windows.Open(EnbPlayerWindows.Cargo));
        client.Until(() => windows.IsOpen(EnbPlayerWindows.Cargo), "the hold");
        int shown = client.Surface.Presented;
        client.Until(() => client.Surface.Presented > shown + 40, "it stands still");
        // Everywhere on it, and nowhere beside it: what is hidden of it, the closed windows and the cockpit do not count.
        List<string> gaps = [], beside = [];
        for (int y = 2; y < 480; y += 3)
            for (int x = 2; x < 640; x += 3)
            {
                bool isCovered = EnbOwnInterface.IsCovered(x / 640f, y / 480f);
                if (x is > 10 and < 116 && y is > 140 and < 345 && !isCovered) gaps.Add(x + "/" + y);
                if (x > 135 && isCovered) beside.Add(x + "/" + y);
            }

        Assert.True(gaps.Count == 0, gaps.Count + " gaps: " + string.Join(" ", gaps.Take(40)));
        Assert.True(beside.Count == 0, beside.Count + " beside it: " + string.Join(" ", beside.Take(40)));
        Assert.False(HasMouse(60, 240));
        EnbNext.RetailRender.Tests.EnbAllocations.None(50, () => _ = ((IEnbOwnWindow)part).HasMouse);
        Assert.True(HasMouse(320, 200)); // beside it
        windows.CloseAll();
        client.Until(() => !windows.IsAnyOpen, "closed");
        shown = client.Surface.Presented;
        client.Until(() => client.Surface.Presented > shown + 40, "it has gone");
        Assert.True(HasMouse(60, 240));
    });
}
