using EnbNext.App;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>A graphics device that goes away comes back, and the session with it.</summary>
public sealed class EnbDeviceLossRecoveryTests
{
    // An application's loop with a card that can be taken away; every frame takes 10 ms.
    private sealed class Game
    {
        public long Now = 1_000_000;
        public bool Lost, OldCardThere = true, AnyCardThere = true;
        public Action WhileFilled = () => { };
        public readonly List<string> Log = [];
        public readonly List<bool> Attempts = [];
        public int Drawn, Faults, Ended;
        public string Message = "";
        public readonly DeviceLossRecovery Loss;

        public Game() => Loss = new(() => Lost, anyCard =>
        {
            Attempts.Add(anyCard);
            if (!OldCardThere && !anyCard) return false;
            if (!OldCardThere && !AnyCardThere) throw new InvalidOperationException("eglInitialize failed");
            Lost = false;
            WhileFilled();
            return true;
        }, Log.Add, m => { Ended++; Message = m; }, () => Now);

        public void Frame(Action? draw = null)
        {
            try
            {
                if (Loss.Ready()) { draw?.Invoke(); Drawn++; }
            }
            catch (Exception e) { if (!Loss.Explains(e)) Faults++; }
            Now += 10;
        }

        public void Frames(int n) { for (int i = 0; i < n; i++) Frame(); }
    }

    [Fact]
    public void A_loss_in_the_middle_of_a_frame_costs_that_frame()
    {
        var game = new Game();
        game.Frames(3);
        // The draw runs into the dead device and throws, as an upload does whose object could not be made.
        game.Frame(() => { game.Lost = true; throw new InvalidOperationException("glFenceSync failed"); });
        Assert.True(game.Loss.Active);
        game.Frames(3);
        Assert.Equal((6, 0, 0, false), (game.Drawn, game.Faults, game.Ended, game.Loss.Active));
        Assert.Equal([false], game.Attempts);
        Assert.Contains(game.Log, l => l.Contains("glFenceSync failed", StringComparison.Ordinal));
        // One that nothing throws for is seen at the start of the next frame.
        game.Lost = true;
        game.Frame();
        Assert.Equal((7, 2), (game.Drawn, game.Attempts.Count));
        // A fault with the device there is one of the game.
        game.Frame(() => throw new InvalidOperationException("a fault"));
        Assert.Equal((1, false), (game.Faults, game.Loss.Active));
    }

    [Fact]
    public void A_driver_update_is_waited_for_and_nothing_is_drawn_or_thrown_meanwhile()
    {
        var game = new Game { Lost = true, OldCardThere = false };
        game.Frames(1000); // 10 s
        Assert.Equal((0, 0, 0), (game.Drawn, game.Faults, game.Ended));
        Assert.Equal(50, game.Attempts.Count); // five a second, not one a frame
        Assert.DoesNotContain(true, game.Attempts);
        game.OldCardThere = true;
        game.Frames(21);
        Assert.InRange(game.Drawn, 1, 21);
        Assert.Equal(2, game.Log.Count); // lost, back
    }

    [Fact]
    public void Another_card_does_when_the_old_one_stays_away()
    {
        var game = new Game { Lost = true, OldCardThere = false };
        game.Frames(1499);
        Assert.Equal(0, game.Drawn);
        game.Frames(25);
        Assert.True(game.Drawn > 0 && game.Attempts[^1]);
    }

    [Fact]
    public void Without_any_card_the_game_ends_with_one_message()
    {
        var game = new Game { Lost = true, OldCardThere = false, AnyCardThere = false };
        game.Frames(5999);
        Assert.Equal((0, 0), (game.Ended, game.Faults));
        game.Frames(500);
        Assert.Equal((1, 0, 0), (game.Ended, game.Drawn, game.Faults));
        Assert.Contains("eglInitialize failed", game.Message);
    }

