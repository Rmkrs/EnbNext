using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>UVController (0xC bytes, vtables 00AEAA18 and 00AEAA20; uvcontrl.cpp): the offset of a texture of an object, set from outside in place of running by itself. A field of its one
/// owner here, as its parts are managed. Never copied. Type: +0xC.</summary>
public struct EnbUvController
{
    /// <summary>00B72E64: uvcontrl.cpp.</summary>
    private const uint File = 0x00B72E64;

    /// <summary>The owner's pointer is not 0.</summary>
    public bool Present;
    /// <summary>+4: the object, counted.</summary>
    public EnbRenderObjClass? Object04;
    /// <summary>+8: the mapper of its texture, counted.</summary>
    public EnbLinearOffsetMapperClass? Mapper08;

    /// <summary>004A1240(object, vertex material, stage) (RET 0xC) with 004A10D0: the linear offset mapper (id 1) of that stage, which stands still from now on. None of any kind is
    /// reported ("!mapper" 00B72E50, line 0x70; one of another kind 00B72E28, line 0x71), then "!Mapper" (00B72E94, line 0x80). An object without a material info or without that
    /// material ends the client in retail: refused, reported as one without a mapper.</summary>
    public EnbUvController(EnbRenderObjClass robj, int material, int stage)
    {
        Present = true;
        Object04 = robj;
        robj.AddRef();
        Mapper08 = Find<EnbLinearOffsetMapperClass>(robj, material, stage, 1);
        if (Mapper08 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B72E94, File, 0x80);
            return;
        }
        Mapper08.UPerMs = 0f * -0.001f;
        Mapper08.VPerMs = 0f * -0.001f;
    }

    /// <summary>004A10D0(object, vertex material, stage, mapper id) (RET 0x10): the mapper, counted.</summary>
    internal static T? Find<T>(EnbRenderObjClass robj, int material, int stage, int id) where T : EnbTextureMapperClass
    {
        T? mapper = null;
        var info = robj.GetMaterialInfo();
        var found = !info.IsNull && material < info.VertexMaterials.Count ? info.VertexMaterials[material]?.Mappers[stage] : null;
        if (found is null) EnbRetailReport.ReportFailIfTriggered(0x00B72E50, File, 0x70);
        else if (found.GetMapperId() != id || found is not T right) EnbRetailReport.ReportFailIfTriggered(0x00B72E28, File, 0x71);
        else
        {
            right.AddRef();
            mapper = right;
        }
        if (!info.IsNull) info.ReleaseRef();
        return mapper;
    }

    /// <summary>004A1080, the destructor, and the end of its block.</summary>
    public void Release()
    {
        Mapper08?.ReleaseRef();
        Mapper08 = null;
        Object04?.ReleaseRef();
        Object04 = null;
        Present = false;
    }

    /// <summary>004A13A0(offset) (thunk 00409453, RET 4; raw): no mapper: reported (line 0x94).</summary>
    public readonly void SetOffset(float u, float v)
    {
        if (Mapper08 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B72E94, File, 0x94);
            return;
        }
        Mapper08.UCurrent = u;
        Mapper08.VCurrent = v;
    }
}

/// <summary>UVController (0xC bytes, vtable 00AEAA24; uvcontrl.cpp): which picture of a texture with many an object shows, set from outside. A field of its one owner here, as <see
/// cref="EnbUvController"/>. Never copied. Type: +0xC.</summary>
public struct EnbUvFrameController
{
    /// <summary>00B72E64: uvcontrl.cpp.</summary>
    private const uint File = 0x00B72E64;

    /// <summary>The owner's pointer is not 0.</summary>
    public bool Present;
    /// <summary>+4: the object, counted.</summary>
    public EnbRenderObjClass? Object04;
    /// <summary>+8: the mapper of its texture, counted.</summary>
    public EnbGridMapperClass? Mapper08;

    /// <summary>004A13F0(object, vertex material, stage) (thunk 00401C62, RET 0xC; raw) with 004A10D0: the grid mapper (id 9) of that stage, which stands still from now on (00933820). None
    /// is reported ("!Mapper" 00B72E94, line 0x9F); an object without a material as in <see cref="EnbUvController"/>.</summary>
    public EnbUvFrameController(EnbRenderObjClass robj, int material, int stage)
    {
        Present = true;
        Object04 = robj;
        robj.AddRef();
        Mapper08 = EnbUvController.Find<EnbGridMapperClass>(robj, material, stage, 9);
        if (Mapper08 is null) EnbRetailReport.ReportFailIfTriggered(0x00B72E94, File, 0x9F);
        else Mapper08.SetFramesPerSecond(0f, EnbTextureMapperClass.ConstructionTime());
    }

    /// <summary>004A1500, the destructor, and the end of its block.</summary>
    public void Release()
    {
        Mapper08?.ReleaseRef();
        Mapper08 = null;
        Object04?.ReleaseRef();
        Object04 = null;
        Present = false;
    }

