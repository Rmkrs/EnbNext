using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The gadget with a ship or a person in a window (ship_pip.cpp 0080B2E0..0080E840, 0xF4 bytes, vtable 00B07DF4, 37 slots): a scene of its own with two lights that the
/// window's view draws, and a camera that the mouse turns (left button), moves (both) and brings nearer (right). Left alone the picture turns on for a while and gets slower; a ship
/// also turns by itself. <para>Use: <see cref="Init"/>, <see cref="Place"/>, <see cref="SetLights"/>, <see cref="SetObject"/>; <see cref="Step"/> in each frame; the camera's part of
/// the screen is the caller's.</para> <para>The functions are single precision, as the client's FPU is; a sum of three may be added in another order here. A kind that is none
/// (asserted by the constructor) has retail's middle of nothing: the fields stay 0.</para> Managed as every gadget; counted: scene, camera, lights, the object and its parent. Type:
/// +0xF4.</summary>
public sealed class EnbShipPip : EnbGadget
{
    /// <summary>00BA74A4: ship_pip.cpp.</summary>
    private const uint File = 0x00BA74A4;
    /// <summary>The kinds of +0x30.</summary>
    public const int Ship = 0, Person = 1;
    /// <summary>00BA74D4: the bone of "BONE_HOV01A" (00BA74F4) that holds the object.</summary>
    private const string Bone = "NewShipScale";
    /// <summary>00B07D78: the polygons the scene may have.</summary>
    private const float Polygons = 50000f;
    private const int MouseUsual = 2, MouseZoomOut = 0x16, MouseZoomIn = 0x17, MouseDrag = 0x18;

    // 0080B6F0..0080BA80: three colours each, set before main.
    private static ReadOnlySpan<float> ShipDiffuse2 => [0.06f, 0.42f, 0.83f, 0.06f, 0.42f, 0.83f, 0.06f, 0.42f, 0.83f];      // 00BE8C38
    private static ReadOnlySpan<float> PersonAmbient => [0.15f, 0.1f, 0.09f, 0.15f, 0.1f, 0.1f, 0.15f, 0.1f, 0.1f];         // 00BE8BC8
    private static ReadOnlySpan<float> PersonDiffuse => [0.9f, 0.9f, 0.75f, 0.9f, 0.8f, 0.85f, 0.9f, 0.8f, 0.85f];          // 00BE8BF0
    private static ReadOnlySpan<float> PersonDiffuse2 => [0.5f, 0f, 0f, 0.5f, 0.4f, 0.1f, 0.1f, 0.45f, 0.45f];              // 00BE8C70
    private static readonly Vector3 s_ship1 = new(1f, -1f, -1f), s_ship2 = new(-1f, 1f, 1f);                                 // 00BE8C60, 00BE8C28
    private static readonly Vector3 s_person1 = new(0.5f, -1f, -2f), s_person2 = new(-0.75f, 1f, 1f);                        // 00BE8C18, 00BE8C98

