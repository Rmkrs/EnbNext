namespace EnbNext.Net7.Tests;

/// <summary>The lights of the stations.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbSimulationPlaceholderTests
{
    /// <summary>The lights of the stations are there from the start of the client to its end, and leave nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public unsafe void TheLightsOfTheStationsComeAndGo() => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        EnbStarbaseLights.End();
        uint blocks = EnbNext.RetailMath.EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        for (int i = 0; i < 3; i++)
        {
            EnbStarbaseLights.Start(EnbClientGameObject.Files!);
            EnbStarbaseLights.Start(EnbClientGameObject.Files!);
            Assert.True(EnbNext.RetailMath.EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks() > blocks);
            EnbStarbaseLights.End();
            EnbStarbaseLights.End();
            Assert.Equal(blocks, EnbNext.RetailMath.EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        }
    });
}
