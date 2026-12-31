using EnbNext.Assets;
namespace EnbNext.RetailRender;

/// <summary>An RSL (render state list) definition: 0x30 bytes, vtable 00AE8004, built by 0045BE40 (thunk 004040A2)
/// from an rs.ini section. +4 is the head of its states, a singly linked list through state +0xC that the state
/// constructors the factory makes (0045C430) push at the head (00457F60), so the list runs in reverse STATE order;
/// +8..+0x20 the active list (header vtable 00AE8010 over the sentinel nodes +0xC / +0x18, vtable 00AE7D54); +0x24 /
/// +0x28 = 0; +0x2C the RST_ flags. The RSL render object's +0x90 is one too (0045C1B0: +0x28 the definition its states
/// are cloned from, +0x2C the definition's flags, +0x24 the state whose render object is the current model).</summary>
public sealed partial class EnbRenderStateListClass : IEnbRenderStateOwner
{
    /// <summary>+0x2C bit RST_USE_CULLING.</summary>
    public const byte UseCulling = 0x08;
    /// <summary>+0x2C bit RST_HINT_STATIONARY.</summary>
    public const byte HintStationary = 0x10;
    /// <summary>+0x2C bits RST_SHADOW_SOURCE.</summary>
    public const byte ShadowSource = 0x28;
    /// <summary>+0x2C bits RST_PROJECTION_TARGET.</summary>
    public const byte ProjectionTarget = 0x48;
    /// <summary>+0x2C bits RST_SIMPLE_SHADOW.</summary>
    public const byte SimpleShadow = 0xA8;

    /// <summary>+4: the head of the state list (through state +0xC).</summary>
    public EnbRenderStateClass? StateHead { get; set; }
    /// <summary>+0xC: the active list's head sentinel (vtable 00AE7D54).</summary>
    public readonly EnbRenderStateNode ActiveHead = new();
    /// <summary>+0x18: the active list's tail sentinel (vtable 00AE7D54); its +8 is the definition's +0x20.</summary>
    public EnbRenderStateNode ActiveTail { get; } = new();

    /// <summary>0045A870(host, time) (thunk 00406F7D, RET 8): the first active node (+0x10, the head sentinel's next) when
    /// its own next is set; each state (asserted RS_ENABLED, line 0xC6, reported only) gets vt+0x30(host, time); its next
    /// is read after the call, and a null next or one whose next is null (the tail sentinel) ends the walk.</summary>
    public void UpdateActive(EnbRslRenderObjClass host, float time)
    {
        var node = ActiveHead.Next;
        if (node is null || node.Next is null) return;
        while (true)
        {
            ((EnbRenderStateClass)node).Update(host, time);
            node = node.Next;
            if (node is null || node.Next is null) return;
        }
    }

    /// <summary>0045A8F0(host, rinfo): the same walk with vt+0x28(host, rinfo) (assert RS_ENABLED at line 0xD7, reported
    /// only).</summary>
    public void PushPasses(EnbRslRenderObjClass host, ref EnbRenderInfoClass rinfo)
    {
        var node = ActiveHead.Next;
        if (node is null || node.Next is null) return;
        while (true)
        {
            ((EnbRenderStateClass)node).PushRenderPass(host, ref rinfo);
            node = node.Next;
            if (node is null || node.Next is null) return;
        }
    }

    /// <summary>0045A970(host, rinfo): the same walk with vt+0x2C(host, rinfo) (assert at line 0xE2).</summary>
    public void PopPasses(EnbRslRenderObjClass host, ref EnbRenderInfoClass rinfo)
    {
        var node = ActiveHead.Next;
        if (node is null || node.Next is null) return;
        while (true)
        {
            ((EnbRenderStateClass)node).PopRenderPass(host, ref rinfo);
            node = node.Next;
            if (node is null || node.Next is null) return;
        }
    }

    /// <summary>0045A9F0(host) (thunk 0041526C, RET 4): the same walk with vt+0x38(host) and no assertion.</summary>
    public void GatherAnimations(EnbRslRenderObjClass host)
    {
        var node = ActiveHead.Next;
        if (node is null || node.Next is null) return;
        while (true)
        {
            ((EnbRenderStateClass)node).AddAnimation(host);
            node = node.Next;
            if (node is null || node.Next is null) return;
        }
    }
    /// <summary>+0x24 (0 from the constructors): in the RSL render object's list (its +0xB4) the state whose render object
    /// is the current model (set by 00460940).</summary>
    public EnbRenderStateClass? CurrentState;
    /// <summary>+0x28 (0 from 0045BE40: a definition has no definition to clone from; 0045C1B0's definition).</summary>
    public EnbRenderStateListClass? Definition { get; }
    /// <summary>The states from +4 through +0xC (reverse STATE order).</summary>
    public StateWalk States => new(StateHead);

