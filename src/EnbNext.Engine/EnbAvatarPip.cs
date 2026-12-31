using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The picture of a person beside a talk (avatar_pip.cpp 007E31B0..007E4940, 0x3C bytes, no vtable): whoever speaks, in a part of a window, from before the head. The person is the client's own
/// object and is in its own scene too; here a proxy draws it. Something that is no person (a ship, a station) is shown whole. <para>Use: <see cref="Init"/> with the object whose box it lies in, <see
/// cref="Show"/> in each frame, <see cref="Clear"/> or <see cref="Release"/>.</para> Managed: made with its window; counted: everything but the client and the view. Type: +0x3C.</summary>
public sealed unsafe class EnbAvatarPip
{
    /// <summary>00BA1278: avatar_pip.cpp.</summary>
    private const uint File = 0x00BA1278;

    /// <summary>+0: the client, not counted.</summary>
    public IEnbInterfaceClient? Client00;
    /// <summary>+4: the view it is drawn with, not counted.</summary>
    public EnbUiView? View04;
    /// <summary>+8.</summary>
    public EnbCameraClass? Camera08;
    /// <summary>+0xC.</summary>
    public EnbSimpleSceneClass? Scene0C;
    /// <summary>+0x10: it lies in the box of this one.</summary>
    public EnbRenderObjClass? Place10;
    /// <summary>+0x14 / +0x18: the size of that box.</summary>
    public Vector2 Size14;
    /// <summary>+0x1C: its place.</summary>
    public Vector3 At1C;
    /// <summary>+0x28: a lamp before the face.</summary>
    public EnbLightClass? Light28;
    /// <summary>+0x2C: the person.</summary>
    public EnbClientAvatarObject? Person2C;
    /// <summary>+0x30: what is shown, the person or another object.</summary>
    public EnbRenderObjClass? Shown30;
    /// <summary>+0x34: it draws +0x30 in this scene.</summary>
    public EnbProxyRenderObj? Proxy34;
    /// <summary>+0x38: from nearer, and with the head: see <see cref="PlaceEye"/>.</summary>
    public bool Near38;

    /// <summary>Not in retail: it is in no view (<see cref="InitAlone"/>).</summary>
    public bool IsAlone { get; private set; }

    /// <summary>007E31B0 (thunk 0040DC51): the proxy, and a lamp of the kind 0: half of white around, white, nothing that shines, 1000000 far.</summary>
    public EnbAvatarPip()
    {
        Proxy34 = new EnbProxyRenderObj(false);
        Light28 = new EnbLightClass(0) { Intensity = 1f, AttenuationStart = 1e6f, AttenuationEnd = 1e6f, Ambient = new Vector3(0.5f), Specular = Vector3.Zero, Diffuse = Vector3.One };
        Light28.Bits |= EnbRenderObjBits.ForceVisible;             // vt+0x194(1)
        Light28.SetTransform(EnbMatrix3D.Identity);
    }

    /// <summary>007E3410: nobody is shown, and everything let go.</summary>
    public void Release()
    {
        Leave();
        Let(ref Proxy34);
        Let(ref Light28);
        Clear();
        View04 = null;
    }

    /// <summary>007E35D0: nobody is shown, no scene and no place.</summary>
    public void Clear()
    {
        Leave();
        Client00 = null;
        Let(ref Place10);
        Scene0C?.ReleaseRef();
        Scene0C = null;
        Let(ref Camera08);
        Size14 = default;
        IsAlone = false;
    }

    private static void Let<T>(ref T? held) where T : EnbRenderObjClass
    {
        held?.ReleaseRef();
        held = null;
    }

