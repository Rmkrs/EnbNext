using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A picture of the <see cref="EnbTargetDisplay"/> (vtable 00AF34DC, 13 slots; ui_mfd.cpp 005BBB50..005BBC90): this one shows nothing, and is there for a target that has nothing to
/// show. Type: base +8.</summary>
public class EnbTargetMonitor
{
    /// <summary>vt+0.</summary>
    public virtual void Destroy() { }
    /// <summary>vt+4 (RET 4).</summary>
    public virtual void SetTarget(EnbClientGameObject? target) { }
    /// <summary>vt+8.</summary>
    public virtual void Show() { }
    /// <summary>vt+0xC.</summary>
    public virtual void Hide() { }
    /// <summary>vt+0x10, once a frame while it is the one that is shown.</summary>
    public virtual void Step() { }
    /// <summary>vt+0x14: it has something to show.</summary>
    public virtual bool IsAvailable => false;

    /// <summary>00941E60 (raw): the place of a render object in the world.</summary>
    internal static Vector3 PlaceOf(EnbRenderObjClass robj)
    {
        robj.ValidateTransform();
        return new Vector3(robj.Transform.M14, robj.Transform.M24, robj.Transform.M34);
    }
}

/// <summary>The target itself, small, in a scene of its own that is drawn over the scanner's glass, seen from the player's ship (0x58 bytes, vtable 00AF3AFC on 00AF3AAC; ui_mfdm.cpp
/// 005C2000..005C2F00). Type: +0x58.</summary>
public sealed class EnbTargetSceneMonitor : EnbTargetMonitor
{
    /// <summary>00B82624: ui_mfdm.cpp.</summary>
    private const uint File = 0x00B82624;
    /// <summary>The planes while there is nothing: a ten thousandth and a tenth.</summary>
    private static readonly float s_near = BitConverter.Int32BitsToSingle(0x38D1B717), s_far = BitConverter.Int32BitsToSingle(0x3DCCCCCC);
    private static readonly float s_perWidth = 1f / 640f, s_perHeight = 1f / 480f;

    /// <summary>+4.</summary>
    private readonly EnbTargetDisplay _owner04;
    /// <summary>+8.</summary>
    public readonly EnbCameraClass Camera08;
    /// <summary>+0xC.</summary>
    public readonly EnbSimpleSceneClass Scene0C;
    /// <summary>+0x10: from where it is seen. (With the byte +0x40, which nobody sets, the camera would stand there.)</summary>
    private EnbMatrix3D _eye10 = EnbMatrix3D.Identity;
    /// <summary>+0x44: the scanner's glass; +0x48, +0x4C its size.</summary>
    private EnbRenderObjClass? _glass44;
    private readonly float _width48 = -1f, _height4C = -1f;
    /// <summary>+0x50.</summary>
    public readonly EnbLightClass Light50;
    /// <summary>+0x54: stands for the target's render object, which stays in the world.</summary>
    public readonly EnbProxyRenderObj Proxy54;

    /// <summary>005C2CD0 (RET 4) with 005C2000 (raw).</summary>
    public EnbTargetSceneMonitor(EnbTargetDisplay owner)
    {
        _owner04 = owner;
        Light50 = new EnbLightClass(0);
        Scene0C = new EnbSimpleSceneClass();
        Scene0C.SetFogEnable(false);
        Scene0C.SetAmbient(new Vector3(0.2f, 0.2f, 0.2f));
        Camera08 = new EnbCameraClass
        {
            ViewportMin = new Vector2(BitConverter.Int32BitsToSingle(0x3E99999A), BitConverter.Int32BitsToSingle(0x3F300001)),
            ViewportMax = new Vector2(BitConverter.Int32BitsToSingle(0x3EF00000), BitConverter.Int32BitsToSingle(0x3F600001)),
            ProjectionValid = false
        };
        float wide = BitConverter.Int32BitsToSingle(0x3F63126F);
        Camera08.SetProjectionBounds(new Vector2(-wide, -0.5f), new Vector2(wide, 0.5f));
        Camera08.SetClipPlanes(5f, 5000f);
        Light50.Intensity = 1f;
        Light50.SetForceVisible(true);
        Light50.AttenuationStart = 1e6f;
        Light50.AttenuationEnd = 1e6f;
        Light50.Ambient = default;
        Light50.Specular = default;
        Light50.Diffuse = Vector3.One;
        Light50.SetTransform(EnbMatrix3D.Identity);
        Light50.AddToScene(Scene0C);
        // Without the part retail reads through the null: the display's Load has told of it, for the button is on the same one.
        _glass44 = owner.ModelA0!.GetSubObjectByName("scanner_click");
        if (_glass44 is { } glass)
        {
            var extent = glass.GetBoundingBox().Extent;
            _width48 = extent.X + extent.X;
            _height4C = extent.Y + extent.Y;
        }
        Proxy54 = new EnbProxyRenderObj(true);
    }