    /// <summary>Every new device goes with its first frame: the fifth loss within a minute ends the game, once and with its message.</summary>
    [Fact]
    public void A_device_that_never_holds_ends_the_game()
    {
        var game = new Game { Lost = true };
        void Run(int frames) { for (int i = 0; i < frames; i++) game.Frame(() => { game.Lost = true; throw new InvalidOperationException("the wait failed"); }); }
        while (game.Attempts.Count < DeviceLossRecovery.MostLosses - 1) { Run(1); Assert.Equal(0, game.Ended); }
        Run(300);
        Assert.Equal((DeviceLossRecovery.MostLosses - 1, 1, 0), (game.Attempts.Count, game.Ended, game.Faults));
        Assert.Contains("5 times within a minute", game.Message);
    }

    /// <summary>Losses further apart go on being made good, however many there are.</summary>
    [Theory]
    [InlineData(1450, 1)] // the first and the fifth are 58 s apart
    [InlineData(1550, 0)] // and 62
    public void Only_losses_within_a_minute_count(int frames, int ended)
    {
        var game = new Game();
        for (int loss = 0; loss < 12 && game.Ended == 0; loss++) { game.Lost = true; game.Frames(frames); }
        Assert.Equal(ended, game.Ended);
        Assert.Equal(ended == 0 ? 12 : DeviceLossRecovery.MostLosses - 1, game.Attempts.Count);
    }

    [Fact]
    public void A_second_loss_while_the_new_device_is_filled_is_one_more_attempt()
    {
        var game = new Game { Lost = true };
        int fills = 0;
        game.WhileFilled = () => { if (++fills < 3) { game.Lost = true; if (fills == 2) throw new InvalidOperationException("a texture could not be made"); } };
        game.Frame();
        Assert.True(game.Loss.Active);
        game.Frames(60);
        Assert.Equal((3, 0, 0, false), (fills, game.Faults, game.Ended, game.Loss.Active));
        Assert.True(game.Drawn > 0);
    }
}

/// <summary>The window's side of it on the graphics card. The device is not taken away by force: that would reset the card for
/// every program. What is tested is that a new one is as good as the first.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class EnbDeviceRemakeRealDriverTests(EnbRealDriver driver)
{
    [InstalledRealDriverFact]
    public void A_window_draws_on_a_new_device_and_says_when_it_has_none()
    {
        driver.OnWindow(window =>
        {
            long luid = window.AdapterLuid!.Value;
            try
            {
                for (int round = 0; round < 3; round++)
                {
                    Assert.False(window.DeviceLost);
                    Assert.True(EnbRetailHost.Start(window.Gl, EnbOneRetailHostTests.Box, EnbOneRetailHostTests.ClientExecutable, null, window.PixelWidth, window.PixelHeight), EnbRetailHost.Diagnostic);
                    for (int i = 0; i < 4; i++)
                    {
                        Assert.True(EnbOpenGlFrameQueue.WaitForRoom(window.Gl));
                        Assert.True(EnbOpenGlFrameQueue.TryEnter(window.Gl, out var frame));
                        using (frame)
                        {
                            window.Gl.UseProgram(EnbRetailHost.Program);
                            EnbWW3D.BeginRender(true, true, new System.Numerics.Vector3(1f, 0f, 0f), null);
                            EnbWW3D.EndRender(true);
                        }
                        window.Swap();
                    }
                    Assert.Equal(0, window.Gl.GetError());
                    EnbRetailHost.Stop();
                    var before = window.Gl;
                    if (round == 1)
                    {
                        // A card that is not there: no device, and the window says so; the calls of the old one do no harm.
                        Assert.Throws<InvalidOperationException>(() => window.RemakeDevice(0x7FFFFFFF_00000001));
                        Assert.True(window.DeviceLost);
                        before.Clear(0x4000);
                        EnbOpenGlFrameQueue.Release(before, contextLost: true);
                    }
                    window.RemakeDevice(luid);
                    Assert.NotSame(before, window.Gl);
                    Assert.Equal(luid, window.AdapterLuid);
                }
            }
            finally
            {
                EnbRetailHost.Stop();
                if (window.DeviceLost) window.RemakeDevice(null);
            }
        });
        // The driver's own scenes go on, on the new device.
        driver.Run(s => { s.Rect(0, 0, 8, 8, 0.5f, 0xFF00FF00); s.Window().Is(0xFF00FF00, 4, 4, "after the remakes"); });
    }
}
