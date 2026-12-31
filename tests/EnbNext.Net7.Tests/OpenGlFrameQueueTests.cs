using System.Diagnostics;
using EnbNext.Rendering.OpenGL;
using Xunit;
namespace EnbNext.Net7.Tests;
public class OpenGlFrameQueueTests
{
    // A card with a clock of its own: a fence signals when it is told to, and a sleep takes 250 us.
    private sealed class Card : EnbOpenGlFrameQueue.IOperations
    {
        public readonly List<string> Calls = [];
        public Func<nint, uint> Answer = _ => 0x911A;
        public Func<bool> IsLost = () => false;
        public long Now;
        public int Sleeps, Asked;
        private nint _next;
        public nint Next { init => _next = value - 1; }
        public static long Ms(double ms) => (long)(ms * Stopwatch.Frequency / 1000);
        public nint Fence() { Calls.Add("fence"); return ++_next; }
        public uint Poll(nint sync, uint flags) { if (flags != 0) Calls.Add("wait" + sync); return Answer(sync); }
        public bool Lost() { Asked++; return IsLost(); }
        public void Delete(nint sync) => Calls.Add("delete" + sync);
        public void Flush() => Calls.Add("flush");
        public EnbOpenGlFrameQueue.Queue Queue() => new(this, () => Now, () => { Sleeps++; Now += Ms(0.25); });
        public EnbOpenGlFrameQueue.Queue Full()
        {
            var queue = Queue();
            for (int i = 0; i < 2; i++) { Assert.True(queue.TryBegin()); queue.End(); }
            Calls.Clear();
            return queue;
        }
    }

    [Fact] public void LimitsTwoFramesAndSharesNestedPasses()
    {
        var card = new Card();
        var queue = card.Queue();
        queue.TryBegin(); queue.TryBegin(); queue.End(); Assert.Empty(card.Calls); queue.End();
        queue.TryBegin(); queue.End();
        Assert.Equal(new[] {"fence", "flush", "fence", "flush"}, card.Calls);
        queue.TryBegin(); queue.End(); queue.Release(false);
        Assert.Equal(new[] {"fence", "flush", "fence", "flush", "wait1", "delete1", "fence", "flush", "delete3", "delete2"}, card.Calls);
    }

    [Theory] [InlineData(60)] [InlineData(1500)]
    public void AThirdFrameWaitsForTheFirstHoweverLongThatTakes(int ms)
    {
        var card = new Card();
        card.Answer = sync => sync == 1 && card.Now < Card.Ms(ms) ? 0x911Bu : 0x911Au;
        var queue = card.Full();
        queue.SetOwner("a slow card " + ms, null);
        Assert.True(queue.TryBegin());
        Assert.InRange(card.Now, Card.Ms(ms), Card.Ms(ms + 1));
        Assert.Equal(new[] {"wait1", "delete1"}, card.Calls); // nothing was submitted in between
        queue.End();
        // The next one waits for the second, which is done: no sleep. A wait of a second and more is told once.
        int sleeps = card.Sleeps;
        Assert.True(queue.TryBegin()); queue.End();
        Assert.Equal(sleeps, card.Sleeps);
        var told = EnbOpenGlFrameQueue.SnapshotTimeoutEvents().Where(e => e.Role == "a slow card " + ms).ToArray();
        Assert.Equal(ms >= 1000 ? 1 : 0, told.Length);
        if (ms >= 1000) Assert.InRange(told[0].WaitMs!.Value, ms, ms + 1);
    }

    [Fact] public void TheWaitBeforeAFrameLeavesNothingToWaitForInside()
    {
        var card = new Card();
        card.Answer = _ => card.Now < Card.Ms(30) ? 0x911Bu : 0x911Au;
        var queue = card.Full();
        Assert.True(queue.MakeRoom());
        Assert.Equal(new[] {"wait1", "delete1"}, card.Calls);
        int sleeps = card.Sleeps;
        // Asked again, and entered with a view inside: no fence is looked at any more.
        Assert.True(queue.MakeRoom());
        Assert.True(queue.TryBegin()); Assert.True(queue.TryBegin()); queue.End(); queue.End();
        Assert.Equal((sleeps, 0), (card.Sleeps, card.Calls.Count(c => c == "wait2")));
        // Two frames are out again; a view that asks inside an open frame does not wait for them.
        Assert.True(queue.TryBegin());
        card.Answer = _ => throw new Exception("waited inside a frame");
        Assert.True(queue.MakeRoom());
        queue.End();
    }

    [Fact] public void ALostDeviceEndsTheWaitAndEveryLaterFrame()
    {
        var card = new Card { Answer = _ => 0x911B };
        card.IsLost = () => card.Now > Card.Ms(250);
        var queue = card.Full();
        Assert.Throws<InvalidOperationException>(() => queue.TryBegin());
        Assert.InRange(card.Now, Card.Ms(300), Card.Ms(301)); // asked ten times a second, not at every poll
        Assert.Equal(3, card.Asked);
        Assert.Throws<InvalidOperationException>(() => queue.TryBegin());
        Assert.Equal(new[] {"wait1"}, card.Calls);
    }

    [Fact] public void AClosingWindowLeavesTheFrameOutAndKeepsTheFences()
    {
        var card = new Card { Answer = _ => 0x911B };
        bool closing = false;
        var queue = card.Full();
        queue.SetOwner("frame", () => closing || (closing = card.Now > Card.Ms(150)));
        Assert.False(queue.TryBegin());
        Assert.Equal(new[] {"wait1"}, card.Calls);
        // The player stays after all: the next frame waits again and goes on when the card is done.
        closing = false;
        card.Answer = _ => 0x911C;
        Assert.True(queue.TryBegin()); queue.End();
        Assert.Equal(new[] {"wait1", "wait1", "delete1", "fence", "flush"}, card.Calls);
        // A frame that is open is not asked again by what draws inside it.
        Assert.True(queue.TryBegin());
        queue.SetOwner("view", () => throw new Exception("asked"));
        Assert.True(queue.TryBegin());
        queue.End(); queue.End();
    }

    [Fact] public void AFailedWaitNeverSubmitsAThirdFrame()
    {
        var card = new Card { Answer = _ => 0x911D };
        var queue = card.Full();
        Assert.Throws<InvalidOperationException>(() => queue.TryBegin());
        Assert.Throws<InvalidOperationException>(() => queue.TryBegin());
        Assert.Equal(new[] {"wait1"}, card.Calls);
    }

    [Fact] public void LostContextDiscardsWithoutCallingDriver()
    {
        var card = new Card();
        var queue = card.Full();
        queue.Release(true); queue.Release(false);
        Assert.Empty(card.Calls);
    }

    [Fact] public void FailedFenceStopsFurtherSubmission()
    {
        var card = new Card { Next = 0 };
        var queue = card.Queue();
        queue.TryBegin(); Assert.Throws<InvalidOperationException>(() => queue.End());
        Assert.Throws<InvalidOperationException>(() => queue.TryBegin());
        Assert.Equal(new[] {"fence"}, card.Calls);
    }
}
