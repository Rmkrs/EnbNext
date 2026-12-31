using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The Engine's startup runs WW3D::Init 00917660 where RunClient does (the EnbRetailStaticMeshes init): 00BFAE4C set,
/// the static-sort list 0097CF10 in 00BFAE68 / 00BFAE6C, the sorting renderer's globals there; 00917730's clear on dispose.
/// While the shader-mesh renderer DAT_00C406C4 (00A07D90 at device create) is not made, WW3D cannot render, so the live
/// MainView does not draw the world view and the world frame draws every Next layer itself (the live world is never
/// invisible).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbLiveMainViewFallbackTests
{

    [Fact]
    public void WW3DInitReturnsFiveWhenTheDx8InitFailsAndSkipsTheDeviceStepsWithoutADevice()
    {
        bool savedInit = EnbWW3D.Initialized;
        var savedList = EnbWW3D.StaticSortList;
        var savedDefault = EnbWW3D.DefaultStaticSortList;
        try
        {
            EnbWW3D.Initialized = false;
            EnbWW3D.StaticSortList = null;
            EnbWW3D.DefaultStaticSortList = null;
            int timer = 0;
            var files = new EnbRetailStaticMeshesTests.Files("box.w3d", EnbRetailStaticMeshesTests.BoxFile());
            Assert.Equal(5, EnbWW3D.Init(() => false, () => timer++, files, noDevice: false));
            Assert.Equal(0, timer);
            Assert.Null(EnbWW3D.StaticSortList);
            Assert.Equal(0, EnbWW3D.Init(() => true, () => timer++, files, noDevice: true));
            Assert.Equal(1, timer);
            Assert.NotNull(EnbWW3D.StaticSortList);
            Assert.False(EnbWW3D.Initialized);
        }
        finally
        {
            EnbWW3D.Initialized = savedInit;
            EnbWW3D.StaticSortList = savedList;
            EnbWW3D.DefaultStaticSortList = savedDefault;
        }
    }
}
