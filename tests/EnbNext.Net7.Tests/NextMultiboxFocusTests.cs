using System.Diagnostics;
using EnbNext.App;
using EnbNext.Presentation;
using Area = EnbNext.Presentation.EnbFocusModePlacement.Area;

namespace EnbNext.Net7.Tests;

/// <summary>Focus mode without a window, over the real pipe: every client works out its own place, a click on a small picture changes the two and is never one in the game.</summary>
public sealed class NextMultiboxFocusTests
{
    private sealed class Window : INextFocusWindow
    {
        public readonly List<string> Did = [];
        public Area? Now;
        public bool Small;
        public Area WorkArea { get; set; } = new(100, 50, 2560, 1400);
        public void Place(Area area, bool isThumbnail) { (Now, Small) = (area, isThumbnail); Did.Add("place"); }
        public void Restore() { Now = null; Did.Add("restore"); }
        public void Raise() => Did.Add("raise");
    }

    private sealed class Room : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-focus-" + Guid.NewGuid().ToString("N"));
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private long _time;
        public readonly List<(string Name, Guid Id, NextMultiboxFocus Focus, Window Window, MultiboxPeer Bus)> Seats = [];

        public Room(params string[] names)
        {
            foreach (string name in names)
            {
                var id = Guid.NewGuid();
                var bus = new MultiboxPeer(_folder, new(id, "Sunrise", Guid.Empty, 1, name, 0, null, false, false, [], "", null, false));
                var window = new Window();
                Seats.Add((name, id, new(id, name, window) { Bus = bus, Clock = () => ++_time }, window, bus));
            }
            Until(() => Seats.All(s => s.Bus.Peers.Length == names.Length - 1));
        }

