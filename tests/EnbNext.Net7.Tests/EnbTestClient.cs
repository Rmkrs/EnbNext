using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>A client with nothing in it, for the parts that want one: the bridge, and an influence object with its main view.</summary>
internal sealed class EnbTestClient : IEnbBridgeClient, IEnbBaseAssetClient, IEnbMainViewClient, IEnbMainViewSClient
{
    public EnbMainView? MainView1354 { get; set; }
    public EnbEnvironmentMap? EnvironmentMap1338 { get; } = new();
    public uint Time10BC => 0;
    public EnbRenderStateListStore? Definitions => null;
    public bool OverbrightOnCreate => true;
    public IEnbMainViewSClient GetSClient() => this;
    public int Mode => 0;
    public void RebuildAvatarCache() { }
    public void FlushAudioCache() { }
    public void ReportAssertionFailure(uint message, uint file, int line) => EnbRetailReport.ReportAssertionFailure(message, file, line);
    public int DefaultLandPoly => 0;
    public int DefaultLandDetail => 0;
    public int DefaultSpacePoly => 0;
    public int DefaultTextureReduction => 0;
    public byte LandFlag => 1;
    public uint Id112C => 0;
    public IEnbPresentedView? ActiveView1350 => null;
    public IEnbCockpitView? CockpitView135C => null;
    public IEnbMainViewBoundTarget? Target128C => null;
    public int DebugPage14EC => 0;
    public IEnbMainViewDebugOverlay DebugOverlay => EnbMainViewDebugOverlayUnwired.Instance;
}

/// <summary>A window of the main view that does nothing.</summary>
internal sealed class EnbTestInterface : IEnbMainViewInterface
{
    public bool Byte7C => false;
    public void Vt58() { }
    public void Vt5C() { }
    public void Vt88(EnbRenderObjClass? obj) { }
    public int Count3C { get; set; }
    public void Vt60() { }
    public void Vt64() { }
}
