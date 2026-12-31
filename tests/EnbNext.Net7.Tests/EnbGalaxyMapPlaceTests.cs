using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The galaxy map system element's quad 007B3770, on elements built by 007B2B30. </summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGalaxyMapPlaceTests : IDisposable
{
    private readonly EnbInterfaceTextTestSetup _text = new();
    private readonly float _savedScale = EnbGalaxyMapRenderObj.SystemNameScale;

    public EnbGalaxyMapPlaceTests() => EnbGalaxyMapRenderObj.SystemNameScale = 0.3f;

    public void Dispose()
    {
        EnbGalaxyMapRenderObj.SystemNameScale = _savedScale;
        _text.Dispose();
    }

    private static EnbGalaxyMapRenderObj Element(int dword0C, int kind) => EnbStarMapElementBuildTests.Build(kind, "SOL", new Vector3(0.5f, 0.5f, 0.5f), (uint)dword0C);

    /// <summary>007B3440: around all the sectors of the system.</summary>
    [Fact]
    public void ItSpansItsSectors()
    {
        var e = Element(0, 1);
        e.Span([new Vector3(-3f, 2f, 9f), new Vector3(5f, 1f, 9f), new Vector3(1f, -2f, 9f)]);
        // 8 and 4 wide; 1 more on each side makes 10 and 6, and an eighth of that more on each side.
        Assert.Equal([new Vector3(-5.25f, 3.75f, 0f), new Vector3(7.25f, 3.75f, 0f), new Vector3(-5.25f, -3.75f, 0f), new Vector3(7.25f, -3.75f, 0f)], e.Model!.Positions!.ToArray()[..4]);
        Assert.Equal((0, 7.25f, 0f), (e.FlagsF4 & 6, e.Offset110, e.Offset114)); // the first one is left and up, though the second is farther
        e.Span([new Vector3(1f, -6f, 0f), new Vector3(-30f, 20f, 0f)]);
        Assert.Equal(6, e.FlagsF4 & 6);
        e.Span([new Vector3(0f, 0f, 0f)]);
        Assert.Equal((0, 1.25f), (e.FlagsF4 & 6, e.Offset110));
        e.Span([]);
        Assert.Equal((-0.5f, -5f), (e.Offset110, e.Offset114));
        for (int i = 0; i < 4; i++) Assert.Equal(new Vector3(-0.5f, -5f, 0f), e.Model!.Positions![i]);
        e.FlagsF4 = 1;
        e.Span([new Vector3(1f, -6f, 0f)]);
        Assert.Equal(7, e.FlagsF4); // the bit of its number stays
        // A place that is no number compares as farther: it holds the next one then, and with the next one the one after it.
        e.Span([new Vector3(float.NaN, 1f, 0f), new Vector3(2f, -1f, 0f)]);
        Assert.Equal(6, e.FlagsF4 & 6);
        e.Span([new Vector3(float.NaN, 1f, 0f), new Vector3(2f, -1f, 0f), new Vector3(3f, 3f, 0f)]);
        Assert.Equal(2, e.FlagsF4 & 6);
    }

    /// <summary>007B3690 and 007B3700.</summary>
    [Fact]
    public void ItPulsesAndItsNameComesAndGoes()
    {
        var e = Element(0, 1);
        e.SetPulse(false);
        Assert.Equal(0u, e.PulseClock);
        e.SetPulse(true);
        Assert.Equal(1u, e.PulseClock);
        e.PulseClock = 500;
        e.IconMaterial!.SetEmissive(Vector3.One);
        e.SetPulse(true); // goes on where it is
        Assert.Equal((500u, Vector3.One), (e.PulseClock, e.IconMaterial.GetEmissive()));
        e.SetPulse(false);
        Assert.Equal((0u, new Vector3(0.5f, 0.5f, 0.5f)), (e.PulseClock, e.IconMaterial.GetEmissive()));

        var name = e.NameElement!;
        name.SetHidden(true);
        name.Field420 = 77;
        e.ShowName(false);
        Assert.Equal((2, 0, true), (name.Field440, name.Field420, name.IsHidden()));
        name.Field420 = 77;
        e.ShowName(false); // it is gone already
        Assert.Equal((2, 77), (name.Field440, name.Field420));
        e.ShowName(true);
        Assert.Equal((0, 0, false), (name.Field440, name.Field420, name.IsHidden()));
        name.Field420 = 77;
        e.ShowName(true);
        Assert.Equal((0, 77), (name.Field440, name.Field420));
    }

    private static Vector2 UV(EnbGalaxyMapRenderObj e, int i)
        => EnbInterfaceElementGameHelpers.GetUVArray(e.Model!.Material!, 0, true)![i];

    [Fact]
    public void TheBuildsOwnCallMakesADegenerateQuadOnTheIconMaterial()
    {
        var e = Element(0, 1);
        for (int i = 0; i < 4; i++) Assert.Equal(new Vector3(-0.5f, -5f, 0f), e.Model!.Positions![i]);
        Assert.Equal((EnbTexturedQuadFactory.PresetShaderC01180 & 0xFFF7E7FFu) | 0x400u, e.Model!.Material!.Shaders[0]);
        var info = e.PeekMaterialInfo()!;
        Assert.Contains(e.IconMaterial!, info.VertexMaterials.Items());
        Assert.Contains(e.IconTexture!, info.Textures.Items());
        Assert.Equal(-0.5f, e.Offset110);
        Assert.Equal(-5f, e.Offset114);
        var t = e.NameElement!.Transform;
        Assert.Equal(new Vector3(-0.5f, -5f, 0f), new Vector3(t.M14, t.M24, t.M34));
        Assert.Equal((EnbRenderObjBits)0, e.Bits & EnbRenderObjBits.BoundsValid);
    }

    [Fact]
    public void TheUVsFollowTheFlagsAndBitZeroTransposesThem()
    {
        var plain = Element(0, 1);
        Assert.Equal(new Vector2(1f, 1f), UV(plain, 0));
        Assert.Equal(new Vector2(0f, 1f), UV(plain, 1));
        Assert.Equal(new Vector2(1f, 0f), UV(plain, 2));
        Assert.Equal(new Vector2(0f, 0f), UV(plain, 3));
        var swapped = Element(1, 1);
        Assert.Equal(new Vector2(1f, 1f), UV(swapped, 0));
        Assert.Equal(new Vector2(1f, 0f), UV(swapped, 1));
        Assert.Equal(new Vector2(0f, 1f), UV(swapped, 2));
        Assert.Equal(new Vector2(0f, 0f), UV(swapped, 3));
    }

    [Theory]
    [InlineData(0, 1f, 6f)]
    [InlineData(1, 3f, 6f)]
    [InlineData(2, 2f, 8f)]
    [InlineData(3, 2f, 4f)]
    public void ACallWithTwoCornersPlacesTheNameByKind(int kind, float x, float y)
    {
        var e = Element(0, kind);
        e.FlagsF4 = 2;
        var a = new Vector2(1f, 4f);
        var b = new Vector2(3f, 8f);
        e.SetPosition(new Vector3(10f, 20f, 30f));
        e.Place(ref a, ref b, 1);
        Assert.Equal(x, e.Offset110);
        Assert.Equal(y, e.Offset114);
        Assert.Equal(new Vector3(1f, 8f, 0f), e.Model!.Positions![0]);
        Assert.Equal(new Vector3(3f, 8f, 0f), e.Model!.Positions![1]);
        Assert.Equal(new Vector3(1f, 4f, 0f), e.Model!.Positions![2]);
        Assert.Equal(new Vector3(3f, 4f, 0f), e.Model!.Positions![3]);
        Assert.Equal(new Vector2(1f, 0f), UV(e, 0));
        Assert.Equal(new Vector2(0f, 1f), UV(e, 3));
        var t = e.NameElement!.Transform;
        Assert.Equal(new Vector3(10f + x, 20f + y, 30f), new Vector3(t.M14, t.M24, t.M34));
    }

    [Fact]
    public void AnUnknownKindKeepsTheOffsets()
    {
        var e = Element(0, 9);
        Assert.Equal(0f, e.Offset110);
        Assert.Equal(0f, e.Offset114);
    }
}