        public void Dispose()
        {
            foreach (var seat in Seats)
                if (seat.Focus.Bus != null) seat.Bus.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(30));
            try { Directory.Delete(_folder, true); }
            catch (IOException) { }
        }

        public void Until(Func<bool> there)
        {
            while (!there())
            {
                Assert.True(_clock.Elapsed < TimeSpan.FromSeconds(120), "the clients did not come together");
                Step();
                Thread.Sleep(5);
            }
        }

        public void Step()
        {
            foreach (var seat in Seats) seat.Focus.Step();
        }

        /// <summary>Where all stand, as the layout of that client's monitor says.</summary>
        public void Stand(int main)
        {
            var others = Seats.Where((_, i) => i != main).OrderBy(static s => s.Name, StringComparer.OrdinalIgnoreCase).ThenBy(static s => s.Id).ToList();
            var monitor = new Area(100, 50, 2560, 1400);
            Until(() => Seats[main].Window is { Small: false } big && big.Now == EnbFocusModePlacement.Main(monitor, others.Count) &&
                others.Select((s, i) => s.Window.Small && s.Window.Now == EnbFocusModePlacement.Thumbnail(monitor, i, others.Count)).All(static x => x));
            Assert.Equal(Seats.Select((_, i) => i != main), Seats.Select(static s => s.Focus.IsThumbnail));
        }
    }

    [Fact]
    public void OneIsBigAndTheOthersChangeWithIt()
    {
        using var room = new Room("Jenna", "bo", "Ann", "Bo");
        var (jenna, ann) = (room.Seats[0], room.Seats[2]);
        room.Step();
        Assert.All(room.Seats, static s => Assert.Empty(s.Window.Did));
        jenna.Focus.SetNameSize(24);
        ann.Window.WorkArea = new(0, 0, 800, 600);
        jenna.Focus.Set(true);
        room.Stand(0);
        Assert.All(room.Seats, static s => Assert.Equal((true, 24), (s.Focus.IsOn, s.Focus.NameSize)));
        Assert.All(room.Seats, static s => Assert.Equal(["place"], s.Window.Did));

        // The big one plays; a small one takes nothing of the mouse, and its other events go on.
        Assert.False(jenna.Focus.Takes(NextFocusEvent.ButtonDown, 1000) || jenna.Focus.Takes(NextFocusEvent.Moved, 1000) || jenna.Focus.Takes(NextFocusEvent.Activated, 1000));
        Assert.True(ann.Focus.Takes(NextFocusEvent.Moved, 1000) && ann.Focus.Takes(NextFocusEvent.Wheel, 1000) && ann.Focus.Takes(NextFocusEvent.ButtonUp, 1000));
        Assert.False(ann.Focus.Takes(NextFocusEvent.Other, 1000));
        Assert.True(ann.Focus.IsThumbnail);

        // A click on it: it is the big one at once, and comes to the front.
        Assert.True(ann.Focus.Takes(NextFocusEvent.ButtonDown, 1000));
        Assert.False(ann.Focus.IsThumbnail);
        Assert.Equal("raise", ann.Window.Did[^1]);
        room.Stand(2);

        // The window that the system brings to the front: the click that did it is kept for 400 ms.
        Assert.False(jenna.Focus.Takes(NextFocusEvent.Activated, 5000));
        Assert.False(jenna.Focus.IsThumbnail);
        Assert.True(jenna.Focus.Takes(NextFocusEvent.ButtonDown, 5399) && jenna.Focus.Takes(NextFocusEvent.ButtonUp, 5399));
        Assert.False(jenna.Focus.Takes(NextFocusEvent.Moved, 5399) || jenna.Focus.Takes(NextFocusEvent.ButtonDown, 5400) || jenna.Focus.Takes(NextFocusEvent.ButtonUp, 5400));
        room.Stand(0);

        // The size of the names is that of all while it runs.
        ann.Focus.SetNameSize(99);
        room.Until(() => room.Seats.All(static s => s.Focus.NameSize == NextMultiboxFocus.BiggestName));

        // So is whether the small ones show no interface; the big one always has its own.
        Assert.All(room.Seats, static s => Assert.False(s.Focus.IsHidden));
        ann.Focus.SetHidesInterface(true);
        room.Until(() => room.Seats.All(static s => s.Focus.HidesInterface && s.Focus.IsHidden == s.Focus.IsThumbnail));
        Assert.False(jenna.Focus.IsHidden);
        Assert.True(ann.Focus.Takes(NextFocusEvent.ButtonDown, 9000));
        Assert.False(ann.Focus.IsHidden);
        room.Until(() => jenna.Focus.IsHidden);

        // Off by any of them: all go back.
        ann.Focus.Set(false);
        room.Until(() => room.Seats.All(static s => !s.Focus.IsOn && s.Window.Now == null && !s.Focus.IsThumbnail));
        Assert.All(room.Seats, static s => Assert.Equal("restore", s.Window.Did[^1]));
        Assert.Equal((24, NextMultiboxFocus.BiggestName), (jenna.Focus.NameSize, ann.Focus.NameSize));
        ann.Focus.SetNameSize(1);
        Assert.Equal(NextMultiboxFocus.SmallestName, ann.Focus.NameSize);
        Assert.False(ann.Focus.IsOn);
    }

    /// <summary>Whether the small ones show no interface is one choice for all: who begins focus mode anew does not matter, nor whether it runs while the player chooses.</summary>
    [Fact]
    public void WhoBeginsItAnewHidesTheInterfaceToo()
    {
        using var room = new Room("Jenna", "Ann", "Bo");
        var (jenna, ann, bo) = (room.Seats[0].Focus, room.Seats[1].Focus, room.Seats[2].Focus);
        void All(bool hides) => room.Until(() => room.Seats.All(s => s.Focus.HidesInterface == hides && s.Focus.IsHidden == (hides && s.Focus.IsThumbnail)));
        void Off(NextMultiboxFocus by)
        {
            by.Set(false);
            room.Until(() => room.Seats.All(static s => !s.Focus.IsOn && !s.Focus.IsThumbnail));
        }

        ann.Set(true);
        room.Stand(1);
        ann.SetHidesInterface(true);
        All(true);
        Off(jenna);
        jenna.Set(true);
        room.Stand(0);
        All(true);
        Assert.True(ann.IsHidden && bo.IsHidden && !jenna.IsHidden);

        // While it is off.
        Off(bo);
        bo.SetHidesInterface(false);
        All(false);
        ann.Set(true);
        room.Stand(1);
        All(false);
        Off(ann);
        jenna.SetHidesInterface(true);
        All(true);
        bo.Set(true);
        room.Stand(2);
        All(true);
        Assert.True(jenna.IsHidden && ann.IsHidden);
    }

    [Fact]
    public async Task WhoIsAloneAndWhoseBigOneHasGone()
    {
        var window = new Window();
        var alone = new NextMultiboxFocus(Guid.NewGuid(), "Jenna", window);
        alone.Set(true);
        alone.Step();
        Assert.Equal((false, 0), (alone.IsOn, window.Did.Count));

        using var room = new Room("Jenna", "Ann", "Bo");
        room.Seats[0].Focus.Set(true);
        room.Stand(0);
        EnbNext.RetailRender.Tests.EnbAllocations.None(1000, () => room.Step());

        // Multibox is switched off here: this window goes back. The others wait for a big one, and are as they were.
        room.Seats[0].Focus.Bus = null;
        room.Seats[0].Focus.Step();
        Assert.Equal((null, false), (room.Seats[0].Window.Now, room.Seats[0].Focus.IsOn));
        await room.Seats[0].Bus.DisposeAsync();
        room.Until(() => room.Seats[1].Window.Now == null && room.Seats[2].Window.Now == null);
        Assert.False(room.Seats[1].Focus.IsThumbnail || room.Seats[1].Focus.Takes(NextFocusEvent.ButtonDown, 0));
        Assert.True(room.Seats[1].Focus.IsOn);
    }
}