    /// <summary>The walk, for foreach.</summary>
    public struct StateWalk(EnbRenderStateClass? head)
    {
        private EnbRenderStateClass? _next = head;

        public EnbRenderStateClass Current { get; private set; } = null!;

        public readonly StateWalk GetEnumerator() => this;

        public bool MoveNext()
        {
            if (_next is null) return false;
            Current = _next;
            _next = _next.NextState;
            return true;
        }
    }
    /// <summary>0045C310, the destructor: the head state deleted through vt+0(1), which deletes the next first; the sentinels of the active
    /// list are parts of the object.</summary>
    public void Destroy()
    {
        StateHead?.Destroy();
        StateHead = null;
    }

    /// <summary>+0x2C: the RST_ flags.</summary>
    public byte Flags;

    /// <summary>0045BE40(ini, section, factory): +4 = 0; the empty active list (+0xC.Next = +0x18, +0x20 = +0xC), +0x24 / +0x28 / +0x2C = 0; then through 009CB860
    /// (default false) on the section: RST_USE_CULLING |= 8, RST_HINT_STATIONARY |= 0x10, RST_SHADOW_SOURCE |= 0x28,
    /// RST_PROJECTION_TARGET |= 0x48, RST_SIMPLE_SHADOW |= 0xA8. Then for i = 0, 1, ... while the section
    /// \"&lt;section&gt;\STATE&lt;i&gt;\" (00B71258) exists: its TYPE (00B71250) through IniGetString (default \"\", 0x104
    /// bytes); when not empty it is lower-cased (00A2704D, C locale) and the factory's vt+0 called with (this, ini, state
    /// section, type, i).</summary>
    public EnbRenderStateListClass(EnbRetailIniDocument ini, string section, IEnbRenderStateFactory factory)
    {
        StateHead = null;
        ActiveHead.Next = ActiveTail;
        ActiveTail.Prev = ActiveHead;
        CurrentState = null;
        Definition = null;
        Flags = 0;
        if (EnbRetailIni.GetBool(ini, section, "RST_USE_CULLING", false)) Flags |= UseCulling;
        if (EnbRetailIni.GetBool(ini, section, "RST_HINT_STATIONARY", false)) Flags |= HintStationary;
        if (EnbRetailIni.GetBool(ini, section, "RST_SHADOW_SOURCE", false)) Flags |= ShadowSource;
        if (EnbRetailIni.GetBool(ini, section, "RST_PROJECTION_TARGET", false)) Flags |= ProjectionTarget;
        if (EnbRetailIni.GetBool(ini, section, "RST_SIMPLE_SHADOW", false)) Flags |= SimpleShadow;
        for (int i = 0; ; i++)
        {
            string stateSection = section + "\\STATE" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!ini.TryGetSection(stateSection, out _)) break;
            string type = EnbRetailIni.GetString(ini, stateSection, "TYPE", "", 0x104);
            if (type.Length == 0) continue;
            factory.CreateState(this, ini, stateSection, EnbRetailIni.ToLowerAscii(type), i);
        }
    }
}

public sealed partial class EnbRenderStateListClass
{
    /// <summary>0045C1B0(definition), the RSL render object's +0x90: +4 = 0, the empty active list (+0xC / +0x18), +0x24 = 0,
    /// +0x28 = the definition, +0x2C = its flags (+0x2C).</summary>
    public EnbRenderStateListClass(EnbRenderStateListClass definition)
    {
        StateHead = null;
        ActiveHead.Next = ActiveTail;
        ActiveTail.Prev = ActiveHead;
        CurrentState = null;
        Definition = definition;
        Flags = definition.Flags;
    }

    /// <summary>What 0045BE40 builds for a section without any STATE section: no states, the flags byte.</summary>
    public EnbRenderStateListClass(byte flags)
    {
        StateHead = null;
        ActiveHead.Next = ActiveTail;
        ActiveTail.Prev = ActiveHead;
        CurrentState = null;
        Definition = null;
        Flags = flags;
    }

    /// <summary>vt+4 = 0045C990 (thunk 0040C694)(first, second): with a definition, each of its states (+4 through +0xC):
    /// vt+0x10, a clone for this list (vt+4), the clone's vt+0x40(first, second), pushed (00457F60).</summary>
    public void CloneDefinitionStates(float scale, ReadOnlySpan<float> hsv)
    {
        if (Definition is null) return;
        for (var state = Definition.StateHead; state is not null; state = state.NextState)
        {
            state.Prepare();
            var clone = state.Clone(this);
            clone.Slot40(scale, hsv);
            clone.PushInto(this);
        }
    }
}

