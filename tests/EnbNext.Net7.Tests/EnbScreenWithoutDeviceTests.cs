using EnbNext.App;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Net7.Tests;

/// <summary>Which card a new device is made on, and what is let go before.</summary>
public sealed class EnbGraphicsRemakeTests
{
    private sealed class Cards
    {
        public (string, long)[] There = [("A", 1), ("B", 2), ("C", 3)];
        public readonly HashSet<long> Broken = [];
        public readonly List<string> Log = [];
        public string? Taken = "-";
        public Action Resumed = () => { };
        private readonly GraphicsRemake _remake;
        public Cards() => _remake = new(step => { try { step(); } catch (InvalidOperationException) { Log.Add("failed"); } },
            [() => Log.Add("one"), () => throw new InvalidOperationException(), () => Log.Add("three")], () => There,
            id => { Log.Add("make " + (id?.ToString() ?? "any")); if (id is { } i && Broken.Contains(i)) throw new InvalidOperationException("card " + i); },
            () => { Log.Add("resume"); Resumed(); });
        public bool Try(string? running, bool any) { Log.Clear(); return _remake.Try(running, any, key => Taken = key); }
    }

    [Fact]
    public void The_running_card_is_waited_for_and_everything_is_let_go_once()
    {
        var c = new Cards();
        Assert.False(c.Try("D", false));
        Assert.Equal(["one", "failed", "three"], c.Log); // a step that throws keeps none of the others
        Assert.False(c.Try("D", false));
        Assert.Empty(c.Log);
        c.Broken.Add(2);
        Assert.Equal("card 2", Assert.Throws<InvalidOperationException>(() => c.Try("B", false)).Message);
        Assert.Equal(["make 2"], c.Log); // no other card yet
        c.Broken.Clear();
        Assert.True(c.Try("B", false));
        Assert.Equal(["make 2", "resume"], c.Log);
        Assert.Equal("B", c.Taken);
        // The next loss, or one while the new device was filled, lets go again.
        c.Resumed = () => throw new InvalidOperationException("lost again");
        Assert.Throws<InvalidOperationException>(() => c.Try("B", false));
        Assert.Equal(["one", "failed", "three", "make 2", "resume"], c.Log);
        c.Resumed = () => { };
        Assert.True(c.Try("B", false));
        Assert.Equal(["one", "failed", "three", "make 2", "resume"], c.Log);
    }

    /// <summary>A card that Windows still lists and that makes no device does not keep the others from it.</summary>
    [Fact]
    public void Any_card_is_any_card_also_while_the_old_one_is_listed()
    {
        var c = new Cards();
        c.Broken.Add(2);
        Assert.True(c.Try("B", true));
        Assert.Equal(["make 2", "make 1", "resume"], c.Log[^3..]);
        Assert.Equal("A", c.Taken);
        c.Broken.Add(1);
        Assert.True(c.Try("B", true));
        Assert.Equal(["make 2", "make 1", "make 3", "resume"], c.Log[^4..]);
        Assert.Equal("C", c.Taken);
        c.Broken.Add(3);
        Assert.Equal("card 3", Assert.Throws<InvalidOperationException>(() => c.Try("B", true)).Message);
        c.Broken.Clear();
        Assert.True(c.Try("gone", true));
        Assert.Equal("A", c.Taken);
        c.There = [];
        Assert.False(c.Try("B", false));
        Assert.True(c.Try("B", true));
        Assert.Equal(["make any", "resume"], c.Log[^2..]);
    }

    [Fact]
    public void What_fails_without_a_device_is_named_once()
    {
        bool lost = true;
        long now = 0;
        var log = new List<string>();
        var loss = new DeviceLossRecovery(() => lost, _ => false, log.Add, _ => { }, () => now);
        Assert.False(loss.Ready());
        for (int i = 0; i < 3; i++) Assert.True(loss.Explains(new InvalidOperationException("no texture")));
        Assert.True(loss.Explains(new InvalidOperationException("a fault of the game")));
        Assert.Equal(1, log.Count(l => l.Contains("no texture", StringComparison.Ordinal)));
        Assert.Equal(1, log.Count(l => l.Contains("a fault of the game", StringComparison.Ordinal)));
        for (int i = 0; i < 100; i++) loss.Explains(new InvalidOperationException("number " + i));
        Assert.True(log.Count < 30);
    }
}

/// <summary>Screens that are made while the window has no graphics device, on the graphics card. The window's device is let go by its own
/// means (a card that does not exist is asked for); the real card is not touched.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class EnbScreenWithoutDeviceTests(EnbRealDriver driver)
{

    /// <summary>A failed wait lets no frame of its context through any more, so it counts as a lost device, though Windows still has it.</summary>
    [RealDriverFact]
    public void A_failed_frame_queue_is_a_lost_device()
        => driver.OnWindow(window =>
        {
            long luid = window.AdapterLuid!.Value;
            Assert.True(EnbOpenGlFrameQueue.WaitForRoom(window.Gl));
            Assert.False(window.DeviceLost);
            window.Gl.FrameQueue!.Release(false); // as after a wait that failed
            Assert.Throws<InvalidOperationException>(() => EnbOpenGlFrameQueue.WaitForRoom(window.Gl));
            Assert.True(window.DeviceLost);
            window.RemakeDevice(luid);
            Assert.False(window.DeviceLost);
            Assert.True(EnbOpenGlFrameQueue.WaitForRoom(window.Gl));
        });
}
