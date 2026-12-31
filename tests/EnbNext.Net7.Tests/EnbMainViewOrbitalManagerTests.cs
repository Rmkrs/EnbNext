namespace EnbNext.Net7.Tests;

/// <summary>InitializeMainViewRenderResources 0050BA60 makes the OrbitalManager +0x140 (004F3250 at 0050BD4F /
/// 0050BD5F) over the view interface 00AED01C (vt+0 = MainView vt+0x74 = +0x11C, vt+4 = +0x1C8).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewOrbitalManagerTests
{
    [Fact]
    public void InitializeMakesTheManagerOverTheOrbitalScene()
    {
        var view = new EnbMainView();
        view.InitializeRenderResources(EnbMainViewOptionsApplyTests.Dx8(), noProjectors: true, 0, new EnbTestMainViewOptions());
        try
        {
            var manager = view.OrbitalManager;
            Assert.NotNull(manager);
            var orbitalView = Assert.IsType<EnbMainViewOrbitalView>(manager!.View);
            Assert.Same(view.Scene11C, orbitalView.GetScene());
            // 004F3310 at construction: the nearest / farthest edges 1.0.
            Assert.Equal(1f, manager.MinDistance);
            Assert.Equal(1f, manager.MaxDistance);
            // No orbital client at +0x4C: the manager keeps none (retail stores +0x4C as it is).
            Assert.Null(manager.Client);
        }
        finally { view.ReleaseRenderResources(); }
        Assert.Null(view.OrbitalManager);
    }

    [Fact]
    public void TheViewInterfaceGivesTheStoredSector()
    {
        var view = new EnbMainView();
        view.InitializeRenderResources(EnbMainViewOptionsApplyTests.Dx8(), noProjectors: true, 0, new EnbTestMainViewOptions());
        try
        {
            view.OrbitalSector = 1060;
            Assert.Equal(1060, view.OrbitalManager!.View!.GetSectorNumber());
        }
        finally { view.ReleaseRenderResources(); }
    }

}
