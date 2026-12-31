using System.Numerics;
using System.Runtime.InteropServices;

namespace EnbNext.RetailRender;

/// <summary>The packed shader (EnbDX8CachedShader, dirty 0x8000), its apply 0093B510 and retail's render-state and
/// texture-stage-state redundancy filters (Set_DX8_Render_State cache 00BFF438, Set_DX8_Texture_Stage_State cache
/// 00BFEFF8).</summary>
public sealed partial class EnbDX8Wrapper
{
    // D3DTEXTUREOP
    private const uint OpDisable = 1, OpSelectArg1 = 2, OpSelectArg2 = 3, OpModulate = 4, OpModulate2X = 5, OpAdd = 7,
        OpAddSigned = 8, OpAddSigned2X = 9, OpSubtract = 10, OpAddSmooth = 11, OpBlendTextureAlpha = 13,
        OpBlendCurrentAlpha = 16, OpModulateAlphaAddColor = 0x12, OpBumpEnvMap = 22, OpBumpEnvMapLuminance = 23;
    // D3DTA
    private const uint ArgDiffuse = 0, ArgCurrent = 1, ArgTexture = 2;
    // D3DBLEND
    private const uint BlendZero = 1, BlendOne = 2, BlendInvSrcAlpha = 6;
    private static readonly uint[] DestBlendTable = [1, 2, 3, 4, 5, 6, 0, 0]; // 00C01100 (init 0093B4B0; 6-7 zero)
    private static readonly uint[] SrcBlendTable = [1, 2, 5, 6];              // 00C01148 (init 0093B460)

    private const uint DepthBits = 0x7, DepthWriteBit = 0x8, ColourWriteBit = 0x10, DestBlendBits = 0xE0, FogBits = 0x300,
        GradientBits = 0x1C00, SpecularBit = 0x2000, SrcBlendBits = 0xC000, TexturingBit = 0x10000, PatchBit = 0x20000,
        AlphaTestBit = 0x40000, CullBit = 0x80000, ColourFuncBits = 0xF00000, AlphaFuncBits = 0x7000000;

    private readonly uint[] _renderStateCache = NewCache(256);   // 00BFF438
    private readonly uint[] _stageStateCache = NewCache(8 * 32); // 00BFEFF8 + stage*0x80 + type*4 (0x100 dwords)
    private uint _appliedShader;                                  // 00C01194

    /// <summary>WW3D init 009211C0 and the device create/reset paths 00923570, 00921C20, 00921C50 fill both caches with
    /// 0x12345678.</summary>
    private const uint CacheInvalid = 0x12345678;
    private static uint[] NewCache(int length) { var cache = new uint[length]; Array.Fill(cache, CacheInvalid); return cache; }

    /// <summary>EnbDX8CachedShader: the packed shader dword (category +0x14).</summary>
    public uint Shader { get; private set; }
    /// <summary>00BBB034: forces the shader write and every group of its apply; set by init 009211C0 and the device
    /// create/reset paths, so the first apply is forced (00C01194 itself starts at 0).</summary>
    public bool ForceShader { get; set; } = true;
    /// <summary>00C00654: fog on for the scene.</summary>
    public bool FogOn { get; set; }
    /// <summary>00C00658: the scene fog colour.</summary>
    public uint FogColor { get; set; }
    /// <summary>00BBB038: the cull mode bit 19 selects (2 = D3DCULL_CW in this image).</summary>
    public uint CullMode { get; set; } = 2;
    /// <summary>00BB965C: the N-patch level (1 in the image), an unsigned dword at every retail reference (the writer
    /// 00917600, the CMP dword readers 00958750 / 00948620 / 00979180 / 00978B70, the IMUL of 00993260 and the
    /// zero-extended FILD qword of the shader apply 0093B510). Only EnbWW3D.SetNPatchLevel 00917600 writes it.</summary>
    public uint PatchSegments { get; set; } = 1;