    /// <summary>vt+0 005C2D90 -&gt; 005C2DC0, 005C2470.</summary>
    public override void Destroy()
    {
        Proxy54.ReleaseRef();
        Light50.ReleaseRef();
        _glass44?.ReleaseRef();
        _glass44 = null;
        Scene0C.ReleaseRef();
        Camera08.ReleaseRef();
    }

    /// <summary>vt+0x30 005C2E40.</summary>
    private EnbProxyRenderObj? Shown => Proxy54.Wrapped is null ? null : Proxy54;

    /// <summary>vt+0x14 005C25A0.</summary>
    public override bool IsAvailable => Proxy54.Wrapped is not null;

    /// <summary>vt+4 005C2E60: an object without a render object is asserted (line 0x13F).</summary>
    public override void SetTarget(EnbClientGameObject? target)
    {
        var robj = target?.RenderObject;
        if (target is not null && robj is null) EnbRetailReport.ReportAssertionFailure(0x00B82664, File, 0x13F);
        Proxy54.SetWrapped(robj);
        _seenOf = null;
    }

    /// <summary>vt+8 005C2ED0 with 005C25C0 (raw): into its scene, and the scene onto the glass, over the model's own level (or that of its part "FRAME_SELECT", else 9), with a tenth of the
    /// polygons the player gives space. The light is the sector's first one.</summary>
    public override void Show()
    {
        if (Shown is not { } shown) return;
        if (shown.PeekScene() is null) shown.AddToScene(Scene0C);
        _isApart = _owner04.IsUnseen;
        if (_isApart) Camera08.SetProjectionBounds(new Vector2(-0.5f, -0.5f), new Vector2(0.5f, 0.5f)); // as wide as it is high there
        else PutOnGlass();
        var client = _owner04.Client40?.GetSClient();
        if (client is null || !client.GetSectorLight(out var colour, out float intensity)) return;
        Light50.Diffuse = colour;
        Light50.Intensity = intensity;
    }

    /// <summary>Not in the original client: it is in its scene, and that is not on the glass, for nobody sees the scanner.</summary>
    private bool _isApart;

    /// <summary>So many radii before a ball the camera of Next's own frame stands: it touches the edges at the root of 5, 2.24, and what moves in it has a little room.</summary>
    private const float ApartWay = 2.35f;

    // Of which thing, in which state, the ball is: measured when that is another one, not in each picture. A gate that opens moves its parts for some seconds, so it is looked at some times more then; the camera follows softly.
    private const uint LookEvery = 250, LookFor = 6000;
    private const float FollowsIn = 300f;
    private EnbRenderObjClass? _seenOf;
    private int _seenState;
    private uint _seenSince, _seenAt, _seenStep;
    private bool _hasSeen;
    private EnbSphereClass _seen, _seenNow;

