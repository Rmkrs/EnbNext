using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The mouse on the screen (smouse.cpp, mousetbl.cpp) and what it drags (drag_mouse.cpp, drag_slot_data.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbInterfaceMouseTests : IDisposable
{
    private sealed class View : EnbClientView;

    private sealed class Pointer : EnbMouseHandler
    {
        public float X = 0.5f, Y = 0.5f;
        public override void GetPosition(out float x, out float y) => (x, y) = (X, Y);
    }

    private sealed class Client : IEnbInterfaceClient
    {
        public EnbInterfaceMouse? Mouse;
        public EnbView? Shown;
        public IEnbInterfaceClient? GetSClient() => this;
        public EnbClientGameObject? GetPlayerObject() => null;
        public bool IsStateCurrent() => true;
        public uint FrameTime10BC => 0;
        public bool IsOutside117C => true;
        public IEnbInterfaceMouse Mouse1274 => Mouse!;
        public EnbView? View1350 => Shown;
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

    private readonly EnbRetailReport.DiagnosticQueue? _reportBefore = EnbRetailReport.DiagnosticManager;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundBefore = EnbRslSoundSystem.LoadAudioResource;
    private readonly List<int> _lines = [];
    private readonly List<string> _sounds = [];
    private readonly EnbInterfaceTextTestSetup _setup = new();
    private readonly Pointer _pointer = new();
    private readonly Client _client = new();
    private readonly View _view;
    private readonly EnbInterfaceMouse _mouse;

    public EnbInterfaceMouseTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbRslSoundSystem.LoadAudioResource = (name, mode) =>
        {
            _sounds.Add(System.Text.Encoding.Latin1.GetString(name) + " " + mode);
            return null;
        };
        EnbInputHandlers.Mouse = _pointer;
        _view = new View { Client4C = _client };
        _view.InitializeClientViewRenderResources();
        EnbMousePictures.Acquire();
        _mouse = _client.Mouse = new EnbInterfaceMouse(_client);
        _client.Shown = _view;
        _lines.Clear(); // the view has no dynawin.ini for its tooltip
    }

    public void Dispose()
    {
        _mouse.Destroy();
        EnbMousePictures.Release();
        Assert.Equal(0, EnbMousePictures.Users);
        _view.ReleaseClientViewRenderResources();
        _setup.Dispose();
        EnbRslSoundSystem.LoadAudioResource = _soundBefore;
        EnbRetailReport.DiagnosticManager = _reportBefore;
    }

    // 00976FE0 puts it at twice x and minus twice y.
    private static Vector3 PlaceOf(EnbScreenSpriteRenderObj sprite) => new(sprite.Transform.M14 * 0.5f, sprite.Transform.M24 / (-2f * sprite.Aspect), sprite.Transform.M34);

    [Fact]
    public void ThePictureIsWhereTheMouseIs()
    {
        Assert.Equal((-1, new Vector2(-1f, -1f), Vector2.Zero, null), (_mouse.Picture0C, _mouse.Place14, _mouse.Size1C, _mouse.Sprite04));
        var scene = (IEnbSceneClass)_view.Scene24!;
        Assert.Null(_mouse.SetScene(scene));
        Assert.Equal(-1, _mouse.SetPicture00515120(EnbMousePictures.Arrow));
        var arrow = _mouse.Sprite04!;
        Assert.Equal((1, scene, new Vector3(-1f, -1f, 0f)), (_mouse.Picture0C, arrow.PeekScene(), PlaceOf(arrow)));
        _mouse.Update();
        Assert.Equal((new Vector2(0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0f)), (_mouse.Place14, PlaceOf(arrow)));
        // A way of up to 0.0001 is none, on either side.
        _pointer.X = 0.50005f;
        _pointer.Y = 0.49995f;
        _mouse.Update();
        Assert.Equal(new Vector2(0.5f, 0.5f), _mouse.Place14);
        _pointer.X = 0.5f;
        _pointer.Y = 0.25f;
        _mouse.Update();
        Assert.Equal(new Vector2(0.5f, 0.25f), _mouse.Place14);
        _pointer.X = 0.75f;
        _mouse.Update();
        Assert.Equal(new Vector2(0.75f, 0.25f), _mouse.Place14);
        EnbAllocations.None(200, () =>
        {
            _pointer.X = 1.25f - _pointer.X;
            _mouse.Update();
        });

        Assert.Equal(1, _mouse.SetPicture00515120(EnbMousePictures.Arrow));
        Assert.Same(arrow, _mouse.Sprite04);
        // Another one: its point on the mouse's place, and as the old one was turned.
        arrow.SetTransform(new EnbMatrix3D { M11 = 0f, M12 = -1f, M21 = 1f, M22 = 0f, M33 = 1f });
        Assert.Equal(1, _mouse.SetPicture00515120(4));
        var csr = _mouse.Sprite04!;
        Assert.Equal((true, scene), (arrow.Freed, csr.PeekScene()));
        Assert.Equal(new Vector2(0x40 * -0.0015625f, 0x32 * -0.0020833334f), _mouse.Size1C);
        Assert.Equal((new Vector3(0.75f + 0x40 * -0.0015625f, 0.25f + 0x32 * -0.0020833334f, 0f), -1f), (PlaceOf(csr), csr.Transform.M12));

        // Hidden, and there again; without a scene not.
        _mouse.Restore00515400();
        Assert.Same(csr, _mouse.Sprite04);
        _mouse.Hide005153B0();
        Assert.Equal((null, true, true, 4), (_mouse.Sprite04, _mouse.Hidden24, csr.Freed, _mouse.Picture0C));
        _mouse.Hide005153B0();
        _mouse.Update();
        Assert.Same(scene, _mouse.SetScene(null));
        _mouse.Restore00515400();
        Assert.True(_mouse.Hidden24);
        Assert.Null(_mouse.SetScene(scene));
        _mouse.Restore00515400();
        Assert.Equal((false, 4, scene), (_mouse.Hidden24, _mouse.Picture0C, _mouse.Sprite04!.PeekScene()));
        Assert.Same(scene, _mouse.SetScene(null));
        Assert.Null(_mouse.Sprite04.PeekScene());
        _mouse.SetScene(scene);
        Assert.Same(scene, _mouse.Sprite04.PeekScene());
        Assert.Empty(_lines);

        // No picture.
        foreach (int no in (int[])[-1, 0x19, int.MaxValue, int.MinValue]) Assert.Equal(4, _mouse.SetPicture00515120(no));
        Assert.Equal([0x21, 0x21, 0x21, 0x21], _lines);
        Assert.Equal(4, _mouse.Picture0C);
    }

    [Fact]
    public void ThePicturesAreMadeOnceAndGoWithTheLast()
    {
        EnbMousePictures.Acquire();
        Assert.Equal(2, EnbMousePictures.Users);
        Assert.True(EnbMousePictures.TryGet(3, out var texture, out var point));
        Assert.Equal((new Vector2(32f, 32f), "cursor_y.tga"), (point, texture!.Name));
        for (int i = 0; i < EnbMousePictures.Max; i++) Assert.True(EnbMousePictures.TryGet(i, out _, out _));
        int refs = texture.RefCount;
        EnbMousePictures.Acquire();
        Assert.Equal(refs, texture.RefCount);
        EnbMousePictures.Release();
        EnbMousePictures.Release();
        Assert.True(EnbMousePictures.TryGet(3, out var same, out _));
        Assert.Same(texture, same);
        Assert.Equal(refs, texture.RefCount);
        texture.AddRef();
        EnbMousePictures.Release();
        Assert.Equal(refs, texture.RefCount);
        texture.ReleaseRef();
        Assert.False(EnbMousePictures.TryGet(3, out _, out _));
        Assert.Equal([0x21], _lines);
        EnbMousePictures.Acquire();
    }

    [Fact]
    public void AHundredPicturesLeaveNothing()
    {
        _mouse.SetScene(_view.Scene24);
        int blocks = 0;
        for (int i = 0; i < 102; i++)
        {
            _mouse.SetPicture00515120(i % EnbMousePictures.Max);
            _mouse.Update();
            if (i % 7 == 0)
            {
                _mouse.Hide005153B0();
                _mouse.Restore00515400();
            }
            if (i == 26) blocks = EnbMaterialBlocks.LiveOfThread;
        }
        Assert.Equal(blocks, EnbMaterialBlocks.LiveOfThread);

        // The login's own, freed with its picture.
        var other = new EnbInterfaceMouse(null);
        other.SetScene(_view.Scene24);
        other.SetPicture00515120(1);
        var sprite = other.Sprite04!;
        other.Destroy();
        Assert.Equal((true, null, null), (sprite.Freed, sprite.PeekScene(), other.Sprite04));
        Assert.Empty(_lines);
    }

    // ---- what is dragged ----

    private sealed class Drag(IEnbInterfaceMouse? mouse) : EnbMouseDrag(mouse)
    {
        public readonly List<bool> Steps = [];
        public override bool Step(float x, float y)
        {
            Steps.Add(StepHere(x, y));
            return Steps[^1];
        }
    }

    private void MoveTo(float x, float y)
    {
        (_pointer.X, _pointer.Y) = (x, y);
        _mouse.Update();
    }

    [Fact]
    public void AThingMovesWhenTheMouseHasComeFarEnough()
    {
        _mouse.SetScene(_view.Scene24);
        _mouse.SetPicture00515120(1);
        MoveTo(0.5f, 0.5f);
        var drag = new Drag(_mouse);
        Assert.False(drag.Cancel());
        drag.StopIfActive();
        drag.Begin();
        Assert.Equal((EnbMouseDrag.Pressed, new Vector2(0.5f, 0.5f), drag), (drag.State10, drag.Start08, _mouse.Drag2C));
        MoveTo(0.52f, 0.52f); // 0.0008
        Assert.Equal((EnbMouseDrag.Pressed, false), (drag.State10, _mouse.Hidden24));
        MoveTo(0.5f, 0.531f); // 0.00096
        Assert.Equal((EnbMouseDrag.Moves, false), (drag.State10, _mouse.Hidden24));
        MoveTo(0.5f, 0.5f);
        Assert.True(_mouse.Hidden24);
        Assert.Equal([false, true, false], drag.Steps);
        Assert.True(drag.Drop());
        Assert.Equal((EnbMouseDrag.Dropped, false, drag), (drag.State10, _mouse.Hidden24, _mouse.Drag2C));
        Assert.True(drag.Cancel());
        Assert.Equal((EnbMouseDrag.Inactive, null), (drag.State10, _mouse.Drag2C));
        Assert.Empty(_lines);

        // One that does not move is no drag.
        drag.Begin();
        Assert.False(drag.Drop());
        Assert.Equal((EnbMouseDrag.Inactive, null), (drag.State10, _mouse.Drag2C));
        // Hidden and cancelled: the picture is back. Another scene cancels it as well.
        drag.Begin();
        MoveTo(0.9f, 0.5f);
        MoveTo(0.9f, 0.5f);
        Assert.True(_mouse.Hidden24);
        Assert.True(drag.Cancel());
        Assert.False(_mouse.Hidden24);
        drag.Begin();
        _mouse.SetScene(null);
        Assert.Equal((EnbMouseDrag.Inactive, null), (drag.State10, _mouse.Drag2C));
        Assert.Empty(_lines);

        // Another one lets the first go.
        var other = new Drag(_mouse);
        drag.Begin();
        other.Begin();
        Assert.Equal((EnbMouseDrag.Inactive, EnbMouseDrag.Pressed, other), (drag.State10, other.State10, _mouse.Drag2C));
        Assert.False(_mouse.EndDrag(drag));
        Assert.False(_mouse.EndDrag(null));
        Assert.False(_mouse.StartDrag(null));
        Assert.Equal([0x10D, 0x116, 0x10B], _lines);
        _lines.Clear();
        other.Begin(); // twice
        Assert.Equal([0x3A, 0x10D], _lines);
        _lines.Clear();
        Assert.Equal((EnbMouseDrag.Inactive, other), (other.State10, _mouse.Drag2C)); // as in retail: it let itself go
        Assert.False(other.Drop());
        Assert.Equal([0x5D], _lines);
        Assert.True(_mouse.EndDrag(other));
        other.Destroy();
        Assert.Null(other.Mouse04);
        _lines.Clear();
        var none = new Drag(null);
        Assert.Equal([0x2D], _lines);
        none.Begin();
        none.Step(1f, 1f);
        none.Step(1f, 1f);
        Assert.True(none.Drop());
        Assert.True(none.Cancel());
        Assert.Equal([0x2D], _lines);
        // No number is far enough.
        none.Begin();
        Assert.True(none.Step(float.NaN, 0f));
    }

    private sealed class Render(List<string> log) : IEnbSlotRender
    {
        public int Refs = 1, Slots;
        public Vector3 At;
        public Func<object?>? Layer;
        public IEnbSlotData? Data08 => null;
        public EnbRenderObjClass? Object0C => null;
        public int Slot20 => Slots;
        public byte* GetTooltip(ref EnbHeapString text) => null;
        public void Step(bool anew) { }
        public bool GetColour(ref Vector3 colour) => false;
        public void OnPress() { }
        public void SetSlot(int slot) => Slots = slot;
        public void Slot30(uint value) => log.Add("kind " + value);
        public void DropObject10() => log.Add("drop");
        public void AddToScene(IEnbSceneClass scene) => log.Add("into " + (Layer!() is null ? "none" : "the top"));
        public void RemoveFromScene() => log.Add("out");
        public void SetPosition(Vector3 place) => At = place;
        public void AddRef() => Refs++;
        public void ReleaseRef() => Refs--;
    }

    [Fact]
    public void WhatIsInASlotGoesWithTheMouse()
    {
        _mouse.SetScene(_view.Scene24);
        _mouse.SetPicture00515120(1);
        MoveTo(0.5f, 0.5f);
        List<string> log = [];
        var list = _view.GetSortList()!;
        var render = new Render(log) { Layer = () => list.Current == list.BaseLayer ? list.Current : null };
        var drag = new EnbSlotDrag(_client, render);
        Assert.Equal(["kind 6", "drop"], log);
        Assert.Equal(2, render.Refs);
        drag.Begin(7, 3, true);
        Assert.Equal((7, 7, 3, true, drag), (render.Slots, drag.GetSlot(), drag.Count1C, drag.Flag20, _mouse.Drag2C));
        MoveTo(0.51f, 0.5f);
        Assert.Equal(default, render.At);
        MoveTo(0.75f, 0.25f);
        Assert.Equal((new Vector3(160f, 120f, -1f), 3), (render.At, log.Count));
        Assert.Equal("into the top", log[2]);
        Assert.Equal(["SR_ziprollover02.wav 2"], _sounds);
        MoveTo(0f, 1f);
        Assert.Equal((new Vector3(-320f, -240f, -1f), 3, true), (render.At, log.Count, _mouse.Hidden24));
        float x = 0f;
        EnbAllocations.None(200, () => MoveTo(x += 0.001f, 0.5f));
        Assert.True(drag.Drop());
        Assert.Equal("TextClick02.wav 2", _sounds[^1]);
        Assert.True(drag.Cancel());
        Assert.Equal(("out", -1, 2), (log[^1], render.Slots, _sounds.Count));
        Assert.False(drag.Cancel());
        drag.Begin(1, 0, false);
        Assert.False(drag.Drop()); // it did not move: no sound
        Assert.Equal((2, 5), (_sounds.Count, log.Count));
        Assert.Empty(_lines);

        // No view: said once, and it goes on.
        _client.Shown = null;
        drag.Begin(1, 0, false);
        MoveTo(0.9f, 0.9f);
        Assert.Equal([0x71], _lines);
        drag.Cancel();
        drag.Begin();
        Assert.Equal([0x71, 0x2C], _lines);
        drag.Destroy();
        Assert.Equal((1, null), (render.Refs, drag.Mouse04));
        _lines.Clear();

        var empty = new EnbSlotDrag(_client, null);
        empty.Begin(1, 1, false);
        Assert.Equal(-1, empty.GetSlot());
        empty.Step(0.5f, 0.5f);
        Assert.True(empty.Cancel());
        Assert.Equal([0x40, 0x9B, 0xD2, 0x63, 0xC4], _lines);
    }
}