    /// <summary>004A1550(picture) (thunk 0041638D, RET 4; raw): no mapper: reported (line 0xA5).</summary>
    public readonly void SetFrame(int picture)
    {
        if (Mapper08 is null) EnbRetailReport.ReportFailIfTriggered(0x00B72E94, File, 0xA5);
        else Mapper08.Frame = unchecked((uint)picture);
    }
}

/// <summary>A button whose texture can run (0x80 bytes, vtable 00AFB278, 44 slots; gd_slot_data.cpp). It notes what the mouse did for a window that asks once a frame. Made with the
/// windows of the abilities, the cockpit, the hold, the station and the character screens, and as the base of the buffs. Type: +0x80.</summary>
public class EnbMovingButtonGadget : EnbUiButtonGadget
{
    /// <summary>+0x64..+0x66: a button went down on it, is held, was let go, since <see cref="Forget"/>.</summary>
    public bool Pressed64, Held65, Released66;
    /// <summary>+0x68: what moves the texture.</summary>
    public EnbUvController Texture68;
    /// <summary>+0x6C: how long it has run, in seconds.</summary>
    public float Time6C;
    /// <summary>+0x70: how fast.</summary>
    public float Speed70;
    /// <summary>+0x74: it runs.</summary>
    public bool Runs74;
    /// <summary>+0x78 / +0x7C: which way.</summary>
    public readonly int WayU78, WayV7C;

    /// <summary>00671300(object, textured, layer, u, v, looks) (RET 0x18; raw): the events 0x77.</summary>
    public EnbMovingButtonGadget(EnbRenderObjClass? robj, EnbRenderObjClass? textured, in EnbRenderLayer layer, int wayU, int wayV, uint looks) : base(robj, in layer, 0x77, looks)
    {
        (WayU78, WayV7C) = (wayU, wayV);
        if (textured is not null) Texture68 = new EnbUvController(textured, 0, 0);
    }

    /// <summary>00671410(object, textured, u, v, looks) (RET 0x14): without a layer.</summary>
    public EnbMovingButtonGadget(EnbRenderObjClass? robj, EnbRenderObjClass? textured, int wayU, int wayV, uint looks) : base(robj, 0x77, looks)
    {
        (WayU78, WayV7C) = (wayU, wayV);
        if (textured is not null) Texture68 = new EnbUvController(textured, 0, 0);
    }

    /// <summary>vt+0 006713E0 -&gt; 006714F0.</summary>
    protected override void Destruct()
    {
        if (Texture68.Present) Texture68.Release();
        base.Destruct();
    }

    /// <summary>vt+0x2C 00671570(event, x, y, events) (RET 0x10; raw): a button's (0066B910), whose answer is not asked for; a press, a held button and a release are noted, each of either
    /// button, whoever holds it. Nothing else, so the wheel is not told.</summary>
    public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
    {
        if (!IsEnabled() || (events & 0x77) == 0) return false;
        PressButton(ref e, x, y, events);
        if ((events & 0x11) != 0) Pressed64 = true;
        else if ((events & 0x22) != 0) Held65 = true;
        else Released66 = true;
        return true;
    }

    /// <summary>0066B910 for the classes on this one.</summary>
    protected bool PressButton(ref EnbInputEvent e, float x, float y, uint events) => base.OnEvent(ref e, x, y, events);

    /// <summary>00671630: what the mouse did is forgotten.</summary>
    public void Forget() => Pressed64 = Held65 = Released66 = false;

    /// <summary>vt+0xA4 00671650(speed) (RET 4): the texture runs.</summary>
    public virtual void Run(float speed) => (Runs74, Speed70) = (true, speed);

    /// <summary>vt+0xA8 00671670 (raw): it stands, at the beginning. Without a texture retail reads through a null: refused, reported ("!Mapper" of <see
    /// cref="EnbUvController.SetOffset"/>).</summary>
    public virtual void Stop()
    {
        Runs74 = false;
        Time6C = 0f;
        Speed70 = 0f;
        Texture68.SetOffset(0f, 0f);
    }

    /// <summary>vt+0xAC 006716B0 (raw), once a frame.</summary>
    public virtual void Step()
    {
        if (!Texture68.Present || !Runs74) return;
        Time6C = FrameSeconds() + Time6C;
        float way = Time6C * Speed70;
        float u = EnbX87.MulI32(WayU78, way);
        Texture68.SetOffset(u, EnbX87.MulI32(WayV7C, way));
    }

    /// <summary>00671740(on, speed) (RET 8): dark, and its texture runs; or as it was. The steering buttons of the cockpit (00581670).</summary>
    public void RunDimmed(bool on, float speed)
    {
        if (on)
        {
            Run(speed);
            Dim();
        }
        else
        {
            Stop();
            Undim();
        }
    }

