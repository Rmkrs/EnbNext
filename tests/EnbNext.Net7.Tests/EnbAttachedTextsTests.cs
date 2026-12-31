using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The texts that are attached to a window's model by the text styles (fontdatabase.cpp 006CE990, fontmanager.cpp 006D16E0).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAttachedTextsTests : IDisposable
{
    private sealed class Bone : EnbRenderObjClass
    {
        public EnbAABoxClass Room;
        public override ref readonly EnbAABoxClass GetBoundingBox() => ref Room;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    /// <summary>A window's model: its bones by name, and what hangs on them.</summary>
    private sealed class Model(string name) : EnbRenderObjClass
    {
        public readonly Dictionary<string, Bone> Bones = [];
        public readonly List<(EnbRenderObjClass Obj, string Bone)> Parts = [];
        public override string? GetName() => name;
        public override EnbRenderObjClass? GetSubObjectByName(ReadOnlySpan<char> bone)
        {
            if (!Bones.TryGetValue(bone.ToString(), out var found)) return null;
            found.AddRef();
            return found;
        }
        public override void AddSubObjectToBone(EnbRenderObjClass obj, ReadOnlySpan<char> bone)
        {
            Parts.Add((obj, bone.ToString()));
            obj.AddRef();
            obj.SetContainer(this);
        }
        public override int RemoveSubObject(EnbRenderObjClass obj)
        {
            int at = Parts.FindIndex(p => p.Obj == obj);
            if (at < 0) return 0;
            Parts.RemoveAt(at);
            obj.SetContainer(null);
            obj.ReleaseRef();
            return 1;
        }
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];
    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly EnbAttachedTexts _texts;

    public EnbAttachedTextsTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        var font = _setup.Font;
        font.PixelWidth.AsSpan().Fill(6);
        font.Spacing = font.BaseSpacing = 0;
        font.PixelHeight = 12;
        font.Scale = 1f;
        (font.DisplayWidth, font.DisplayHeight) = (640f, 480f);
        _texts = new EnbAttachedTexts();
    }

    public void Dispose()
    {
        _texts.Destroy();
        _setup.Manager.ClearStyles();
        _setup.Dispose();
        EnbRetailReport.DiagnosticManager = _reportBefore;
    }

    // These tests run alone (the collection), so what the retail heap holds is theirs.
    private static uint Used => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;

    private static byte[] Z(string text) => Encoding.Latin1.GetBytes(text + "\0");

    private EnbTextStyle Style(string name, string model, string bone, string text, string key = "")
    {
        var style = new EnbTextStyle();
        style.Name.AssignCString(Z(name));
        style.String04.AssignCString(Z(key));
        style.String08.AssignCString(Z(text));
        style.String0C.AssignCString(Z(model));
        style.String10.AssignCString(Z(bone));
        _setup.Manager.Styles.Set(name, style);
        return style;
    }

    private static string TextOf(EnbInterfaceTextElementRenderObj element) => Encoding.Latin1.GetString(element.Style.String08.Text);

    [Fact]
    public void AModelGetsTheTextsThatNameIt()
    {
        Style("TITLE", "panel", "bone_a", "Hello");
        Style("SUB", "panel", "bone_b", "There", key: "other");
        Style("ELSE", "panel2", "bone_a", "No");
        var model = new Model("panel");
        _texts.Add(model);
        Assert.Equal((1, 2, 2), (_texts.Count, _texts.Peek(model)!.Count, model.Parts.Count));
        var title = _texts.Get("TITLE\0"u8, model);
        var sub = _texts.Get("other\0"u8, model);
        Assert.Equal(("Hello", "There", false), (TextOf(title), TextOf(sub), _texts.Peek(model)!.Lines08));
        Assert.Contains((title, "bone_a"), model.Parts);
        Assert.Contains((sub, "bone_b"), model.Parts);
        Assert.Equal((2, 2), (title.RefCount, sub.RefCount)); // its own and the model's
        Assert.Same(title, _texts.Hold("TITLE\0"u8, model));
        Assert.Equal(3, title.RefCount);
        title.ReleaseRef();
        _texts.SetText("TITLE\0"u8, Z("New"), model, 0);
        Assert.Equal("New", TextOf(title));
        EnbAllocations.None(300, () => _texts.Get("TITLE\0"u8, model));
        Assert.Empty(_lines);
        // Whatever the case of the model's name.
        var other = new Model("PaNeL2");
        _texts.Add(other);
        Assert.Equal((1, "No"), (_texts.Peek(other)!.Count, TextOf(_texts.Get("ELSE\0"u8, other))));
        _texts.Remove(other);

        // What is not there: said, and an element that is on nothing.
        Assert.Same(_texts.None18, _texts.Get("SUB\0"u8, model)); // it has a key of its own
        var stranger = new Model("x");
        Assert.Same(_texts.None18, _texts.Get("TITLE\0"u8, stranger));
        Assert.Same(_texts.None18, _texts.Get("TITLE\0"u8, null));
        Assert.Same(_texts.None18, _texts.Hold("nope\0"u8, model));
        Assert.Same(_texts.None18, _texts.Hold("nope\0"u8, stranger));
        Assert.Equal(3, _texts.None18.RefCount);
        _texts.None18.ReleaseRef();
        _texts.None18.ReleaseRef();
        _texts.SetText("nope\0"u8, Z("x"), model, 0);
        _texts.SetText("TITLE\0"u8, Z("x"), stranger, 0);
        _texts.Get(Z(new string('n', 5000)), model);
        Assert.Equal([0x215, 0x20C, 0x20C, 0x226, 0x226, 0x215, 0x20C, 0x215], _lines);
        _lines.Clear();

        // It goes; a second time and none are nothing.
        _texts.Remove(model);
        Assert.Equal((0, 0, true, true), (_texts.Count, model.Parts.Count, title.Freed, sub.Freed));
        _texts.Remove(model);
        _texts.Remove(null);
        _texts.Add(null);
        // One that is given twice has its texts once.
        _texts.Add(model);
        _texts.Add(model);
        Assert.Equal((1, 2), (_texts.Count, model.Parts.Count));
        Assert.Empty(_lines);
        // One without texts is there, without any.
        _texts.Add(stranger);
        Assert.Equal((2, 0), (_texts.Count, _texts.Peek(stranger)!.Count));
        // Two of one name: the second is said, and stays on the model.
        Style("TWIN", "panel", "bone_c", "Twin", key: "TITLE");
        _texts.Add(model);
        Assert.Equal([0x168], _lines);
        Assert.Equal((2, 3), (_texts.Peek(model)!.Count, model.Parts.Count));
        _texts.Remove(model);
        Assert.Equal(1, Assert.Single(model.Parts).Obj.RefCount);
    }

    [Fact]
    public void ATextOfManyLinesIsCutToItsBone()
    {
        var style = Style("W_TALK", "panel", "box", "0123456789 0123456789 0123456789");
        (style.F44, style.F48, style.F5C, style.F50, style.F54) = (5f, 2f, -1.5f, 0.5f, 0.25f);
        var model = new Model("panel");
        // 200.4 wide from -100.7 to 99.7: whole numbers -100 and 99; less 10 and the width of three points, 18: 171, two words.
        model.Bones["box"] = new Bone { Room = new EnbAABoxClass { Center = new Vector3(-0.5f, 0f, 0f), Extent = new Vector3(100.2f, 12.25f, 0f) } };
        _texts.Add(model);
        var set = _texts.Peek(model)!;
        Assert.Equal((2, true, 1), (set.Count, set.Lines08, model.Bones["box"].RefCount));
        var first = _texts.Get("W_TALK\0"u8, model);
        var second = _texts.Get("W_TALK_1\0"u8, model);
        Assert.Same(first, _texts.Get("W_TALK_0\0"u8, model));
        Assert.Equal(("0123456789 0123456789", "0123456789"), (TextOf(first), TextOf(second)));
        Assert.Equal((500, 750, 2, 2, 1, 2), (first.Field26C, second.Field26C, first.Field45C, second.Field45C, first.Field460, second.Field460));
        // 12 a line, 1.5 lines down each; 36 in all, 20 (20.5) in the bone: 16 more.
        Assert.Equal((-18f, first.Position47C.Y + 16f, second.Position47C.Y + 16f), (second.Position47C.Y - first.Position47C.Y, first.Field454, second.Field454));
        Assert.Equal(second.Position47C, second.Position470);
        Assert.All(model.Parts, part => Assert.Equal("box", part.Bone));
        Assert.Empty(_lines);

        // Larger letters: it is cut anew, one word in each line, and is seen or not as before; and back.
        _setup.Font.PixelWidth.AsSpan().Fill(12);
        set.SetHidden("W_TALK\0"u8, true);
        _texts.FontsChosenAgain();
        Assert.Equal((3, 3, true, true), (set.Count, model.Parts.Count, first.Freed, second.Freed));
        Assert.All(model.Parts, static part => Assert.True(part.Obj.IsHidden()));
        set.SetHidden("W_TALK\0"u8, false);
        _setup.Font.PixelWidth.AsSpan().Fill(6);
        _texts.FontsChosenAgain();
        Assert.Equal((2, 2), (set.Count, model.Parts.Count));
        Assert.All(model.Parts, static part => Assert.False(part.Obj.IsHidden()));
        (first, second) = (_texts.Get("W_TALK\0"u8, model), _texts.Get("W_TALK_1\0"u8, model));
        Assert.Equal(("0123456789 0123456789", "0123456789"), (TextOf(first), TextOf(second)));

        // Another text: other lines, from the style they had.
        set.SetLines("W_TALK\0"u8, Z("One"));
        Assert.Equal((1, 1, true, true), (set.Count, model.Parts.Count, first.Freed, second.Freed));
        var one = _texts.Get("W_TALK\0"u8, model);
        Assert.Equal(("One", 1, -1.5f, 500), (TextOf(one), one.Field45C, one.Style.F5C, one.Field26C));
        // It fits: it cannot be moved.
        Assert.Equal(one.Position47C.Y, one.Field454);
        // None of that name: a style of its own, as in retail. Then there is one.
        set.SetLines("NOPE\0"u8, Z("x"));
        Assert.Equal(2, set.Count);
        Assert.Equal("x", TextOf(_texts.Get("NewStringInfo\0"u8, model)));
        Assert.Empty(_lines);

        // 199 less 55.5 and 18: 125.5, and two words are 126.
        style.F44 = 27.75f;
        _texts.Add(model);
        Assert.Equal(3, _texts.Peek(model)!.Count);
        style.F44 = 27.5f;
        _texts.Add(model);
        Assert.Equal(2, _texts.Peek(model)!.Count);
        // Its own width goes before the bone's; an empty text is a space.
        style.F4C = 100f;
        _texts.Add(model);
        Assert.Equal(3, _texts.Peek(model)!.Count);
        Assert.Equal(first.Position47C.Y + (float)(54f - 0f), _texts.Get("W_TALK_0\0"u8, model).Field454); // no bone is asked: no height
        style.String08.AssignCString("\0"u8);
        _texts.Add(model);
        Assert.Equal((1, " "), (_texts.Peek(model)!.Count, TextOf(_texts.Get("W_TALK\0"u8, model))));
        // Neither: 640.
        style.F4C = 0f;
        style.String08.AssignCString(Z(string.Join(' ', Enumerable.Repeat("0123456789", 12))));
        model.Bones.Clear();
        _texts.Add(model);
        Assert.Equal((2, 98), (_texts.Peek(model)!.Count, TextOf(_texts.Get("W_TALK\0"u8, model)).Length)); // nine words of 11 in 622
        Assert.Empty(_lines);
    }

    [Fact]
    public void AHundredModelsLeaveNothing()
    {
        Style("TITLE", "panel", "a", "Hello");
        Style("W_TALK", "panel", "a", "0123456789 0123456789").F4C = 90f;
        (int, int, uint) before = default;
        for (int i = 0; i < 102; i++)
        {
            var model = new Model("panel");
            _texts.Add(model);
            Assert.Equal(3, model.Parts.Count);
            _texts.Peek(model)!.SetLines("W_TALK\0"u8, Z("0123456789 0123456789 0123456789"));
            _texts.FontsChosenAgain();
            if (i % 2 == 0) _texts.Remove(model);
            else
            {
                _texts.Add(model);
                _texts.Remove(model);
            }
            Assert.Equal((0, 1), (model.Parts.Count, model.RefCount));
            model.ReleaseRef();
            if (i == 1) before = (EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, Used);
        }
        Assert.Equal(before, (EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, Used)); // the styles and the cut texts too
        Assert.Empty(_lines);
        // The end of the client frees what is left.
        var left = new Model("panel");
        _texts.Add(left);
        var none = _texts.None18;
        Assert.Equal(1, none.RefCount);
        _texts.Destroy();
        Assert.Equal(0, none.RefCount);
        Assert.Equal((0, 0, true), (left.Parts.Count, _texts.Count, none.Freed));
    }
}
