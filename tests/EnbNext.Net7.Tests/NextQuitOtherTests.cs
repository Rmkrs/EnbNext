using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.RetailRender.Tests;
using Seat = EnbNext.Net7.Tests.NextMultiboxStateTests.Seat;
using Table = EnbNext.Net7.Tests.NextMultiboxFollowTests.Table;

namespace EnbNext.Net7.Tests;

/// <summary>"Quit" in "My characters": another client of the player's leaves by its own way out, asked for from here.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextQuitOtherTests
{
    /// <summary>Jenna's client shows the panel; Ann and Bo are the others.</summary>
    private sealed class Room : IDisposable
    {
        public readonly Table Table = new();
        public readonly List<string> Said = [], Sounds = [];
        public readonly NextCharacters Panel;
        public long Now = 1_000_000;
        public bool AnnHangs;
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();

        public Room()
        {
            Panel = new NextCharacters(Path.Combine(Table.Folder, "groups.json"), Said.Add, Said.Add, Sounds.Add);
            foreach (var seat in Table.Seats)
            {
                seat.Box.LeaveClock = () => Now;
            }
            Panel.Claim();
            Panel.Take(Me.Box);
            Until(() => Rows.Length == 3 && Row("Ann").CanQuit && Row("Bo").CanQuit, "all are there");
            foreach (var seat in Table.Seats) seat.World.TakeSent();
        }

        public Seat Me => Table.Seats[0];
        public Seat Ann => Table.Seats[1];
        public Seat Bo => Table.Seats[2];
        public EnbOwnCharacterRow[] Rows => [.. Panel.Rows];
        public EnbOwnCharacterRow Row(string name) => Rows.Single(r => r.Name == name);
        public void Press(string name) => Panel.Quit(Array.FindIndex(Rows, r => r.Name == name));
        public static bool Left(Seat seat) => seat.World.Client.LogoffKind138C == 1;

        public void Step()
        {
            foreach (var seat in Table.Seats)
            {
                if (AnnHangs && seat == Ann) continue;
                seat.World.Client.FrameTime += 100;
                seat.Box.Step();
            }
            Panel.Step();
            Thread.Sleep(5);
        }

        public void Until(Func<bool> there, string what)
        {
            while (!there())
            {
                Assert.True(_clock.Elapsed < TimeSpan.FromSeconds(60), what + ": " + string.Join(" / ", Said) + " | " + string.Join(", ", Rows.AsEnumerable()));
                Step();
            }
        }

        public void For(double seconds)
        {
            for (var since = System.Diagnostics.Stopwatch.StartNew(); since.Elapsed.TotalSeconds < seconds;) Step();
        }

        public void Dispose()
        {
            Panel.Take(null);
            Table.Dispose();
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ItGoesAndNoneElse()
    {
        using var room = new Room();
        Assert.False(room.Row("Jenna").CanQuit); // the client in front itself
        room.Press("Jenna");
        room.For(.3);
        Assert.DoesNotContain(room.Table.Seats, Room.Left);
        var ann = room.Me.Box.Bus!.Peers.Single(static p => p.Name == "Ann");
        Assert.False(room.Me.Box.AskToLeave(ann with { Avatar = 9999 })); // somebody else plays there
        room.Press("Ann");
        room.Until(() => Room.Left(room.Ann), "it goes");
        Assert.StartsWith("B9 ", Assert.Single(room.Ann.World.TakeSent())); // the game's own packet, once
        room.Until(() => !room.Row("Ann").CanQuit, "not twice");
        Assert.False(room.Me.Box.AskToLeave(ann));
        Assert.False(Room.Left(room.Bo) || Room.Left(room.Me));

        // It has gone: nothing is said, and its row goes as with every client that ends.
        room.Ann.Box.Bus!.DisposeAsync().AsTask().Wait();
        room.Ann.Box.Bus = null;
        room.Until(() => room.Rows.Length == 2, "gone");
        room.Now += NextMultibox.LeaveTime * 2;
        room.For(.3);
        Assert.Empty(room.Said);
        Assert.False(room.Me.Box.IsLeaving(room.Ann.Box.Instance));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void OneThatHangsIsLeftAlone()
    {
        using var room = new Room();
        room.AnnHangs = true;
        room.Press("Ann");
        room.For(.5);
        Assert.Empty(room.Said);
        room.Now += NextMultibox.LeaveAnswerTime;
        room.Until(() => room.Said.Count > 0, "he is told");
        Assert.Equal("Ann's client does not answer. It is still running; nothing was closed.", Assert.Single(room.Said));
        // It goes on again: what was asked then is not done now.
        room.AnnHangs = false;
        room.For(.5);
        Assert.False(Room.Left(room.Ann));
        room.Until(() => room.Row("Ann").CanQuit, "once more");
        room.Press("Ann");
        room.Until(() => Room.Left(room.Ann), "it goes");
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void OneThatLoadsAndOneTheServerKeeps()
    {
        using var room = new Room();
        room.Ann.World.Client.IsLoading = true; // the others do not know it yet
        room.Press("Ann");
        room.Until(() => room.Said.Count > 0, "he is told");
        Assert.Equal("Ann cannot quit right now. Try again in a moment.", Assert.Single(room.Said));
        Assert.False(Room.Left(room.Ann));
        room.Until(() => !room.Row("Ann").CanQuit, "it loads");
        room.Ann.World.Client.IsLoading = false;

        room.Said.Clear();
        room.Until(() => room.Row("Bo").CanQuit, "Bo");
        room.Press("Bo");
        room.Until(() => Room.Left(room.Bo), "asked the server");
        room.For(.3);
        room.Now += NextMultibox.LeaveTime;
        room.Until(() => room.Said.Count > 0, "he is told");
        Assert.Equal("The server has not let Bo go yet. That client is still running.", Assert.Single(room.Said));
        room.Until(() => room.Row("Bo").CanQuit, "he may press again");
    }

    /// <summary>Somebody of another server asks: nothing. And the order is for the character, not for whoever plays in that client.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OnlyHisOwnOnThisServerMay()
    {
        using var room = new Room();
        using var far = new Seat("Far", 12, "Sunset");
        far.Box.LeaveClock = () => room.Now;
        far.Box.Options = new(true);
        far.Box.Bus = new(room.Table.Folder, far.Box.Capture()!);
        room.Until(() => room.Ann.Box.Bus!.Peers.Length == 3 && far.Box.Bus.Peers.Length == 3, "he is known");
        var ann = far.Box.Bus.Peers.Single(static p => p.Name == "Ann");
        Assert.False(far.Box.AskToLeave(ann));
        void Send(Seat from, uint whom) => from.Box.Bus!.SendAsync(ann.Instance, "event", Guid.NewGuid(), "leaveGame", command: new(Guid.NewGuid(), "leaveGame", whom, from.Box.Context!) { Text = room.Now.ToString(System.Globalization.CultureInfo.InvariantCulture) }).Wait();
        Send(far, ann.Avatar);
        Send(room.Bo, ann.Avatar + 1);
        room.For(.5);
        Assert.False(Room.Left(room.Ann));
        Send(room.Bo, ann.Avatar);
        room.Until(() => Room.Left(room.Ann), "its own number");
        far.Box.Bus.DisposeAsync().AsTask().Wait();
        far.Box.Bus = null;
    }
}
