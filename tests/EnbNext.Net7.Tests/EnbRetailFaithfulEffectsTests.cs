using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>No invented failure: the effect family reads its fields as retail does. Every row of section 1a is class
/// iii: a null client (+0x20), link, camera or bucket node is retail's own crash, so the port's custom throws went and
/// the plain dereference's NullReferenceException is that crash.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbRetailFaithfulEffectsTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;

    public EnbRetailFaithfulEffectsTests() => EnbW3DAssetManager.Instance = new EnbW3DAssetManager();

    public void Dispose() => EnbW3DAssetManager.Instance = _savedAssets;

    private sealed class Robj : EnbRenderObjClass
    {
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Robj();
    }

    [Fact]
    public void MarkTreeForRemovalWithoutAClientIsRetailsNullRead()
    {
        // 006E6E30 reads the client's +0x10BC with no null test.
        var e = new EnbRenderObjectEffect(null, 3, 0, 0, 0, new Robj());
        var ex = Record.Exception(() => e.MarkTreeForRemoval());
        Assert.IsType<NullReferenceException>(ex);
    }
}