    /// <summary>007E36B0(client, place, near) (thunk 00414399, RET 0xC): a scene without fog and without a light of its own and a camera, in the box of that object, in the view that is shown. No
    /// object ("!vp" 00B7D8BC, line 0x9B), no client ("!sclient" 00B766B4, 0x9C), no view (00BA125C, 0xA1) or one without an interface (00BA1250, 0xA3) are reported, false.</summary>
    public bool Init(IEnbInterfaceClient? client, EnbRenderObjClass? place, bool near)
    {
        Clear();
        if (place is null) return Refuse(0x00B7D8BC, 0x9B);
        if (client is null) return Refuse(0x00B766B4, 0x9C);
        if (client.View1350 is not { } shown) return Refuse(0x00BA125C, 0xA1);
        View04 = shown as EnbUiView;
        if (View04 is null) return Refuse(0x00BA1250, 0xA3);
        place.AddRef();
        Place10 = place;
        Begin(client, near);
        FollowPlace(true);
        return true;
    }

    private void Begin(IEnbInterfaceClient client, bool near)
    {
        Client00 = client;
        Scene0C = new EnbSimpleSceneClass();
        Scene0C.SetFogEnable(false);
        Scene0C.SetAmbient(Vector3.Zero);
        Camera08 = new EnbCameraClass();
        Near38 = near;
    }

    /// <summary>Not in retail: the picture is in no window of the client's and in no view; a window of Next's own draws the scene with the camera (<see cref="EnbOwnView"/>).</summary>
    public void InitAlone(IEnbInterfaceClient client, bool near)
    {
        Clear();
        View04 = null;
        Begin(client, near);
        Fit(1f, 1f);
        IsAlone = true;
    }

    /// <summary>The picture is so much wider than high, and 1 high (007E4740).</summary>
    public void Fit(float width, float height)
    {
        var half = new Vector2((float)(0.5f / height) * width, 0.5f);
        Camera08!.SetProjectionBounds(-half, half);
    }

    private static bool Refuse(uint message, int line)
    {
        EnbRetailReport.ReportFailIfTriggered(message, File, line);
        return false;
    }

    /// <summary>007E4350: whoever is shown leaves the picture.</summary>
    public void Leave()
    {
        if (Shown30 is null) return;
        Light28!.RemoveFromScene();
        Proxy34!.RemoveFromScene();
        Proxy34.SetWrapped(null);
        View04?.RemovePipScene(Scene0C);
        Let(ref Person2C);
        Let(ref Shown30);
    }

    /// <summary>007E43E0(person) (RET 4): this person from now on.</summary>
    public void SetPerson(EnbClientAvatarObject? person)
    {
        Leave();
        person?.AddRef();
        Let(ref Person2C);
        Person2C = person;
        SetShown(person);
    }

    // In 007E4520: a tenth of the polygons of space.
    internal int Polygons => unchecked((int)EnbX87.Ftol(Client00!.SpacePolygons * 0.1f));

    /// <summary>007E4520(object) (RET 4): this object is drawn; none: nothing. It may have a tenth of the polygons of space (00AE74F8), in the layer behind the object it lies in. (Retail lets the person go
    /// here too when somebody is shown; both callers have done that.)</summary>
    private void SetShown(EnbRenderObjClass? shown)
    {
        if (Shown30 is not null) Leave();
        if (shown is null) return;
        shown.AddRef();
        Shown30 = shown;
        Proxy34!.SetWrapped(shown);
        Proxy34.SetTransform(EnbMatrix3D.Identity);
        Proxy34.AddToScene(Scene0C!);
        if (Place10 is not null)
        {
            View04!.AddPipScene(Scene0C, Camera08, Polygons, (uint)(Place10.GetStaticSortLevel() + 1));
        }
        Light28!.AddToScene(Scene0C!);
    }