    /// <summary>Inline in 0097A230 (category +0x14): a changed shader (or 00BBB034) is stored and marks 0x8000.</summary>
    public void SetShader(uint packed)
    {
        if (packed == Shader && !ForceShader) return;
        Shader = packed;
        Dirty |= EnbDX8DirtyMask.Shader;
    }

    /// <summary>00921C20: every render-state (00BFF438, 256) and stage-state (00BFEFF8, 256) cache entry = 0x12345678, and
    /// 00BBB034 = 1.</summary>
    public void InvalidateStateCaches()
    {
        Array.Fill(_renderStateCache, CacheInvalid);
        Array.Fill(_stageStateCache, CacheInvalid);
        ForceShader = true;
    }

    // 009270D0's render states, in its order, through the cache.
    private static readonly (uint State, uint Value)[] DefaultRenderStates =
    [
        (0x07, 1), (0x09, 2), (0x0E, 1), (0x0F, 0), (0x13, 2), (0x14, 1), (0x16, 2), (0x17, 4), (0x18, 0), (0x19, 4),
        (0x1A, 0), (0x1B, 0), (0x1C, 0), (0x1D, 0), (0x2F, 0), (0x34, 0), (0x35, 1), (0x36, 1), (0x37, 1), (0x38, 8),
        (0x39, 0), (0x3A, 0xFFFFFFFF), (0x3B, 0xFFFFFFFF), (0x3C, 0), (0x88, 1), (0x89, 0), (0x8D, 1), (0x99, 0),
        (0xA8, 0xF), (0xAB, 1),
    ];

    /// <summary>009270D0: the default render states through the cache; per stage below MaxTextureStages (caps +0x124),
    /// through 009217E0: COLOROP 1, COLORARG1 2, COLORARG2 0, ALPHAOP 1, ALPHAARG1 2, ALPHAARG2 0, TEXCOORDINDEX stage,
    /// ADDRESSU 1, ADDRESSV 1, BORDERCOLOR 0, TEXTURETRANSFORMFLAGS 0, then the stage's cached texture, when there is one,
    /// released and cleared (dirty |= 0x40 &lt;&lt; stage); then 0047F470(0), 00927640(0, 0x60 zero constants), 009276A0(0, 8 zero
    /// constants), 009275E0(0x252) and 00927610(0).</summary>
    public void SetDefaultStates()
    {
        foreach (var (state, value) in DefaultRenderStates) SetRenderState(state, value);
        for (int stage = 0; stage < Caps!.MaxTextureStages; stage++)
        {
            SetTextureStageState(stage, 1, 1);
            SetTextureStageState(stage, 2, 2);
            SetTextureStageState(stage, 3, 0);
            SetTextureStageState(stage, 4, 1);
            SetTextureStageState(stage, 5, 2);
            SetTextureStageState(stage, 6, 0);
            SetTextureStageState(stage, 11, (uint)stage);
            SetTextureStageState(stage, 13, 1);
            SetTextureStageState(stage, 14, 1);
            SetTextureStageState(stage, 15, 0);
            SetTextureStageState(stage, 24, 0);
            if (CachedTextures[stage] is not { } texture) continue; // 00927507: no dirty bit either
            (texture as EnbRefCountClass)?.ReleaseRef();
            CachedTextures[stage] = null;
            Dirty |= (EnbDX8DirtyMask)(0x40u << stage);
        }
        SetCachedMaterial(null);
        Span<Vector4> zeros = stackalloc Vector4[0x60];
        zeros.Clear();
        SetVertexShaderConstants(0, zeros);
        SetPixelShaderConstants(0, zeros[..8]);
        SetVertexShaderHandle(0x252);
        SetPixelShaderHandle(0);
    }

    private readonly Vector4[] _vertexShaderConstants = new Vector4[96]; // 00BFFEF0 (zeroed)
    private readonly Vector4[] _pixelShaderConstants = new Vector4[8];   // 00BFAF38 (zeroed)

