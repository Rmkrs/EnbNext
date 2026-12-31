using EnbNext.Assets;
namespace EnbNext.RetailRender;

/// <summary>The RSL anim state (0x60, vtable 00AE7E78; made by 0045AD90 -> 004596A0, copied by 004598B0 -> 004597E0,
/// destroyed by 004597B0 -> 00459940): the state base (00457B60) with +0x2C the combo data (HAnimComboDataClass, 0x18,
/// 00931350(1)), +0x44 the NEXT state's id, +0x48 that state (0045A7E0), +0x4C the ANIM name, +0x50 the SUFFIX, +0x54
/// the tree its animation was looked up for, +0x58 the fade weight (-1 none), +0x5C the fade rate per ms.</summary>
public sealed class EnbRenderStateAnim : EnbRenderStateClass
{
    /// <summary>00AE7244: 0.0f, the fade range's floor.</summary>
    private const float FadeFloor = 0f;
    /// <summary>00AE7240: 1.0f, the fade range's ceiling and the fade-in rate's numerator.</summary>
    private const float FadeCeiling = 1f;
    /// <summary>00AE784C: -1.0f, the fade-out rate's numerator.</summary>
    private const float FadeOutNumerator = -1f;
    /// <summary>00AE7840: 1e-4f, the shortest fade time divided by.</summary>
    private const float ShortestFade = 1.0e-4f;

    /// <summary>+0x2C..+0x44.</summary>
    public readonly EnbHAnimComboEntry Combo = new(true);
    /// <summary>+0x44: the NEXT state's id.</summary>
    public int NextId;
    /// <summary>+0x48: the NEXT state, found on the first need.</summary>
    public EnbRenderStateClass? NextStateFound;
    /// <summary>+0x4C: the ANIM name (a duplicate; asserted not null).</summary>
    public string AnimName;
    /// <summary>+0x50: the SUFFIX (a duplicate).</summary>
    public string Suffix;
    /// <summary>+0x54: the tree the animation was looked up for (compared by pointer).</summary>
    public EnbHTreeClass? Tree;
    /// <summary>+0x58: the fade weight; outside 0..1 means no fade.</summary>
    public float FadeWeight;
    /// <summary>+0x5C: the fade weight's change per ms.</summary>
    public float FadeRate;

    /// <summary>004596A0(id, link, flags, anim, suffix, next, combo): 00457B60; 00931350(+0x2C, 1); +0x44 = next, +0x48 /
    /// +0x54 / +0x5C = 0, +0x58 = -1.0f; +0x4C / +0x50 duplicates of anim / suffix; 009313B0(+0x2C, combo).</summary>
    public EnbRenderStateAnim(IEnbRenderStateOwner? owner, int id, int linkId, uint flags, string animName, string suffix, int nextId, EnbHAnimComboEntry? combo)
        : base(owner, id, linkId, flags)
    {
        NextId = nextId;
        NextStateFound = null;
        Tree = null;
        FadeWeight = -1f;
        FadeRate = 0f;
        AnimName = animName;
        Suffix = suffix;
        Combo.Copy(combo);
    }

    /// <summary>004597E0(source): 00457BE0; 00931350(+0x2C, 1); +0x44 the source's, +0x48 / +0x54 / +0x5C = 0, +0x58
    /// = -1.0f; +0x4C / +0x50 duplicates of the source's; 009313B0(+0x2C, source +0x2C).</summary>
    private EnbRenderStateAnim(IEnbRenderStateOwner? owner, EnbRenderStateAnim source) : base(owner, source)
    {
        NextStateFound = null;
        NextId = source.NextId;
        Tree = null;
        FadeWeight = -1f;
        FadeRate = 0f;
        AnimName = source.AnimName;
        Suffix = source.Suffix;
        Combo.Copy(source.Combo);
    }