    /// <summary>+0x30.</summary>
    public readonly int Kind30;
    /// <summary>+0x34: the view it is drawn with, not counted.</summary>
    public EnbUiView? View34;
    /// <summary>+0x38.</summary>
    public EnbCameraClass? Camera38;
    /// <summary>+0x3C.</summary>
    public EnbSimpleSceneClass? Scene3C;
    /// <summary>+0x40 / +0x44: its size on the 640 x 480 screen.</summary>
    public Vector2 Size40;
    /// <summary>+0x48: the layer it is drawn behind.</summary>
    public uint Level48;
    /// <summary>+0x4C and +0x50.</summary>
    public EnbLightClass? Light4C, Light50;
    /// <summary>+0x54: the ship or the person.</summary>
    public EnbRenderObjClass? Object54;
    /// <summary>+0x58: the middle of its sphere.</summary>
    public Vector3 Centre58;
    /// <summary>+0x64 / +0x68: its left and top edge.</summary>
    public Vector2 Corner64;
    /// <summary>+0x6C: where the eye is, without <see cref="OffsetCC"/>.</summary>
    public EnbMatrix3D Eye6C = EnbMatrix3D.Identity;
    /// <summary>+0x9C / +0xA0: the mouse when it was used last, from the corner.</summary>
    public int LastX9C, LastYA0;
    /// <summary>+0xA4 / +0xA8: the mouse now.</summary>
    public int MouseXA4, MouseYA8;
    /// <summary>+0xAC, +0xB0: the farthest and the nearest.</summary>
    public float FarthestAC, NearestB0;
    /// <summary>+0xB4: how far the eye is.</summary>
    public float DistanceB4;
    /// <summary>+0xB8 / +0xBC: how fast a button turns it.</summary>
    public Vector2 TurnB8;
    /// <summary>+0xC0 / +0xC4: how fast a button moves it.</summary>
    public Vector2 MoveC0;
    /// <summary>+0xC8: how fast a button brings it nearer.</summary>
    public float ZoomC8;
    /// <summary>+0xCC / +0xD0: how far the eye is moved to its right and up.</summary>
    public Vector2 OffsetCC;
    /// <summary>+0xD4: "BONE_HOV01A".</summary>
    public EnbRenderObjClass? ParentD4;
    /// <summary>+0xDC: a person is seen from near.</summary>
    public bool NearDC;
    /// <summary>+0xE0 / +0xE4: how fast it turns on by itself.</summary>
    public Vector2 SpinE0;
    /// <summary>+0xE8: <see cref="Step"/> does something: not while the mouse turns it.</summary>
    public bool StepsE8 = true;
    /// <summary>+0xEC / +0xF0: the nearest and the farthest in radii (00B07DB4..00B07DC0).</summary>
    public readonly float NearestEC, FarthestF0;

    // +0xD8, a counted object nothing sets, is left out.