    /// <summary>The REP STOSD pair of the lost-device reset (00924890 at 009249A8): 00BFFEF0 (0x180 dwords, the
    /// vertex-shader constant cache) and 00BFAF38 (0x20 dwords, the pixel-shader constant cache) zeroed.</summary>
    internal void ClearShaderConstantCaches()
    {
        Array.Clear(_vertexShaderConstants);
        Array.Clear(_pixelShaderConstants);
    }

    /// <summary>EnbDX8CallCount 00C006AC: one more after every device call of the ported paths (the render-state set
    /// 0047F300, 00924CC0's GetDepthStencilSurface and Clear, 00927640, 009276A0, 009275E0, 00927610, 00511E00 state 3
    /// and its other states).</summary>
    public int CallCount { get; private set; }
    /// <summary>00926E40(bytes): the device (00C00660) +0x14 ResourceManagerDiscardBytes(bytes), EnbDX8CallCount + 1.</summary>
    public void ResourceManagerDiscardBytes(uint bytes)
    {
        Device.ResourceManagerDiscardBytes(bytes);
        CallCount++;
    }

    /// <summary>00926110(source, destination) (cdecl): the device (00C00660) +0x74 UpdateTexture(source +0x34,
    /// destination +0x34), EnbDX8CallCount + 1.</summary>
    public void UpdateTexture(EnbTextureClass source, EnbTextureClass destination)
    {
        Device.UpdateTexture(source.Surface!, destination.Surface!);
        CallCount++;
    }

    /// <summary>EnbDX8CallCount + 1 for a device call made outside the wrapper's own methods (the caps object 009AFEF0).</summary>
    internal void CountDeviceCall() => CallCount++;
    /// <summary>C0068C: one more after every device SetTexture the texture apply 0094BC80 sends.</summary>
    public int C0068C { get; private set; }
    /// <summary>0094BC80's counts after its device SetTexture (vt+0xF4): EnbDX8CallCount + 1 and C0068C + 1.</summary>
    internal void CountSetTexture()
    {
        CallCount++;
        C0068C++;
    }
    /// <summary>00C00678: one more per transform sent: 00511E00's other-state path (that path bumps both counters) and the
    /// world / view sends of 009254A0.</summary>
    public int C00678 { get; private set; }
    /// <summary>00C00690: one more after every device SetRenderState the render-state cache sends (0047F300 and the
    /// inline set in 00917C80).</summary>
    public int C00690 { get; private set; }
    /// <summary>C005B0: the dword 00511E00(3) zeroes (its readers are not traced).</summary>
    public uint ProjectionDword5B0 { get; set; }
    /// <summary>C00630: the dword 00511E00(3) zeroes (its readers are not traced).</summary>
    public uint ProjectionDword630 { get; set; }

    /// <summary>00511E00(state, m), the cached SetTransform; every cache and device matrix is m transposed. VIEW (2): the
    /// cache 00BFFE8C, dirty &amp;= ~0x80000, |= 2, no device call; WORLD (0x100): the cache 00BFFE4C, dirty &amp;= ~0x40000,
    /// |= 1, no device call; PROJECTION (3): C00630 = 0, C005B0 = 0 and the device SetTransform at once; any other state:
    /// C00678 + 1 and the device SetTransform; every device call adds 1 to EnbDX8CallCount 00C006AC.</summary>
    public void SetTransformCached(uint state, in Matrix4x4 m)
    {
        var d3d = Matrix4x4.Transpose(m);
        switch (state)
        {
            case 2: SetViewTransform(d3d); break;
            case 0x100: SetWorldTransform(d3d); break;
            case 3:
                ProjectionDword630 = 0;
                ProjectionDword5B0 = 0;
                Device.SetTransform(3, d3d);
                CallCount++;
                break;
            default:
                C00678++;
                Device.SetTransform(state, d3d);
                CallCount++;
                break;
        }
    }
    /// <summary>The device's GetTransform (vt+0x98) as 00938840 calls it: the matrix the device holds, call count + 1.</summary>
    public Matrix4x4 GetDeviceTransform(uint state)
    {
        var m = Device.GetTransform(state);
        CallCount++;
        return m;
    }