    private bool FindSeen(EnbRenderObjClass thing)
    {
        // A ship gets its wings and engines one after the other; a gate has other states.
        int state = thing.GetNumSubObjects();
        if (thing is EnbRslRenderObjClass { States: { } states })
            for (var node = states.ActiveHead.Next; node is { Next: not null }; node = node.Next) state = unchecked(state * 31 + ((EnbRenderStateClass)node).Id);
        uint now = EnbTimerOrigin.GetMilliseconds(), passed = now - _seenStep;
        _seenStep = now;
        if (_seenOf != thing)
        {
            (_seenOf, _seenState, _seenSince, _seenAt) = (thing, state, now - LookFor, now);
            _hasSeen = EnbSeenBounds.Measure(thing, out _seenNow);
            _seen = _seenNow;
            return _hasSeen;
        }

        if (state != _seenState) (_seenState, _seenSince, _seenAt) = (state, now, now - LookEvery);
        if (now - _seenSince < LookFor && now - _seenAt >= LookEvery)
        {
            _seenAt = now;
            bool had = _hasSeen;
            _hasSeen = EnbSeenBounds.Measure(thing, out _seenNow);
            if (!had) _seen = _seenNow;
        }

        float part = 1f - MathF.Exp(-(float)passed / FollowsIn);
        _seen.Center += (_seenNow.Center - _seen.Center) * part;
        _seen.Radius += (_seenNow.Radius - _seen.Radius) * part;
        return _hasSeen;
    }

    // The rest of 005C25C0 but for the light.
    private void PutOnGlass()
    {
        var model = _owner04.ModelA0!;
        int level = model.GetStaticSortLevel();
        if (level == 0 && model.GetSubObjectByName("FRAME_SELECT") is { } frame)
        {
            level = frame.GetStaticSortLevel();
            frame.ReleaseRef();
        }
        if (level == 0) level = 9;
        var client = _owner04.Client40?.GetSClient();
        _owner04.View48?.AddPipScene(Scene0C, Camera08, Polygons, (uint)level);
        var place = _glass44 is { } glass ? PlaceOf(glass) : default;
        float left = place.X - _width48 * 0.5f + 320f, top = 240f - (_height4C * 0.5f + place.Y);
        Camera08.ViewportMin = new Vector2(left * s_perWidth, top * s_perHeight);
        Camera08.ViewportMax = new Vector2((left + _width48) * s_perWidth, (top + _height4C) * s_perHeight);
        Camera08.ProjectionValid = false;
        float half = (float)(0.5 / _height4C) * _width48;
        Camera08.SetProjectionBounds(new Vector2(-half, -0.5f), new Vector2(half, 0.5f));
    }

    // In 005C25C0: a tenth of the polygons of space.
    internal int Polygons => (int)EnbX87.Ftol((_owner04.Client40?.GetSClient()?.SpacePolygons ?? 0) * 0.1f);

    /// <summary>vt+0xC 005C28D0.</summary>
    public override void Hide()
    {
        if (Shown is { } shown && shown.PeekScene() is not null) shown.RemoveFromScene();
        if (!_isApart) _owner04.View48?.RemovePipScene(Scene0C);
    }

    /// <summary>vt+0x10 005C2F00 (raw): where the target is and from where the player sees it. When the target has another render object by now, it is put out and in again, but the old one
    /// stays in it until the target is chosen anew, as in retail.</summary>
    public override void Step()
    {
        if (_owner04.Target88 is { } target)
        {
            if (Proxy54.Wrapped != target.RenderObject)
            {
                Hide();
                Show();
            }
            Proxy54.SetTransform(target.GetTransform28(true));
            _eye10 = (_owner04.Client40?.GetPlayerObject() ?? target).GetTransform28(true);
        }
        else if (Proxy54.Wrapped is not null)
        {
            Hide();
            Show();
        }
        PlaceCamera();
    }