    /// <summary>00BFAE3C less 00BFAE40, times 00AEDC40.</summary>
    protected static float FrameSeconds()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        return EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
    }
}

/// <summary>What <see cref="EnbWarpButtonGadget"/> shows (+0x84).</summary>
public enum EnbWarpButtonState
{
    /// <summary>The bar is empty.</summary>
    Empty = 0,
    /// <summary>It fills until the time that is given.</summary>
    Fills = 1,
    /// <summary>The light goes up and down, after a flash of the button.</summary>
    Pulses = 2, PulsesToo = 3,
    /// <summary>It empties until the time that is given.</summary>
    Empties = 4,
    /// <summary>The bar is full.</summary>
    Full = 5,
}

/// <summary>The warp button of the cockpit (0x94 bytes, vtable 00AFBB58; gd_uisld.cpp): a bar of light in it fills while the ship prepares to warp. One, made with the cockpit (0057DD20
/// +0xB4), stepped once a frame (00581670). Type: +0x94.</summary>
public class EnbWarpButtonGadget : EnbMovingButtonGadget
{
    /// <summary>00AFA27C: the texture's offset for a full bar.</summary>
    private const float FullBar = 0.46f;

    /// <summary>+0x80: the bar, counted.</summary>
    public EnbRenderObjClass? Bar80;
    /// <summary>+0x84.</summary>
    public EnbWarpButtonState State84;
    /// <summary>+0x88: the seconds from the call to <see cref="Until8C"/>.</summary>
    public float Duration88;
    /// <summary>+0x8C.</summary>
    public uint Until8C;
    /// <summary>+0x90: what is left of the flash, in seconds.</summary>
    public float Flash90;

    /// <summary>00676000(object, bar, layer) (RET 0xC): the bar red.</summary>
    public EnbWarpButtonGadget(EnbRenderObjClass? robj, EnbRenderObjClass? bar, in EnbRenderLayer layer) : base(robj, bar, in layer, 0, 0, DimsHeld | DimsOff)
    {
        Bar80 = bar;
        bar?.AddRef();
        LightBar(1f);
    }

    /// <summary>vt+0 006760D0 -&gt; 00676100.</summary>
    protected override void Destruct()
    {
        Bar80?.ReleaseRef();
        Bar80 = null;
        base.Destruct();
    }

    private void LightBar(float red) => EnbEffectMaterials.SetEmissiveRecursive(Bar80, red, 0f, 0f);

    /// <summary>00676190(state, until) (RET 8; raw): filling and emptying towards a time that is over, or that is 0x80000000 and more, is the state 0. The pulse begins with a
    /// flash.</summary>
    public void SetState(EnbWarpButtonState state, uint until)
    {
        State84 = state;
        Until8C = until;
        Time6C = 0f;
        if (state is EnbWarpButtonState.Fills or EnbWarpButtonState.Empties)
        {
            Speed70 = 0f;
            uint now = EnbW3DAssetManager.Instance!.Dx8!.TextureClock;
            if (until < 0x80000000 && until > now) Duration88 = EnbX87.MulU32(until - now, 0.001f);
            else State84 = EnbWarpButtonState.Empty;
        }
        else if (state is EnbWarpButtonState.Pulses or EnbWarpButtonState.PulsesToo) Flash90 = 1f;
        if (!Texture68.Present) return;
        if (State84 == EnbWarpButtonState.Full) Texture68.SetOffset(0f, FullBar);
        else if (State84 == EnbWarpButtonState.Empty) Texture68.SetOffset(0f, 0f);
    }

    /// <summary>vt+0xAC 006762B0 (raw), once a frame: the flash goes from red to the colour of its state. Then, while it runs: the bar's length, or its light, which goes up and down with
    /// the cosine of eight times the time and the speed.</summary>
    public override void Step()
    {
        float seconds = FrameSeconds();
        if (Flash90 > 0f)
        {
            float other = 1f - Flash90;
            SetEmissive(new Vector3(1f, other, other));
            float left = Flash90 - seconds;
            if (0f > left) left = 0f;
            Flash90 = left;
            if (!(left < 0f || left > 0f)) SetEmissive(IsEnabled() ? GetPlainColour() : GetDimColour());
        }
        if (!Texture68.Present || !Runs74) return;
        if (State84 is EnbWarpButtonState.Fills or EnbWarpButtonState.Empties)
        {
            Time6C = seconds + Time6C;
            float part = Time6C / Duration88;
            if (!(1f >= part)) part = 1f;
            if (State84 == EnbWarpButtonState.Fills)
            {
                Texture68.SetOffset(0f, part * FullBar);
                return;
            }
            Texture68.SetOffset(0f, (1f - part) * FullBar);
            LightBar(1f);
            return;
        }
        float phase = seconds * Speed70;
        phase *= 8f;
        phase += Time6C;
        Time6C = phase;
        LightBar((float)(Math.Cos((double)phase) + 1.0) * 0.5f);
    }
}
