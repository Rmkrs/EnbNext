using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A gauge (0x6C bytes, vtable 00AFA1AC, 43 slots; gd_gauge.cpp): an object whose first texture is moved up as far as the value, 0 to 1, says. Made with a line of the factions
/// (0058E210, two) and with what draws a skill in a slot (006A5EA0, one). Type: +0x6C.</summary>
public class EnbGaugeGadget : EnbRenderObjectGadget
{
    /// <summary>00B8CFFC: gd_gauge.cpp.</summary>
    private protected const uint File = 0x00B8CFFC;
    /// <summary>00AFA27C: the texture's offset for a full gauge.</summary>
    private protected const float Full = 0.46f;

    /// <summary>+0x60: it has an object.</summary>
    public bool Present60;
    /// <summary>+0x64: what moves the texture.</summary>
    public EnbUvController Texture64;
    /// <summary>+0x68.</summary>
    public float Value68 = -1f;

    /// <summary>00669570(object, name) (thunk 004035A8, RET 8): with a name the part of the object that has it; none is no gauge. The slots are this class's own here.</summary>
    public EnbGaugeGadget(EnbRenderObjClass? robj, string? name) : base(null, 0)
    {
        if (robj is null) return;
        if (string.IsNullOrEmpty(name)) robj.AddRef();
        else robj = robj.GetSubObjectByName(PartName(name, 0, 0x41));
        if (robj is null) return;
        SetGauge(robj, true);
        robj.ReleaseRef();
    }

    /// <summary>The name with the part's number for its %d (00A266DA into 0x20 bytes and the one behind them, which is asked for a letter: "!obj_name[size]" 00B8CFE8). More than 0x20 letters are asserted.</summary>
    private protected static string PartName(string name, int part, int line)
    {
        name = name.Replace("%d", part == 0 ? "0" : "1");
        if (name.Length > 0x20) EnbRetailReport.ReportAssertionFailure(0x00B8CFE8, File, line);
        return name;
    }

    /// <summary>vt+0 006696B0 -&gt; 006696E0.</summary>
    protected override void Destruct()
    {
        if (Texture64.Present) Texture64.Release();
        base.Destruct();
    }

    /// <summary>vt+0x24 00669760(position, frame, with arrows) (RET 0xC): only what flashes with arrows.</summary>
    public override EnbRenderObjClass? GetFlashObject(ref Vector3 position, ref float frame, bool arrows)
        => arrows ? base.GetFlashObject(ref position, ref frame, arrows) : null;

    /// <summary>vt+0x94 00669790(object) (RET 4; raw): its materials become its own, and the gauge is empty. A gauge that has an object already is asserted ("!Current.Gauge" 00B8D05C,
    /// line 0x65); one that is empty then leaves the new texture where it is, as in retail.</summary>
    public override void SetObject(EnbRenderObjClass? robj) => SetGauge(robj, false);

    private void SetGauge(EnbRenderObjClass? robj, bool own)
    {
        base.SetObject(robj);
        Present60 = robj is not null;
        if (robj is not null)
        {
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(robj, true);
            if (Texture64.Present) EnbRetailReport.ReportAssertionFailure(0x00B8D05C, File, 0x65);
        }
        if (Texture64.Present) Texture64.Release();
        if (robj is null) return;
        Texture64 = new EnbUvController(robj, 0, 0);
        if (own) SetValueHere(0f);
        else SetValue(0f);
    }

    /// <summary>vt+0x74 0051ADC0: nothing. It is a part of a model, and in the scene with that.</summary>
    public override void AddToLayer() { }
    /// <summary>vt+0x78 006607D0.</summary>
    public override void RemoveFromLayer() => StopFlash();

    /// <summary>0 to 1; what is no number is 0.</summary>
    private protected static float Clamp(float value) => !(value >= 0f) ? 0f : value > 1f ? 1f : value;

    /// <summary>vt+0xA4 006698C0(value) (RET 4; raw), once a frame. True: it is another value.</summary>
    public virtual bool SetValue(float value) => SetValueHere(value);

    private protected bool SetValueHere(float value)
    {
        if (!Present60) return false;
        value = Clamp(value);
        if (Value68 == value) return false;
        Texture64.SetOffset(0f, value * Full);
        Value68 = value;
        return true;
    }

    /// <summary>vt+0xA8 00669990(value) (RET 4; raw): the value, whatever it was, and without an object too. Gives it back as it is kept.</summary>
    public virtual float ResetValue(float value)
    {
        value = Clamp(value);
        if (Present60) Texture64.SetOffset(0f, value * Full);
        Value68 = value;
        return value;
    }
}

/// <summary>A gauge with a second one behind it that follows slowly when the value falls (0x88 bytes, vtable 00AFA280; gd_gauge.cpp): what was lost is seen for a while. The two
/// progress bars of the skills (0059E2C0) and, as the base of 00AF5CA0, the ship's reactor, shield and hull (005DBFC0): five with the cockpit. Type: +0x88.</summary>
public class EnbTrailingGaugeGadget : EnbGaugeGadget
{
    /// <summary>38D1B717: a ten thousandth of the gauge in a millisecond.</summary>
    private const float Rate = 0.0001f;

    /// <summary>+0x6C: what moves the second one's texture.</summary>
    public EnbUvController Trail6C;
    /// <summary>+0x70: what the second one shows.</summary>
    public float Shown70 = -1f;
    /// <summary>+0x74: its way to the value.</summary>
    public EnbAccelerator Way74;
    /// <summary>+0x84: added to it.</summary>
    public float Added84;

    /// <summary>00669A30(object, name) (RET 8; raw): the parts 0 and 1 of the name ("reactor_bar_%d"). Without the second one it is a plain gauge.</summary>
    public EnbTrailingGaugeGadget(EnbRenderObjClass? robj, string name) : base(robj, name)
    {
        if (!Present60) return;
        if (robj!.GetSubObjectByName(PartName(name, 1, 0x9D)) is { } trail)
        {
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(trail, true);
            Trail6C = new EnbUvController(trail, 0, 0);
            trail.ReleaseRef();
            Way74.Construct(0f, 0f, Rate);
        }
        SetTrailingValue(0f);
    }

    /// <summary>vt+0 00669BA0 -&gt; 00669BD0.</summary>
    protected override void Destruct()
    {
        if (Trail6C.Present) Trail6C.Release();
        base.Destruct();
    }

    /// <summary>vt+0xA4 00669C70(value) (RET 4; raw), once a frame, as the second one moves with the time: at once when the value rises, by the rate when it falls.</summary>
    public override bool SetValue(float value) => SetTrailingValue(value);

    private bool SetTrailingValue(float value)
    {
        bool changed = SetValueHere(value);
        if (changed)
        {
            if (Value68 > Shown70) Way74.Construct(Value68, Value68, Rate);
            else Way74.SetTarget(Value68, Rate);
        }
        if (!Trail6C.Present) return changed;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float time = (float)(double)unchecked(dx8.TextureClock - dx8.PreviousTextureClock);
        float shown = Clamp((Way74.Active ? Way74.Update(time) : Way74.Current) + Added84);
        if (shown == Shown70) return changed;
        Trail6C.SetOffset(0f, shown * Full);
        Shown70 = shown;
        return changed;
    }

    /// <summary>vt+0xA8 00669E70(value) (RET 4; raw): both at once.</summary>
    public override float ResetValue(float value)
    {
        value = base.ResetValue(value);
        if (!Trail6C.Present) return value;
        Way74.Construct(value, value, Rate);
        Trail6C.SetOffset(0f, value * Full);
        Shown70 = value;
        return value;
    }
}
