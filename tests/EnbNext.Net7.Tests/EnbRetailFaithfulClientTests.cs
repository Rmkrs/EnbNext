using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>No invented failure: the client, MainView, orbital and ship utility code does what retail does. Class iii: a plain
/// read / cast, whose exception is retail's own crash; i-report: ReportAssertionFailure 0040AA51 and on through the field;
/// i-unset: the 00512BB0 cam_dist_idx walk reads the adjacent stack array instead of throwing (unreachable: the candidate is
/// always in the distance order, so no test drives it).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbRetailFaithfulClientTests : IDisposable
{
    private readonly Action<uint, uint, int>? _savedAssert = EnbClientGameObject.ReportAssertionFailure;

    public void Dispose() => EnbClientGameObject.ReportAssertionFailure = _savedAssert;

    [Fact]
    public void AnOrbitalManagerWithoutAViewReportsThenReadsThroughIt()
    {
        // 004F3310 (run by the constructor): no +0x1D0 -> ReportAssertionFailure("ViewInterface" 00B75A08, 00B759A0,
        // 0x126), then the call through the null view interface.
        var asserts = new List<(uint, uint, int)>();
        EnbClientGameObject.ReportAssertionFailure = (a, b, c) => asserts.Add((a, b, c));
        var ex = Record.Exception(() => new EnbOrbitalManager(null, null, null));
        Assert.IsType<NullReferenceException>(ex);
        Assert.Equal([(0x00B75A08u, 0x00B759A0u, 0x126)], asserts);
    }

    [Fact]
    public void TheBaseAssetFactoryCallsVt78AsRetailDoes()
    {
        // 006F51D0 calls DAT_00BDADC0 vt+0x78 blind; only ENBAssetManager 00AEA5C8 has that slot (the base vtable
        // 00B10A84 ends at +0x74), so another manager is retail's undefined call: the cast's exception here.
        var ex = Record.Exception(() => EnbBaseAssetRenderObjectFactory.CreateRenderObj(new EnbW3DAssetManager(), "x", 1f, [0f, 0f, 0f]));
        Assert.IsType<InvalidCastException>(ex);
    }
}
