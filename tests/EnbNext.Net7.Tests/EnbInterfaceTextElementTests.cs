using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The text element's text build 006D6390, placement 006D5D40 and the vtable 00AFECB4 slots that differ from
/// the element's. These build the element through its constructor 006D47C0 (EnbInterfaceTextTestSetup).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceTextElementTests : IDisposable
{
    private readonly EnbInterfaceTextTestSetup _text = new();
    private readonly EnbInterfaceFont _font;

    public EnbInterfaceTextElementTests()
    {
        _font = _text.Font;
    }

    public void Dispose()
    {
        _text.Dispose();
    }

    private static byte[] Z(string s) => Encoding.ASCII.GetBytes(s + "\0");

    /// <summary>A render object with named sub-objects, a class id, a static sort level and a box of its own.</summary>
    private sealed class Node(string name, int classId = 9) : EnbInterfaceElementRenderObj(2, 4)
    {
        public readonly List<EnbRenderObjClass> Subs = [];
        public EnbAABoxClass BoxValue;
        public override int GetNumSubObjects() => Subs.Count;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            Subs[index].AddRef();
            return Subs[index];
        }
        public override string? GetName() => name;
        public override int GetClassId() => classId;
        public override ref readonly EnbAABoxClass GetBoundingBox() => ref BoxValue;
    }

    [Fact]
    public void TheTextBuildMeasuresTheTextIntoItsTextureAndRunsTheGlyphBuild()
    {
        var o = _text.Element("!!");
        o.Style.String08.AssignCString(Z(" "));
        o.BuildText();
        Assert.Equal(1, o.Byte408);
        Assert.Equal(1, o.Byte4C4);
        int w = _font.TextWidth(Z(" "));
        Assert.Equal((w, w), (o.Field2C4, o.Field424));
        Assert.Equal((4, 4), (o.Field2C8, o.Field42C));
        Assert.Same(_font, o.TextTexture.Font);
        o.Style.String08.AssignCString(Z("!!"));
        o.BuildText();
        Assert.Equal(0, o.Byte408);
    }

    [Fact]
    public void ThePlacementClampsTheNamedSubObjectsBoxIntoTheScreenBox()
    {
        var o = _text.Element();
        o.Style.String10.AssignCString(Z("bone"));
        o.Style.F44 = 1f;
        o.Style.F48 = 2f;
        o.PlaceText();
        // 006D5D40 without an owner writes nothing: +0x250 stays at the reset's 2 (006D5170).
        Assert.Equal(2, o.Field250);
        var owner = new Node("owner");
        var bone = new Node("Bone") { BoxValue = new EnbAABoxClass { Center = new Vector3(10.5f, 20f, 0f), Extent = new Vector3(5f, 6f, 0f) } };
        owner.Subs.Add(bone);
        o.Owner = owner;
        o.PlaceText();
        Assert.Equal(1, o.Field250);
        Assert.Equal((6, 14, 24, 16), (o.Field430, o.Field434, o.Field438, o.Field43C));
        Assert.Equal(1, bone.RefCount);
        bone.BoxValue.Center = new Vector3(-1000f, 1000f, 0f);
        o.PlaceText();
        Assert.Equal((-320, -320, 240, 240), (o.Field430, o.Field434, o.Field438, o.Field43C));
        owner.Subs.Clear();
        o.PlaceText();
        Assert.Equal(2, o.Field250);
    }

    [Fact]
    public void TheObjectBoxIsTheMeasuredTextAtTheDisplayScaleAlignedByTheStyle()
    {
        var o = _text.Element();
        o.DisplayWidth = 800;
        o.DisplayHeight = 600;
        o.Field424 = 100;
        o.Field42C = 20;
        var box = default(EnbAABoxClass);
        o.GetObjectBox(ref box);
        // The reset style: +0x30 = 3 (x = w), +0x2C = 1 (y = -h).
        Assert.Equal(new Vector3(40f, -8f, 0f), box.Center);
        Assert.Equal(new Vector3(40f, 8f, 0f), box.Extent);
        o.Style.Dword30 = 4;
        o.Style.Dword2C = 2;
        o.GetObjectBox(ref box);
        Assert.Equal(new Vector3(-40f, 8f, 0f), box.Center);
        o.Style.Dword30 = 0;
        o.Style.Dword2C = 0;
        o.GetObjectBox(ref box);
        Assert.Equal(Vector3.Zero, box.Center);
        var sphere = default(EnbSphereClass);
        o.GetObjectSphere(ref sphere);
        Assert.Equal(40f, sphere.Radius);
        o.Field42C = 200;
        o.GetObjectSphere(ref sphere);
        Assert.Equal(80f, sphere.Radius);
    }

    [Fact]
    public void SetTransformKeepsTheTranslationAndClearsTheLayoutByteOnlyWhenItMoves()
    {
        var o = _text.Element();
        o.Byte4C5 = 7;
        var m = new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f };
        o.SetTransform(in m);
        Assert.Equal(1, o.Byte4E5);
        Assert.Equal(7, o.Byte4C5);
        m.M14 = 1f;
        m.M24 = 2f;
        m.M34 = 3f;
        o.SetTransform(in m);
        Assert.Equal(0, o.Byte4C5);
        Assert.Equal((1f, 2f, 3f), (o.Field4D0, o.Field4D4, o.Field4D8));
        // An unordered compare counts as the same.
        o.Byte4C5 = 7;
        m.M14 = float.NaN;
        o.SetTransform(in m);
        Assert.Equal(7, o.Byte4C5);
        o.SetPosition(new Vector3(5f, 6f, 7f));
        Assert.Equal(0, o.Byte4C5);
    }

    [Fact]
    public void TheSmallSlots()
    {
        var o = _text.Element();
        Assert.Equal(0x1000D, o.GetClassId());
        Assert.Equal("FontSys", o.GetName());
        Assert.False(o.IsComplete());
        o.Byte404 = 1;
        Assert.True(o.IsComplete());
        o.SetHidden(true);
        Assert.Equal(0, o.Byte300);
        Assert.Equal((EnbRenderObjBits)0, o.Bits & EnbRenderObjBits.NotHidden);
        o.SetHidden(false);
        Assert.Equal(1, o.Byte300);
        Assert.Equal(EnbRenderObjBits.NotHidden, o.Bits & EnbRenderObjBits.NotHidden);
    }

    [Fact]
    public void SetContainerTakesOneLevelInFrontOfTheLowestSiblingLevel()
    {
        var o = _text.Element();
        var container = new Node("c");
        var a = new Node("a");
        a.SetStaticSortLevel(3);
        var b = new Node("b");
        b.SetStaticSortLevel(2);
        var text = new Node("t", 0x1000D);
        text.SetStaticSortLevel(1);
        container.Subs.AddRange([a, text, b]);
        o.SetContainer(container);
        Assert.Equal(1, o.GetStaticSortLevel());
        Assert.Equal((EnbMeshModelBits)0, o.Model!.Bits & (EnbMeshModelBits)0x10);
        Assert.Same(container, o.GetContainer());
        Assert.Equal((1, 1, 1), (a.RefCount, b.RefCount, text.RefCount));
        b.SetStaticSortLevel(1);
        o.SetContainer(container);
        Assert.Equal(1, o.GetStaticSortLevel());
        container.SetStaticSortLevel(5);
        container.Subs.Clear();
        o.SetContainer(container);
        Assert.Equal(4, o.GetStaticSortLevel());
        o.SetContainer(null);
        Assert.Equal(0, o.GetStaticSortLevel());
        Assert.Equal((EnbMeshModelBits)0x10, o.Model!.Bits & (EnbMeshModelBits)0x10);
        Assert.Null(o.GetContainer());
    }

    [Fact]
    public void TheLastHolderDestroyedReleasesTheSharedSurface()
    {
        EnbFontTextTexture.HoldersMade = 0;
        var a = new EnbFontTextTexture();
        var b = new EnbFontTextTexture();
        a.Build(_font, Z("!"), 0);
        Assert.Equal(2, _font.RefCount);
        a.Destroy();
        Assert.Null(a.Texture);
        Assert.Null(a.Font);
        Assert.Equal(1, _font.RefCount);
        Assert.False(EnbFontTextTexture.SharedSurface.IsNull);
        b.Destroy();
        Assert.Equal(0, EnbFontTextTexture.HoldersMade);
        Assert.True(EnbFontTextTexture.SharedSurface.IsNull);
    }
}
