using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The pictures of the mouse (mousetbl.cpp 007228C0 and 00723150; the table 00BE7C70): their textures, and the point of each that is the mouse's place. The client and the login make
/// them when they start (00740F60, 007675D0) and count them. The textures are loaded when a picture is shown.</summary>
public static class EnbMousePictures
{
    /// <summary>MCURSOR_MAX.</summary>
    public const int Max = 0x19;
    /// <summary>00B94DD0: mousetbl.cpp.</summary>
    private const uint File = 0x00B94DD0;

    /// <summary>The pictures the code asks for by number: none, the arrow, a talk, a terminal, an exit, the zooms and the hand that drags. 8 to 21 are the arrows of the station.</summary>
    public const int Blank = 0, Arrow = 1, Talk = 5, Terminal = 6, Exit = 7, FirstTurn = 8, ZoomIn = 0x16, ZoomOut = 0x17, HandGrab = 0x18;

    private static readonly (string File, int X, int Y)[] s_files =
    [
        ("arrow_blank.tga", 0, 0), ("arrow.tga", 0, 0), ("cursor_w.tga", 0, 0), ("cursor_y.tga", 0x20, 0x20), ("csr0000.tga", 0x40, 0x32), ("c_talk.tga", 3, 0xF), ("c_terminal.tga", 10, 0),
        ("c_exit.tga", 10, 0), ("arr_bl3.tga", 0, 0x20), ("arr_l3.tga", 0, 0x10), ("arr_tl3.tga", 0, 0x10), ("arr_t3.tga", 0, 0x10), ("arr_tr3.tga", 0, 0x10), ("arr_r3.tga", 0, 0x10),
        ("arr_br3.tga", 0, 0x20), ("arr_bl4.tga", 0, 0x20), ("arr_l4.tga", 0, 0x10), ("arr_tl4.tga", 0, 0x10), ("arr_t4.tga", 0, 0x10), ("arr_tr4.tga", 0, 0x10), ("arr_r4.tga", 0, 0x10),
        ("arr_br4.tga", 0, 0x20), ("c_zoomin.tga", 0, 0), ("c_zoomout.tga", 0, 0), ("c_handgrab.tga", 0, 0),
    ];

    /// <summary>00BE7C70: an entry's block (0xC bytes) is its texture, counted, and two numbers.</summary>
    private static readonly EnbTextureClass?[] s_textures = new EnbTextureClass?[Max];

    /// <summary>00BE7CD4: how many use them.</summary>
    public static int Users { get; private set; }

    /// <summary>007228C0.</summary>
    public static void Acquire()
    {
        if (Users == 0)
            for (int i = 0; i < Max; i++) s_textures[i] = EnbW3DAssetManager.Instance!.GetTexture(s_files[i].File, 1, 0, true);
        Users++;
    }

    /// <summary>00723150.</summary>
    public static void Release()
    {
        if (--Users != 0) return;
        foreach (ref var texture in s_textures.AsSpan())
        {
            texture?.ReleaseRef();
            texture = null;
        }
    }

    /// <summary>A number that is no picture, and one before <see cref="Acquire"/>: retail reads through what is there; here refused and reported ("idx &lt; MCURSOR_MAX" 00B94DB8, line 0x21).</summary>
    internal static bool TryGet(int picture, out EnbTextureClass? texture, out Vector2 point)
    {
        if ((uint)picture < Max && s_textures[picture] is { } found)
        {
            texture = found;
            point = new Vector2(s_files[picture].X, s_files[picture].Y);
            return true;
        }
        EnbRetailReport.ReportFailIfTriggered(0x00B94DB8, File, 0x21);
        texture = null;
        point = default;
        return false;
    }
}

/// <summary>The mouse on the screen (0x30 bytes, no vtable; smouse.cpp 00514FE0..005155A0): its picture in the scene of the view that is shown, and what it drags. The client has one at
/// +0x1274 (00741180), the login another (007675D0). Managed; a new picture is a new sprite, as in retail. Type: +0x30.</summary>
public sealed class EnbInterfaceMouse : IEnbInterfaceMouse
{
    /// <summary>00B76820: smouse.cpp.</summary>
    private const uint File = 0x00B76820;

    private EnbScreenSpriteRenderObj? _sprite04;
    private IEnbSceneClass? _scene08;
    private int _picture0C = -1;
    private Vector2 _place14 = new(-1f, -1f), _point1C;
    private bool _hidden24, _overPage;
    private EnbMouseDrag? _drag2C;