    /// <summary>007E3A20(what is said, id, person) (thunk 0040E14C, RET 0xC): the step of a frame. While there is nobody: the person that is given, or the one of the id, or without an id that of "PIPAvatarID"
    /// (00B9A8B4) of the player; an object of that id that is no person is shown whole. Then the person says it (a C text; 00784A50: its moods and gestures) and moves (vt+0x1C4 00783B50, once in a frame), and the camera and the lamp go before it. True
    /// when a person came in by its id in this step. No client ("!Client" 00B7C16C, line 0xD0), no tree of the player ("!aux" 00B7FAA8, 0xD3) and no id ("!npc_id" 00BA12AC, 0xDD) are reported.</summary>
    public bool Show(byte[]? text, uint id, EnbClientAvatarObject? person)
    {
        if (Camera08 is null) return false;
        bool came = false;
        if (Person2C is null)
        {
            if (person is not null) SetPerson(person);
            else
            {
                if (Client00 is not { } client) return Refuse(0x00B7C16C, 0xD0);
                if (client.PlayerTree12C0 == null) return Refuse(0x00B7FAA8, 0xD3);
                if (id == 0)
                {
                    if (FindWanted(client) is var wanted && wanted == null) return Refuse(0x00BA12AC, 0xDD);
                    id = unchecked((uint)wanted->Value);
                }
                if (client.TakeAvatar(id) is { } found)
                {
                    SetPerson(found);
                    found.ReleaseRef();
                    came = true;
                }
                else if (Shown30 is null && (client as IEnbGameObjectClient)?.FindObject(id)?.RenderObject is { } other) SetShown(other);
            }
        }
        if (Person2C is not null)
        {
            if (Person2C.F204 == 0) Person2C.SetF204(1);
            if (text is not null) Person2C.Say(text, true, false);
            Person2C.AnimateFrame();
        }
        if (Person2C is null && Shown30 is null) return came;
        FollowPlace(false);
        var eye = EnbMatrix3D.Identity;
        var middle = Vector3.Zero;
        if (Person2C is not null)
        {
            // Where its own scene has it (+0x330).
            var own = Person2C.F330;
            var at = new EnbMatrix3D
            {
                M11 = own[0], M12 = own[1], M13 = own[2], M14 = own[3], M21 = own[4], M22 = own[5], M23 = own[6], M24 = own[7], M31 = own[8], M32 = own[9], M33 = own[10], M34 = own[11],
            };
            middle = new Vector3(at.M14, at.M24, at.M34);
            Proxy34!.SetTransform(in at);
            Person2C.SetTransform(in at);
            PlaceEye(Person2C, ref eye, Near38);
        }
        else
        {
            Proxy34!.SetTransform(EnbMatrix3D.Identity);
            float away = Shown30!.GetBoundingSphere().Radius * 1.8f;                                                         // 00B0749C
            Upright(ref eye);
            eye.M14 = (float)(eye.M13 * away);
            eye.M24 = (float)(eye.M23 * away);
            eye.M34 = (float)(eye.M33 * away);
        }
        Camera08!.SetTransform(in eye);
        float dx = eye.M14 - middle.X, dy = eye.M24 - middle.Y, dz = eye.M34 - middle.Z;
        float distance = MathF.Sqrt((float)((float)(dx * dx) + (float)(dz * dz)) + (float)(dy * dy));
        Camera08.SetClipPlanes(0.1f, distance + distance);
        var lamp = EnbMatrix3D.Identity;
        (lamp.M14, lamp.M24, lamp.M34) = (middle.X, (float)(distance * 1.5f) + middle.Y, (float)(distance * 1.5f) + middle.Z);
        Light28!.SetTransform(in lamp);
        return came;
    }