    /// <summary>C00640: the vertex shader (FVF) handle 009275E0 last sent.</summary>
    public uint VertexShaderHandle { get; private set; }
    /// <summary>C00644: the pixel shader handle 00927610 last sent.</summary>
    public uint PixelShaderHandle { get; private set; }

    /// <summary>0047F470: when the material differs from the cached one, the new one's reference +1 (when set), the old
    /// one's -1 (vt+0 at 0), the cache stored and dirty |= 0x4000.</summary>
    public void SetCachedMaterial(EnbVertexMaterialClass? material)
    {
        if (ReferenceEquals(CachedMaterial, material)) return;
        if (material is not null) material.RefCount++;
        if (CachedMaterial is EnbVertexMaterialClass old) old.ReleaseRef();
        CachedMaterial = material;
        Dirty |= EnbDX8DirtyMask.Material;
    }

    /// <summary>00927640(start, data, count): count*16 bytes compared with the cache 00BFFEF0 + start*16 (REPE CMPSB); only
    /// on a difference copied in and sent (device vt+0x13C), the call count +1.</summary>
    public void SetVertexShaderConstants(int start, ReadOnlySpan<Vector4> data)
    {
        var cache = _vertexShaderConstants.AsSpan(start, data.Length);
        if (MemoryMarshal.AsBytes(cache).SequenceEqual(MemoryMarshal.AsBytes(data))) return;
        data.CopyTo(cache);
        Device.SetVertexShaderConstant(start, data);
        CallCount++;
    }

    /// <summary>009276A0: the same with the cache 00BFAF38 and device vt+0x16C.</summary>
    public void SetPixelShaderConstants(int start, ReadOnlySpan<Vector4> data)
    {
        var cache = _pixelShaderConstants.AsSpan(start, data.Length);
        if (MemoryMarshal.AsBytes(cache).SequenceEqual(MemoryMarshal.AsBytes(data))) return;
        data.CopyTo(cache);
        Device.SetPixelShaderConstant(start, data);
        CallCount++;
    }

    /// <summary>009275E0(v): when C00640 differs, stored and sent (device vt+0x130 SetVertexShader), the call count +1.</summary>
    public void SetVertexShaderHandle(uint value)
    {
        if (VertexShaderHandle == value) return;
        VertexShaderHandle = value;
        Device.SetVertexShader(value);
        CallCount++;
    }

    /// <summary>00927610(v): when C00644 differs, stored and sent (device vt+0x160 SetPixelShader), the call count +1.</summary>
    public void SetPixelShaderHandle(uint value)
    {
        if (PixelShaderHandle == value) return;
        PixelShaderHandle = value;
        Device.SetPixelShader(value);
        CallCount++;
    }

    /// <summary>Set_DX8_Render_State 0047F300: only when the value differs from the cache 00BFF438[state], the cache is
    /// stored, the device SetRenderState (vt+0xC8) called, EnbDX8CallCount 00C006AC + 1 and 00C00690 + 1.</summary>
    public void SetRenderState(uint state, uint value)
    {
        if (_renderStateCache[state] == value) return;
        _renderStateCache[state] = value;
        Device.SetRenderState(state, value);
        CallCount++;
        C00690++;
    }

    /// <summary>Set_DX8_Texture_Stage_State: stages 0/1 go through the cache 00BFEFF8 + stage*0x80 + type*4; stage 2 bypasses.</summary>
    public void SetTextureStageState(int stage, uint type, uint value)
    {
        if (stage < 2)
        {
            int slot = stage * 32 + (int)type;
            if (_stageStateCache[slot] == value) return;
            _stageStateCache[slot] = value;
        }
        Device.SetTextureStageState(stage, type, value);
    }

