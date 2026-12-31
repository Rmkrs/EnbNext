using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What a text element costs on the managed heap (retail: 0x4E8 bytes with its style). The test device keeps the pixels of its textures in managed arrays; that share is measured by itself and
/// taken off.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbTextElementBytesTests : IDisposable
{
    private readonly EnbInterfaceTextTestSetup _setup = new();

    public void Dispose() => _setup.Dispose();

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveOptimization)]
    private static long BytesOf(Action work)
    {
        for (int i = 0; i < 50; i++) work();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) work();
        return (GC.GetAllocatedBytesForCurrentThread() - before) / 100;
    }

    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    [Fact]
    public void ATextElementIsUnderOneAndAHalfKilobytes()
    {
        byte[] style = EnbInterfaceTextTestSetup.Z("Nope"), text = EnbInterfaceTextTestSetup.Z("ab");
        var dx8 = _setup.Dx8;
        // The two textures of an element, 32 x 32 each, are the test device's.
        long textures = 2 * BytesOf(() => EnbTextureClass.CreateBlank(dx8, 32, 32, 7, 1, 1, false).ReleaseRef());
        long all = BytesOf(() => new EnbInterfaceTextElementRenderObj(style, null, text).ReleaseRef());
        Assert.InRange(all - textures, 1, 1500);
        Assert.InRange(BytesOf(() => new EnbInterfaceElementRenderObj(2, 4).ReleaseRef()), 1, 350);
        Assert.InRange(BytesOf(() => new EnbTextStyle().Destroy()), 1, 24);
    }

    [Fact]
    public void ItsBlocksGoWithIt()
    {
        for (int i = 0; i < 3; i++) _setup.Element("ab").ReleaseRef();
        uint before = Used;
        for (int i = 0; i < 50; i++)
        {
            var element = _setup.Element("ab");
            Assert.True(Used > before + 600);
            element.ReleaseRef();
            var style = new EnbTextStyle();
            style.Destroy();
            style.Destroy(); // once is enough
        }
        Assert.Equal(before, Used);
    }

    [Fact]
    public void ANewOneFindsNothingOfTheOneBefore()
    {
        var element = _setup.Element("ab");
        element.Fields254.Fill(-1);
        element.Fields270.Fill(-1);
        element.Bytes303.Fill(0xFF);
        element.ReleaseRef();
        element = _setup.Element("ab");
        Assert.DoesNotContain(-1, element.Fields254.ToArray());
        Assert.DoesNotContain(-1, element.Fields270.ToArray());
        Assert.DoesNotContain((byte)0xFF, element.Bytes303.ToArray());
        element.ReleaseRef();
    }

    [Fact]
    public void AnElementHasEffectsWhenItsStyleNamesThem()
    {
        var pulse = new EnbTextEffect { Type = 1 };
        _setup.Manager.Effects.GetOrAdd("Pulse", () => pulse);
        var style = new EnbTextStyle();
        style.Names8C[3].AssignCString("Pulse\0"u8);
        style.Names9C[2].AssignCString("Pulse\0"u8);
        style.NamesAC[0].AssignCString("Pulse\0"u8);
        style.NamesBC[3].AssignCString("Pulse\0"u8);
        style.NamesCC[1].AssignCString("Pulse\0"u8);
        style.NamesDC[3].AssignCString("Pulse\0"u8);
        var element = new EnbInterfaceTextElementRenderObj(style, null, "ab\0"u8);
        Assert.True(style.Destroyed);
        for (int i = 0; i < 24; i++) Assert.Same(i is 3 or 6 or 8 or 15 or 17 or 23 ? pulse : null, element.Effects[i]);
        Assert.Equal(1, element.Field440);
        element.ReleaseRef();
        var plain = _setup.Element("ab");
        Assert.False(plain.HasEffects);
        Assert.Equal(new EnbTextEffect?[24], plain.Effects);
        plain.ReleaseRef();
    }
}
