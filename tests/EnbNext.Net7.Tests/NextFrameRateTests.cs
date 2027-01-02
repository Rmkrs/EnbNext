using EnbNext.App;
using EnbNext.Presentation;
using EnbNext.Rendering;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>"/fps" with the Modern UI in the whole client: in the title while there is one, else one line on the picture.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextFrameRateTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-frame-rate-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    /// <summary>A change between a window and full screen takes the counter along at once; so does a change of the interface. The mouse finds nothing on the line, nothing is said in the chat, and with the interface hidden it is not seen.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItStandsWhereItIsSeen() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true), options: server.Options with { ProxyFeatures = Net7FeatureFlags.None });
        var session = NextTypingTests.Enters(client, false);
        var things = client.Own.Things!;
        var (surface, line) = (client.Surface, things.FrameRate);
        long said = client.Own.Lines.LastId;
        void Types() { unsafe { fixed (byte* text = "/fps\0"u8) Assert.True(session.RunCommand34(text)); } }
        string Shown() => Assert.IsType<string>(things.Title.OnPicture);
        string name = surface.Title;

        surface.State = EnbWindowState.FullScreen;
        Types();
        client.Until(() => line.IsOpen, "the line");
        Assert.Equal(name, surface.Title);
        Assert.Matches(@"^\d+ FPS \| \d+\.\d\d ms$", Shown());
        Assert.True(client.Host.Turn());
        var at = Assert.Single(line.Elements.OfType<EnbInterfaceTextElement>()).Bounds;
        var (screen, strip) = (things.Desk.Size, EnbModernMeasures.GutterDesign);
        Assert.True(at.X >= strip * screen.Width / 640 - 4 && at.Right < screen.Width / 2 && at.Y >= 0 && at.Bottom < screen.Height / 8, at.ToString());
        Assert.Empty(line.Hits);
        Assert.NotSame(line, things.Desk.WindowAt(at.Center));
        string first = Shown();
        int layouts = line.Layouts;
        client.Until(() => !ReferenceEquals(first, Shown()), "the next half second");
        Assert.InRange(line.Layouts, layouts, layouts + 1);

        things.Hidden.Toggle();
        Assert.True(things.Hidden.IsHidden);
        Assert.True(client.Host.Turn());
        things.Hidden.Show();

        // Back in a window, then at a place of focus mode, which has no title bar either.
        surface.State = EnbWindowState.Normal;
        Assert.True(client.Host.Turn());
        Assert.Equal((false, null), (line.IsOpen, things.Title.OnPicture));
        Assert.Contains(" FPS | ", surface.Title);
        ((INextFocusWindow)client.Host.Window).Place(new(0, 0, 800, 600), false);
        Assert.True(client.Host.Turn());
        Assert.Equal((true, name), (line.IsOpen, surface.Title));
        ((INextFocusWindow)client.Host.Window).Restore();

        surface.State = EnbWindowState.FullScreen;
        Assert.True(client.Host.Turn());
        Assert.True(line.IsOpen);
        client.Own.Options.Keep(client.Own.Options.Kept with { Quality = client.Own.Options.Kept.Quality with { ModernUi = false } });
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        Assert.Equal((false, true), (line.IsOpen, session.Byte1155)); // the original's own
        client.Own.Options.Keep(client.Own.Options.Kept with { Quality = client.Own.Options.Kept.Quality with { ModernUi = true } });
        client.Until(() => line.IsOpen, "the line again");
        Types();
        Assert.True(client.Host.Turn());
        Assert.Equal((false, name, said), (line.IsOpen, surface.Title, client.Own.Lines.LastId));
        client.Host.End();
    });
}