    // "PIPAvatarID" (00B9A8B4) of the player's own tree, once it has a value; another type is reported and none.
    private static EnbAuxDataValue<int>* FindWanted(IEnbInterfaceClient client)
    {
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.PIPAvatarID);
        return EnbAuxDataTrees.FindValidValue<int>(client.PlayerTree12C0, &name);
    }

    /// <summary>Whom the server names for the picture; 0: nobody. Not in retail as a question of its own, and nothing is reported.</summary>
    internal static uint Wanted(IEnbInterfaceClient client) => client.PlayerTree12C0 != null && FindWanted(client) is var wanted && wanted != null ? unchecked((uint)wanted->Value) : 0;

    /// <summary>007E4740(anyway) (RET 4; raw): the camera gets the part of the screen where the box of the object is, 1 high; nothing when the box has not moved.</summary>
    public void FollowPlace(bool anyway)
    {
        if (Place10 is null) return;
        Place10.ValidateTransform();
        var at = new Vector3(Place10.Transform.M14, Place10.Transform.M24, Place10.Transform.M34);
        ref readonly var box = ref Place10.GetBoundingBox();
        var size = new Vector2(box.Extent.X + box.Extent.X, box.Extent.Y + box.Extent.Y);
        if (!anyway && at == At1C && size == Size14) return;
        (Size14, At1C) = (size, at);
        float left = (float)(at.X - (float)(size.X * 0.5f)) + 320f, top = 240f - (float)((float)(size.Y * 0.5f) + at.Y);
        var camera = Camera08!;
        camera.ViewportMin = new Vector2(left * (1f / 640f), top * (1f / 480f));                                             // 00AF1560, 00AF155C
        camera.ViewportMax = new Vector2((float)(left + size.X) * (1f / 640f), (float)(top + size.Y) * (1f / 480f));
        camera.ProjectionValid = false;
        Fit(size.X, size.Y);
    }

    /// <summary>00786410(eye, near) (client_avatar.cpp, RET 8): the eye before the head of a person, looking back at it: where the person stands, moved by the way from "skel_reference" to "K_HEAD": near:
    /// 0.1 higher than the head and 2.5 before it; else 0.1 lower and 3 before the person, whatever the head does to the front. (No matrix is reported there; it cannot be here.)</summary>
    public static void PlaceEye(EnbClientAvatarObject person, ref EnbMatrix3D eye, bool near)
    {
        person.ValidateTransform();
        eye = person.Transform;
        Upright(ref eye);
        var head = person.F2BC!.GetBoneTransform("K_HEAD");
        var foot = person.F2BC.GetBoneTransform("skel_reference");
        var way = new Vector3(head.M14 - foot.M14, head.M24 - foot.M24, head.M34 - foot.M34);
        float side = (float)((float)(eye.M31 * way.Z) + (float)(eye.M11 * way.X)) + (float)(eye.M21 * way.Y);
        float up = near ? way.Z + 0.1f : way.Z - 0.1f;                                                                       // 00B04744, 00AE74F8
        float front = near ? (float)((float)(eye.M33 * way.Z) + (float)(eye.M13 * way.X)) + (float)(eye.M23 * way.Y) : 0f;
        float before = near ? 2.5f : 3f;                                                                                     // 00B04740, 00AE7960
        eye.M14 = (float)(eye.M13 * before) + (float)((float)((float)((float)(eye.M12 * up) + eye.M14) + (float)(eye.M11 * side)) + (float)(eye.M13 * front));
        eye.M24 = (float)(eye.M23 * before) + (float)((float)((float)((float)(eye.M22 * up) + eye.M24) + (float)(eye.M21 * side)) + (float)(eye.M23 * front));
        eye.M34 = (float)(eye.M33 * before) + (float)((float)((float)((float)(eye.M32 * up) + eye.M34) + (float)(eye.M31 * side)) + (float)(eye.M33 * front));
    }

    // Turned by a right angle (00AEEA60) about its own x, then about its new y: from "x ahead, z up" to a camera's.
    private static void Upright(ref EnbMatrix3D m)
    {
        const float s = 1f, c = -4.371139E-08f;                                                                              // FSIN and FCOS of it, single
        (m.M12, m.M13) = ((float)(m.M12 * c) + (float)(m.M13 * s), (float)(m.M13 * c) - (float)(m.M12 * s));
        (m.M22, m.M23) = ((float)(m.M22 * c) + (float)(m.M23 * s), (float)(m.M23 * c) - (float)(m.M22 * s));
        (m.M32, m.M33) = ((float)(m.M32 * c) + (float)(m.M33 * s), (float)(m.M33 * c) - (float)(m.M32 * s));
        (m.M11, m.M13) = ((float)(m.M11 * c) - (float)(m.M13 * s), (float)(m.M11 * s) + (float)(m.M13 * c));
        (m.M21, m.M23) = ((float)(m.M21 * c) - (float)(m.M23 * s), (float)(m.M21 * s) + (float)(m.M23 * c));
        (m.M31, m.M33) = ((float)(m.M31 * c) - (float)(m.M33 * s), (float)(m.M31 * s) + (float)(m.M33 * c));
    }
}
