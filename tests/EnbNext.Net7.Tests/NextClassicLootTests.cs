namespace EnbNext.Net7.Tests;

/// <summary>"Loot all" in the original window of what the player has found, beside the earlier client's.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed class NextClassicLootTests : IDisposable
{
    private readonly NextModernLootTests _around = new();
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;

    public void Dispose()
    {
        EnbInputHandlers.Mouse = _mouse;
        _around.Dispose();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheButtonIsWhereTodayHasIt() => NextModernLootTests.TheClassicButtonIsWhereTodayHasIt();

    [InstalledRetailFact(windowsOnly: true)]
    public void OneAfterTheOtherIsTaken() => NextModernLootTests.TheClassicButtonTakesOneAfterTheOther();
}