    /// <summary>C00694: one more after every device SetTextureStageState the stage cache sends (009217E0 and its inlined
    /// copies in 009322F0 / 0093AB90).</summary>
    public int C00694 { get; private set; }

    /// <summary>009217E0(stage, type, value), the cached stage state (00BFEFF8 + stage*0x80 + type*4) for any stage, as
    /// 00930C10 writes state 0x0B: only on a change the cache is stored, the device SetTextureStageState (vt+0xFC) called,
    /// EnbDX8CallCount 00C006AC + 1 and C00694 + 1.</summary>
    internal void SetStageStateCached(int stage, uint type, uint value)
    {
        int slot = stage * 32 + (int)type;
        if (_stageStateCache[slot] == value) return;
        _stageStateCache[slot] = value;
        Device.SetTextureStageState(stage, type, value);
        CallCount++;
        C00694++;
    }

    private const uint Stage0Mask = 0x11C00, Stage1Mask = 0x7F10000, BlendBitsConsumed = ColourWriteBit | DestBlendBits | SrcBlendBits;

    /// <summary>0093B510: the shader is stored as applied (00C01194) and 00BBB034 cleared; the blend, alpha-test and fog
    /// groups are written when their bits changed, then stage 0 and stage 1 (changed &amp; 0x7F10000); when any other
    /// changed bit is left, all of 0x1D, 0x17, 0xE, 0x16, 0xA4 (bit 0x20000 changed only) and 0xF are re-asserted through
    /// the cache. The caps it reads: the vendor class +0x13C and device index +0x130, TextureOpCaps (caps +0x98), the fog
    /// byte +0x123 and MODULATEALPHA_ADDCOLOR +0x11E. Class 7 with index 2 (bVar1) widens stage 0's mask to 0x7F11C00
    /// and, when stage 0's colour arg 2 is DIFFUSE and stage 1 is not wholly disabled, moves stage 0's ops to stage 2
    /// written directly (see ApplyStage0Second); after a stage 0 written normally, stage 2 gets the follow-up states of
    /// ApplyStage2Follow.</summary>
    private void ApplyShader()
    {
        uint shader = Shader, changed = ForceShader ? uint.MaxValue : shader ^ _appliedShader;
        if (changed == 0) return;
        _appliedShader = shader;
        ForceShader = false;
        if ((changed & (BlendBitsConsumed | AlphaTestBit)) != 0)
        {
            uint src, dst;
            if ((shader & ColourWriteBit) == 0) { src = BlendZero; dst = BlendOne; }
            else { src = SrcBlendTable[(shader & SrcBlendBits) >> 14]; dst = DestBlendTable[(shader & DestBlendBits) >> 5]; }
            bool blend = !(src == BlendOne && dst == BlendZero);
            if (blend) { SetRenderState(0x13, src); SetRenderState(0x14, dst); }
            SetRenderState(0x1B, blend ? 1u : 0u);
            if ((shader & AlphaTestBit) != 0)
            {
                bool inverse = src == BlendInvSrcAlpha;
                SetRenderState(0x18, inverse ? 0x9Fu : 0x60u);
                SetRenderState(0x19, inverse ? 4u : 7u);
            }
        }
        if ((changed & FogBits) != 0)
        {
            uint mode = (shader & FogBits) >> 8;
            bool fog = Caps!.Flag123 && FogOn && mode != 0;
            SetRenderState(0x1C, fog ? 1u : 0u);
            if (fog) SetRenderState(0x22, mode switch { 1 => FogColor, 2 => 0u, _ => 0xFFFFFFu });
        }
        // bVar1: caps +0x13C == 7 and +0x130 == 2. local_c = the stage-1 gate (0x7F10000, or 0x7F11C00 with bVar1);
        // uStack_8 = the changed stage-0 bits under 0x11C00 (0x7F11C00 with bVar1).
        bool second = Caps!.VendorClass == 7 && Caps.DeviceIndex == 2;
        uint stage1Gate = second ? Stage0Mask | Stage1Mask : Stage1Mask;
        uint stage0Changed = changed & (second ? Stage0Mask | Stage1Mask : Stage0Mask);
        var s1 = Stage1Ops(shader, (changed & stage1Gate) != 0);
        bool stage2Follow = false; // bVar2
        if (stage0Changed != 0)
        {
            var s0 = Stage0Ops(shader);
            if (second && s0.ColourArg2 == ArgDiffuse && (s1.AlphaOp != OpDisable || s1.ColourOp != OpDisable))
                stage2Follow = ApplyStage0Second(shader, s0, ref s1);
            else
            {
                Stage(0, s0.ColourOp, s0.ColourArg1, s0.ColourArg2, s0.AlphaOp, s0.AlphaArg1, s0.AlphaArg2);
                stage2Follow = true;
            }
        }
        if ((changed & Stage1Mask) != 0) Stage(1, s1.ColourOp, s1.ColourArg1, s1.ColourArg2, s1.AlphaOp, ArgTexture, s1.AlphaArg2);
        if (second && stage2Follow) ApplyStage2Follow(s1);
        if ((changed & ~(BlendBitsConsumed | FogBits | Stage0Mask | Stage1Mask)) == 0) return;
        SetRenderState(0x1D, (shader & SpecularBit) != 0 ? 1u : 0u);
        SetRenderState(0x17, (shader & DepthBits) + 1);
        SetRenderState(0xE, (shader & DepthWriteBit) != 0 ? 1u : 0u);
        SetRenderState(0x16, (shader & CullBit) != 0 ? CullMode : 1u);
        // 0093CC55..0093CC7A: 1.0f, or with bit 17 the level as MOV [ESP+40] / 0 into [ESP+44], FILD qword, FSTP float.
        if ((changed & PatchBit) != 0) SetRenderState(0xA4, BitConverter.SingleToUInt32Bits((shader & PatchBit) != 0 ? (float)(ulong)PatchSegments : 1f));
        SetRenderState(0xF, (shader & AlphaTestBit) != 0 ? 1u : 0u);
    }

