namespace EnbNext.RetailRender;

/// <summary>The device create tail 00921EF0 (after CreateDevice) and the wrapper's part of the shutdown 00921DA0.</summary>
public sealed partial class EnbDX8Wrapper
{
    /// <summary>BFAE88: the global texture filter mode (0 at start), set by SetGlobalTextureFilterMode 00917A90.</summary>
    public int TextureFilterMode;

    /// <summary>BFF838: the adapter identifier 00921EF0 reads (GetAdapterIdentifier, flags 2); the displacement gate 00466BE0
    /// reads its VendorId (00BFFC40).</summary>
    public EnbD3DAdapterIdentifier AdapterIdentifier;

    /// <summary>The host's system modules (d3d8.dll) that D3DXAssembleShader 008E89DB reaches through 008F15CE; the
    /// displacement shader 00467E40 assembles with them.</summary>
    public IEnbSystemModules? SystemModules { get; set; }

    /// <summary>SetGlobalTextureFilterMode 00917A90(mode): a negative mode is 0, a mode above 2 is 2; BFAE88 = it and
    /// ApplyTextureFilterModeToD3DDevice 0094CA30.</summary>
    public void SetGlobalTextureFilterMode(int mode)
    {
        if (mode < 0) mode = 0;
        else if (mode > 2) mode = 2;
        TextureFilterMode = mode;
        ApplyTextureFilterMode(mode);
    }

    /// <summary>00921EF0 from its step 4, once the device exists. 00995980(back-buffer format) is called for a result
    /// retail discards, so nothing of it is ported. The old caps object is freed and a new one made (009AFEF0 with the
    /// D3D8 object, the display format and the adapter identifier); the missing texture built (009AF1E0, its tables read
    /// out of the installed client.exe by the owner); ApplyTextureFilterModeToD3DDevice(BFAE88) (0094CA30). Then retail
    /// sets up systems outside this wrapper - 0097AAB0(00C07630), 00A07D90 (the shader meshes: no installed file has one), the box draw 009988E0
    /// (EnbBoxRenderObjClass.InitDraw), the vertex material presets 00930ED0 (EnbVertexMaterialPresets), the point
    /// groups 00957370 (EnbPointGroupClass.StaticInit), 009AD650 (EnbShatterMeshBuilder.SetUpPlanes) - the others not ported; the texture loader starts (00948C40). Last the
    /// defaults 00921880 (SetDefaultGlobalRenderStates).</summary>
    public void OnDeviceCreated(IEnbD3D8 d3d, int displayFormat, EnbD3DAdapterIdentifier identifier, EnbMissingTexture missingTextureTables)
    {
        AdapterIdentifier = identifier;
        Caps = null;
        Caps = new EnbDX8Caps(d3d, this, displayFormat, identifier);
        BuildMissingTexture(missingTextureTables);
        ApplyTextureFilterMode(TextureFilterMode);
        EnbBoxRenderObjClass.InitDraw();
        EnbVertexMaterialPresets.Init();
        EnbPointGroupClass.StaticInit(this);
        EnbShatterMeshBuilder.SetUpPlanes();
        EnbTextureLoader.Start();
        SetDefaultGlobalRenderStates();
    }

    /// <summary>00921880 (from the device create 00921EF0 and the lost-device reset of 00924890): through the
    /// render-state cache (inline 0047F300: a changed value stored, the device's SetRenderState, call count and C00690 +
    /// 1; the 00BFAE75 debug text is not render code) RANGEFOGENABLE (0x30) = caps +0x2C (RasterCaps) &gt;&gt; 16 &amp;
    /// 1, 0x23 = 0, 0x8C = 3, 0x92 = 0, 0x8D = 1, 0x2F = 0; then the stage states through the stage cache (the first
    /// inline, the rest 009217E0; call count and C00694 + 1 each sent): (1, 0x16, 1.0f), (1, 0x17, 0), (0, 7, 1.0f), (0,
    /// 8, 0), (0, 9, 0), (0, 10, 1.0f).</summary>
    public void SetDefaultGlobalRenderStates()
    {
        SetRenderState(0x30, Caps!.DeviceCaps.RasterCaps >> 16 & 1);
        SetRenderState(0x23, 0);
        SetRenderState(0x8C, 3);
        SetRenderState(0x92, 0);
        SetRenderState(0x8D, 1);
        SetRenderState(0x2F, 0);
        const uint One = 0x3F800000; // 1.0f
        SetStageStateCached(1, 0x16, One);
        SetStageStateCached(1, 0x17, 0);
        SetStageStateCached(0, 7, One);
        SetStageStateCached(0, 8, 0);
        SetStageStateCached(0, 9, 0);
        SetStageStateCached(0, 10, One);
    }

    /// <summary>00921DA0, the wrapper's part: the two stream buffers (00BFFEE0) and the index buffer (00BFFEE8) released and cleared, the
    /// cached material and each cached stage texture below caps +0x124 released and cleared, then the calls in the raw's order: the
    /// texture loader stopped (00948C70, 00921E68), 00984820, the dynamic VB / IB globals (009507A0, 00951670), 009AD810
    /// (EnbShatterMeshBuilder.TearDownPlanes), the point groups 009579F0 (00921E81, EnbPointGroupClass.StaticShutdown), the vertex
    /// material presets 00930F30 (00921E86, EnbVertexMaterialPresets), the box draw release 00998980 (00921E8B,
    /// EnbBoxRenderObjClass.ReleaseDraw), the shader-mesh teardown 00A07CF0 (00921E90, not ported), the mesh renderer 0097AB00 (00921E9A),
    /// the missing texture released (009AF380, 00921E9F), the caps object freed (00412B7A, C006A0 = 0). The calls not named here are for
    /// systems outside this wrapper.</summary>
    public void OnDeviceDestroyed()
    {
        for (int stream = 0; stream < _streamBuffers.Length; stream++) _streamBuffers[stream] = null;
        IndexBuffer = null;
        (CachedMaterial as EnbRefCountClass)?.ReleaseRef();
        CachedMaterial = null;
        for (int stage = 0; stage < Caps!.MaxTextureStages; stage++)
        {
            (CachedTextures[stage] as EnbRefCountClass)?.ReleaseRef();
            CachedTextures[stage] = null;
        }
        EnbTextureLoader.Stop();
        EnbWW3D.SortingRenderer?.Shutdown(); // null in a host that never draws sorted: retail has globals
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
        EnbShatterMeshBuilder.TearDownPlanes();
        EnbPointGroupClass.StaticShutdown();
        EnbVertexMaterialPresets.Release();
        EnbBoxRenderObjClass.ReleaseDraw();
        if (EnbWW3D.MeshRenderer is { } renderer && ReferenceEquals(renderer.Dx8, this)) renderer.Shutdown(); // retail has one of each
        MissingTexture?.Release();
        MissingTexture = null;
        Caps = null;
    }
}
