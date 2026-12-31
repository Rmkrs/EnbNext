using EnbNext.Assets;
namespace EnbNext.RetailRender;

/// <summary>The RSL effect-pass state (0x34, vtable 00AE7DB4; made by 0045B990 -> 0045B550 -> 00458C10, copied by
/// 00458FA0 -> 00458DD0, destroyed by 00458DA0 / 00458F10): +0x2C its material pass, +0x30 TWO_SIDED, +0x31 HIDDEN. While
/// on, the host's render pushes the pass and the override flags (vt+0x28) and pops them after (vt+0x2C).</summary>
public sealed class EnbRenderStateEffectPass : EnbRenderStateClass
{
    /// <summary>The SHADER presets 0045B550 takes (jump table 0045B894; the ShaderClass presets C0113C (0 and any
    /// other value), C010F8, C01174, C0117C, C01184, C010F0, C01130, set by 0093B2F0, 0093B2D0, 0093B2E0, 0093B330,
    /// 0093B350, 0093B370, 0093B390).</summary>
    public static readonly uint[] ShaderPresets = [0x8441B, 0x94033, 0x980B3, 0xD401B, 0xD80BB, 0x94073, 0x90053];

    /// <summary>EFFECT_PASS_TYPE's names (00B70E40, read by 009CB2E0): Axial 0, Silhouette 1, Environment 2, Screen 3.</summary>
    public static readonly string[] PassTypes = ["Axial", "Silhouette", "Environment", "Screen"];

    /// <summary>+0x2C: the material pass.</summary>
    public EnbMaterialPassClass? Pass;
    /// <summary>+0x30: TWO_SIDED.</summary>
    public bool TwoSided;
    /// <summary>+0x31: HIDDEN.</summary>
    public bool Hidden;

    /// <summary>00458C10(id, link, flags, twoSided, hidden, texture, clampU, clampV, shader) (RET 0x28): 00457B60; +0x2C
    /// a new material pass (0092E620); +0x30 / +0x31; a new vertex material (0092E8D0) set (0092E860) and released;
    /// Get_Texture (vt+0x30)(texture, 0, 0, 1) with +0x64 = clampU != 0, +0x68 = clampV != 0 (no null test), set at stage
    /// 0 (0092E800) and released; then 0092E840(shader).</summary>
    public EnbRenderStateEffectPass(IEnbRenderStateOwner? owner, int id, int linkId, uint flags, bool twoSided, bool hidden, string texture, bool clampU, bool clampV, uint shader)
        : base(owner, id, linkId, flags)
    {
        Pass = new EnbMaterialPassClass();
        TwoSided = twoSided;
        Hidden = hidden;
        var material = new EnbVertexMaterialClass();
        Pass.SetMaterial(material);
        material.ReleaseRef();
        var tex = EnbW3DAssetManager.Instance!.GetTexture(texture, 0, 0, true)!;
        tex.AddressU = clampU ? 1 : 0;
        tex.AddressV = clampV ? 1 : 0;
        Pass.SetTexture(tex, 0);
        tex.ReleaseRef();
        Pass.SetShader(shader);
    }

    /// <summary>00458DD0(source): 00457BE0; a new pass; +0x30 / +0x31 the source's; a copy of the source pass's vertex material
    /// (EnbVertexMaterialCopyConstruct) set and released; the source pass's stage-0 texture and shader.</summary>
    private EnbRenderStateEffectPass(IEnbRenderStateOwner? owner, EnbRenderStateEffectPass source) : base(owner, source)
    {
        Pass = new EnbMaterialPassClass();
        TwoSided = source.TwoSided;
        Hidden = source.Hidden;
        var material = EnbVertexMaterialClass.CopyFrom(source.Pass!.Material!);
        Pass.SetMaterial(material);
        material.ReleaseRef();
        Pass.SetTexture(source.Pass.Textures[0], 0);
        Pass.SetShader(source.Pass.Shader);
    }

    /// <summary>0045B990(definition, ini, section, id): LINK (-1), the RS_ flags, NEXT (read, unused), FILE; a file
    /// names the pass description, 0045B550(definition, file, link, flags, id); a state made is pushed (00457F60).</summary>
    public static EnbRenderStateEffectPass? CreateEffectPass(EnbRenderStateListClass definition, EnbRetailIniDocument ini, string section, int id)
    {
        int link = EnbRetailIni.GetInt(ini, section, "LINK", -1);
        uint flags = EnbRenderStateLists.ReadFlags(ini, section);
        EnbRetailIni.GetInt(ini, section, "NEXT", -1);
        string file = EnbRetailIni.GetString(ini, section, "FILE", "", 0x104);
        if (file.Length == 0) return null;
        var state = Load(definition, file, link, flags, id);
        state?.PushInto(definition);
        return state;
    }