    /// <summary>One stage's ops as 0093B510 computes them before writing (stage 0: uVar9, uVar7, uVar10, uVar6,
    /// uStack_28, uStack_24; stage 1: uStack_34, uStack_2C, uStack_30, uStack_1C, alpha arg 1 TEXTURE and local_10).</summary>
    private struct StageOps
    {
        public uint ColourOp, ColourArg1, ColourArg2, AlphaOp, AlphaArg1, AlphaArg2;
        public StageOps(uint colourOp, uint colourArg1, uint colourArg2, uint alphaOp, uint alphaArg1, uint alphaArg2)
        {
            ColourOp = colourOp; ColourArg1 = colourArg1; ColourArg2 = colourArg2;
            AlphaOp = alphaOp; AlphaArg1 = alphaArg1; AlphaArg2 = alphaArg2;
        }
    }

    private void Stage(int stage, uint colourOp, uint colourArg1, uint colourArg2, uint alphaOp, uint alphaArg1, uint alphaArg2)
    {
        SetTextureStageState(stage, 1, colourOp); SetTextureStageState(stage, 2, colourArg1); SetTextureStageState(stage, 3, colourArg2);
        SetTextureStageState(stage, 4, alphaOp); SetTextureStageState(stage, 5, alphaArg1); SetTextureStageState(stage, 6, alphaArg2);
    }

