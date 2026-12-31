using System.Diagnostics;
using EnbNext.App;
using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

/// <summary>Several clients of one player show themselves on Discord as one, over the real way between them (<see cref="MultiboxPeer"/>) and without a Discord. In the whole client: EnbHostToldTests.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextSharedPresenceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enb-shared-presence-" + Guid.NewGuid().ToString("N"));
    private readonly List<One> _all = [];

    public void Dispose()
    {
        foreach (var one in _all) one.Dispose();
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private sealed class One : IDisposable
    {
        public readonly NextMultiboxStateTests.Seat Seat;
        public readonly NextSharedPresence Shared;
        public readonly DiscordPresenceActivity Alone;
        public string? Place = "Beta";
        public long Now = 100000;
        public int Parted;
        public Task Gone = Task.CompletedTask;

        public One(NextSharedPresenceTests test, string name, uint character, long since)
        {
            Seat = new(name, character);
            Seat.World.Client.PlayerObjectId = 100 + character;
            Alone = DiscordPresenceActivity.Create("Beta", false, "Terran Trader", 5, name, since);
            Shared = new(() => Seat.Box, () => Place, test._folder, () => { Parted++; return Gone; }, () => Now);
            Seat.Box.Bus = new MultiboxPeer(test._folder, Seat.Box.Capture()!);
            Combined = false;
            test._all.Add(this);
        }

        public bool Combined { set => Seat.Box.Options = new(true, CombinePresence: value); }

        // One second of the game: what it says of itself goes to the others.
        public void Second()
        {
            Seat.World.Client.FrameTime += 1000;
            Seat.Box.Step();
        }

        public void Dispose()
        {
            Shared.End().Wait(TimeSpan.FromSeconds(30));
            Seat.Box.Bus?.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(30));
            Seat.Box.Bus = null;
            Seat.Dispose();
        }
    }

    private bool IsFree()
    {
        using var lease = MultiboxPeer.TryAcquirePresenceLease(_folder);
        return lease is not null;
    }

    private static void Until(Func<bool> done, params One[] all)
    {
        for (var since = Stopwatch.StartNew(); !done(); Thread.Sleep(20))
        {
            Assert.True(since.Elapsed < TimeSpan.FromSeconds(60));
            foreach (var one in all) one.Second();
        }
    }

    [Fact]
    public void OneShowsThemAll()
    {
        One ann = new(this, "Ann", 7, 2000), bo = new(this, "Bo", 8, 1000);
        // Nobody wants it: each shows itself, and what it shows is told to the others all the same.
        Assert.Same(ann.Alone, ann.Shared.Show(ann.Alone));
        Assert.Same(bo.Alone, bo.Shared.Show(bo.Alone));
        Assert.False(ann.Shared.Shows || bo.Shared.Shows);
        Assert.Same(bo.Alone, bo.Seat.Box.Capture()!.Presence);

        // Only she wants it: he is not one of them.
        ann.Combined = true;
        Until(() => ann.Seat.Box.Bus!.Peers is [{ Presence: not null }], ann, bo);
        Assert.Same(ann.Alone, ann.Shared.Show(ann.Alone));
        Assert.True(ann.Shared.Shows);
        Assert.False(IsFree());

        bo.Combined = true;
        Assert.Null(bo.Shared.Show(bo.Alone));
        Assert.False(bo.Shared.Shows);
        Until(() => ann.Seat.Box.Bus!.Peers is [{ CombinePresence: true }], ann, bo);
        var both = ann.Shared.Show(ann.Alone)!;
        Assert.Equal(("Beta", "Multiboxing \u00b7 2 ships", 1000L, 2), (both.Details, both.State, both.StartedAt, both.PartySize));

        // The same again is the same, and nothing is made; another place is another one.
        var peers = ann.Seat.Box.Bus!.Peers;
        var same = ann.Shared.Show(ann.Alone);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) if (!ReferenceEquals(same, ann.Shared.Show(ann.Alone)) && ReferenceEquals(peers, ann.Seat.Box.Bus.Peers)) throw new InvalidOperationException();
        if (ReferenceEquals(peers, ann.Seat.Box.Bus.Peers)) Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        ann.Place = "Gamma";
        both = ann.Shared.Show(ann.Alone)!;
        Assert.Equal(("Across 2 sectors", 2), (both.Details, both.PartySize));
        ann.Place = null;
        Assert.Equal("Across 2 sectors", ann.Shared.Show(ann.Alone)!.Details);
    }

    /// <summary>What one shows is gone from Discord before another shows anything, and who was refused asks again after five seconds.</summary>
    [Fact]
    public void TheNextShowsWhenTheFirstIsGone()
    {
        One ann = new(this, "Ann", 7, 2000), bo = new(this, "Bo", 8, 1000);
        ann.Combined = bo.Combined = true;
        Assert.NotNull(ann.Shared.Show(ann.Alone));
        Assert.Null(bo.Shared.Show(bo.Alone));

        // She wants it no more; Discord has not heard it yet.
        var heard = new TaskCompletionSource();
        ann.Gone = heard.Task;
        ann.Combined = false;
        Assert.Null(ann.Shared.Show(ann.Alone));
        Assert.Null(ann.Shared.Show(ann.Alone));
        Assert.Equal(1, ann.Parted);
        ann.Combined = true; // and does again
        Assert.Null(ann.Shared.Show(ann.Alone));
        Assert.Equal(1, ann.Parted);
        Assert.False(IsFree());
        heard.SetResult();
        Until(IsFree);
        Assert.NotNull(ann.Shared.Show(ann.Alone)); // without five seconds
        ann.Gone = Task.CompletedTask;
        ann.Combined = false;
        Assert.Same(ann.Alone, ann.Shared.Show(ann.Alone));
        Assert.True(IsFree());

        bo.Now += NextSharedPresence.Again - 1;
        Assert.Null(bo.Shared.Show(bo.Alone));
        Assert.True(IsFree());
        bo.Now++;
        Assert.NotNull(bo.Shared.Show(bo.Alone));
        Assert.False(IsFree());

        // Nothing to show: at the login, and at the end.
        Assert.Null(bo.Shared.Show(null));
        Assert.Null(bo.Seat.Box.Capture()!.Presence);
        Assert.Equal(1, bo.Parted);
        Until(IsFree);
        Assert.NotNull(bo.Shared.Show(bo.Alone)); // at once, for nobody had refused it
        Until(() => bo.Shared.End().IsCompleted);
        Assert.Equal(2, bo.Parted);
        Assert.True(IsFree());
        Assert.True(bo.Shared.End().IsCompleted);
        Assert.Equal(2, bo.Parted);
    }

    /// <summary>A way to Discord that ends with a fault lets the lease go too.</summary>
    [Fact]
    public void AFaultLetsItGo()
    {
        var ann = new One(this, "Ann", 7, 2000) { Combined = true, Gone = Task.FromException(new IOException("made up")) };
        Assert.NotNull(ann.Shared.Show(ann.Alone));
        ann.Combined = false;
        Assert.Same(ann.Alone, ann.Shared.Show(ann.Alone));
        Assert.True(IsFree());
        ann.Gone = Task.CompletedTask;
        ann.Combined = true;
        Assert.NotNull(ann.Shared.Show(ann.Alone));
    }
}
