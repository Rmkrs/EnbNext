using System.Reflection;
using EnbNext.RetailRender;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>In the whole client: whatever view makes the picture, Next's own windows are in it, once, behind the interface with its camera, before what lies under the mouse; not while the client loads.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class NextWindowsInEveryViewTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();

    public void Dispose()
    {
        EnbOwnInterface.CloseAll();
        _around.Dispose();
    }

    /// <summary>The views that draw their picture themselves. One that is new here (the films') has to call EnbOwnInterface.Draw or its base, and gets a line in the test below.</summary>
    [Fact]
    public void TheseViewsMakeAPicture()
    {
        var own = typeof(EnbView).Assembly.GetTypes().Where(static t => t.IsSubclassOf(typeof(EnbView)) && t.GetMethod("Render", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, [typeof(bool)]) is { IsAbstract: false });
        Assert.Equal([nameof(EnbCharacterView), nameof(EnbLoadingView), nameof(EnbMainView), nameof(EnbStationView), nameof(EnbUiView)], own.Select(static t => t.Name).Order(StringComparer.Ordinal));
    }

    // One window of Next's is open: how often it is drawn in a picture of that view, and whether at its place.
    private static void Seen(string what, EnbUiView view, Action picture, int times = 1)
    {
        int seen = 0;
        var window = new EnbNextHooksTests.Own
        {
            OnDraw = v =>
            {
                Assert.True(v == view && EnbWW3D.InRender && EnbWW3D.CurrentCamera == view.Camera20, what);
                seen++;
            },
        };
        EnbOwnInterface.Open(window);
        try
        {
            picture();
            Assert.True(EnbOwnInterface.IsOpen(window), what);
        }
        finally { EnbOwnInterface.CloseAll(); }
        Assert.Equal((what, times), (what, seen));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void InSpaceOverAGasGiantAndOnAPlanet() => EnbSClientSequenceTests.With(rig =>
    {
        var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
        try
        {
            client.IsLoading = false;
            var view = client.MainView1354!;
            foreach (int mode in new[] { 0, 5 })
            {
                client.SetMode(mode);
                EnbSClientSequenceTests.Run(client, rig, 1);
                Seen("mode " + mode, view, client.UpdatePicture);
            }
            client.SetMode(1);
            client.EnterSector(-1, 1493);
            Seen("mode 1", view, client.UpdatePicture);
            Seen("beginning", view, () => view.RenderInitializing());
            client.IsLoading = true;
            Seen("the client loads", view, () => view.RenderInitializing(), 0);
            var loading = (EnbLoadingView)client.LoadingView!;
            loading.Begin("Earth Station"u8, "Sol"u8, "Glenn"u8, "Alpha Centauri"u8);
            Seen("loading", loading, () => loading.Render(true), 0);
            client.IsLoading = false;
            Seen("out of a station, by the map alone", loading, () => loading.Render(true), 0);
            loading.End();
        }
        finally { EnbSClientSequenceTests.End(client); }
    });

    /// <summary>In a station, alone and over each of the client's windows there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void InAStation() => EnbSClientSequenceTests.With(rig =>
    {
        var client = Arrive(rig);
        var view = client.Station!;
        Seen("the hangar", view, client.UpdatePicture);
        foreach (int command in new[] { EnbStationView.Refinery, EnbStationView.Analysis, EnbStationView.Manufacturing, EnbStationView.Jobs, EnbStationView.Talk, EnbStationView.ShipLooks, EnbStationView.AvatarLooks })
        {
            view.OpenWindow(command, 0x1234);
            EnbSClientSequenceTests.Run(client, rig, 1);
            Seen("command " + command, view, client.UpdatePicture);
        }
        EnbSClientSequenceTests.End(client);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AtTheLogin() => EnbSClientSequenceTests.With(rig =>
    {
        var view = new EnbCharacterView(null, 1);
        view.SetModel(1, "FE01C");
        view.SetModel(4, "FE_NAR_AGG");
        rig.Pass(500);
        Seen("the login", view, () => view.Render(true));
        view.Destroy();
    });
}
