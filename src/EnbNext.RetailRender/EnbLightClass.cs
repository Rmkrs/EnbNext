using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>LightClass (0xE8; vtables 00B11B20 / +8 00B11B0C / +0x10 00B11B08), a render object: the reference count +0x04
/// and the transform +0x1C..+0x48 are the base's (the translation is the position 009261C0 reads).</summary>
public sealed class EnbLightClass : EnbRenderObjClass
{
    /// <summary>+0x8C: 0 point, 1 directional, 2 spot.</summary>
    public int Type;
    /// <summary>+0x98</summary>
    public float Intensity;
    /// <summary>+0x9C</summary>
    public Vector3 Ambient;
    /// <summary>+0xA8</summary>
    public Vector3 Diffuse;
    /// <summary>+0xB4</summary>
    public Vector3 Specular;
    /// <summary>+0xC8</summary>
    public float AttenuationStart;
    /// <summary>+0xCC</summary>
    public float AttenuationEnd;
    /// <summary>+0xD0: theta and phi.</summary>
    public float SpotAngle;
    /// <summary>+0xD4</summary>
    public float SpotCosine;
    /// <summary>+0xD8</summary>
    public float Falloff;
    /// <summary>+0xDC</summary>
    public Vector3 Direction;

    /// <summary>00953600(type) over the base 00941880: intensity 1, ambient / diffuse / specular white, attenuation 50..100,
    /// spot angle pi/4 with its cosine, falloff 1, direction (0, 0, 1); a directional light (type 1) is force-visible
    /// (Bits 0x800). +0x90, +0x94, +0xC0 and +0xC4 are written 0 and are not ported.</summary>
    public EnbLightClass(int type)
    {
        Type = type;
        Intensity = 1f;
        Ambient = Vector3.One;
        Diffuse = Vector3.One;
        Specular = Vector3.One;
        AttenuationStart = 50f;
        AttenuationEnd = 100f;
        SpotAngle = 0.7853982f;
        SpotCosine = 0.70710677f;
        Falloff = 1f;
        Direction = new Vector3(0f, 0f, 1f);
        if (type == 1) Bits |= EnbRenderObjBits.ForceVisible;
    }

    /// <summary>00953890 (LightClass's assignment; 00941A60): nothing when the source is this light; else the base
    /// 00941A60, then +0x8C..+0xE4 copied word by word: the type, intensity, ambient, diffuse, specular, attenuation, spot
    /// angle and cosine, falloff and the direction (+0x90, +0x94, +0xC0 and +0xC4 are copied too; 00953600 writes them 0
    /// and they are not ported). The transform is not copied.</summary>
    public EnbLightClass Assign(EnbLightClass source)
    {
        if (ReferenceEquals(this, source)) return this;
        AssignBase(source);
        Type = source.Type;
        Intensity = source.Intensity;
        Ambient = source.Ambient;
        Diffuse = source.Diffuse;
        Specular = source.Specular;
        AttenuationStart = source.AttenuationStart;
        AttenuationEnd = source.AttenuationEnd;
        SpotAngle = source.SpotAngle;
        SpotCosine = source.SpotCosine;
        Falloff = source.Falloff;
        Direction = source.Direction;
        return this;
    }

    /// <summary>The copy constructor 00953750: the base's default constructor 00941880 (not its copy: the transform,
    /// bits and bounds start as a new object's, and no force-visible bit is set), then +0x8C..+0xE4 copied word by word:
    /// the type, intensity, ambient, diffuse, specular, attenuation, spot angle and cosine, falloff and the direction
    /// (+0x90, +0x94, +0xC0 and +0xC4 are copied too and are not ported); the vtables last.</summary>
    private EnbLightClass(EnbLightClass source)
    {
        Type = source.Type;
        Intensity = source.Intensity;
        Ambient = source.Ambient;
        Diffuse = source.Diffuse;
        Specular = source.Specular;
        AttenuationStart = source.AttenuationStart;
        AttenuationEnd = source.AttenuationEnd;
        SpotAngle = source.SpotAngle;
        SpotCosine = source.SpotCosine;
        Falloff = source.Falloff;
        Direction = source.Direction;
    }

    /// <summary>vt+0x08: a new 0xE8 object by the copy constructor 00953750.</summary>
    public override EnbRenderObjClass Clone() => new EnbLightClass(this);

    /// <summary>vt+0x0C 004814C0: 0xE.</summary>
    public override int GetClassId() => 0xE;

    /// <summary>vt+0x24 004814E0: nothing.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo) { }

    /// <summary>vt+0x58: the base 00942190, then scene vt+0x3C Register(this, 1) (the light list).</summary>
    public override void SetSceneField(IEnbSceneClass? scene)
    {
        base.SetSceneField(scene);
        scene?.Register(this, 1);
    }

    /// <summary>vt+0x5C: scene vt+0x40 Unregister(this, 1), then the base 009421A0.</summary>
    public override void ClearSceneField(IEnbSceneClass? scene)
    {
        scene?.Unregister(this, 1);
        base.ClearSceneField(scene);
    }

    /// <summary>vt+0xF8: centre 0, radius +0xCC.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere)
    {
        sphere.Center = Vector3.Zero;
        sphere.Radius = AttenuationEnd;
    }

    /// <summary>vt+0xFC: centre 0, extent +0xCC on each axis.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box)
    {
        box.Center = Vector3.Zero;
        box.Extent = new Vector3(AttenuationEnd, AttenuationEnd, AttenuationEnd);
    }
}
