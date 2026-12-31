using System.Runtime.CompilerServices;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Net7;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Xunit.Abstractions;
using Hands = EnbNext.Net7.Tests.NextTypingTests.Hands;
using Server = EnbNext.Net7.Tests.EnbHostNetworkTests.Server;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The Modern UI as a whole, in the client as the program makes it: all of its windows together, none of the client's own beside them, nothing made in quiet frames, and nothing left of it when the player has gone from one interface to the other and back.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextModernUiTests(ITestOutputHelper output) : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-whole-ui-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private Whole Start(Server server, bool modern = true) => new(_root, server, choices: new(ModernUi: modern), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });

    // Every window he can open by himself, as its button or its key does it.
    private static List<EnbOwnWindow> OpenAll(Whole client, EnbSClient session, Hands hands, bool station)
    {
        var modern = client.Own.Things!.Modern!;
        var (chat, windows, panel) = (modern.Chat, (EnbPlayerWindows)session.Player1284!, (EnbChatPanel)session.ChatPanel!);
        Assert.False(panel.PageF8 is EnbCaptainsLogWindow { Open7C: true });
        hands.Press(Hands.PlaceOf('o'), 'o', 'o');
        hands.Press(Hands.PlaceOf('g'), 'g', 'g');
        chat.Person.Toggle(chat.Person.Factions);
        chat.Person.Toggle(chat.Person.Skills);
        chat.Person.Toggle(chat.Person.Missions);
        if (!chat.Local.IsOpen) chat.Local.Toggle();
        modern.Items.Toggle();
        modern.Music.Toggle();
        panel.ToggleLog();
        if (station) windows.Open(EnbPlayerWindows.Vault);
        List<EnbOwnWindow> all = [modern.Hold, chat.Maps.Galaxy, chat.Person.Factions, chat.Person.Skills, chat.Person.Missions, chat.Local, modern.Items, modern.Music, chat.Social.Log];
        if (station) all.Add(modern.Vault);
        for (int i = 0; i < 40 && !all.All(static w => w.IsOpen); i++) hands.Heard();
        Assert.True(all.All(static w => w.IsOpen), "not open: " + string.Join(' ', all.Where(static w => !w.IsOpen).Select(static w => w.Name)));
        hands.Heard();
        return all;
    }

    // What of the client's own windows is drawn in the next pictures. The list of a picture asks once for each layer, and once more for each thing that is put into it: the window of the keys has nothing to see, so who is asked for more often than that is seen.
    private static SortedSet<string> Seen(Hands hands)
    {
        Dictionary<EnbInterfaceWindow, int> asked = [];
        var replaced = EnbUiLayeredSortList.Replaced;
        Assert.NotNull(replaced);
        EnbUiLayeredSortList.Replaced = ui =>
        {
            if (replaced(ui)) return true;
            if (ui is EnbInterfaceWindow window) asked[window] = asked.GetValueOrDefault(window) + 1;
            return false;
        };
        try { hands.Heard(); }
        finally { EnbUiLayeredSortList.Replaced = replaced; }
        int pictures = asked.Single(static x => x.Key is EnbHotKeyWindow).Value;
        Assert.True(pictures > 1);
        return new(asked.Where(x => x.Value > pictures).Select(static x => x.Key.GetType().Name), StringComparer.Ordinal);
    }

    /// <summary>All windows that open by themselves together, over the parts of the screen: each stands there, no window of the client's own is seen, and 300 quiet turns make nothing.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AllTogether(bool station) => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, station);
        var hands = new Hands(client);
        hands.Heard();
        output.WriteLine("before: " + string.Join(' ', Seen(hands)));
        var all = OpenAll(client, session, hands, station);
        var seen = Seen(hands);
        output.WriteLine("all: " + string.Join(' ', seen));
        for (int i = 0; i < 300; i++) Assert.True(client.Host.Turn());
        long least = long.MaxValue;
        // What was opened makes this and that in its first seconds: a round behind that makes nothing.
        for (int round = 0; round < 40 && least != 0; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 300; i++) client.Host.Turn();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }

        Assert.All(all, static w => Assert.True(w.IsOpen, w.Name));
        // The hold, the equipment and the vault stand each by itself, and the bridge does not turn for them.
        Assert.True(((EnbPlayerWindows)session.Player1284!).Apart);
        Assert.Equal(0, least);
        Assert.Empty(seen);
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    /// <summary>He goes from one interface to the other and back while he plays, with all windows open: retail's come and go with it, and nothing stays behind of the Modern UI that was there before.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NothingIsLeftOfIt() => EnbHostLoopTests.Alone(server =>
    {
        using var client = Start(server);
        var session = NextTypingTests.Enters(client, false);
        var hands = new Hands(client);
        hands.Heard();
        var desk = client.Own.Things!.Desk;
        void Take(bool modern)
        {
            client.Host.Window.Change(p => p with { QualityOfLife = new(ModernUi: modern) });
            for (int i = 0; i < 4; i++) Assert.True(client.Host.Turn());
            Assert.True(modern == client.Own.Things!.Modern is not null, modern + ": " + string.Join('\n', client.Told));
        }

        List<WeakReference> gone = [];
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Round(bool all)
        {
            if (all) OpenAll(client, session, hands, false);
            gone.Add(new(client.Own.Things!.Modern));
            Take(false);
            Assert.True(client.Own.Things!.Modern is null, string.Join('\n', client.Told));
            // The captain's log does not go along, neither there nor back.
            var panel = (EnbChatPanel)session.ChatPanel!;
            Assert.False(panel.PageF8 is EnbCaptainsLogWindow { Open7C: true });
            if (all) panel.ToggleLog();
            Assert.True(!all || panel.PageF8 is EnbCaptainsLogWindow { Open7C: true });
            Assert.Empty(desk.Followers);
            Assert.False(((EnbPlayerWindows)session.Player1284!).Apart);
            Take(true);
        }

        // What waits to be written or to be sent is a few blocks, once so and once so; one that each of the hundred rounds leaves is seen.
        static bool IsSame((uint Blocks, int, int, int) one, (uint Blocks, int, int, int) other) => (long)other.Blocks - one.Blocks < 90 && one with { Blocks = 0 } == other with { Blocks = 0 };
        (uint, int, int, int) Now()
        {
            hands.Heard();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            return Used();
        }

        // Until the client has loaded all it loads once: three rounds behind each other the same.
        var before = Now();
        for (int same = 0, rounds = 0; same < 3; rounds++)
        {
            Assert.True(rounds < 40, "each round leaves something: " + before);
            Round(true);
            var now = Now();
            same = IsSame(before, now) ? same + 1 : 0;
            before = now;
        }

        for (int i = 0; i < 100; i++) Round(false);
        Round(true);
        var after = Now();
        int alive = gone.Count(static w => w.IsAlive);
        Assert.True(alive <= 1, $"{alive} of {gone.Count} are held by somebody");
        output.WriteLine($"BLOCKS {before} {after}");
        Assert.True(IsSame(before, after), $"{before} {after}");
        Assert.DoesNotContain(client.Told, static text => text.Contains("FAULT", StringComparison.Ordinal));
    });

    private static (uint Blocks, int Handles, int Materials, int Surfaces) Used() => (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread);
}