    /// <summary>+0: the client, none for the login's.</summary>
    public readonly IEnbInterfaceClient? Client00;
    /// <summary>+4: the picture, counted.</summary>
    public EnbScreenSpriteRenderObj? Sprite04 => _sprite04;
    EnbRenderObjClass? IEnbInterfaceMouse.Sprite04 => _sprite04;
    /// <summary>+8: the scene it is in, not counted.</summary>
    public IEnbSceneClass? Scene08 => _scene08;
    /// <summary>+0xC, 00515320: which picture; -1 none yet.</summary>
    public int Picture0C => _picture0C;
    /// <summary>+0x24: it is hidden (<see cref="Hide005153B0"/>).</summary>
    public bool Hidden24 => _hidden24;
    /// <summary>+0x2C: what it drags, not counted.</summary>
    public EnbMouseDrag? Drag2C => _drag2C;
    /// <summary>+0x14: its place, 0..1 of the screen; -1 before the first <see cref="Update"/>.</summary>
    public Vector2 Place14 => _place14;
    /// <summary>+0x1C: from its place to the picture's corner.</summary>
    public Vector2 Size1C => _point1C;

    /// <summary>00514FE0(client) (RET 4; raw).</summary>
    public EnbInterfaceMouse(IEnbInterfaceClient? client) => Client00 = client;

    /// <summary>00515030, the destructor (raw).</summary>
    public void Destroy()
    {
        FreeSprite();
        LetGo();
    }

    private void FreeSprite()
    {
        if (_sprite04 is null) return;
        _sprite04.RemoveFromScene();
        _sprite04.ReleaseRef();
        _sprite04 = null;
    }

    private void LetGo()
    {
        _drag2C?.StopIfActive();
        _drag2C = null;
    }

    /// <summary>PresentationControllerSetMode 00515120(picture) (thunk 0040DD23, RET 4; raw): another picture, where the old one was; the number of the old one. The sprite is
    /// PresentationControllerCreateModeObject 00515080's. A number that is no picture: refused, reported (<see cref="EnbMousePictures"/>).</summary>
    public int SetPicture00515120(int picture)
    {
        int before = _picture0C;
        if (picture == before || !EnbMousePictures.TryGet(picture, out var texture, out var point)) return before;
        var transform = EnbMatrix3D.Identity;
        if (_sprite04 is not null)
        {
            _sprite04.ValidateTransform();
            transform = _sprite04.Transform;
            FreeSprite();
        }
        _picture0C = picture;
        _point1C = new Vector2(point.X * -0.0015625f, point.Y * -0.0020833334f);
        _sprite04 = new EnbScreenSpriteRenderObj(texture!, 0f, 0f, false, false, false, false);
        _sprite04.SetTransform(transform);
        PlaceSprite();
        if (_scene08 is not null) _sprite04.AddToScene(_scene08);
        return before;
    }

    private void PlaceSprite() => _sprite04!.SetPosition(new Vector3(_place14.X + _point1C.X, _place14.Y + _point1C.Y, 0f));

    /// <summary>SetBoundSceneObject 00515340(scene) (RET 4; raw): what it drags let go, its picture into that scene; the scene before.</summary>
    public IEnbSceneClass? SetScene(IEnbSceneClass? scene)
    {
        LetGo();
        var before = _scene08;
        _sprite04?.RemoveFromScene();
        _scene08 = scene;
        if (_sprite04 is not null && scene is not null) _sprite04.AddToScene(scene);
        return before;
    }

    /// <summary>ReleasePresentationResourceAndMarkDeferred 005153B0 (raw): no picture until <see cref="Restore00515400"/>.</summary>
    public void Hide005153B0()
    {
        if (_hidden24 || _sprite04 is null) return;
        FreeSprite();
        _hidden24 = true;
    }

    /// <summary>PresentationControllerApplyDeferredMode 00515400 (raw): the picture again, when there is a scene.</summary>
    public void Restore00515400()
    {
        if (!_hidden24 || _scene08 is null) return;
        int picture = _picture0C;
        _picture0C = -1;
        SetPicture00515120(picture);
        _hidden24 = false;
    }

    /// <summary>00515440 (raw), once a frame (00744690): where the mouse is; a way of up to 0.0001 is none.</summary>
    public void Update()
    {
        EnbInputHandlers.GetMousePosition(out float x, out float y);
        if (MathF.Abs(_place14.X - x) > 0.0001f || MathF.Abs(_place14.Y - y) > 0.0001f) _place14 = new Vector2(x, y);
        // Not in retail: over a page of the browser the pointer is the page's, and there is one.
        bool over = IEnbBrowserLinks.Instance?.OverPage == true;
        if (over || _overPage) _sprite04?.SetHidden(over);
        _overPage = over;
        if (_sprite04 is not null) PlaceSprite();
        _drag2C?.Step(_place14.X, _place14.Y);
    }