    /// <summary>0080B2E0(kind) (RET 4): the events 0x77. Another kind is asserted ("false" 00B6F5E0, line 0x84).</summary>
    public EnbShipPip(int kind) : base(0x77)
    {
        Kind30 = kind;
        if (kind == Ship) (NearestEC, FarthestF0) = (0.5f, 2.1f);
        else if (kind == Person) (NearestEC, FarthestF0) = (0.75f, 3f);
        else EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x84);
    }

    /// <summary>vt+0 0080B4F0 -> 0080B520.</summary>
    protected override void Destruct()
    {
        TakeOut();
        Let(ref ParentD4);
        Let(ref Light50);
        Let(ref Light4C);
        Scene3C?.ReleaseRef();
        Scene3C = null;
        Let(ref Camera38);
        base.Destruct();
    }

    private static void Let<T>(ref T? held) where T : EnbRenderObjClass
    {
        held?.ReleaseRef();
        held = null;
    }

    /// <summary>vt+0x74 0080BAB0(which) (RET 4): new lights, 0 to 2: for a person the colours differ. Another number is refused (retail reads behind its tables).</summary>
    public void SetLights(int which)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)which, 2u);
        if (Kind30 == Ship)
        {
            Set(ref Light4C, 3f, Vector3.Zero, Vector3.One, s_ship1);                                                       // 00BE8CD0, 00BE8CA8: all alike
            Set(ref Light50, 1.3f, Vector3.Zero, Of(ShipDiffuse2, which), s_ship2);
        }
        else if (Kind30 == Person)
        {
            Set(ref Light4C, 1f, Of(PersonAmbient, which), Of(PersonDiffuse, which), s_person1);
            Set(ref Light50, 1f, Vector3.Zero, Of(PersonDiffuse2, which), s_person2);
        }

        static Vector3 Of(ReadOnlySpan<float> table, int i) => new(table[i * 3], table[i * 3 + 1], table[i * 3 + 2]);

        static void Set(ref EnbLightClass? slot, float intensity, Vector3 ambient, Vector3 diffuse, Vector3 direction)
        {
            var light = new EnbLightClass(1);
            slot?.ReleaseRef();
            slot = light;
            light.Intensity = intensity;
            (light.AttenuationStart, light.AttenuationEnd) = (1e6f, 1e6f);
            light.Ambient = ambient;
            light.Specular = Vector3.Zero;
            light.Diffuse = diffuse;
            light.SetTransform(EnbMatrix3D.Identity);
            light.Direction = direction;
        }
    }

    /// <summary>0080C180: nothing in it, and no scene.</summary>
    public void Clear()
    {
        TakeOut();
        Let(ref ParentD4);
        Scene3C?.ReleaseRef();
        Scene3C = null;
        Let(ref Camera38);
        Size40 = default;
    }

    /// <summary>0080C220(view) (RET 4; its vt+0x1C gives the view with the interface): cleared, then a scene without fog and without a light of its own, a camera, and the object's parent.
    /// No view: reported ("!PIPView" 00BA1250, line 0xFD), false. No parent is asserted ("FloatParent" 00BA74E4, line 0x10B); true.</summary>
    public bool Init(EnbUiView? view)
    {
        Clear();
        View34 = view;
        if (view is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA1250, File, 0xFD);
            return false;
        }
        Scene3C = new EnbSimpleSceneClass();
        Scene3C.SetFogEnable(false);
        Scene3C.SetAmbient(Vector3.Zero);
        Camera38 = new EnbCameraClass();
        ParentD4 = EnbW3DAssetManager.Instance!.CreateRenderObj("BONE_HOV01A");
        if (ParentD4 is null) EnbRetailReport.ReportAssertionFailure(0x00BA74E4, File, 0x10B);
        return true;
    }

    /// <summary>0080C540(size, middle, level) (RET 0xC): where the mouse finds it, on the 640 x 480 screen with 0, 0 in the middle.</summary>
    public void Place(Vector2 size, Vector2 middle, uint level)
    {
        Level48 = level;
        Size40 = size;
        Corner64 = new Vector2((float)(middle.X - (float)(size.X * 0.5f)) + 320f, 240f - (float)((float)(size.Y * 0.5f) + middle.Y));
    }

    /// <summary>vt+0x80 0080C5C0: the object, if there is one, and the lights out of the scene, and the scene out of the view.</summary>
    public void TakeOut()
    {
        if (Object54 is null) return;
        Light4C!.RemoveFromScene();
        Light50!.RemoveFromScene();
        ParentD4!.RemoveSubObjectsFromBone(Bone);
        View34!.RemovePipScene(Scene3C);
        Let(ref Object54);
    }

    /// <summary>vt+0x7C 0080C640(object) (RET 4): it is shown, its middle in the middle, from where <see cref="ResetView"/> says. Counted. The
    /// parent goes into the scene each time and nobody takes it out; from the second time on it is there already, and the scene does not count it again (00965D80).</summary>
    public void SetObject(EnbRenderObjClass shown)
    {
        TakeOut();
        float radius = Take(shown);
        shown.SetTransform(EnbMatrix3D.Identity);
        FarthestAC = radius * FarthestF0;
        NearestB0 = radius * NearestEC;
        DistanceB4 = FarthestAC;
        Eye6C = EnbMatrix3D.Identity;
        Eye6C.M34 = FarthestAC;
        Light4C!.AddToScene(Scene3C!);
        Light50!.AddToScene(Scene3C!);
        ParentD4!.AddToScene(Scene3C!);
        int bone = ParentD4.GetBoneIndex(Bone);
        ParentD4.CaptureBone(bone);
        shown.ValidateTransform();
        var at = shown.Transform;
        Translate(ref at, -Centre58);
        ParentD4.ControlBone(bone, in at, false);
        ParentD4.AddSubObjectToBone(shown, Bone);
        View34!.AddPipScene(Scene3C, Camera38, Polygons, Level48);
        ResetOffset();
        ResetView();
        Update();
    }

    // The object counted into +0x54, the middle of its sphere at +0x58; the radius.
    private float Take(EnbRenderObjClass shown)
    {
        shown.AddRef();
        Object54?.ReleaseRef();
        Object54 = shown;
        ref readonly var sphere = ref shown.GetBoundingSphere();
        Centre58 = sphere.Center;
        return sphere.Radius;
    }

    /// <summary>vt+0x84 0080CA30(object) (RET 4): another object in the place of the one there, seen from where the eye is, but not from nearer or farther than its size allows. The bone keeps
    /// the middle of the first one.</summary>
    public void Exchange(EnbRenderObjClass shown)
    {
        if (Object54 is not null)
        {
            ParentD4!.RemoveSubObjectsFromBone(Bone);
            Let(ref Object54);
        }
        float radius = Take(shown);
        FarthestAC = radius * FarthestF0;
        NearestB0 = radius * NearestEC;
        if (DistanceB4 < NearestB0) Zoom(NearestB0 - DistanceB4);
        if (DistanceB4 > FarthestAC) Zoom(FarthestAC - DistanceB4);
        shown.SetTransform(EnbMatrix3D.Identity);
        ParentD4!.AddSubObjectToBone(shown, Bone);
        Update();
    }

    /// <summary>0080CD90(x, y, z) (RET 0xC; and where it is written out): moved along its own axes.</summary>
    private static void Translate(ref EnbMatrix3D m, Vector3 by)
    {
        m.M14 = (float)((float)(by.Y * m.M12 + by.Z * m.M13) + by.X * m.M11) + m.M14;
        m.M24 = (float)((float)(by.X * m.M21 + by.Y * m.M22) + by.Z * m.M23) + m.M24;
        m.M34 = (float)((float)(by.X * m.M31 + by.Y * m.M32) + by.Z * m.M33) + m.M34;
    }

    /// <summary>0080E190(way) (RET 4; also written out in 0080CA30, 0080CE10 and 0080D5E0): nearer or farther by so much, within its bounds.</summary>
    public void Zoom(float way)
    {
        if (IsNone(way)) return;
        float to = way + DistanceB4;
        if (to < NearestB0) to = NearestB0;
        else if (to > FarthestAC) to = FarthestAC;
        Translate(ref Eye6C, new Vector3(0f, 0f, to - DistanceB4));
        DistanceB4 = to;
    }

    // FCOMP 0, TEST AH,0x40: no number counts as none.
    private static bool IsNone(float value) => value == 0f || float.IsNaN(value);

    private static float FrameSeconds()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        return (float)(dx8.TextureClock - dx8.PreviousTextureClock) * 0.001f;
    }

    /// <summary>vt+0x78 0080CE10: the step of a frame. A ship turns by 0.05 in a second. A button that is held (+0xB8..+0xC8) moves it, else brings it nearer, else turns it; with none held it turns
    /// on as the mouse left it, a hundredth slower in each frame. A person turns only about the upright.</summary>
    public void Step()
    {
        if (!StepsE8) return;
        float seconds = FrameSeconds();
        if (Kind30 == Ship && ParentD4 is { } parent)
        {
            float angle = 0.05f * seconds;
            parent.ValidateTransform();
            var m = parent.Transform;
            float c = MathF.Cos(angle), s = MathF.Sin(angle);
            (m.M11, m.M12) = ((float)(m.M11 * c) + (float)(m.M12 * s), (float)(m.M12 * c) - (float)(m.M11 * s));
            (m.M21, m.M22) = ((float)(m.M21 * c) + (float)(m.M22 * s), (float)(m.M22 * c) - (float)(m.M21 * s));
            (m.M31, m.M32) = ((float)(m.M31 * c) + (float)(m.M32 * s), (float)(m.M32 * c) - (float)(m.M31 * s));
            parent.SetTransform(in m);
        }
        bool turns = !IsNone(TurnB8.X), tilts = !IsNone(TurnB8.Y), moves = !IsNone(MoveC0.X) || !IsNone(MoveC0.Y), zooms = !IsNone(ZoomC8);
        if (!turns && !tilts && !moves && !zooms) SpinE0 = new Vector2(SpinE0.X * 0.99f, SpinE0.Y * 0.99f);
        else
        {
            if (turns) SpinE0.X = 0f;
            if (tilts) SpinE0.Y = 0f;
        }
        if (moves)
        {
            float speed = MoveSpeed();
            MoveOffset((float)(speed * seconds) * MoveC0.X, (float)(speed * MoveC0.Y) * seconds);
            Update();
            return;
        }
        if (zooms)
        {
            Zoom((float)(MoveSpeed() * seconds) * ZoomC8);
            Update();
            return;
        }
        float x = turns ? seconds * TurnB8.X : IsNone(SpinE0.X) ? 0f : seconds * SpinE0.X;
        float y = tilts ? seconds * TurnB8.Y : IsNone(SpinE0.Y) ? 0f : seconds * SpinE0.Y;
        if (!(Math.Abs((double)x) >= 1e-4) && !(Math.Abs((double)y) >= 1e-4)) return;                                       // 00B07EA8
        Turn(Trackball(0f, 0f, x, Kind30 == Ship ? y : 0f, 0.8f));
        Update();
    }

    // The eye turns about the middle of the scene.
    private void Turn(Quaternion by)
    {
        var inverse = Eye6C.OrthonormalInverse();
        var middle = new Vector3(inverse.M14, inverse.M24, inverse.M34);
        Translate(ref Eye6C, middle);
        Eye6C = EnbMatrix3D.MultiplyTransform(in Eye6C, EnbMatrix3D.FromQuaternion(by));
        Translate(ref Eye6C, -middle);
    }

    /// <summary>008D1CE0(from x, from y, to x, to y, radius) (cdecl): the turn of a ball of this radius that a hand drags from one place to another; outside the ball it is a
    /// hyperbola.</summary>
    public static Quaternion Trackball(float fromX, float fromY, float toX, float toY, float radius)
    {
        if ((fromX == toX || float.IsNaN(fromX) || float.IsNaN(toX)) && (fromY == toY || float.IsNaN(fromY) || float.IsNaN(toY))) return Quaternion.Identity;
        float z0 = Height(fromX, fromY, radius), z1 = Height(toX, toY, radius);
        var axis = new Vector3((float)(z0 * toY) - (float)(z1 * fromY), (float)(z1 * fromX) - (float)(z0 * toX), (float)(fromY * toX) - (float)(fromX * toY));
        float dx = fromX - toX, dy = fromY - toY, dz = z0 - z1;
        float t = MathF.Sqrt((float)((float)(dz * dz) + (float)(dy * dy)) + (float)(dx * dx)) / (radius + radius);
        if (t > 1f) t = 1f;
        else if (t < -1f) t = -1f;
        float half = MathF.Asin(t);                                                                                          // 00A2AA70; twice it, then halved (00AE7930)
        float length2 = (float)((float)(axis.Z * axis.Z) + (float)(axis.Y * axis.Y)) + (float)(axis.X * axis.X);
        if (!IsNone(length2)) axis *= (float)EnbCollisionMath.InvSqrt(length2);
        float sin = MathF.Sin(half);
        return new Quaternion(sin * axis.X, axis.Y * sin, axis.Z * sin, MathF.Cos(half));

        static float Height(float x, float y, float r)
        {
            float d = MathF.Sqrt((float)(x * x) + (float)(y * y));
            if (d < (float)(r * 0.70710677f)) return MathF.Sqrt((float)(r * r) - (float)(d * d));
            float inner = r * 0.70710677f;
            return (float)(inner * inner) / d;
        }
    }

    // __ftol of the mouse less the corner, in the picture's own pixels.
    private (int X, int Y) InPicture(float x, float y)
        => (unchecked((int)EnbX87.Ftol((float)(x * 640f) - Corner64.X)), unchecked((int)EnbX87.Ftol((float)(y * 480f) - Corner64.Y)));

    /// <summary>vt+0x30 0080D540(x, y) (RET 8): the mouse in the picture; its place is kept, also beside it.</summary>
    public override bool HitTest(float x, float y)
    {
        if (!IsEnabled()) return false;
        (MouseXA4, MouseYA8) = InPicture(x, y);
        return MouseXA4 >= 0 && !(MouseXA4 > Size40.X) && MouseYA8 >= 0 && !(MouseYA8 > Size40.Y);
    }

    /// <summary>vt+0x2C 0080D5E0(event, x, y, events) (RET 0x10): a press takes the mouse. The left button turns it as a ball, the right one brings it nearer, both move it; in the last two the mouse goes
    /// back to the middle of the screen after each step. When the left one is let go, the picture turns on.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (!IsEnabled()) return false;
        base.OnEvent(ref e, x, y, events);
        if ((events & 0x11) != 0)
        {
            Capture();
            (MouseXA4, MouseYA8) = InPicture(x, y);
            (LastX9C, LastYA0) = (MouseXA4, MouseYA8);
            return true;
        }
        bool left = StickyLeft == this, right = StickyRight == this;
        if ((events & 4) != 0 && left || (events & 0x40) != 0 && right)
        {
            SetMouse(MouseUsual);
            if (StickyLeft == this) StepsE8 = true;
            ReleaseCapture();
            return true;
        }
        bool leftDown = (events & 2) != 0 && left, rightDown = (events & 0x20) != 0 && right;
        if (leftDown && (events & 0x20) == 0 && !right && IsNone(TurnB8.X) && IsNone(TurnB8.Y))
        {
            (MouseXA4, MouseYA8) = InPicture(x, y);
            TurnByMouse();
            Update();
            (LastX9C, LastYA0) = (MouseXA4, MouseYA8);
            SetMouse(MouseDrag);
            return true;
        }
        if (!rightDown) return false;
        (MouseXA4, MouseYA8) = InPicture(x, y);
        if (leftDown)
        {
            float speed = MoveSpeed();
            MoveOffset((float)((LastX9C - MouseXA4) / Size40.X) * speed, (float)((float)((LastYA0 - MouseYA8) / Size40.Y) * -1f) * speed);
            Update();
            SetMouse(MouseDrag);
        }
        else
        {
            float way = (float)((float)((LastYA0 - MouseYA8) / Size40.Y) * DistanceB4) * 3f;
            Zoom(way);
            Update();
            if (way > 0f) SetMouse(MouseZoomIn);
            else if (way < 0f) SetMouse(MouseZoomOut);
        }
        EnbInputHandlers.CentreMouse();
        HitTest(EnbInputHandlers.GetMouseX(), EnbInputHandlers.GetMouseY());
        if (leftDown) LastX9C = MouseXA4;
        LastYA0 = MouseYA8;
        return true;
    }

    private void TurnByMouse()
    {
        float halfX = Size40.X * 0.5f, halfY = Size40.Y * 0.5f;
        float fromX = (LastX9C - halfX) / halfX, fromY = (halfY - LastYA0) / halfY, toX = (MouseXA4 - halfX) / halfX, toY = (halfY - MouseYA8) / halfY;
        float seconds = FrameSeconds();
        if (seconds > 0f)
        {
            float dx = toX - fromX, dy = toY - fromY;
            SpinE0 = new Vector2(IsNone(dx) ? SpinE0.X * 0.66f : dx / seconds, IsNone(dy) ? SpinE0.Y * 0.66f : dy / seconds);
            if (!(MathF.Abs(SpinE0.Y) + MathF.Abs(SpinE0.X) >= 1f)) SpinE0 = default;
        }
        StepsE8 = false;
        Turn(Kind30 == Ship ? Trackball(fromX, fromY, toX, toY, 0.8f) : Trackball(fromX, 0f, toX, 0f, 0.8f));
    }

    /// <summary>0080E020(right, up) (thunk 00402DF6, RET 8): the eye moved, not farther than 70 and 50 (a ship) or 2 and 4.75 (a person) from the middle (00B07D7C..00B07D98).</summary>
    public void MoveOffset(float right, float up)
    {
        var bound = Kind30 == Ship ? new Vector2(70f, 50f) : new Vector2(2f, 4.75f);
        OffsetCC = new Vector2(Within(right + OffsetCC.X, bound.X), Within(up + OffsetCC.Y, bound.Y));

        static float Within(float to, float most) => to < -most ? -most : to > most ? most : to;
    }

    /// <summary>vt+0x88 0080E260: where the eye stands before the player moves it: a ship 3 below; a person 2.5 up, and from near at the head: 4 and what it is taller than 7.3 (+0x234 of the person,
    /// 0077D9F0; retail reads it of whatever is shown).</summary>
    public void ResetOffset()
    {
        if (Kind30 == Ship) OffsetCC = new Vector2(0f, -3f);
        else if (Kind30 == Person)
            OffsetCC = new Vector2(0f, !NearDC ? 2.5f : Object54 is EnbClientAvatarObject person ? 4f + (float)(person.F234 - 7.3f) : 4f);
        Update();
    }

    /// <summary>vt+0x8C 0080E350: the eye where it was at first: a ship from (128, -100, the farthest), a person from the front, from near with +0xDC. <see cref="DistanceB4"/> is only its own
    /// farthest or nearest then, also for a ship.</summary>
    public void ResetView()
    {
        float distance = Kind30 != Ship && NearDC ? NearestB0 : FarthestAC;
        Eye6C = EnbRingRenderObjClass.ObjLookAt(Kind30 == Ship ? new Vector3(128f, -100f, distance) : new Vector3(distance, 0f, 0f), Vector3.Zero);
        DistanceB4 = distance;
        Update();
    }

    /// <summary>vt+0x90 0080E530: the camera and the lights, which go with it.</summary>
    public void Update()
    {
        var eye = Eye6C;
        eye.M14 = (float)((float)(Eye6C.M11 * OffsetCC.X) + Eye6C.M14) + (float)(Eye6C.M12 * OffsetCC.Y);
        eye.M24 = (float)(Eye6C.M24 + (float)(Eye6C.M21 * OffsetCC.X)) + (float)(Eye6C.M22 * OffsetCC.Y);
        eye.M34 = (float)(Eye6C.M34 + (float)(Eye6C.M31 * OffsetCC.X)) + (float)(Eye6C.M32 * OffsetCC.Y);
        Camera38!.SetTransform(in eye);
        Light4C!.Direction = eye.RotateVector(Kind30 == Ship ? s_ship1 : s_person1);
        Light50!.Direction = eye.RotateVector(Kind30 == Ship ? s_ship2 : s_person2);
    }

    /// <summary>0080E7A0: how far a full drag moves it: 60 for a ship, 0.6 of its distance for a person.</summary>
    public float MoveSpeed() => Kind30 == Ship ? 60f : DistanceB4 * 0.6f;

    // 0080E7D0: the mouse of the task of the characters (+0x14 of the view, vt+8, +0x18), or of the game (vt+0x30 of the view, +0x4C, +0x1274).
    private void SetMouse(int picture)
        => ((View34 as EnbCharacterView)?.Task14?.Mouse18 ?? View34?.GetMouse())?.SetPicture00515120(picture);
}
