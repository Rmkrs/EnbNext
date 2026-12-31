namespace EnbNext.RetailRender;

/// <summary>The null render object (0xAC; vtables 00B11388 / 00B11374 at +8 / 00B11370 at +0x10; constructor 00941330
/// over RenderTransformBaseCtor 00941880): +0x8C its name (strcpy of the constructor's text, 0x20 bytes to the end of
/// the object). Built by the RSL object state when no render object of its name loads (0045EF80, with "NULL"
/// 00B6F588).</summary>
public sealed class EnbNullRenderObjClass : EnbRenderObjClass
{
    /// <summary>+0x8C: the name.</summary>
    public string Name;

    /// <summary>00941330(name): the base, the vtables, +0x8C = a copy of the name.</summary>
    public EnbNullRenderObjClass(string name) => Name = name;

    /// <summary>vt+8 = 009414C0: a new 0xAC object over the base constructor with this object's name.</summary>
    public override EnbRenderObjClass Clone() => new EnbNullRenderObjClass(Name);

    /// <summary>vt+0xC = 009414B0: 0x16.</summary>
    public override int GetClassId() => 0x16;

    /// <summary>vt+0x10 = 00941380: +0x8C.</summary>
    public override string? GetName() => Name;

    /// <summary>vt+0xF8 = 00941540: centre 0, radius 0.1f (0x3DCCCCCD).</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere) => sphere = new EnbSphereClass { Radius = 0.1f };

    /// <summary>vt+0xFC = 00941560: centre 0, extent 0.1f each.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box) => box = new EnbAABoxClass { Extent = new System.Numerics.Vector3(0.1f, 0.1f, 0.1f) };

    /// <summary>vt+0x24 = 00941530: nothing.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo) { }
}