    /// <summary>00515510(drag) (thunk 0040F380, RET 4; raw): it drags that from now on. None is reported ("!drag" 00B76818, line 0x10B), and that there was one ("DragObject" 00B76808, line 0x10D),
    /// which is let go.</summary>
    public bool StartDrag(EnbMouseDrag? drag)
    {
        if (drag is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76818, File, 0x10B);
            return false;
        }
        if (_drag2C is not null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76808, File, 0x10D);
            LetGo();
        }
        _drag2C = drag;
        return true;
    }

    /// <summary>005155A0(drag) (thunk 004169AF, RET 4; raw): it drags that no more; another one is reported ("DragObject != drag" 00B76850, line 0x116).</summary>
    public bool EndDrag(EnbMouseDrag? drag)
    {
        if (drag is null) return false;
        if (_drag2C != drag)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76850, File, 0x116);
            return false;
        }
        LetGo();
        return true;
    }
}

/// <summary>Something that can be dragged with the mouse (0x14 bytes, vtable 00AFC3D4, 6 slots; drag_mouse.cpp 00684F20..00685190). Made with the window whose things can be dragged. Type:
/// +0x14.</summary>
public abstract class EnbMouseDrag
{
    /// <summary>00B8FC14: drag_mouse.cpp.</summary>
    private const uint File = 0x00B8FC14;

    /// <summary>STATE_INACTIVE, pressed but not moved yet, on its way, dropped.</summary>
    public const int Inactive = 0, Pressed = 1, Moves = 2, Dropped = 3;

    /// <summary>+4: the mouse, not counted.</summary>
    public IEnbInterfaceMouse? Mouse04 { get; private set; }
    /// <summary>+8: where it was pressed.</summary>
    public Vector2 Start08 { get; private set; }
    /// <summary>+0x10.</summary>
    public int State10 { get; private set; }

    /// <summary>00684F20(mouse) (RET 4; raw): without one: asserted ("Mouse" 00B8FC0C, line 0x2D).</summary>
    protected EnbMouseDrag(IEnbInterfaceMouse? mouse)
    {
        Mouse04 = mouse;
        if (mouse is null) EnbRetailReport.ReportAssertionFailure(0x00B8FC0C, File, 0x2D);
    }

    /// <summary>vt+0 00684F70 -&gt; 00684FB0.</summary>
    public virtual void Destroy() => Mouse04 = null;

    /// <summary>vt+4 00684FD0.</summary>
    public virtual void Begin() => BeginHere();

    /// <summary>00684FD0 (raw): pressed; when it is not inactive asserted (00B8FC48, line 0x3A).</summary>
    protected void BeginHere()
    {
        if (State10 != Inactive) EnbRetailReport.ReportAssertionFailure(0x00B8FC48, File, 0x3A);
        State10 = Pressed;
        if (Mouse04 is null) return;
        Mouse04.StartDrag(this);
        Start08 = Mouse04.Place14;
    }

    /// <summary>vt+8 006850E0 (raw): the button let go: dropped here, true; one that did not move is cancelled, false. An inactive one is asserted (00B8FC64, line 0x5D).</summary>
    public virtual bool Drop()
    {
        if (State10 == Inactive) EnbRetailReport.ReportAssertionFailure(0x00B8FC64, File, 0x5D);
        if (State10 == Moves)
        {
            State10 = Dropped;
            Mouse04?.Restore00515400();
            return true;
        }
        Cancel();
        return false;
    }

    /// <summary>vt+0xC 00685150 (raw): it is over; false when it was before.</summary>
    public virtual bool Cancel()
    {
        if (State10 == Inactive) return false;
        State10 = Inactive;
        if (Mouse04 is not null)
        {
            Mouse04.EndDrag(this);
            Mouse04.Restore00515400();
        }
        return true;
    }

    /// <summary>vt+0x10(x, y) (RET 8), once a frame from the mouse (00515440); the base's own is <see cref="StepHere"/>.</summary>
    public abstract bool Step(float x, float y);

    /// <summary>00685060(x, y) (thunk 00418881, RET 8; raw): true once, when it has come far enough from where it was pressed. While it moves the mouse has no picture.</summary>
    protected bool StepHere(float x, float y)
    {
        if (State10 == Pressed)
        {
            float dx = x - Start08.X, dy = y - Start08.Y;
            if (!(GetLeastWay() >= (float)(dx * dx) + (float)(dy * dy)))
            {
                State10 = Moves;
                return true;
            }
        }
        if (State10 == Moves) Mouse04?.Hide005153B0();
        return false;
    }

