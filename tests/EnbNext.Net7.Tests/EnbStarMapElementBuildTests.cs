using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The galaxy map system element 007B2B30 (vtable 00B05A44) and its slots 007B3100, 007B32E0, 007B3260,
/// 007B32B0, 007B31F0, with the text element's 006CE7D0. The 007B3770 call runs too.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStarMapElementBuildTests : IDisposable
{
    private readonly EnbInterfaceTextTestSetup _text = new();
    private readonly float _savedScale = EnbGalaxyMapRenderObj.SystemNameScale;

    public void Dispose()
    {
        EnbGalaxyMapRenderObj.SystemNameScale = _savedScale;
        _text.Dispose();
    }

    /// <summary>The element of a system of the galaxy map, which keeps nothing of it.</summary>
    internal static EnbGalaxyMapRenderObj Build(int kind = 1, string? name = "SOL", Vector3? colour = null, uint hash = 3)
    {
        var system = EnbGalaxyMapSystem.New();
        system->HashId0C = hash;
        fixed (byte* text = Encoding.ASCII.GetBytes((name ?? "") + "\0"))
            if (name is not null) system->Name10.Assign(text);
        system->Colour20 = colour ?? new Vector3(0.2f, 0.4f, 0.6f);
        system->NameSide3C = kind;
        var element = new EnbGalaxyMapRenderObj(system);
        EnbNext.RetailMath.EnbHeapRefCountClass.ReleaseRef(&system->Entry.Base);
        return element;
    }

    private void Ini(string scale) => _text.Files.AddBytes("galaxy_map_c.ini",
        Encoding.ASCII.GetBytes("[GalaxyMap]\r\nSystemNameScale=" + scale + "\r\n"));

    [Fact]
    public void TheBuildReadsTheScaleAndMakesTheNameIconAndMaterial()
    {
        EnbGalaxyMapRenderObj.SystemNameScale = -1f;
        Ini("0.5");
        var e = Build();
        Assert.Equal(7, e.FlagsF4);
        Assert.Equal(0.5f, EnbGalaxyMapRenderObj.SystemNameScale);
        var n = e.NameElement!;
        Assert.Equal("SOL", Encoding.ASCII.GetString(n.String2F0.Text));
        Assert.Equal(0.5f, n.Field2F4);
        Assert.Equal(1, n.Field450);
        Assert.Equal(new Vector4(0.2f, 0.4f, 0.6f, n.Colour494.W), n.Colour494);
        Assert.Equal(n.Colour494, n.Colour4A4);
        Assert.Equal(0, n.Style.Dword2C);
        Assert.Equal(3, n.Style.Dword30);
        Assert.NotNull(e.IconTexture);
        var m = e.IconMaterial!;
        Assert.Equal(new Vector3(0.2f, 0.4f, 0.6f), m.GetEmissive());
        Assert.Equal(Vector3.Zero, m.GetDiffuse());
        Assert.Equal(Vector3.Zero, m.GetAmbient());
        Assert.True(m.Lighting);
        Assert.NotEqual(0u, m.Reserved64);
        Assert.Equal(0u, e.PulseClock);
        Assert.Equal(-0.5f, e.Offset110);
        Assert.Equal(-5f, e.Offset114);
    }

    [Fact]
    public void AScaleBelowEpsilonFallsBackAndASetScaleSkipsTheIni()
    {
        EnbGalaxyMapRenderObj.SystemNameScale = -1f;
        Ini("0");
        Build();
        Assert.Equal(0.3f, EnbGalaxyMapRenderObj.SystemNameScale);
        EnbGalaxyMapRenderObj.SystemNameScale = 0.25f;
        var e = Build(name: null);
        Assert.Equal(0.25f, EnbGalaxyMapRenderObj.SystemNameScale);
        Assert.Equal("", Encoding.ASCII.GetString(e.NameElement!.String2F0.Text));
    }

    [Theory]
    [InlineData(0, 0, 4)]
    [InlineData(2, 2, 0)]
    [InlineData(3, 1, 0)]
    public void TheKindAlignsTheName(int kind, int a, int b)
    {
        EnbGalaxyMapRenderObj.SystemNameScale = 0.3f;
        var n = Build(kind).NameElement!;
        Assert.Equal(a, n.Style.Dword2C);
        Assert.Equal(b, n.Style.Dword30);
    }

    [Fact]
    public void AnUnknownKindLeavesTheStyle()
    {
        EnbGalaxyMapRenderObj.SystemNameScale = 0.3f;
        var plain = _text.Element().Style;
        var n = Build(7).NameElement!;
        Assert.Equal(plain.Dword30, n.Style.Dword30);
        Assert.Equal(plain.Dword2C, n.Style.Dword2C);
    }

    [Fact]
    public void RenderPulsesTheColourOfTheIconAndTheName()
    {
        EnbGalaxyMapRenderObj.SystemNameScale = 0.3f;
        var e = Build();
        e.SetHidden(true);
        _text.Dx8.PreviousTextureClock = 100;
        _text.Dx8.TextureClock = 2850;
        e.PulseClock = 1;
        var rinfo = new EnbRenderInfoClass(new EnbCameraClass());
        e.Render(ref rinfo);
        Assert.Equal(2751u, e.PulseClock);
        float f = 249f * BitConverter.Int32BitsToSingle(0x3B03126F);
        f = f * 0.75f;
        var c = new Vector3((-0.2f * f) + 0.2f, (-0.4f * f) + 0.4f, (-0.6f * f) + 0.6f);
        Assert.Equal(c, e.IconMaterial!.GetEmissive());
        Assert.Equal(c.X, e.NameElement!.Colour494.X);
        Assert.Equal(c.Z, e.NameElement!.Colour4A4.Z);
        e.PulseClock = 0;
        e.IconMaterial!.SetEmissive(Vector3.One);
        e.Render(ref rinfo);
        Assert.Equal(Vector3.One, e.IconMaterial!.GetEmissive());
    }

    [Fact]
    public void SetPositionMovesTheNameByTheOffset()
    {
        EnbGalaxyMapRenderObj.SystemNameScale = 0.3f;
        var e = Build();
        e.Offset110 = 1.5f;
        e.Offset114 = -2f;
        e.SetPosition(new Vector3(10f, 20f, 30f));
        var t = e.NameElement!.Transform;
        Assert.Equal(new Vector3(11.5f, 18f, 30f), new Vector3(t.M14, t.M24, t.M34));
        Assert.Equal(10f, e.Transform.M14);
    }

    [Fact]
    public void RestartTextClearsTheTimersAndTheClip()
    {
        EnbGalaxyMapRenderObj.SystemNameScale = 0.3f;
        var n = Build().NameElement!;
        n.Fields270[16] = 5;
        n.Field26C = 4;
        n.Fields254[0] = 1;
        n.Field420 = 3;
        n.Field428 = 3;
        n.Byte404 = 1;
        n.Bytes303[2] = 1;
        n.RestartText(2);
        Assert.Equal(2, n.Field440);
        Assert.Equal(0, n.Fields270[16]);
        Assert.Equal(0, n.Field26C);
        Assert.Equal(0, n.Fields254[0]);
        Assert.Equal(0, n.Field420);
        Assert.Equal(n.Field2C4, n.Field424);
        Assert.Equal(n.Field2C8, n.Field42C);
        Assert.Equal(0, n.Byte404);
        Assert.Equal(0, n.Bytes303[2]);
    }
}
