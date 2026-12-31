using System.Globalization;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One of the bars of what the player has learned (0x6C bytes, vtable 00AF15EC; ui_experience.cpp, 0058BFE0..0058C450): its texture is pushed on by the part that is full. Type: base +0x60, +0x6C.</summary>
public sealed class EnbExperienceBarGadget : EnbWindowPartGadget
{
    private const uint NoExists = 0x00B7EFB0;
    /// <summary>00AF16B0: how far the texture goes for a full bar.</summary>
    private const double Way = 0.46;

    /// <summary>+0x60: the model has the bar.</summary>
    public readonly bool Exists60;
    /// <summary>+0x64: its texture.</summary>
    private EnbUvController _texture64;
    /// <summary>+0x68: how much of it is full, 0 to 1; -1 before the first.</summary>
    public float Value68 { get; private set; } = -1f;

    /// <summary>0058BFE0(model, name) (RET 8; raw): empty. No such part: reported (00B7200C, line 0x55), and there is no bar. (No name, line 0x4F, cannot be.)</summary>
    public EnbExperienceBarGadget(EnbRenderObjClass model, string name) : base(null, 0)
    {
        SetSort(-1);
        if (model.GetSubObjectByName(name) is not { } part)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7200C, EnbExperienceBars.File, 0x55);
            return;
        }
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, true);
        Exists60 = true;
        _texture64 = new EnbUvController(part, 0, 0);
        SetObject(part);
        SetValue(0f);
        part.ReleaseRef();
    }

    /// <summary>vt+0 0058C250 -> 0058C280.</summary>
    protected override void Destruct()
    {
        if (_texture64.Present) _texture64.Release();
        base.Destruct();
    }

    /// <summary>vt+0x24 0058C1F0(place, frame, arrows) (RET 0xC): only an arrow points at it; it does not light up.</summary>
    public override EnbRenderObjClass? GetFlashObject(ref System.Numerics.Vector3 position, ref float frame, bool arrows) => arrows ? base.GetFlashObject(ref position, ref frame, arrows) : null;

    /// <summary>In line everywhere (its copy 0058C300 is dead): so much is full; the same as before does nothing. Without the part reported (line 0x6A).</summary>
    public void SetValue(float value)
    {
        if (!Exists60) EnbRetailReport.ReportFailIfTriggered(NoExists, EnbExperienceBars.File, 0x6A);
        else if (Value68 != value)
        {
            _texture64.SetOffset(0f, (float)(value * Way));
            Value68 = value;
        }
    }

    /// <summary>In line everywhere (its copy 0058C390 is dead): empty, whatever it was.</summary>
    public void Clear()
    {
        _texture64.SetOffset(0f, 0f);
        Value68 = 0f;
    }
}

/// <summary>The three bars of what the player has learned, of fight, trade and exploration (0x28 bytes, vtable 00AF16BC over 00AF0DD0; ui_experience.cpp, 0058C450..0058D000), on the buttons of the player's windows and on his sheet. The window has the
/// gadgets borrowed. Managed with its window. Type: +0x28.</summary>
public sealed unsafe class EnbExperienceBars : IEnbExperienceBars
{
    /// <summary>00B7EFBC: ui_experience.cpp.</summary>
    internal const uint File = 0x00B7EFBC;
    /// <summary>00AEA214.</summary>
    private const float Hundred = 100f;

    private static readonly byte* s_combat = EnbInternedText.Intern("RPGInfo.CombatExp"u8), s_trade = EnbInternedText.Intern("RPGInfo.TradeExp"u8), s_explore = EnbInternedText.Intern("RPGInfo.ExploreExp"u8);

    private sealed class Listener(EnbExperienceBars owner) : EnbObjectUpdateListener
    {
        // vt+4 0057DC20: vt+0xC 0058C8E0, empty, and vt+8 with no object, which does the same first.
        protected override void ObjectRemoved(EnbClientGameObject obj) => owner.SetObject(null);
    }

    /// <summary>+4: whose they are, not counted.</summary>
    public EnbClientGameObject? Object04 { get; private set; }
    /// <summary>+8.</summary>
    private readonly Listener _listener08;
    /// <summary>+0x18: the window they are in.</summary>
    private readonly EnbInterfaceWindow _window18;
    /// <summary>+0x1C / +0x20 / +0x24.</summary>
    public readonly EnbExperienceBarGadget Combat1C, Trade20, Explore24;

    /// <summary>0058C450(model, window) (RET 8).</summary>
    public EnbExperienceBars(EnbRenderObjClass model, EnbInterfaceWindow window)
    {
        _window18 = window;
        _listener08 = new Listener(this);
        Combat1C = Make(model, "combat_bar", "COMBAT\0"u8);
        Trade20 = Make(model, "trade_bar", "TRADE\0"u8);
        Explore24 = Make(model, "explore_bar", "EXPLORE\0"u8);
    }

    private EnbExperienceBarGadget Make(EnbRenderObjClass model, string name, ReadOnlySpan<byte> tooltip)
    {
        var bar = new EnbExperienceBarGadget(model, name);
        bar.SetLocalizedTooltip("UI_EXPERIENCE\0"u8, tooltip);
        if (bar.Exists60) _window18.Gadgets64.Add(bar, 0, _window18.View48, true, true);
        return bar;
    }

    /// <summary>0058CF60, out of the window, and vt+0 0058C6B0 -> 0058C6E0.</summary>
    public void Destroy()
    {
        Destroy(Combat1C);
        Destroy(Trade20);
        Destroy(Explore24);
        _listener08.Listen(null);
        Object04 = null;
    }

    private void Destroy(EnbExperienceBarGadget bar)
    {
        if (bar.Exists60) _window18.Gadgets64.Remove(bar);
        EnbGadget.Destroy(bar);
    }

    /// <summary>vt+8 0058CA10(object) (RET 4): empty, and of that object from now on.</summary>
    public void SetObject(EnbClientGameObject? player)
    {
        if (Combat1C.Exists60) Combat1C.Clear();
        if (Trade20.Exists60) Trade20.Clear();
        if (Explore24.Exists60) Explore24.Clear();
        Object04 = player;
        _listener08.Listen(player);
    }

    /// <summary>vt+0x10 0058CB50 (raw): how far the player is to the next level of each, which the server says as a part of 1. No client (line 0xC3) and no sclient (0xC5) are reported.</summary>
    public void Step()
    {
        if (Object04 is null) return;
        if (_window18.Client40 is not { } client) // retail asks the object for it
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76408, File, 0xC3);
            return;
        }
        if (client.GetSClient() is not { } sclient)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0xC5);
            return;
        }
        var tree = sclient.PlayerTree12C0;
        Step(Combat1C, tree, s_combat);
        Step(Trade20, tree, s_trade);
        Step(Explore24, tree, s_explore);
    }

    private static void Step(EnbExperienceBarGadget bar, EnbAuxDataObject* tree, byte* name)
    {
        if (!bar.Exists60) return;
        EnbAuxDataName wanted = default;
        wanted.Construct(name);
        var found = EnbAuxDataTrees.FindValidValue<float>(tree, &wanted);
        float value = found == null ? 0f : found->Value;
        bar.SetValue(value);
        Span<byte> text = stackalloc byte[0x20 + 16];
        "Progress: "u8.CopyTo(text);
        ((double)(value * Hundred)).TryFormat(text[10..], out int length, "F2", CultureInfo.InvariantCulture);
        text[10 + length] = (byte)'%';
        // _snprintf: 0x20 letters at most.
        bar.SetTooltip(text[..Math.Min(11 + length, 0x1F)]);
    }
}
