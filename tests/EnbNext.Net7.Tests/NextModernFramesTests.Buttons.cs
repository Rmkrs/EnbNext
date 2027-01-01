using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The row of small buttons with its two menus and the light of the connection, beside the earlier client's.</summary>
public sealed unsafe partial class NextModernFramesTests
{
    private static readonly string[] s_buttonKeys =
        ["next/Status", "next/Inventory", "next/Vault", "hud/SHIP_BUT", "next/Skills", "next/Missions", "next/Factions", "hud/MAP_BUT", "next/Galaxy", "next/Local", "next/Music", "next/Items", "next/Social", "next/Log", "multibox", "next/Help", "hud/OPTIONS_BUT"];

    private static EnbOwnButtons Buttons(Both b)
    {
        var buttons = new EnbOwnButtons(b.Desk, () => b.Client);
        Assert.True(buttons.Open());
        b.Scanner.SetUnseen(true); // the client's own window in this corner
        b.Windows = [buttons];
        return buttons;
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1024, 768)]
    [InlineData(1, 1600, 900)]
    [InlineData(1.5, 2560, 1440)]
    public void TheSmallButtonsStandInTheCorner(double scale, int width, int height) => With(b =>
    {
        var buttons = Buttons(b);
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-buttons-" + Guid.NewGuid().ToString("N"));
        var layout = Layout(b, folder);
        void Choose(string option, bool on)
        {
            layout.Begin();
            layout.SetOption(option, on);
            Assert.True(layout.Save(), layout.Error);
        }
        bool multibox = false;
        var station = Station();
        foreach (var (docked, several, connection) in new[] { (false, false, false), (false, true, false), (false, false, true), (false, true, true), (true, false, false), (true, true, false), (true, false, true), (true, true, true) })
        {
            b.Client.Shown = docked ? station : null;
            (multibox, buttons.ShowsMultibox) = (several, several);
            buttons.ShowsConnection = connection;
            string what = $"{docked} {several} {connection}";
            b.Point(new(1, 1));
            b.Compare(what);
            foreach (string lines in new[] { "1", "2", "3", "4" })
            {
                Choose(EnbModernMeasures.MicroLinesOption + lines, true);
                b.Compare(what + " lines " + lines);
                Choose(EnbModernMeasures.MicroVerticalOption, true);
                b.Compare(what + " upright " + lines);
                Choose(EnbModernMeasures.MicroVerticalOption, false);
                Choose(EnbModernMeasures.MicroLinesOption + lines, false);
            }
            Choose(EnbModernMeasures.MicroVerticalOption, true);
            b.Compare(what + " upright");
            Choose(EnbModernMeasures.MicroVerticalOption, false);
            b.Compare(what + " as at first");
            // Each lights up under the mouse, says what it is, and does what it did.
            for (int i = 1; i < s_buttonKeys.Length; i++)
            {
                if (!buttons.Hits.Any(h => h.Index == i)) continue;
                b.Point(buttons.PlaceOf((EnbOwnButton)i)!.Value.Center);
                if (i == (int)EnbOwnButton.Multibox)
                {
                    Assert.Equal("Multibox", buttons.Tip);
                }
                b.Compare(what + " on " + i);
            }
        }
        Assert.True(b.Compared > 3000, b.Compared.ToString());
        Directory.Delete(folder, true);
    }, scale, width, height);

    [InstalledRetailFact(windowsOnly: true)]
    public void EachSmallButtonIsPressed() => With(b =>
    {
        var buttons = Buttons(b);
        var pressed = new List<string>();
        var sounds = new List<string>();
        b.Desk.Sound = sounds.Add;
        buttons.Chosen = (button, at) =>
        {
            pressed.Add(button.ToString());
            Assert.True(Both.Near(at, buttons.Hits.Single(h => h.Index == (int)button).Bounds));
        };
        bool several = true;
        b.Client.Shown = Station();
        (buttons.ShowsMultibox, buttons.ShowsConnection) = (true, true);
        b.Compare("all of them");
        foreach (bool on in new[] { false, true })
        {
            buttons.ShowsMultibox = several = on;
            b.Compare("multibox " + on); // seen at once, with the mouse at rest
        }
        for (var button = EnbOwnButton.Connection; button <= EnbOwnButton.Options; button++)
        {
            if (button is EnbOwnButton.Help or EnbOwnButton.Social) continue;
            b.PointAt(buttons, EnbOwnButtons.Small, (int)button);
            pressed.Clear();
            b.Press(2); // the right one does nothing
            b.Press(2, up: true);
            Assert.Empty(pressed);
            b.Press(1);
            Assert.Equal(button == EnbOwnButton.Connection ? "" : button.ToString(), string.Join(", ", pressed)); // with the press
            b.Press(1, up: true);
            Assert.True(pressed.Count <= 1);
        }

        // The two menus, which stand over their button, light it up while they are open, and are shut by it.
        var done = new List<string>();
        (buttons.Commands, buttons.Wiki, buttons.Database, buttons.Support, buttons.Friends, buttons.Guild, buttons.GroupFinder) = (() => done.Add("Commands"), () => done.Add("Wiki"), () => done.Add("Database"), () => done.Add("GM"), () => done.Add("Friends"), () => done.Add("Guild"), () => done.Add("Finder"));
        foreach (var (button, title, entries) in new[] { (EnbOwnButton.Help, "Help", "Commands, Net-7 Wiki, Net-7 Database, Contact a GM"), (EnbOwnButton.Social, "Social", "Friends list, Guild, Group finder"), (EnbOwnButton.Help, "Help", "Commands, Net-7 Wiki, Net-7 Database, Contact a GM, Send a report to the developer") })
        {
            buttons.Report = entries.Contains("report") ? () => done.Add("Report") : null;
            void Open()
            {
                b.PointAt(buttons, EnbOwnButtons.Small, (int)button);
                b.Press(1);
                b.Press(1, up: true);
            }
            Open();
            Assert.True(b.Desk.Menu.IsOpen);
            Assert.Equal(entries, string.Join(", ", b.Desk.Menu.Entries.Select(e => e.Label)));
            Assert.Equal("SR_scifielectronic40.wav", sounds[^1]);
            Assert.All(b.Desk.Menu.Entries, e => Assert.True(e.Bounds.Bottom <= buttons.Hits.Single(h => h.Index == (int)button).Bounds.Y));
            b.Point(new(1, 1));
            b.Compare("its menu is open");
            Open(); // again: it shuts
            Assert.False(b.Desk.Menu.IsOpen);
            Assert.Equal("SR_scifielectronic42.wav", sounds[^1]);
            for (int e = 0; e < entries.Split(", ").Length; e++)
            {
                Open();
                done.Clear();
                b.Point(b.Desk.Menu.Entries.ElementAt(e).Bounds.Center);
                b.Press(1);
                b.Press(1, up: true);
                Assert.False(b.Desk.Menu.IsOpen);
                Assert.Single(done);
                Assert.StartsWith(new[] { "Commands", "Wiki", "Database", "GM", "Report", "Friends", "Guild", "Finder" }[button == EnbOwnButton.Social ? 5 + e : e], done[0]);
            }
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheLightOfTheConnectionSaysHowItIs() => With(b =>
    {
        var buttons = Buttons(b);
        Net7ConnectionSample? now = null;
        LivePerformanceSnapshot? speed = null;
        int read = 0;
        buttons.Connection = () =>
        {
            read++;
            return now;
        };
        buttons.Performance = () => speed;
        for (int i = 0; i < 5; i++) b.Step(500);
        Assert.Equal(0, read); // nobody asks while it is not shown
        buttons.ShowsConnection = true;
        void Look(string what, double received = 0, double sent = 0)
        {
            b.Point(new(1, 1));
            b.Step(500);
            b.Compare(what, 0);
            b.PointAt(buttons, EnbOwnButtons.Small, (int)EnbOwnButton.Connection);
            Assert.Equal(EnbConnectionTexts.ConnectionTip(now, received, sent, speed), buttons.Tip);
            Assert.Same(buttons.Tip, buttons.Tip);
        }
        Look("no connection");
        var quiet = new Net7ConnectionSample { BytesReceived = 1000, BytesSent = 100 };
        foreach (var sample in new Net7ConnectionSample[]
        {
            quiet, quiet with { LatencyMilliseconds = 120, LatencyAgeMilliseconds = 3000, LastReceivedAgeMilliseconds = 10 }, quiet with { LatencyMilliseconds = 500 }, quiet with { LatencyMilliseconds = 900 }, quiet with { LatencyMilliseconds = 100, PendingMilliseconds = 2500 },
            quiet with { LatencyMilliseconds = 100, PendingMilliseconds = 6000 }, quiet with { LatencyMilliseconds = 100, PendingMilliseconds = 40000 }, quiet with { LatencyMilliseconds = 100, Awaited = Net7AwaitedAnswer.Gate, AwaitedMilliseconds = 21000, ServerAnswersWhileAwaiting = true },
        })
        {
            now = sample;
            Look(sample.ToString());
        }

        // What goes through in a second; more than that is not counted twice, and another connection begins anew.
        now = quiet;
        b.Step(500);
        b.Step(1000);
        now = quiet with { BytesReceived = 4000, BytesSent = 600 };
        b.Step(500);
        Look("a second", 3000, 500);
        Look("no second later", 3000, 500);
        Look("nothing more came");
        now = quiet with { BytesReceived = 8000, BytesSent = 700 };
        b.Step(500);
        Look("more", 4000, 100);
        now = quiet with { BytesReceived = 10, BytesSent = 5 };
        Look("another connection");
        now = null;
        Look("gone");
        read = 0;
        for (int i = 0; i < 25; i++) b.Step(100);
        Assert.Equal(5, read); // twice a second

        // How fast it is drawn stands below.
        speed = new();
        Look("nothing measured");
        speed.Write(143.6, 0, 0, 0, 0, 0, 0, 0, 0, [], 0, "");
        Look("frames");
        Assert.Contains("Frame rate: 144 frames per second", buttons.Tip);
        now = quiet;
        Look("both");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheSmallButtonsMakeNothingInAQuietFrame() => With(b =>
    {
        var buttons = Buttons(b);
        var sample = new Net7ConnectionSample { BytesReceived = 1000, BytesSent = 100, LatencyMilliseconds = 120 };
        (buttons.ShowsConnection, buttons.Connection) = (true, () => sample);
        b.Step();
        b.PointAt(buttons, EnbOwnButtons.Small, (int)EnbOwnButton.Connection);
        string? said = null;
        void Quietly()
        {
            b.Time += 100;
            b.Desk.Step();
            EnbOwnInterface.Draw(null!);
            said = buttons.Tip;
        }
        for (int i = 0; i < 6000; i++) Quietly(); // sixty times read are not enough for the compiler
        int laid = buttons.Layouts;
        EnbAllocations.None(300, Quietly);
        NextModernChatTests.NoFault();
        Assert.Equal(laid, buttons.Layouts);
        Assert.StartsWith("Connection", said);
        LeavesNothing(b, buttons);
    });
}