    /// <summary>0045B550(definition, file, link, flags, id): the file's ini (IniDocumentLoadFile through the file
    /// factory); in "Effect_Pass_Description": EFFECT_PASS_TYPE (009CB2E0 over <see cref="PassTypes"/>, default 0),
    /// TEXTURE, SHADER (0) to its preset, TWO_SIDED, HIDDEN. Environment (2): the state (00458C10 with clamp 1, 1) and an
    /// environment mapper (0xC, 00932150(0), vtable 00AE7FD8) given to it (00459120). Screen (3): the state, then retail
    /// releases a null mapper (a fault), thrown here. Any other type: CYCLE_TIME / START_V_COORD / END_V_COORD read and
    /// no state.</summary>
    public static EnbRenderStateEffectPass? Load(IEnbRenderStateOwner definition, string file, int link, uint flags, int id)
    {
        var doc = EnbRenderStateListStore.ReadIni(EnbGameFiles.Factory, file) ?? EnbRetailIniDocument.Parse("");
        const string section = "Effect_Pass_Description";
        int type = 0;
        if (doc.TryGetSection(section, out var values) && values.TryGetValue("EFFECT_PASS_TYPE", out string? raw))
        {
            int at = Array.FindIndex(PassTypes, n => string.Equals(n, raw, StringComparison.OrdinalIgnoreCase));
            if (at >= 0) type = at;
        }
        string texture = EnbRetailIni.GetString(doc, section, "TEXTURE", "", 0x104);
        int shaderIndex = EnbRetailIni.GetInt(doc, section, "SHADER", 0);
        uint shader = shaderIndex is >= 1 and <= 6 ? ShaderPresets[shaderIndex] : ShaderPresets[0];
        bool twoSided = EnbRetailIni.GetBool(doc, section, "TWO_SIDED", false);
        bool hidden = EnbRetailIni.GetBool(doc, section, "HIDDEN", false);
        switch (type)
        {
            case 2:
            {
                var state = new EnbRenderStateEffectPass(definition, id, link, flags, twoSided, hidden, texture, true, true, shader);
                var mapper = new EnbEnvironmentMapperClass(0);
                state.SetMapper(mapper);
                mapper.ReleaseRef();
                return state;
            }
            case 3:
            {
                // EFFECT_PASS_TYPE Screen: the mapper local is null; its release (vt+0) faults as retail's does.
                EnbTextureMapperClass? mapper = null;
                new EnbRenderStateEffectPass(definition, id, link, flags, twoSided, hidden, texture, true, true, shader).SetMapper(mapper);
                mapper!.ReleaseRef();
                return null!;
            }
            default:
                EnbRetailIni.GetFloat(doc, section, "CYCLE_TIME", 0f);
                EnbRetailIni.GetFloat(doc, section, "START_V_COORD", 0f);
                EnbRetailIni.GetFloat(doc, section, "END_V_COORD", 1f);
                return null;
        }
    }

    /// <summary>00459120(mapper): the pass's vertex material gets +0x6C = 1; the new mapper referenced, the old stage-0
    /// mapper (+0x20) released, then stored.</summary>
    public void SetMapper(EnbTextureMapperClass? mapper)
    {
        var material = Pass!.Material!;
        material.Dirty = true;
        mapper?.AddRef();
        material.Mappers[0]?.ReleaseRef();
        material.Mappers[0] = mapper;
    }

    /// <summary>vt+0 = 00458DA0 over 00458F10: the pass released, +0x2C = 0, then the base destructor.</summary>
    public override void Destroy()
    {
        if (Pass is not null) Pass.ReleaseRef();
        Pass = null;
        base.Destroy();
    }

    /// <summary>vt+4 = 00458FA0 (thunk 0040219E).</summary>
    public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => new EnbRenderStateEffectPass(owner, this);

    /// <summary>vt+0x14 = 00459030 (thunk 004165C7): 00457E10, flags &amp;= ~0x80.</summary>
    public override void Activate(EnbRslRenderObjClass host)
    {
        ActivateInList();
        Flags &= ~Finished;
    }

    /// <summary>vt+0x18 = 00459060 (thunk 0040A8B2): 00457E90.</summary>
    public override void Deactivate(EnbRslRenderObjClass host) => DeactivateInList();

    /// <summary>vt+0x28 = 00459080 (thunk 0041439E): the pass pushed (00930FD0), then the override flags pushed
    /// (00931070) as the current ones (009310A0) | (HIDDEN ? 6 : 0) | (TWO_SIDED ? 1 : 0).</summary>
    public override void PushRenderPass(object? first, ref EnbRenderInfoClass rinfo)
    {
        rinfo.PushPass(Pass);
        bool twoSided = TwoSided, hidden = Hidden;
        uint current = rinfo.CurrentOverrideFlags();
        rinfo.PushOverrideFlags(current | (hidden ? 6u : 0u) | (twoSided ? 1u : 0u));
    }

    /// <summary>vt+0x2C = 004590F0 (thunk 0040E598): the override flags popped (00931090), then the pass (00931010).</summary>
    public override void PopRenderPass(object? first, ref EnbRenderInfoClass rinfo)
    {
        rinfo.PopOverrideFlags();
        rinfo.PopPass();
    }
}
