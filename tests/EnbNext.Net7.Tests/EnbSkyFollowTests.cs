using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The sky follows the camera. SClientRunFrame 00742B60 calls the active view's vt+0x14 (MainView 005129D0)
/// after SClientProcessAI while +0x1198 is clear; 005129D0 runs ClientViewUpdateUiSystems 0065B470, whose
/// ViewObjectUpdateChildren 006B4860 walks the attached interfaces (ClientViewAttachInterface 006B4940, appended
/// through 006B5100) and calls vt+0x60 on each active one (the sky screen: 0053AE30), vt+0x64 on each inactive one (the
/// sky screen: 005156B0, nothing).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbSkyFollowTests
{
    private sealed class Iface(List<string> log, string name, bool active) : IEnbMainViewInterface
    {
        public void Vt88(EnbRenderObjClass? obj) { }
        public bool Byte7C => active;
        public int Count3C { get; set; } = 1;
        public void Vt58() => log.Add(name + ".58");
        public void Vt5C() => log.Add(name + ".5C");
        public void Vt60() => log.Add(name + ".60");
        public void Vt64() => log.Add(name + ".64");
    }

    private sealed class Ui(List<string> log) : IEnbClientViewUi
    {
        public object? CreateAndAttachObject34(EnbUiView view, IEnbMainViewUiView view1C, EnbCameraClass? camera20) => null;
        public void ReleaseObjects(EnbUiView view, object? object34) { }
        public void UpdateUiSystems(EnbUiView view, object? object34) => log.Add("tooltips");
        public void UpdateInterfaceShake(EnbMainView view) => log.Add("shake");
    }

    [Fact]
    public void AttachAppendsAndCountsAndANullInterfaceReports()
    {
        var log = new List<string>();
        var reports = new List<(uint, uint, int)>();
        var view = new EnbMainView { ReportFailIfTriggered = (m, f, l) => reports.Add((m, f, l)) };
        var a = new Iface(log, "a", true);
        var b = new Iface(log, "b", false);
        view.Attach(a);
        view.Attach(b);
        view.Attach(null);
        Assert.Equal([a, b], EnbInterfaceViewTests.WindowsOf(view));
        Assert.Equal(2, a.Count3C);
        Assert.Equal(2, b.Count3C);
        Assert.Equal([(0x00B91D34u, 0x00B91D08u, 0x6A)], reports);
    }

    [Fact]
    public void TheViewUpdateWalksTheInterfacesInOrderBeforeTheShake()
    {
        var log = new List<string>();
        var view = new EnbMainView();
        view.ClientViewUi = new Ui(log);
        view.Attach(new Iface(log, "a", true));
        view.Attach(new Iface(log, "b", false));
        view.Attach(new Iface(log, "c", true));
        view.UpdateView();
        Assert.Equal(["tooltips", "a.60", "b.64", "c.60", "shake"], log);
    }

}