    /// <summary>0045AD90(definition, ini, section, id): FILE (00B70F98) through IniGetString, a non-empty one handed to the
    /// asset manager's vt+8 (Load_3D_Assets); ANIM (00B70FB0), SUFFIX (00B70FA8), NEXT (00B70FC0, -1), LINK (00B70FC8,
    /// -1), the RS_ flags (0045A530); a local combo 00931350(0). When \"&lt;section&gt;\PIVOTMAP0\" (00B71160) exists the
    /// combo is the one handed on and a 0x38 named pivot map is made, filled for i = 0, 1, ... while
    /// \"&lt;section&gt;\PIVOTMAP&lt;i&gt;\" (00B71148) exists from each non-empty BONE (00B70FB8) with its WEIGHT
    /// (00B71158, 009CA770, 0.0) through 00931200. The map is never stored in the combo (the asm keeps it only in EBP), so
    /// the state's combo has no pivot map either way. Then 004596A0 (0x60), pushed (00457F60), and the local combo
    /// released (00931410).</summary>
    public static EnbRenderStateAnim Create(EnbRenderStateListClass definition, EnbRetailIniDocument ini, string section, int id)
    {
        string file = EnbRetailIni.GetString(ini, section, "FILE", "", 0x104);
        if (file.Length != 0) EnbW3DAssetManager.Instance!.Load3DAssets(file);
        string anim = EnbRetailIni.GetString(ini, section, "ANIM", "", 0x104);
        string suffix = EnbRetailIni.GetString(ini, section, "SUFFIX", "", 0x104);
        int next = EnbRetailIni.GetInt(ini, section, "NEXT", -1);
        int link = EnbRetailIni.GetInt(ini, section, "LINK", -1);
        uint flags = EnbRenderStateLists.ReadFlags(ini, section);
        var combo = new EnbHAnimComboEntry(false);
        EnbHAnimComboEntry? handed = null;
        string pivotSection = section + "\\PIVOTMAP0";
        if (ini.TryGetSection(pivotSection, out _))
        {
            handed = combo;
            var map = new EnbNamedPivotMap();
            for (int i = 0; ini.TryGetSection(pivotSection, out _);)
            {
                string bone = EnbRetailIni.GetString(ini, pivotSection, "BONE", "", 0x104);
                if (bone.Length > 0) map.AddName(bone, EnbRetailIni.GetFloat(ini, pivotSection, "WEIGHT", 0f));
                i++;
                pivotSection = section + "\\PIVOTMAP" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
            // Retail loses the map here; nothing points at it any more, so the port lets it go.
            map.Map.ReleaseRef();
        }
        var state = new EnbRenderStateAnim(definition, id, link, flags, anim, suffix, next, handed);
        state.PushInto(definition);
        combo.Release();
        return state;
    }

    /// <summary>vt+0 = 004597B0 over 00459940: +0x4C / +0x50 freed, the combo released (00931410), then the base
    /// destructor 00457D20.</summary>
    public override void Destroy()
    {
        Combo.Release();
        base.Destroy();
    }

    /// <summary>vt+4 = 004598B0 (thunk 0040659B): a new 0x60 state by 004597E0.</summary>
    public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => new EnbRenderStateAnim(owner, this);

    /// <summary>vt+0x14 = 00459D50 (thunk 00401F41): 00457E10; +0x58 = -1.0f; the tree = the host's current state (+0xB4)
    /// vt+0x20's vt+0xCC. A tree other than +0x54: +0x54 = it; none -> 00931490(0); else the name: ANIM empty ->
    /// \"%s.%s%s\" (00B70F08) of the tree's name, the tree's name and SUFFIX; ANIM without '.' -> \"%s.%s\" (00B70F54) of the
    /// tree's name and ANIM; else ANIM; Get_HAnim (asset manager vt+0x28) of it replaces the combo's animation (the old one
    /// released, the new one's reference kept), and with a pivot map its vt+0x18: none -> 009314F0, else 00931270(tree).
    /// Then flags &amp;= ~0x80 and the host's +0x8C &amp;= ~2.</summary>
    public override void Activate(EnbRslRenderObjClass host)
    {
        ActivateInList();
        FadeWeight = -1f;
        var obj = host.CurrentState is { } current ? current.GetRenderObj() : null;
        var tree = obj!.GetHTree();
        if (!ReferenceEquals(Tree, tree))
        {
            Tree = tree;
            if (tree is null)
            {
                Combo.SetAnim(null);
            }
            else
            {
                // Retail joins the name in 0x108 bytes of its frame, reports one it takes for too long (0040AA51) and goes on: a
                // longer one is written over the frame and looked up as it is. Here it has room of its own.
                scoped ReadOnlySpan<char> name = AnimName;
                scoped Span<char> buffer = default;
                bool withSuffix = AnimName.Length == 0;
                if (withSuffix || !AnimName.Contains('.'))
                {
                    int length = withSuffix ? 2 * tree.Name.Length + Suffix.Length + 1 : tree.Name.Length + AnimName.Length + 1;
                    buffer = length < 0x108 ? stackalloc char[0x108] : new char[length];
                }
                if (withSuffix)
                {
                    if ((uint)((Suffix.Length + tree.Name.Length) * 2) >= 0x104)
                        EnbRetailReport.ReportAssertionFailure(0x00B70F14, 0x00B70ED8, 0xD5);
                    name = Join(buffer, tree.Name, tree.Name, Suffix);
                }
                else if (!buffer.IsEmpty)
                {
                    if ((uint)(AnimName.Length + tree.Name.Length + 2) >= 0x104)
                        EnbRetailReport.ReportAssertionFailure(0x00B70F5C, 0x00B70ED8, 0xD0);
                    name = Join(buffer, tree.Name, AnimName, "");
                }
                var anim = EnbW3DAssetManager.Instance!.GetHAnim(name);
                if (Combo.Anim is not null) Combo.Anim.ReleaseRef();
                Combo.Anim = anim;
                if (!Combo.PivotMap.IsNull)
                {
                    var named = Combo.PivotMap.AsNamed();
                    if (named.IsNull) Combo.BuildDefaultPivotMap();
                    else named.UpdateFromTree(tree);
                }
            }
        }
        Flags &= ~Finished;
        host.SceneFlags &= unchecked((byte)~2);
    }

    // sprintf "%s.%s%s"
    private static ReadOnlySpan<char> Join(Span<char> buffer, string tree, string anim, string suffix)
    {
        tree.CopyTo(buffer);
        int n = tree.Length;
        buffer[n++] = '.';
        anim.CopyTo(buffer[n..]);
        n += anim.Length;
        suffix.CopyTo(buffer[n..]);
        return buffer[..(n + suffix.Length)];
    }

    /// <summary>vt+0x18 = 00459FA0 (thunk 00413B6A): 00457E90; +0x58 = -1.0f; previous frame = frame, frame = 0; the
    /// host's +0x8C &amp;= ~2.</summary>
    public override void Deactivate(EnbRslRenderObjClass host)
    {
        DeactivateInList();
        FadeWeight = -1f;
        Combo.PrevFrame = Combo.Frame;
        Combo.Frame = 0f;
        host.SceneFlags &= unchecked((byte)~2);
    }

    /// <summary>vt+0x30 = 00459B10 (thunk 00403472), as the asm runs it: with an animation: old = frame, rate = vt+0x14
    /// (stored as a float). Fade weight outside 0..1 (FCOMP 00AE7244 / 00AE7240) -> weight 1.0f; else weight = fade,
    /// fade = (BFAE3C - BFAE40) * rate + fade, and below 0 the host's 00460710(this, 0x32). frames = vt+0x10; new = rate *
    /// time + old; below (float)(frames - 1): previous = frame, frame = new. Else the time left = time - ((float)frames -
    /// old) / rate, the NEXT state (none for -1; +0x48 found through 0045A7E0 when 0), 004584B0(host, left, next); then
    /// RS_ENABLED set: without RS_STOP / RS_STOP_ONCE (0x44) frame = fmod(new, (float)frames) (00A26E5A), else frame =
    /// frames - 1; RS_ENABLED clear: frame = 0; the previous frame the old frame each time.</summary>
    public override void Update(EnbRslRenderObjClass host, float time)
    {
        var anim = Combo.Anim;
        if (anim is null) return;
        float old = Combo.Frame;
        float rate = anim.GetFrameRate();
        if (!(FadeWeight >= FadeFloor) || FadeWeight > FadeCeiling)
        {
            Combo.Weight = 1f;
        }
        else
        {
            Combo.Weight = FadeWeight;
            var dx8 = EnbW3DAssetManager.Instance?.Dx8;
            uint elapsed = (dx8?.TextureClock ?? 0) - (dx8?.PreviousTextureClock ?? 0);
            FadeWeight = (float)elapsed * FadeRate + FadeWeight;
            if (!(FadeWeight >= FadeFloor)) host.DeactivateState(this, 0x32);
        }
        int frames = anim.GetNumFrames();
        float frame = rate * time + old;
        float last = frames - 1;
        if (!(frame >= last))
        {
            Combo.PrevFrame = Combo.Frame;
            Combo.Frame = frame;
            return;
        }
        float count = frames;
        float left = time - (count - old) / rate;
        EnbRenderStateClass? next = null;
        if (NextId != -1)
        {
            NextStateFound ??= EnbRenderStateLists.FindState(Owner!, NextId);
            next = NextStateFound;
        }
        Finish(host, left, next);
        if ((Flags & RsEnabled) != 0)
        {
            Combo.PrevFrame = Combo.Frame;
            Combo.Frame = (Flags & 0x44) == 0 ? frame % count : last;
            return;
        }
        Combo.PrevFrame = Combo.Frame;
        Combo.Frame = 0f;
    }

    /// <summary>vt+0x34 = 00459D20 (thunk 0040DA3F): with an animation, previous frame = frame, frame = vt+0x14 * time.</summary>
    public override void Start(float time)
    {
        if (Combo.Anim is null) return;
        float rate = Combo.Anim.GetFrameRate();
        Combo.PrevFrame = Combo.Frame;
        Combo.Frame = rate * time;
    }

    /// <summary>vt+0x38 = 00459FE0 (thunk 00406609): with an animation, the host's 00462180(+0x2C).</summary>
    public override void AddAnimation(EnbRslRenderObjClass host)
    {
        if (Combo.Anim is not null) host.AddAnimationCombo(Combo);
    }

    /// <summary>vt+0x3C = 0045A010 (thunk 004074D2): not RS_DELETE -> flags |= 0x20 (RS_ACTIVATE_NEXT_ONCE); else with a
    /// NEXT id (+0x48 found through 0045A7E0 when 0) that state's vt+0x3C.</summary>
    public override void TriggerNext()
    {
        if ((Flags & RsDelete) == 0)
        {
            Flags |= RsActivateNextOnce;
            return;
        }
        if (NextId == -1) return;
        NextStateFound ??= EnbRenderStateLists.FindState(Owner!, NextId);
        NextStateFound?.TriggerNext();
    }

    /// <summary>vt+0x44 = 00459A30 (thunk 0040F5EC): a fade weight outside 0..1 becomes 1.0f; rate = -1.0f, or -1.0f
    /// (00AE784C) / time when time is at least 1e-4f.</summary>
    public override void FadeOut(float time)
    {
        if (!(FadeWeight >= FadeFloor) || FadeWeight > FadeCeiling) FadeWeight = 1f;
        FadeRate = -1f;
        if (time >= ShortestFade) FadeRate = FadeOutNumerator / time;
    }

    /// <summary>vt+0x48 = 00459AA0 (thunk 0040CA5E): a fade weight outside 0..1 becomes 0; rate = 1.0f, or 1.0f (00AE7240)
    /// / time when time is at least 1e-4f.</summary>
    public override void FadeIn(float time)
    {
        if (!(FadeWeight >= FadeFloor) || FadeWeight > FadeCeiling) FadeWeight = 0f;
        FadeRate = 1f;
        if (time >= ShortestFade) FadeRate = FadeCeiling / time;
    }
}