/// <summary>The state factory's interface: vt+0 of the object at BDC0A0.</summary>
public interface IEnbRenderStateFactory
{
    /// <summary>vt+0(definition, ini, section, type, index): makes the state of the type and returns its kind (-1 for
    /// none).</summary>
    int CreateState(EnbRenderStateListClass definition, EnbRetailIniDocument ini, string section, string type, int index);
}

/// <summary>The ini readers the RSL code calls, over the walled document.</summary>
public static class EnbRetailIni
{
    /// <summary>009CB860(ini, section, key, default): the value's first character upper-cased: '0', 'F', 'N' false,
    /// '1', 'T', 'Y' true, anything else (or no value) the default.</summary>
    public static bool GetBool(EnbRetailIniDocument ini, string section, string key, bool fallback)
    {
        if (!ini.TryGetSection(section, out var values) || !values.TryGetValue(key, out string? raw) || raw.Length == 0)
            return fallback;
        return char.ToUpperInvariant(raw[0]) switch
        {
            '0' or 'F' or 'N' => false,
            '1' or 'T' or 'Y' => true,
            _ => fallback,
        };
    }

    /// <summary>ConfigGetInteger 009CA1C0(ini, section, key, default).</summary>
    public static int GetInt(EnbRetailIniDocument ini, string section, string key, int fallback)
        => ini.TryGetSection(section, out var values) ? EnbRetailIniDocument.ReadCurrentRetailInteger(values, key, fallback) : fallback;

    /// <summary>IniGetString 009CAEA0(ini, section, key, default, buffer, size): the value (or the default) cut to size - 1
    /// bytes, then the ASCII white space trimmed (009DB030).</summary>
    public static string GetString(EnbRetailIniDocument ini, string section, string key, string fallback, int size)
    {
        string value = ini.TryGetSection(section, out var values) && values.TryGetValue(key, out string? raw) ? raw : fallback;
        int end = value.IndexOf('\0');
        if (end >= 0) value = value[..end];
        if (value.Length > size - 1) value = value[..(size - 1)];
        return value.Trim(s_white);
    }

    private static readonly char[] s_white = [' ', '\t', '\n', '\v', '\f', '\r'];      // one: Trim would make it for every call

    /// <summary>009CA770(ini, section, key, default): a missing or empty value gives the default; otherwise sscanf "%f"
    /// (no match keeps the default), times 0.01f (00AE72F8) when the text holds '%' (as EnbDazzleTypes reads it).</summary>
    public static float GetFloat(EnbRetailIniDocument ini, string section, string key, float fallback)
        => EnbDazzleTables.GetFloat(ini, section, key, fallback);

    /// <summary>009CB1A0(ini, section, key, null): a heap copy of the value, or the default (null) when there is none or it
    /// is empty.</summary>
    public static string? GetAllocatedString(EnbRetailIniDocument ini, string section, string key)
        => ini.TryGetSection(section, out var values) && values.TryGetValue(key, out string? raw) && raw.Length != 0 ? raw : null;

    /// <summary>009CBDE0(ini, out, section, key, default): the value (or "") cut to 63 bytes (strncpy 0x40) and trimmed;
    /// empty -> the default; else sscanf "%f,%f,%f" (00B726A8) into the stack words the call left (EnbCRC.ScanSlots: the
    /// section's CRC, the key's CRC, the default's address word); a number not converted keeps its word.</summary>
    public static System.Numerics.Vector3 GetVector3(EnbRetailIniDocument ini, string section, string key, System.Numerics.Vector3 fallback)
    {
        string text = GetString(ini, section, key, "", 0x40);
        if (text.Length == 0) return fallback;
        Span<float> v = stackalloc float[3];
        EnbCRC.ScanSlots(section, key, v);
        EnbDazzleTables.ScanList(text, v);
        return new System.Numerics.Vector3(v[0], v[1], v[2]);
    }

    /// <summary>009CBF60: as <see cref="GetVector3"/> with "%f,%f" (00BBB548).</summary>
    public static System.Numerics.Vector2 GetVector2(EnbRetailIniDocument ini, string section, string key, System.Numerics.Vector2 fallback)
    {
        string text = GetString(ini, section, key, "", 0x40);
        if (text.Length == 0) return fallback;
        Span<float> v = stackalloc float[2];
        EnbCRC.ScanSlots(section, key, v);
        EnbDazzleTables.ScanList(text, v);
        return new System.Numerics.Vector2(v[0], v[1]);
    }

    /// <summary>tolower 00A2704D in the C locale, byte by byte: only 'A'..'Z' change.</summary>
    public static string ToLowerAscii(string value)
    {
        var chars = value.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
            if (chars[i] is >= 'A' and <= 'Z') chars[i] = (char)(chars[i] + 0x20);
        return new string(chars);
    }
}
