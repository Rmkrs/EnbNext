using System.Text;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Net7;
using EnbNext.Presentation;
using Hands = EnbNext.Net7.Tests.NextTypingTests.Hands;
using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>What the chat of the Modern UI does not show, through the whole client as the program makes it, with the mouse and the keys as Windows sends them: the kinds of messages the player has switched off, and what the server says to a target he let go with Escape;
/// and the mouse goes through its lines while he is at a terminal.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextChatHidesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-hides-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private Whole Start(Server server, bool modern = true, Action<Whole>? before = null) => new(_root, server, before, choices: new(ModernUi: modern), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });

    // What stands in the windows of the chat.
    private static string Shown(Whole client)
    {
        var text = new StringBuilder();
        foreach (var window in client.Own.Things!.Modern!.Chat.Windows) foreach (var row in window.View.Rows) text.Append(window.View.TextOf(in row)).Append('\n');
        return text.ToString();
    }

    // So that all lines of a test are seen.
    private static void Large(Whole client)
    {
        var window = client.Own.Things!.Modern!.Chat.Windows[0];
        window.Size = new(400, 420);
        window.Dirty();
    }

    private static bool Shows(Whole client, string text) => Shown(client).Contains(text, StringComparison.Ordinal);

    private static readonly (int Kind, string Option)[] s_messages = [(3, "Chat_Tell"), (5, "Chat_NPC"), (6, "Chat_Tips"), (0, "Chat_Status_IC"), (0x15, "Chat_Warnings"), (0x11, "Chat_Errors_IC"), (0x16, "Chat_Attention")];

    // The last kind never stands in the chat, as in retail (0074D990): its lines are shown in the picture alone.
    private static readonly (int Kind, string Option)[] s_inTheChat = s_messages[..^1];

    // The switches of "Set Messages" with the player's hand, and OK.
    private static void Turn(Whole client, Hands hands, EnbSClient session)
    {
        var chat = client.Own.Things!.Modern!.Chat;
        ((EnbChatPanel)session.ChatPanel!).Choose("Set Messages"u8);
        hands.UntilHeard(() => chat.Dialog.IsOpen && chat.Dialog.Hits.Any(h => h.Part == EnbOwnChatDialog.Switch), "the page");
        hands.Heard();
        for (int i = 0; i < s_messages.Length; i++) hands.Click(chat.Dialog, chat.Dialog.Hits.Single(h => h.Part == EnbOwnChatDialog.Switch && h.Index == i));
        hands.Click(chat.Dialog, chat.Dialog.Hits.Single(h => h.Part == EnbOwnChatDialog.Press && h.Index == EnbOptionSwitchWindow.Ok));
        hands.UntilHeard(() => !chat.Dialog.IsOpen, "it closes");
        hands.Heard();
    }

    private static byte Heard(EnbSClient session, string option) => session.Options!.FindBoolean(Encoding.ASCII.GetBytes(option))->Value;

    /// <summary>Switched off in the window, its lines go and new ones do not come; switched on, all are there. A kind without a switch stays. At the next login the player's choice holds from the first line on.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AKindThatIsSwitchedOffIsNotShown() => EnbHostLoopTests.Alone(server =>
    {
        string kept;
        using (var client = Start(server))
        {
            var session = NextTypingTests.Enters(client, false);
            var hands = new Hands(client);
            void Say(string word)
            {
                foreach (var (kind, _) in s_messages) session.AddChatMessage(kind, Encoding.ASCII.GetBytes($"{word}{kind}x"), true);
                session.AddChatMessage(0x17, Encoding.ASCII.GetBytes(word + "always"), true);
                hands.Heard();
            }

            Large(client);
            Say("first");
            Assert.All(s_inTheChat, m => Assert.True(Shows(client, $"first{m.Kind}x"), m.Option + "\n" + Shown(client)));
            Turn(client, hands, session);
            Assert.All(s_messages, m => Assert.Equal((m.Option, 0), (m.Option, Heard(session, m.Option))));
            Say("second");
            foreach (string word in new[] { "first", "second" })
            {
                Assert.All(s_inTheChat, m => Assert.False(Shows(client, $"{word}{m.Kind}x"), m.Option + "\n" + Shown(client)));
                Assert.True(Shows(client, word + "always"));
            }

            Turn(client, hands, session);
            Assert.All(s_inTheChat, m => Assert.True(Shows(client, $"first{m.Kind}x") && Shows(client, $"second{m.Kind}x"), m.Option + "\n" + Shown(client)));
            // Off again, and that is how he leaves.
            Turn(client, hands, session);
            Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
            kept = client.Folder;
        }

        using var next = Start(server, before: client =>
        {
            foreach (string file in Directory.GetFiles(Path.Combine(kept, "output"), "*", SearchOption.AllDirectories))
            {
                string to = Path.Combine(client.Folder, "output", Path.GetRelativePath(Path.Combine(kept, "output"), file));
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.WriteAllBytes(to, File.ReadAllBytes(file));
            }
        });
        var again = NextTypingTests.Enters(next, false);
        Assert.All(s_messages, m => Assert.Equal((m.Option, 0), (m.Option, Heard(again, m.Option))));
        Large(next);
        foreach (var (kind, _) in s_messages) again.AddChatMessage(kind, Encoding.ASCII.GetBytes($"third{kind}x"), true);
        again.AddChatMessage(0x17, "thirdalways"u8, true);
        new Hands(next).Heard();
        Assert.All(s_inTheChat, m => Assert.False(Shows(next, $"third{m.Kind}x"), m.Option + "\n" + Shown(next)));
        Assert.True(Shows(next, "thirdalways"));
    });

    /// <summary>Escape closes the window in front, then lets go of the target without a word about it, then brings the menu; also when the server does not answer.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void EscapeLetsGoOfTheTargetBeforeTheMenuComes(bool answers) => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        var panel = (EnbChatPanel)session.ChatPanel!;
        var scanner = ((EnbCockpitWindow)session.MainView1354!.Interface1D0!).ScannerD4!;
        var things = client.Own.Things!;
        const string Canceled = "Current target canceled.";
        void Tells()
        {
            session.AddChatMessage(0, Encoding.ASCII.GetBytes(Canceled), true);
            hands.Heard();
        }

        var target = EnbClientGameObject.Create(session, 3, 77);
        session.AddGameObject(target);
        scanner.SetTarget(target);
        hands.Press(Hands.PlaceOf('o'), 'o', 'o');
        Assert.True(things.Modern!.Hold.IsOpen);
        hands.Escape();
        Assert.True(!things.Modern.Hold.IsOpen && !session.Targeting12A4!.IsPending10 && panel.Page104 is null);
        // Nobody has let go of anything: what the server says is shown.
        int Said() => Shown(client).Split(Canceled).Length - 1;
        Tells();
        Assert.Equal(1, Said());

        List<string> sounds = [];
        var sound = things.Desk.Sound;
        things.Desk.Sound = file =>
        {
            sounds.Add(file);
            sound?.Invoke(file);
        };
        hands.Escape();
        Assert.True(session.Targeting12A4.IsPending10 && panel.Page104 is null);
        Assert.Equal(["TextClick01.wav"], sounds);
        if (answers)
        {
            scanner.SetTarget(null);
            Tells();
            Assert.Equal(1, Said());
            // The next one is let go in the same way.
            hands.Turns(3);
            session.Targeting12A4.IsPending10 = false;
            scanner.SetTarget(target);
            hands.Turns(3);
            hands.Escape();
            Assert.True(session.Targeting12A4.IsPending10 && panel.Page104 is null);
            scanner.SetTarget(null);
            hands.Turns(3);
        }

        session.Targeting12A4.IsPending10 = false;
        hands.Escape();
        hands.UntilHeard(() => panel.Page104 is { Open7C: true }, "the menu");
        Assert.False(session.Targeting12A4.IsPending10);
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
        scanner.SetTarget(null);
    });

    /// <summary>With retail's interface Escape is retail's: the menu comes, and the target stays; also when he had the Modern UI before. In a station there is no target to let go of, whatever the client still has.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void WhereTheTargetStays(bool begins, bool modern, bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server, begins);
        var session = NextTypingTests.Enters(client, station);
        var hands = new Hands(client);
        if (begins != modern) client.Host.Window.Change(p => p with { QualityOfLife = new(ModernUi: modern) });
        hands.Heard();
        var scanner = ((EnbCockpitWindow)session.MainView1354!.Interface1D0!).ScannerD4!;
        var target = EnbClientGameObject.Create(session, 3, 77);
        session.AddGameObject(target);
        scanner.SetTarget(target);
        hands.Turns(3);
        Assert.Same(target, scanner.Target88);
        hands.Escape();
        hands.UntilHeard(() => ((EnbChatPanel)session.ChatPanel!).Page104 is { Open7C: true }, "the menu");
        Assert.True(!session.Targeting12A4!.IsPending10 && scanner.Target88 == target);
        scanner.SetTarget(null);
    });

    /// <summary>While the menu is open Escape is for the menu, and the target stays.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WithTheMenuOpenTheTargetStays() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        var panel = (EnbChatPanel)session.ChatPanel!;
        hands.Escape();
        hands.UntilHeard(() => panel.Page104 is { Open7C: true }, "the menu");
        var scanner = ((EnbCockpitWindow)session.MainView1354!.Interface1D0!).ScannerD4!;
        var target = EnbClientGameObject.Create(session, 3, 77);
        session.AddGameObject(target);
        scanner.SetTarget(target);
        hands.Turns(3);
        hands.Escape();
        hands.Turns(5);
        Assert.False(session.Targeting12A4!.IsPending10);
        scanner.SetTarget(null);
    });

    /// <summary>At a terminal the lines of the chat are no place for the mouse, and they are again behind it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMouseGoesThroughTheLinesAtATerminal() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, true);
        var hands = new Hands(client);
        var chat = client.Own.Things!.Modern!.Chat;
        bool Catches() => chat.Windows[0].Hits.Any(h => h.Part == EnbOwnChatWindow.Lines);
        hands.Heard();
        Assert.True(Catches());
        ((EnbStationView)session.ActiveView1350!).OpenWindow(EnbStationView.Jobs, 0);
        hands.UntilHeard(() => chat.Terminals.Jobs.IsOpen, "the jobs");
        hands.Heard();
        Assert.False(Catches());
        chat.Terminals.Jobs.Close();
        hands.UntilHeard(() => !((EnbStationView)session.ActiveView1350!).HasTerminal, "it closes");
        hands.Heard();
        Assert.True(Catches());
    });
}