    /// <summary>0093B510's direct stage-2 write: the device SetTextureStageState (vt+0xFC) with no cache, EnbDX8CallCount
    /// + 1 (no C00694).</summary>
    private void DirectStage2(uint type, uint value)
    {
        Device.SetTextureStageState(2, type, value);
        CallCount++;
    }

    /// <summary>0093B510 with bVar1, stage 0's colour arg 2 DIFFUSE and stage 1 not wholly disabled: the arg is CURRENT,
    /// TEXTURE with texturing (uVar10 1 / 2). Colour op SELECTARG1 on DIFFUSE: stage 0's colour and alpha ops DISABLE
    /// through the cache, stage 1's colour arg 2 CURRENT becomes DIFFUSE and its alpha arg 2 (local_10) DIFFUSE; bVar2
    /// set. Otherwise stage 0 = SELECTARG1 of the arg (colour and alpha, through the cache) and stage 2 is written
    /// directly with stage 0's ops on CURRENT / DIFFUSE (states 1-6), texcoord index 0 and no texture (vt+0xF4), and
    /// 00BBB034 set so the next apply sends every group; bVar2 stays clear.</summary>
    private bool ApplyStage0Second(uint shader, in StageOps s0, ref StageOps s1)
    {
        uint arg = (shader & TexturingBit) != 0 ? ArgTexture : ArgCurrent;
        if (s0.ColourOp == OpSelectArg1 && s0.ColourArg1 == ArgDiffuse)
        {
            SetTextureStageState(0, 1, OpDisable);
            SetTextureStageState(0, 4, OpDisable);
            if (s1.ColourArg2 == ArgCurrent) s1.ColourArg2 = ArgDiffuse;
            s1.AlphaArg2 = ArgDiffuse;
            return true;
        }
        SetTextureStageState(0, 1, OpSelectArg1);
        SetTextureStageState(0, 2, arg);
        SetTextureStageState(0, 4, OpSelectArg1);
        SetTextureStageState(0, 5, arg);
        DirectStage2(1, s0.ColourOp);
        DirectStage2(2, ArgCurrent);
        DirectStage2(3, ArgDiffuse);
        DirectStage2(4, s0.AlphaOp);
        DirectStage2(5, ArgCurrent);
        DirectStage2(6, ArgDiffuse);
        DirectStage2(0xB, 0);
        Device.SetTexture(2, null);
        CallCount++;
        ForceShader = true;
        return false;
    }

    /// <summary>0093B510 with bVar1 and bVar2: stage 2 written directly; stage 1's colour or alpha op DISABLE: colour op
    /// and alpha op DISABLE; otherwise colour SELECTARG1 of CURRENT and alpha SELECTARG1 of CURRENT; then texcoord index 0
    /// and no texture (vt+0xF4).</summary>
    private void ApplyStage2Follow(in StageOps s1)
    {
        if (s1.ColourOp == OpDisable || s1.AlphaOp == OpDisable)
        {
            DirectStage2(1, OpDisable);
            DirectStage2(4, OpDisable);
        }
        else
        {
            DirectStage2(1, OpSelectArg1);
            DirectStage2(2, ArgCurrent);
            DirectStage2(4, OpSelectArg1);
            DirectStage2(5, ArgCurrent);
        }
        DirectStage2(0xB, 0);
        Device.SetTexture(2, null);
        CallCount++;
    }

    private bool OpCaps(uint bits) => (Caps!.DeviceCaps.TextureOpCaps & bits) != 0;

