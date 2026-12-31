using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbChatCommandTests;

namespace EnbNext.Net7.Tests;

/// <summary>The windows of the main view that have no gadgets (0050C690): the rate of the frames (0053E970), in a client that made itself.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbMainViewWindowTests : IDisposable
{
    private readonly EnbChatCommandTests _client = new();

    public void Dispose() => _client.Dispose();

    private static IEnbMainViewInterface First(EnbSClient client) => EnbSList<IEnbMainViewInterface>.DataOf(client.MainView1354!.Windows08.Head!);

    private static EnbFrameRateWindow Window(EnbSClient client)
    {
        for (var node = client.MainView1354!.Windows08.Head; node is not null; node = node.Next0)
            if (EnbSList<IEnbMainViewInterface>.DataOf(node) is EnbFrameRateWindow window) return window;
        throw new InvalidOperationException("none");
    }

    private static void After(EnbFrameRateWindow window, uint milliseconds)
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        dx8.PreviousTextureClock = dx8.TextureClock;
        dx8.TextureClock += milliseconds;
        window.Step();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheRateOfTheFrames() => _client.With(client =>
    {
        var window = Window(client);
        var view = client.MainView1354!;
        int at = 0, cockpit = -1, own = -1;
        for (var node = view.Windows08.Head; node is not null; node = node.Next0, at++)
        {
            if (ReferenceEquals(EnbSList<IEnbMainViewInterface>.DataOf(node), window)) own = at;
            if (ReferenceEquals(EnbSList<IEnbMainViewInterface>.DataOf(node), view.Interface1D0)) cockpit = at;
        }
        Assert.Equal((1, true), (own, cockpit > own));  // behind the question, the first of those that 0050C690 makes
        Assert.Equal((true, 1), (window.Open7C, window.Count3C));
        float before = window.Rate84;
        Frame(client);
        Assert.NotEqual(before, window.Rate84);         // the view steps it

        // Retail's own arithmetic over a number of frames.
        for (int i = 0; i < 400; i++) After(window, 20);
        Assert.Equal(50f, window.Rate84, 0.001f);
        float rate = window.Rate84;
        After(window, 0);                               // a frame of no time is one of a millisecond
        Assert.Equal(rate * 0.9f + 1000f * 0.1f, window.Rate84, 0.01f);
        After(window, 40);
        Assert.Equal((rate * 0.9f + 100f) * 0.9f + 25f * 0.1f, window.Rate84, 0.01f);

        // Alt+T: the least and the most anew.
        Assert.True(window.Most8C > 140f && window.Least88 < 50f);
        Assert.True(window.OnAction(0));
        Assert.Equal((99.4f, 0f), (window.Least88, window.Most8C));
        for (int i = 0; i < 100; i++) After(window, 20);
        Assert.True(window.Least88 < 51f && window.Most8C > 100f);
        Assert.Empty(_client.Reports);
        Assert.False(window.OnAction(1));
        Assert.Equal([0x12B], _client.Reports);
        _client.Reports.Clear();
        window.OnAction(0);
        var key = new EnbInputEvent { Key = 0x54, Flags = 0x400 };
        After(window, 20);
        Assert.NotEqual(0f, window.Most8C);
        Assert.True(view.Dispatcher04.Dispatch(ref key));
        Assert.Equal((99.4f, 0f), (window.Least88, window.Most8C));
    });

    /// <summary>What the player gets with "/fps": the number among the texts of the picture, each frame; nothing without it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItIsWrittenWhenThePlayerAsks() => _client.With(client =>
    {
        var window = Window(client);
        var texts = client.DebugText!.Text13C4!;
        client.DebugText.Vt4();
        int none = texts.Vertices.Count;
        window.Step();
        Assert.Equal(none, texts.Vertices.Count);
        fixed (byte* line = "/fps\0"u8) Assert.True(client.RunCommand34(line));
        window.Step();
        int written = texts.Vertices.Count;
        Assert.True(written > none);
        client.DebugText.Vt4();
        client.DebugText.AddText(System.Text.Encoding.ASCII.GetBytes($"FPS = {Math.Round(window.Rate84, MidpointRounding.ToEven),4}\n-26214400 bytes free (AGP + Video)\n\0"), 0xFFFFFFFF);
        Assert.Equal(texts.Vertices.Count, written);
        client.DebugText.Vt4();
        // (The line of the main view beside it, "PB=", makes a text of 88 bytes in each picture as long as the player wants to see it.)
        void Once()
        {
            window.Step();
            client.DebugText.Vt4();
        }
        Once();
        EnbAllocations.None(200, Once);
    });
}
