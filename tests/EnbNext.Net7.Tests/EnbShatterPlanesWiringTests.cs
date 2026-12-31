using EnbNext.Engine;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The planes along which things burst (ShatterPlanes%d.w3d) are asked for when the device is made (009220C4 in 00921EF0) and go with it (00921E7C in 00921DA0). The game has one such file, and still the client has no planes: the asset manager loads nothing by
/// itself yet (+0x4074 is 0 after its constructor; 0044327F, 006919A5 and 006A9CCD set it, each behind the device), and nobody asks a second time. So it is in client.exe too, whose 009AD930, which would use them, nobody calls.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbShatterPlanesWiringTests
{
    [InstalledRetailFact(windowsOnly: true)]
    public void TheyAreAskedForBeforeAnythingIsLoaded() => Rig.With(rig =>
    {
        Assert.Equal((0, 0x20), (EnbShatterMeshBuilder.Planes.Count, EnbShatterMeshBuilder.Elements.Capacity));
        Assert.NotNull(rig.Assets.GetHTree("ShatterPlanes0"));      // now it loads
        Assert.Null(rig.Assets.GetHTree("ShatterPlanes1"));
    });

    /// <summary>In the start of the ported client.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClientThatStartsHasAskedForThem()
    {
        var host = new EnbClientStartTests.Host();
        EnbClientStartTests.Alone(host, () =>
        {
            EnbShatterMeshBuilder.Elements.Resize(1);
            var start = new EnbClientStart(host);
            start.Start();
            Assert.Equal((0, 0x20), (EnbShatterMeshBuilder.Planes.Count, EnbShatterMeshBuilder.Elements.Capacity));
            start.End();
        });
    }
}