    /// <summary>0093B510 stage 0: the primary gradient (bits 10-12) with texturing (bit 16).</summary>
    private StageOps Stage0Ops(uint shader)
    {
        uint gradient = (shader & GradientBits) >> 10;
        if ((shader & TexturingBit) == 0)
            return gradient == 0
                ? new StageOps(OpDisable, ArgTexture, ArgCurrent, OpDisable, ArgTexture, ArgCurrent)
                : new StageOps(OpSelectArg2, ArgTexture, ArgDiffuse, OpSelectArg2, ArgTexture, ArgDiffuse);
        // Gradients 2 and 5 change only the colour op; the alpha op stays MODULATE.
        return gradient switch
        {
            0 => new StageOps(OpSelectArg1, ArgTexture, ArgCurrent, OpSelectArg1, ArgTexture, ArgCurrent),
            2 => Modulating(OpCaps(0x40) ? OpAdd : OpModulate),
            3 when OpCaps(0x200000) => new StageOps(OpBumpEnvMap, ArgTexture, ArgDiffuse, OpDisable, ArgTexture, ArgCurrent),
            4 when OpCaps(0x400000) => new StageOps(OpBumpEnvMapLuminance, ArgTexture, ArgDiffuse, OpDisable, ArgTexture, ArgCurrent),
            3 or 4 => new StageOps(OpSelectArg1, ArgDiffuse, ArgDiffuse, OpSelectArg1, ArgDiffuse, ArgDiffuse),
            5 => Modulating(OpCaps(5) ? OpModulate2X : OpModulate),
            _ => Modulating(OpModulate),
        };
        static StageOps Modulating(uint colourOp) => new(colourOp, ArgTexture, ArgDiffuse, OpModulate, ArgTexture, ArgDiffuse);
    }

    /// <summary>0093B510 stage 1: the post-detail colour (bits 20-23) and alpha (bits 24-26) functions, computed only
    /// when the gate (local_c) has a changed bit and texturing is on; otherwise DISABLE on TEXTURE / CURRENT.</summary>
    private StageOps Stage1Ops(uint shader, bool gate)
    {
        if (!gate || (shader & TexturingBit) == 0) return new StageOps(OpDisable, ArgTexture, ArgCurrent, OpDisable, ArgTexture, ArgCurrent);
        uint colourArg1 = ArgTexture, colourArg2 = ArgCurrent;
        uint Add() => OpCaps(0x40) ? OpAdd : OpDisable;              // case 4
        uint Modulate() => OpCaps(0x8) ? OpModulate : OpDisable;      // case 2
        uint colour = ((shader & ColourFuncBits) >> 20) switch
        {
            1 => OpCaps(0x2) ? OpSelectArg1 : OpDisable,
            2 => Modulate(),
            3 => OpCaps(0x400) ? OpAddSmooth : Add(),
            4 => Add(),
            5 => OpCaps(0x200) ? OpSubtract : OpDisable,
            6 => OpCaps(0x200) ? Swapped(OpSubtract) : OpDisable,
            7 => OpCaps(0x1000) ? OpBlendTextureAlpha : OpDisable,
            8 => OpCaps(0x8000) ? OpBlendCurrentAlpha : OpDisable,
            9 => OpCaps(0x80) ? OpAddSigned : Add(),
            10 => OpCaps(0x100) ? OpAddSigned2X : OpCaps(0x80) ? OpAddSigned : Add(),
            11 => OpCaps(0x10) ? OpModulate2X : Modulate(),
            12 => Caps!.ModulateAlphaAddColor ? Swapped(OpModulateAlphaAddColor) : Add(),
            _ => OpDisable,
        };
        uint alpha = ((shader & AlphaFuncBits) >> 24) switch
        {
            1 when OpCaps(0x2) => OpSelectArg1,
            2 when OpCaps(0x8) => OpModulate,
            3 when OpCaps(0x400) => OpAddSmooth,
            _ => OpDisable,
        };
        if ((colour == OpDisable) != (alpha == OpDisable))
        {
            if (colour == OpDisable) colour = OpSelectArg2;
            else alpha = OpSelectArg2;
        }
        return new StageOps(colour, colourArg1, colourArg2, alpha, ArgTexture, ArgCurrent);

        uint Swapped(uint op) { colourArg1 = ArgCurrent; colourArg2 = ArgTexture; return op; }
    }
}
