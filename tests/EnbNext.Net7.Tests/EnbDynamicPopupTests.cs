using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The parts of a dynamic window (texts, pictures, switches) and the popup window (ui_dynamicwindow.cpp) that shows them.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbDynamicPopupTests : IDisposable
{
    private const string Ini = "[STANDARD_BLANK_WINDOW]\r\nMinX=10\r\nMinY=20\r\nMaxX=400\r\nMaxY=300\r\nBorderX=4\r\nBorderY=3\r\nMeshFile=frame\r\nAnimX=wide\r\nAnimY=high\r\n"
        + "[TOOLTIPS]\r\nUse=STANDARD_BLANK_WINDOW\r\n[OTHER]\r\nUse=STANDARD_BLANK_WINDOW\r\nBorderX=14\r\n";

    private sealed class View : EnbClientView;

    private sealed class Mouse : IEnbInterfaceMouse
    {
        public void Restore00515400() { }
        public void Hide005153B0() { }
        public int SetPicture00515120(int picture) => 0;
        public Vector2 Place14 => new(0.5f, 0.5f);
        public Vector2 Size1C => default;
    }

    private sealed class Client : IEnbInterfaceClient
    {
        private readonly Mouse _pointer = new();
        public IEnbInterfaceClient? GetSClient() => this;
        public EnbClientGameObject? GetPlayerObject() => null;
        public bool IsStateCurrent() => true;
        public uint FrameTime10BC => 0;
        public bool IsOutside117C => true;
        public IEnbInterfaceMouse Mouse1274 => _pointer;
        public IEnbChatPanel? ChatPanel127C => null;
        public EnbClientBridge? Bridge128C => null;
        public IEnbInterfaceCamera Camera12A8 => null!;
        public void SetCameraTurned(uint time12B0, int field12B4) { }
        public long AvatarId12E8 => 0;
        public EnbClientGameObject? GetMainViewTarget() => null;
        public bool IsHeld1368 => false;
        public void AddChatMessage(int kind, byte* text, bool plain) { }
        public Net7.Retail.EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
    }

    /// <summary>The model of a frame.</summary>
    private sealed class Frame : EnbRenderObjClass
    {
        public int Shown;
        public Vector3 At => new(Transform.M14, Transform.M24, Transform.M34);
        public override void GetObjectBox(ref EnbAABoxClass box) => (box.Center, box.Extent) = (default, new Vector3(1f, 1f, 0f));
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
        public override void SetAnimation(EnbHAnimComboClass? combo) => Shown++;
    }

    private sealed class Clip(string name) : EnbHAnimClass
    {
        public override string GetName() => name;
        public override int Load(EnbChunkLoadClass loader) => 0;
        public override int GetNumFrames() => 10;
        public override float GetFrameRate() => 30f;
        public override Vector3 GetTranslation(int pivot, float frame) => default;
        public override Quaternion GetOrientation(int pivot, float frame) => default;
        public override EnbMatrix3D GetTransform(int pivot, float frame) => new();
        public override bool GetVisibility(int pivot, float frame) => true;
        public override int GetNumPivots() => 1;
        public override bool IsNodeMotionPresent(int pivot) => false;
    }

    private sealed class Assets : EnbW3DAssetManager
    {
        public Frame? Made;
        public override EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> name) => name is "frame" ? Made = new Frame() : null;
        public override EnbHAnimClass? GetHAnim(ReadOnlySpan<char> name) => new Clip(name.ToString());
    }

    private sealed class Parent : IEnbDynamicParent
    {
        public int Changes;
        public void OnChildChanged(EnbDynamicElement child) => Changes++;
        public void Clear(bool deep) { }
        public bool Remove(EnbDynamicElement? child) => false;
    }

    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _filesBefore = EnbClientGameObject.Files;
    private readonly (uint, uint) _connected = (EnbSignalMap.Interface.Count, EnbSignalMap.Game.Count);
    private readonly List<int> _lines = [];
    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly Assets _assets;
    private readonly View _view;
    private uint _now = 5000;

    public EnbDynamicPopupTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbClientGameObject.Files = new EnbIniTestDocs.TextFiles(Ini);
        EnbDynamicBackgroundData.Forget();
        _setup.Files.AddBytes("other.tga", EnbInterfaceTextTestSetup.Tga(64, 64, (_, _) => true));
        EnbW3DAssetManager.Instance = _assets = new Assets { Dx8 = _setup.Dx8, FileFactory = _setup.Files };
        EnbTimerOrigin.Reset(() => _now);
        EnbTimerOrigin.GetMilliseconds();
        var font = _setup.Font;
        font.PixelWidth.AsSpan().Fill(6);
        font.Spacing = font.BaseSpacing = 0;
        font.PixelHeight = 10;
        font.Scale = 1f;
        (font.DisplayWidth, font.DisplayHeight) = (640f, 480f);
        _view = new View { Client4C = new Client() };
        _view.InitializeClientViewRenderResources();
        _lines.Clear();
    }

    public void Dispose()
    {
        _view.ReleaseClientViewRenderResources();
        EnbTimerOrigin.Reset();
        EnbClientGameObject.Files = _filesBefore;
        EnbDynamicBackgroundData.Forget();
        _setup.Dispose();
        EnbRetailReport.DiagnosticManager = _reportBefore;
        Assert.Equal(_connected, (EnbSignalMap.Interface.Count, EnbSignalMap.Game.Count));
    }

    private static string TextOf(EnbDynamicText? text) => Encoding.Latin1.GetString(text!.Text4C!.Text.Text);
    private static Vector3 CentreOf(EnbDynamicElement element)
    {
        element.GetBox30(out var box);
        return box.Center;
    }

    // ---- texts ----

    [Fact]
    public void ALineOfText()
    {
        var line = EnbDynamicText.Make("Nope\0"u8, "ab\0"u8, EnbDynamicElement.Left | EnbDynamicElement.Top)!;
        var element = line.Text4C!;
        Assert.Equal((2, element, "ab"), (element.RefCount, line.RenderObject08, TextOf(line)));
        // 10 pixels high on a display of 600 lines are 8 of 480.
        Assert.Equal(new Vector2(12f * (640f / 800f), 10f * (480f / 600f)), element.GetCharacterSize());
        element.FontScale = 2f;
        Assert.Equal(new Vector2(12f * (640f / 800f) * 2f, 16f), element.GetCharacterSize());
        element.FontScale = 1f;
        var parent = new Parent();
        line.SetParent(parent);
        float wide = line.GetSize().X;
        line.SetText("abcd\0"u8);
        Assert.Equal((2, "abcd", true), (parent.Changes, TextOf(line), line.GetSize().X > wide));
        line.ReleaseRef();
        Assert.True(element.Freed);
        Assert.Empty(_lines);
        Assert.Null(EnbDynamicText.Make("\0"u8, "ab\0"u8, 0));
        Assert.Equal([0x19], _lines);
    }

    [Fact]
    public void ManyLinesAreCutToTheirRoom()
    {
        var lines = EnbDynamicLines.Make("Nope\0"u8, new Vector2(60f, 0f), EnbDynamicElement.Left | EnbDynamicElement.Top)!;
        var parent = new Parent();
        lines.SetParent(parent);
        lines.SetText("aaaa bbbb cccc\0"u8);
        Assert.Equal((0, new Vector2(60f, 0f), 1), (lines.LineCount, lines.GetSize(), parent.Changes)); // no room yet
        lines.SetSortLevel(3);
        // Ten characters of 6 in 60. Two lines are 16 high, so it asks for that; they are there twice until it is placed again.
        lines.Place(new Vector2(100f, 50f), new Vector2(60f, 0f));
        Assert.Equal((4, new Vector2(60f, 16f), new Vector2(60f, 16f), false), (lines.LineCount, lines.GetSize(), lines.GetGivenSize(), lines.IsChanged()));
        Assert.True(parent.Changes > 1);
        lines.AddToScene(_view.Scene24);
        lines.Place(new Vector2(100f, 50f), new Vector2(60f, 16f));
        Assert.Equal((2, "aaaa bbbb", "cccc", 3, 3), (lines.LineCount, TextOf(lines.Line(0)), TextOf(lines.Line(1)), lines.GetSortLevel(), lines.Line(1)!.GetSortLevel()));
        Assert.Equal((new Vector2(60f, 8f), new Vector2(60f, 8f)), (lines.Line(0)!.GetGivenSize(), lines.Line(1)!.GetGivenSize()));
        Assert.Equal((new Vector3(130f, 46f, 0f), new Vector3(130f, 38f, 0f), new Vector3(130f, 42f, 0f)), (CentreOf(lines.Line(0)!), CentreOf(lines.Line(1)!), CentreOf(lines)));
        lines.MoveTo(new Vector2(5f, -7f));
        Assert.Equal((new Vector3(135f, 39f, 0f), new Vector3(135f, 31f, 0f), new Vector3(135f, 35f, 0f)), (CentreOf(lines.Line(0)!), CentreOf(lines.Line(1)!), CentreOf(lines)));
        // A place given later keeps the way.
        lines.Place(new Vector2(100f, 50f), new Vector2(60f, 16f));
        Assert.Equal(new Vector3(135f, 31f, 0f), CentreOf(lines.Line(1)!));
        var second = lines.Line(1)!.Text4C!;
        Assert.Equal((_view.Scene24, _view.Scene24), (lines.GetScene(), second.PeekScene()));
        lines.RemoveFromScene();
        Assert.Equal((null, null), (lines.GetScene(), second.PeekScene()));

        // Another text in the room it has; a room that is high enough stays.
        int before = parent.Changes;
        second.AddRef();
        lines.SetText("dd\0"u8);
        Assert.Equal((1, "dd", new Vector2(60f, 16f), true, 1), (lines.LineCount, TextOf(lines.Line(0)), lines.GetSize(), lines.IsChanged(), second.RefCount));
        Assert.True(parent.Changes > before);
        second.ReleaseRef();
        lines.SetText("\0"u8);
        before = parent.Changes;
        lines.SetText("\0"u8);
        Assert.Equal(before + 1, parent.Changes); // itself: there is no line, before or after, to say it
        lines.AddToScene(_view.Scene24);
        lines.MoveTo(default);
        Assert.Equal((0, (int)EnbDynamicElement.Left), (lines.LineCount, lines.Has(EnbDynamicElement.Left) ? 0x10 : 0));
        Assert.Empty(_lines);
        lines.Clear(true);
        Assert.False(lines.Remove(null));
        lines.SetParent(parent);
        lines.ClearParent();
        lines.ClearParent();
        Assert.Equal([0x112, 0x11B, 0xBE, 0xC7], _lines);
        lines.ReleaseRef();

        _lines.Clear();
        Assert.Null(EnbDynamicLines.Make("\0"u8, default, 0));
        _setup.Font.PixelHeight = 0;
        var flat = EnbDynamicLines.Make("Nope\0"u8, new Vector2(60f, 0f), 0)!;
        flat.SetText("a\0"u8);
        flat.Place(default, new Vector2(60f, 20f));
        Assert.Equal([0x1E, 0x74, 0x40, 0x147, 0x9B], _lines); // 0x74: "fh <= 0", the texture of its text (006D8DC0)
        Assert.Equal(0, flat.LineCount);
        flat.ReleaseRef();
    }

    // ---- pictures ----

    [Fact]
    public void APictureIsAsLargeAsItIsAskedFor()
    {
        var icon = EnbDynamicIcon.Make("strip.tga", new Vector2(32f, 16f), 0)!;
        var robj = icon.RenderObject08!;
        Assert.Equal((new Vector2(32f, 16f), 1), (icon.GetSize(), robj.RefCount));
        robj.SetPosition(new Vector3(7f, 8f, 0f));
        robj.AddRef();
        icon.SetTexture(EnbW3DAssetManager.Instance!.GetTexture("other.tga", 0, 0, true));
        var other = icon.RenderObject08!;
        Assert.Equal((1, 1, new Vector2(32f, 16f), 7f, 8f), (robj.RefCount, other.RefCount, icon.GetSize(), other.Transform.M14, other.Transform.M24));
        robj.ReleaseRef();
        icon.ReleaseRef();
        Assert.True(other.Freed);
        Assert.Empty(_lines);
        Assert.Null(EnbDynamicIcon.Make("", new Vector2(1f, 1f), 0));
        foreach (var size in (Vector2[])[new(0f, 1f), new(1f, 0f), new(-1f, 1f), new(float.NaN, 1f)]) Assert.Null(EnbDynamicIcon.Make("strip.tga", size, 0));
        Assert.Equal([0x1C, 0x1D, 0x1D, 0x1D, 0x1D], _lines);
    }

    // ---- the window and its switches ----

    private EnbPopupWindow Popup(string name = "") => new(_view.Client4C, Encoding.Latin1.GetBytes(name + "\0"), 9);

    private static void Free(EnbPopupWindow window)
    {
        window.SetView(null, false);
        window.Release();
    }

    private static readonly string[] s_pictures = ["strip.tga", "other.tga", "strip.tga"];

    private static readonly EnbSignalHandler<EnbToggleEvent> s_onToggle = static (object target, ref EnbToggleEvent e, nuint key, object? sender) => ((List<int>)target).Add(e.State00);
    private static readonly EnbSignalHandler<EnbCollectionGadgetEvent> s_onUsed = static (object target, ref EnbCollectionGadgetEvent e, nuint key, object? sender) => ((List<int>)target).Add(e.Id00);

    [Fact]
    public void ASwitchGoesFromPictureToPicture()
    {
        var window = Popup();
        IEnbGadgetCollection collection = window;
        var toggle = EnbDynamicToggle.Make(s_pictures, new Vector2(20f, 10f), collection, 0)!;
        List<int> states = [], used = [];
        EnbSignalMap.Game.Connect(toggle.Key, states, s_onToggle);
        EnbSignalMap.Game.Connect(collection.CollectionKey, used, s_onUsed);
        Assert.Equal((0, 1, collection.BackGadget!.Sort0C - 2, new Vector2(20f, 10f)), (toggle.State58, window.PartGadgets, toggle.Gadget6C!.Sort0C, toggle.GetSize()));
        var first = toggle.RenderObject08;
        Assert.False(window.OnAction(0x457));
        Assert.Equal((1, false), (toggle.State58, first == toggle.RenderObject08));
        Assert.False(window.OnAction(0x458)); // another one's
        window.OnAction(0x457);
        window.OnAction(0x457);
        Assert.Equal((0, first), (toggle.State58, toggle.RenderObject08));
        Assert.Equal([1, 2, 0], states);
        Assert.Equal([0x457, 0x458, 0x457, 0x457], used);
        toggle.SetState(2);
        Assert.Equal((2, 3), (toggle.State58, states.Count));
        Assert.Empty(_lines);
        toggle.SetState(3);
        toggle.SetState(-1);
        Assert.Equal((2, 0x458), (toggle.State58, collection.NewId()));
        Assert.Equal([0x69, 0x69], _lines);
        _lines.Clear();
        EnbSignalMap.Game.Disconnect(toggle.Key, states, s_onToggle);
        EnbSignalMap.Game.Disconnect(collection.CollectionKey, used, s_onUsed);

        // Freed before its window: its gadget goes with it.
        toggle.ReleaseRef();
        Assert.Equal((0, 1), (window.PartGadgets, window.Gadgets64.Count));
        Assert.Null(EnbDynamicToggle.Make(s_pictures, default, collection, 0));
        Assert.Null(EnbDynamicToggle.Make(["strip.tga", ""], new Vector2(1f, 1f), collection, 0));
        Assert.Null(EnbDynamicToggle.Make([], new Vector2(1f, 1f), collection, 0));
        Assert.Equal([0x22, 0x28, 0x30], _lines);
        Free(window);
    }

    /// <summary>The second and the third taken out, each alone, then the window with the first still in it.</summary>
    [Fact]
    public void OneSwitchTakesOnlyItsOwnGadgetAlong()
    {
        var window = Popup();
        var switches = new EnbDynamicToggle[3];
        var gadgets = new EnbDynamicAreaGadget[3];
        for (int i = 0; i < 3; i++)
        {
            switches[i] = EnbDynamicToggle.Make(s_pictures, new Vector2(20f, 10f), window, 0)!;
            gadgets[i] = switches[i].Gadget6C!;
            window.Add(switches[i], -1);
        }
        Assert.Equal((3, 4), (window.PartGadgets, window.Gadgets64.Count));
        bool Gone(int i) => (gadgets[i].Flags2C & 0x200) != 0;
        window.Remove(switches[1]);
        switches[1].ReleaseRef();
        Assert.Equal((2, 3, false, true, false), (window.PartGadgets, window.Gadgets64.Count, Gone(0), Gone(1), Gone(2)));
        window.Remove(switches[2]);
        switches[2].ReleaseRef();
        Assert.Equal((1, 2, false, true), (window.PartGadgets, window.Gadgets64.Count, Gone(0), Gone(2)));
        window.OnAction(0x457);
        Assert.Equal(1, switches[0].State58);
        // Its gadget goes with the window, and once only.
        int destroyed = 0;
        EnbSignalHandler<EnbDestroyGadgetEvent> onDestroy = (object target, ref EnbDestroyGadgetEvent e, nuint key, object? sender) => destroyed++;
        EnbSignalMap.Interface.Connect(gadgets[0].SignalKey, _view, onDestroy);
        nuint signal = gadgets[0].SignalKey;
        switches[0].ReleaseRef();
        Assert.False(Gone(0));
        Free(window);
        Assert.Equal((true, 1), (Gone(0), destroyed));
        EnbSignalMap.Interface.Disconnect(signal, _view, onDestroy);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ItOpensAsLargeAsItsPartsAndClosesByItself()
    {
        var window = Popup();
        var frame = _assets.Made!;
        window.AddText("Nope\0"u8, -1, EnbDynamicElement.Left, "abc\0"u8);
        window.AddText("Nope\0"u8, 1, EnbDynamicElement.Left, "abcdef\0"u8);
        Assert.Equal((2, 9), (window.Window88.RowCount, window.Window88.GetSortLevel()));
        window.Open(); // in no view
        Assert.False(window.Open7C);
        window.SetView(_view, true);
        Assert.Equal((true, _view.GetScene(), window.Window88.GetSize()), (window.Open7C, frame.PeekScene(), window.Window88.GetGivenSize()));
        window.CentreOn(new Vector2(20f, 30f));
        var middle = window.GetMiddle();
        Assert.True(MathF.Abs(middle.X - 20f) < 0.001f && MathF.Abs(middle.Y - 30f) < 0.001f);
        var dx8 = _setup.Dx8;
        (dx8.PreviousTextureClock, dx8.TextureClock) = (1000, 1500);
        var back = window.BackGadget!;
        window.Step();
        window.Step(); // 1000 is not over a second
        Assert.True(window.Open7C);
        back.Flags2C |= 4; // the mouse is on it
        window.Step();
        back.Flags2C &= ~4u;
        window.Step();
        window.Step();
        Assert.True(window.Open7C);
        window.Step();
        Assert.Equal((false, null), (window.Open7C, frame.PeekScene()));
        window.Open(); // counts from 0
        window.Step();
        window.Step();
        Assert.True(window.Open7C);
        window.ClosesA8 = false;
        EnbAllocations.None(200, window.Step);
        window.ClosesA8 = true;
        dx8.TextureClock = dx8.PreviousTextureClock;
        EnbAllocations.None(200, window.Step);
        Assert.True(window.Open7C);

        // A click beside its parts.
        window.ClosesA9 = false;
        Assert.True(window.OnAction(0xFFFFFF));
        Assert.True(window.Open7C);
        window.ClosesA9 = true;
        Assert.True(window.OnAction(0xFFFFFF));
        Assert.False(window.Open7C);
        Assert.Empty(_lines);

        // Gadgets only while it is closed.
        window.Open();
        window.AddGadget(back, 5, 0);
        window.ClearGadgets();
        window.Close();
        window.AddGadget(null, 5, 0);
        window.Remove(null);
        Assert.Equal([0x130, 0x153, 0x132, 0x102], _lines);
        window.Clear(true);
        Assert.Equal(0, window.Window88.RowCount);
        Free(window);
        Assert.True(frame.Freed);
        var other = Popup("OTHER");
        Assert.Equal(14f, other.Window88.Data60.Border18.X);
        other.Release();
    }

    [Fact]
    public void ItIsMovedByItsBackground()
    {
        var window = Popup();
        window.AddText("Nope\0"u8, 0, 0, "abcdef\0"u8);
        var gadget = EnbPopupMoveGadget.Make(window)!;
        Assert.Equal(1000, gadget.Sort0C);
        window.AddGadget(gadget, 0, 1);
        window.SetView(_view, true);
        window.CentreOn(default);
        Assert.Equal((1001, 1000, true, false), (gadget.Sort0C, window.BackGadget!.Sort0C, gadget.HitTest(0.5f, 0.5f), gadget.HitTest(0.9f, 0.9f)));
        var target = gadget.Target60!;
        Assert.Null(target.GetRenderObject());
        target.SetPlace(new Vector3(100f, 50f, 3f));
        var place = target.GetPlace();
        Assert.True(MathF.Abs(place.X - 100f) < 0.001f && MathF.Abs(place.Y - 50f) < 0.001f && place.Z == 0f);
        Assert.True(gadget.HitTest((100f + 320f) / 640f, (240f - 50f) / 480f));
        Assert.Equal(1, target.RefCount);
        window.Close();
        Assert.Equal(0u, gadget.Flags2C & 0x200);
        Free(window);
        Assert.Equal(0x200u, gadget.Flags2C & 0x200); // destroyed with its window
        Assert.Empty(_lines);
    }

    [Fact]
    public void ItsPartsGoWithItAlsoWhenItsInsideIsHeld()
    {
        var window = Popup();
        var inside = window.Window88;
        inside.AddRef();
        var icon = EnbDynamicIcon.Make("strip.tga", new Vector2(8f, 8f), 0)!;
        window.Add(icon, 0);
        Assert.Equal(2, icon.RefCount);
        window.Release();
        Assert.Equal((1, 1), (icon.RefCount, inside.RefCount));
        icon.ReleaseRef();
        inside.ReleaseRef();
        Assert.Empty(_lines);
    }

    [Fact]
    public void AHundredWindowsLeaveNothingBehind()
    {
        (int, int, int, uint, uint, int, int, uint) before = default;
        for (int i = 0; i < 102; i++)
        {
            var window = Popup();
            var lines = EnbDynamicLines.Make("Nope\0"u8, new Vector2(60f, 0f), 0)!;
            lines.SetText("aaaa bbbb cccc\0"u8);
            window.Add(lines, 0);
            lines.ReleaseRef();
            var icon = EnbDynamicIcon.Make("strip.tga", new Vector2(8f, 8f), 0)!;
            window.Add(icon, 1);
            icon.ReleaseRef();
            var toggle = EnbDynamicToggle.Make(s_pictures, new Vector2(8f, 8f), window, 0)!;
            window.Add(toggle, 1);
            toggle.ReleaseRef();
            window.AddText("Nope\0"u8, 2, 0, "x\0"u8);
            window.SetView(_view, true);
            window.CentreOn(default);
            _view.UpdateView();
            window.CentreOn(default);
            window.OnAction(0x457);
            if (i % 2 == 0) window.Close();
            window.SetView(null, false);
            window.Release();
            var now = (EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, EnbBridgeMeshPoolNode.TotalCount, EnbSignalMap.Interface.Count, EnbSignalMap.Game.Count, _view.Dispatcher04.Count, _view.Gadgets2C!.GroupCount, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
            if (i == 1) before = now;
            else if (i > 1) Assert.Equal(before, now);
        }
        Assert.Empty(_lines);
    }
}