    /// <summary>005C2920 (raw): on the line from the player to the target, 1.8 of its radii before it; the light with it. An object without a radius gets that of its particles (00496E90).</summary>
    private void PlaceCamera()
    {
        if (Shown is not { } shown)
        {
            Camera08.SetClipPlanes(s_near, s_far);
            return;
        }
        var place = PlaceOf(shown);
        var sphere = shown.GetBoundingSphere();
        if (!(sphere.Radius > 0f)) AddParticles(ref sphere, shown);
        float whole = sphere.Radius;
        bool apart = _isApart && FindSeen(Proxy54.Wrapped!);
        if (apart)
        {
            shown.ValidateTransform();
            sphere = _seen with { Center = shown.Transform.RotateVector(_seen.Center) + place };
        }

        var at = EnbRingRenderObjClass.ObjLookAt(new Vector3(_eye10.M14, _eye10.M24, _eye10.M34), sphere.Center);
        float way = apart ? sphere.Radius * ApartWay : (float)(sphere.Radius * 1.8);
        at.M14 = at.M13 * way + sphere.Center.X;
        at.M24 = sphere.Center.Y + at.M23 * way;
        at.M34 = sphere.Center.Z + at.M33 * way;
        Camera08.SetTransform(at);
        if (apart)
        {
            Camera08.SetClipPlanes(MathF.Max(MathF.Min(1f, way * 0.1f), way - 2f * sphere.Radius), way + 2f * whole);
            Light50.SetTransform(at);
            return;
        }

        float x = at.M14 - place.X, y = at.M24 - place.Y, z = at.M34 - place.Z;
        float distance = MathF.Sqrt(z * z + y * y + x * x), wide = sphere.Radius + sphere.Radius, far = wide + distance;
        if (MathF.Abs(Camera08.ZFar - far) > 0.0001)
        {
            float near = distance - wide;
            Camera08.SetClipPlanes(1f > near ? 1f : near, far);
        }
        Light50.SetTransform(at);
    }

    /// <summary>00496E90(sphere, object) (shared\ro_funcs.cpp; raw): the object's own sphere, grown by those of the particles of its emitters. An emitter
    /// without any is reported (line 0x19B).</summary>
    private static void AddParticles(ref EnbSphereClass sphere, EnbRenderObjClass obj)
    {
        sphere = obj.GetBoundingSphere();
        int count = obj.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var part = obj.GetSubObject(i);
            if (part is EnbParticleEmitterClass emitter)
            {
                if (emitter.Buffer is { } buffer) Grow(ref sphere, buffer.GetBoundingSphere());
                else EnbRetailReport.ReportFailIfTriggered(0x00B7257C, 0x00B724F0, 0x19B);
            }
            part?.ReleaseRef();
        }
    }

    internal static void Grow(ref EnbSphereClass sphere, in EnbSphereClass other)
    {
        if (other.Radius == 0f || float.IsNaN(other.Radius)) return;
        var way = other.Center - sphere.Center;
        float distance = MathF.Sqrt(way.X * way.X + way.Y * way.Y + way.Z * way.Z);
        if (distance == 0f || float.IsNaN(distance))
        {
            if (sphere.Radius <= other.Radius) sphere.Radius = other.Radius;
            return;
        }
        float radius = (other.Radius + sphere.Radius + distance) * 0.5f;
        if (radius < sphere.Radius) return;
        if (radius < other.Radius)
        {
            sphere = other;
            return;
        }
        float part = (radius - sphere.Radius) / distance;
        sphere.Center = way * part + sphere.Center;
        sphere.Radius = radius;
    }
}

/// <summary>What there is to know of the target besides its looks, as lines of text over the glass (0xC bytes, vtable 00AF3B78; ui_mfdm.cpp 005C3650..005C3900): now only what can be mined
/// from it. Type: +0xC.</summary>
public sealed class EnbTargetContextMonitor(EnbTargetDisplay owner) : EnbTargetMonitor
{
    /// <summary>+4.</summary>
    private readonly EnbTargetDisplay _owner04 = owner;
    /// <summary>+8, counted in retail: this one is its only owner.</summary>
    public EnbTargetContext? Context08 { get; private set; }

    /// <summary>vt+0 005C36A0 -&gt; 005C36D0.</summary>
    public override void Destroy()
    {
        Context08?.Destroy();
        Context08 = null;
    }

    /// <summary>vt+4 005C3790: no player's object: none.</summary>
    public override void SetTarget(EnbClientGameObject? target)
    {
        EnbTargetContext? context = null;
        if (target is not null && _owner04.Client40?.GetPlayerObject() is not null) context = EnbTargetContext.Create(target, _owner04);
        Context08?.Destroy();
        Context08 = context;
    }

    /// <summary>vt+8 005C38A0.</summary>
    public override void Show() => Context08?.Show();
    /// <summary>vt+0xC 005C38C0.</summary>
    public override void Hide() => Context08?.Hide();
    /// <summary>vt+0x10 005C38E0.</summary>
    public override void Step() => Context08?.Step();
    /// <summary>vt+0x14 005C3900.</summary>
    public override bool IsAvailable => Context08 is not null;
}
