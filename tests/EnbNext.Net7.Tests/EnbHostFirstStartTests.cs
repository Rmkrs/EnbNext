using EnbNext.App;
using EnbNext.RetailRender;
using SDL;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>What the player sees of a first start, which works out the thumbnails of all textures.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbHostFirstStartTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enbnext-first-" + Guid.NewGuid().ToString("N"));
    private readonly long _after = EnbHostFirstStart.LineAfter;

    public void Dispose()
    {
        EnbHostFirstStart.LineAfter = _after;
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    /// <summary>The window stands before anything is made, the line comes when it takes long, and the next start shows nothing of it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0, true)]
    [InlineData(1_000_000, false)]
    public void TheWindowStandsAtOnceAndSaysWhatItDoes(long after, bool line) => EnbHostLoopTests.Alone(server =>
    {
        EnbHostFirstStart.LineAfter = after;
        string kept = Path.Combine(_root, "kept");
        int early = -1, moved = 0;
        using (var client = new Whole(Path.Combine(_root, "one"), server, thumbnails: kept, before: c =>
        {
            c.Surface.OnPresent = () => { if (early < 0) early = Directory.Exists(kept) ? 1 : 0; };
            c.Surface.OnPoll = () =>
            {
                if (c.Host.Kernel is not null || moved++ != 0) return;
                // once he goes to another window, and once he presses a key (which the first would let go of again)
                if (!line) c.Surface.Events.Enqueue(new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST });
                var key = new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_KEY_DOWN };
                (key.key.scancode, key.key.key) = (SDL_Scancode.SDL_SCANCODE_A, SDL_Keycode.SDLK_A);
                if (line) c.Surface.Events.Enqueue(key);
                c.Surface.Position = (77, 88);
                c.Surface.Events.Enqueue(new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_MOVED });
            };
        }))
        {
            var first = client.Host.FirstStart!;
            Assert.Equal(0, early); // before the first file
            Assert.True(moved > 1, "it was asked once only");
            Assert.Equal((line ? 2 : 1, line ? EnbHostFirstStart.Text : null), (first.Pictures, first.Line));
            Assert.Null(EnbThumbnailManager.Made);
            var input = ((IEnbClientHost)client.Host).Input;
            Assert.Equal(line, input.IsForeground());
            Assert.Equal((0, 0), (input.GetKeyState(0x41), input.GetAsyncKeyState(0x41))); // the key was nobody's
            client.Surface.Events.Enqueue(new SDL_Event { type = (uint)SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED });
            Assert.Empty(client.Told);
            client.Login();
        }

        using (var client = new Whole(Path.Combine(_root, "two"), server, thumbnails: kept))
        {
            Assert.Equal((0, (string?)null), (client.Host.FirstStart!.Pictures, client.Host.FirstStart.Line));
        }
    });

    [Fact]
    public void TheLineComesBehindASecond() => Assert.Equal(1000, EnbHostFirstStart.LineAfter);
}
