namespace EnbNext.RetailRender;

/// <summary>The live state block (&amp;EnbDX8CachedShader 00BFFC80 .. 00BFFEEC) assigned from and released for the
/// sorting renderer's immediate draw.</summary>
public sealed partial class EnbDX8Wrapper
{
    /// <summary>00982F00(&amp;EnbDX8CachedShader, block): the material, the two stream VBs, the IB and the eight textures
    /// each take the new object's reference (+1), release the old one (-1; vt+0 at 0)
    /// and store the new one (with each buffer object its device buffer as the wrapper keeps it); the four light-enable bytes are copied, and the light
    /// blocks only while the enables form a run from +0x1C8 (block 0 with +0x1C8, block 1 with +0x1C9 too, ...); then
    /// the shader, the world and view matrices, the two stream modes, the IB mode, the dynamic base / length words, the
    /// start-index word and the IB base-vertex word.</summary>
    internal void AssignStateBlock(EnbDX8StateBlock block)
    {
        if (block.Material is { } material) material.RefCount++;
        if (CachedMaterial is EnbVertexMaterialClass oldMaterial) oldMaterial.ReleaseRef();
        CachedMaterial = block.Material;
        for (int stream = 0; stream < 2; stream++)
        {
            if (block.StreamClasses[stream] is { } vb) vb.RefCount++;
            _streamClasses[stream]?.ReleaseRef();
            _streamClasses[stream] = block.StreamClasses[stream];
            _streamBuffers[stream] = block.StreamBuffers[stream];
            _streamStrides[stream] = block.StreamStrides[stream];
            _streamFvfs[stream] = block.StreamFvfs[stream];
        }
        if (block.IndexClass is { } ib) ib.RefCount++;
        IndexClass?.ReleaseRef();
        IndexClass = block.IndexClass;
        IndexBuffer = block.IndexBuffer;
        for (int stage = 0; stage < 8; stage++)
        {
            if (block.Textures[stage] is { } texture) texture.RefCount++;
            if (CachedTextures[stage] is EnbTextureClass oldTexture) oldTexture.ReleaseRef();
            CachedTextures[stage] = block.Textures[stage];
        }
        for (int i = 0; i < 4; i++) _lightEnabled[i] = block.LightEnabled[i];
        for (int i = 0; i < 4 && _lightEnabled[i]; i++) _lights[i] = block.Lights[i];
        Shader = block.Shader;
        World = block.World;
        View = block.View;
        _streamModes[0] = block.StreamModes[0];
        _streamModes[1] = block.StreamModes[1];
        IndexMode = block.IndexMode;
        DynamicBaseVertex = block.DynamicBaseVertex;
        DynamicLength = block.DynamicLength;
        IndexStart = block.IndexStart;
        IndexBaseVertex = block.IndexBaseVertex;
        VertexFvf = block.StreamFvfs[0];
        VertexCount = block.VertexCount;
    }

    /// <summary>00982F00(block, &amp;EnbDX8CachedShader), the snapshot 00982C50 takes into a node: in the block the
    /// material, the two stream VBs, the IB and the eight textures each take the live object's reference (+1), release
    /// their old one (-1; vt+0 at 0) and store the live one (with each buffer object
    /// its device buffer, stride and FVF as the wrapper keeps them); the four light-enable bytes are copied, and the live
    /// light blocks only while the enables form a run from +0x1C8; then the shader, the world and view matrices, the two
    /// stream modes, the IB mode, the dynamic base / length words, the start-index word and the IB base-vertex word.</summary>
    internal void CaptureStateBlock(EnbDX8StateBlock block)
    {
        var liveMaterial = CachedMaterial as EnbVertexMaterialClass;
        if (liveMaterial is not null) liveMaterial.RefCount++;
        if (block.Material is { } oldMaterial) oldMaterial.ReleaseRef();
        block.Material = liveMaterial;
        for (int stream = 0; stream < 2; stream++)
        {
            if (_streamClasses[stream] is { } vb) vb.RefCount++;
            block.StreamClasses[stream]?.ReleaseRef();
            block.StreamClasses[stream] = _streamClasses[stream];
            block.StreamBuffers[stream] = _streamBuffers[stream];
            block.StreamStrides[stream] = _streamStrides[stream];
            block.StreamFvfs[stream] = _streamFvfs[stream];
        }
        if (IndexClass is { } ib) ib.RefCount++;
        block.IndexClass?.ReleaseRef();
        block.IndexClass = IndexClass;
        block.IndexBuffer = IndexBuffer;
        for (int stage = 0; stage < 8; stage++)
        {
            var liveTexture = CachedTextures[stage] as EnbTextureClass;
            if (liveTexture is not null) liveTexture.RefCount++;
            if (block.Textures[stage] is { } oldTexture) oldTexture.ReleaseRef();
            block.Textures[stage] = liveTexture;
        }
        for (int i = 0; i < 4; i++) block.LightEnabled[i] = _lightEnabled[i];
        for (int i = 0; i < 4 && block.LightEnabled[i]; i++) block.Lights[i] = _lights[i];
        block.Shader = Shader;
        block.World = World;
        block.View = View;
        block.StreamModes[0] = _streamModes[0];
        block.StreamModes[1] = _streamModes[1];
        block.IndexMode = IndexMode;
        block.DynamicBaseVertex = DynamicBaseVertex;
        block.DynamicLength = DynamicLength;
        block.IndexStart = (ushort)IndexStart;
        block.IndexBaseVertex = IndexBaseVertex;
        block.VertexCount = VertexCount;
    }

    /// <summary>00984740 after its engine-reference step: each stream VB and the IB released and cleared (00BFFEE0,
    /// 00BFFEE8), EnbDX8CachedMaterial released and cleared, and each EnbDX8CachedTextureStage below caps +0x124 released
    /// and cleared. The modes and the dirty mask stay.</summary>
    internal void ReleaseBoundState()
    {
        for (int stream = 0; stream < 2; stream++)
        {
            _streamClasses[stream]?.ReleaseRef();
            _streamClasses[stream] = null;
            _streamBuffers[stream] = null;
        }
        IndexClass?.ReleaseRef();
        IndexClass = null;
        IndexBuffer = null;
        if (CachedMaterial is EnbVertexMaterialClass material) material.ReleaseRef();
        CachedMaterial = null;
        for (int stage = 0; stage < Caps!.MaxTextureStages; stage++)
        {
            if (CachedTextures[stage] is EnbTextureClass texture) texture.ReleaseRef();
            CachedTextures[stage] = null;
        }
    }
}