    /// <summary>vt+0x14 00685040: the square of the way it has to come (00AFC3F0).</summary>
    protected virtual float GetLeastWay() => LeastWay;

    internal const float LeastWay = 0.0009f;

    /// <summary>ReleaseObjectIfActive 00685190 (raw).</summary>
    public void StopIfActive()
    {
        if (State10 != Inactive) Cancel();
    }
}

/// <summary>What is in a slot, dragged with the mouse (0x24 bytes, vtable 00AFC47C; drag_slot_data.cpp 006851B0..00685610): the inventory's one (0062DF90) for each window of slots of one kind; a
/// press on a slot begins it (005A05B0, 0062D360). Counted: its render. Type: base +0x14, +0x24.</summary>
public sealed class EnbSlotDrag : EnbMouseDrag
{
    /// <summary>00B8FC84: drag_slot_data.cpp.</summary>
    private const uint File = 0x00B8FC84;
    private const uint NoRender = 0x00B8D668;

    /// <summary>+0x14: the client.</summary>
    public readonly IEnbInterfaceClient Client14;
    /// <summary>+0x18: what draws it, counted.</summary>
    public IEnbSlotRender? Render18;
    /// <summary>+0x1C and +0x20: what <see cref="Begin(int, int, bool)"/> was given.</summary>
    public int Count1C;
    /// <summary>+0x20.</summary>
    public bool Flag20;

    /// <summary>006851B0(client, render) (RET 8; raw): no render is reported ("!SlotRender" 00B8D668, line 0x40).</summary>
    public EnbSlotDrag(IEnbInterfaceClient client, IEnbSlotRender? render) : base(client.Mouse1274)
    {
        Client14 = client;
        render?.AddRef();
        Render18 = render;
        if (render is null) EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0x40);
        else
        {
            render.Slot30(6);
            render.DropObject10();
        }
    }

    /// <summary>vt+0 006852C0 -&gt; 006852F0 (raw).</summary>
    public override void Destroy()
    {
        Render18?.ReleaseRef();
        Render18 = null;
        base.Destroy();
    }

    /// <summary>vt+4 00685290: not without a slot: asserted ("false" 00B6F5E0, drag_slot_data.h 00B8FCBC, line 0x2C).</summary>
    public override void Begin() => EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, 0x00B8FCBC, 0x2C);

    /// <summary>00685500(slot, count, flag) (RET 0xC; raw): that slot of the list is pressed.</summary>
    public void Begin(int slot, int count, bool flag)
    {
        BeginHere();
        Flag20 = flag;
        Count1C = count;
        if (Render18 is null) EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0x9B);
        else Render18.SetSlot(slot);
    }

    /// <summary>vt+0x10 00685380(x, y) (RET 8; raw): when it begins to move, a sound, and what is in the slot goes into the top layer of the view that is shown (none: reported, "!scene"
    /// 00B7960C, line 0x71); from then on it is where the mouse is.</summary>
    public override bool Step(float x, float y)
    {
        bool begins = StepHere(x, y);
        if (Render18 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0x63);
            return begins;
        }
        if (State10 != Moves) return begins;
        if (begins)
        {
            EnbRslSoundSystem.LoadAudioResource("SR_ziprollover02.wav"u8, 2);
            if (Client14.View1350?.AsUiView()?.GetScene() is not { } scene)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B7960C, File, 0x71);
                return begins;
            }
            var sort = new EnbLocalInterfaceSort(scene, true);
            try
            {
                Render18.AddToScene(scene);
            }
            finally
            {
                sort.Close();
            }
        }
        Render18.SetPosition(new Vector3((float)(x * 640f) - 320f, (float)(y * -480f) + 240f, -1f));
        return begins;
    }

    /// <summary>vt+8 00685570 (raw): with a sound.</summary>
    public override bool Drop()
    {
        if (!base.Drop()) return false;
        EnbRslSoundSystem.LoadAudioResource("TextClick02.wav"u8, 2);
        return true;
    }

    /// <summary>vt+0xC 006855A0 (raw): out of the scene, and no slot.</summary>
    public override bool Cancel()
    {
        if (!base.Cancel()) return false;
        if (Render18 is null) EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0xC4);
        else
        {
            Render18.RemoveFromScene();
            Render18.SetSlot(-1);
        }
        return true;
    }

    /// <summary>00685610 (raw): the slot; no render: reported (line 0xD2), -1.</summary>
    public int GetSlot()
    {
        if (Render18 is not null) return Render18.Slot20;
        EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0xD2);
        return -1;
    }
}
