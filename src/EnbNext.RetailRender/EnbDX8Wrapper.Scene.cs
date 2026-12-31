namespace EnbNext.RetailRender;

/// <summary>The embedded browser host DAT_00BFAEE4 (made by 00920240; BrowserHostIsUrlActive 00920A80 reads it) as the
/// wrapper's scene calls reach it: null until the game opens a browser.</summary>
public interface IEnbDX8BrowserHost
{
    /// <summary>vt+0x3C, from 00920560 before the device's BeginScene; a negative result goes to ThrowForFailedHResult.</summary>
    int BeginScene();
    /// <summary>vt+0x38(flag), from 00920590(0) after the device's EndScene; a negative result goes to
    /// ThrowForFailedHResult.</summary>
    int EndScene(int flag);
}

/// <summary>The wrapper's scene bracket (/ /, raw 00924890).</summary>
public sealed partial class EnbDX8Wrapper
{
    /// <summary>DAT_00BFAEE4: the browser host, or none.</summary>
    public IEnbDX8BrowserHost? BrowserHost;
    /// <summary>DAT_00C006A4: frames presented since the last reset.</summary>
    public int PresentedFrames;

    /// <summary>Not as in retail: a picture of which nothing is drawn is not handed over, and the one before stays on the screen. Retail hands it over; its device copies the same back buffer again, so there too the one before is seen. Behind a swap of GL
    /// that buffer has nothing in it: black.</summary>
    public bool HoldsPicture { get; set; }
    /// <summary>DAT_00C005EC: the device-lost byte.</summary>
    public bool DeviceLost;
    /// <summary>00C005B8: the D3DPRESENT_PARAMETERS the device was made with, which the lost-device reset passes to Reset
    /// (+0x38). Zero until the mode set 00923070 fills it (retail .bss).</summary>
    public EnbDX8PresentParameters PresentParameters;
    /// <summary>009DF020(ms) (cdecl): kernel32 Sleep(ms). The host's sleep, replaceable by tests.</summary>
    public static Action<uint> HostSleep = static ms => System.Threading.Thread.Sleep((int)ms);

    /// <summary>D3DERR_DEVICENOTRESET (0x88760869), the cooperative level 00924890 resets on.</summary>
    public const int D3DErrDeviceNotReset = unchecked((int)0x88760869);

    // 00920560 / 00920590: a negative HRESULT from the browser host's vt+0x3C / vt+0x38 goes to 00A401FE(hr, host, IID
    // 00BB9BF8), the comdef _com_issue_errorex, which throws a _com_error: retail's own throw, kept. Confirmed from its
    // body: QueryInterface for IID 00BD32D0 = ISupportErrorInfo (DF0B3D60-548F-101B-8E65-08002B2BD119), vt+0xC
    // InterfaceSupportsErrorInfo(IID), Release, GetErrorInfo on S_OK, then 00A40A2B (_com_raise_error) builds the 16-byte
    // _com_error(hr, IErrorInfo) and _CxxThrowException(00B641A8).
    private static void ThrowForFailedHResult(int hr)
    {
        if (hr < 0) throw new System.Runtime.InteropServices.COMException("00A401FE _com_issue_errorex: browser host", hr);
    }

    /// <summary>00924870: 00920560 (with a browser host its vt+0x3C), the device's BeginScene (+0x88), call count + 1.</summary>
    public void BeginScene()
    {
        if (BrowserHost is { } host) ThrowForFailedHResult(host.BeginScene());
        Device.BeginScene();
        CallCount++;
    }

    /// <summary>DX8WrapperEndSceneAndPresent 00924890(present): the device's EndScene (+0x8C), call count + 1,
    /// 00920590(0) (with a browser host its vt+0x38(0)). With present (the "DX8Device::Present" profiler scope, behind
    /// C40488, not ported): the device's Present(0, 0, 0, 0) (+0x3C), call count + 1. Not negative: C005EC = 0 and C006A4
    /// + 1. Negative: C005EC = 1 and TestCooperativeLevel (+0xC); D3DERR_DEVICENOTRESET: with C0063C set (and the device
    /// C00660, which the wrapper always has) the reset (ResetLostDevice), then TestCooperativeLevel again: 0 -> C005EC
    /// = 0 and on to the tail; any other result of either test: with C005EC set, 009DF020(200) (Sleep). Then 00924E20(0,
    /// 0) (stream 0 cleared), the index slot cleared as 00924EC0(0, 0)
    /// writes it (start 0, the old buffer's engine reference and reference released, mode 4, base 0, dirty | 0x20000),
    /// each cached texture stage below caps +0x124 released and cleared (dirty | 0x40 &lt;&lt; stage when one was set) and
    /// the cached material released and cleared (dirty | 0x4000 when one was set).</summary>
    public void EndSceneAndPresent(bool present)
    {
        Device.EndScene();
        CallCount++;
        if (BrowserHost is { } host) ThrowForFailedHResult(host.EndScene(0));
        if (present && !HoldsPicture)
        {
            int hr = Device.Present();
            CallCount++;
            if (hr >= 0)
            {
                DeviceLost = false;
                PresentedFrames++;
            }
            else
            {
                DeviceLost = true;
                bool reset = false;
                if (Device.TestCooperativeLevel() == D3DErrDeviceNotReset)
                {
                    if (DeviceCreated) ResetLostDevice();
                    if (Device.TestCooperativeLevel() == 0)
                    {
                        DeviceLost = false;
                        reset = true;
                    }
                }
                if (!reset && DeviceLost) HostSleep(200);
            }
        }
        SetVertexBuffer(null, 0);
        SetIndexBuffer(null, 0);
        for (int stage = 0; stage < Caps!.MaxTextureStages; stage++)
        {
            if (CachedTextures[stage] is not { } cached) continue;
            if (cached is EnbTextureClass texture) texture.ReleaseRef();
            CachedTextures[stage] = null;
            Dirty |= (EnbDX8DirtyMask)(0x40u << stage);
        }
        if (CachedMaterial is { } material)
        {
            if (material is EnbVertexMaterialClass vm) vm.ReleaseRef();
            CachedMaterial = null;
            Dirty |= EnbDX8DirtyMask.Material;
        }
    }

    /// <summary>The readiness recovery 00921C50 (from 009179D0, which the scheduler 00443820 calls): C005EC clear -&gt; true.
    /// Else TestCooperativeLevel (+0xC): any result but D3DERR_DEVICENOTRESET -&gt; false (0 too: C005EC stays set until a
    /// present clears it). NOTRESET: with C0063C and C00660 the reset 00921C59..00921D76, the same calls in the same order as
    /// 00924890's (ResetLostDevice: 009179F0, 00924E20(0, 0 / 1), the index slot cleared with dirty | 0x20000, 009507A0,
    /// 00951670, 00995C70, 00A07D10, C006A4 = 0, Reset(00C005B8) and the call count, 00A07D00, 00BFFEF0 / 00BFAF38 zeroed,
    /// 00995CB0, 00BBB034 = 1 and the two state caches 0x12345678, 00921880(0)); then TestCooperativeLevel again: 0 -&gt;
    /// C005EC = 0 and true, else false.</summary>
    public bool RecoverLostDevice()
    {
        if (!DeviceLost) return true;
        if (Device.TestCooperativeLevel() != D3DErrDeviceNotReset) return false;
        if (DeviceCreated) ResetLostDevice();
        if (Device.TestCooperativeLevel() != 0) return false;
        DeviceLost = false;
        return true;
    }

    /// <summary>00923450(mode) (cdecl; from 00918220): C005E8, the present parameters' +0x30
    /// (FullScreen_PresentationInterval), by the jump table 00923784: mode 0 0x80000000 (IMMEDIATE), 2 2 (TWO), 3 4 (THREE),
    /// 1 and any above 3 (unsigned) 1 (ONE). Then, with C0063C and C00660, the reset with the new parameters, the whole of it
    /// inline: the calls of <see cref="ResetLostDevice"/> in its order, 00921C20's fills with 00BBB034 written after them,
    /// and 00921880's states inline or through 0047F300 and 009217E0.</summary>
    public void SetPresentationInterval(uint mode)
    {
        PresentParameters.FullScreenPresentationInterval = mode switch
        {
            0 => 0x80000000,
            2 => 2,
            3 => 4,
            _ => 1,
        };
        if (DeviceCreated) ResetLostDevice();
    }

    /// <summary>The lost-device reset inline in 00924890 (00924952..009249CC), in its order: 009179F0
    /// (InvalidateTextures); 00924E20(0, 0) and 00924E20(0, 1); 00924EC0(0, 0); 009507A0 and 00951670 (the dynamic VB / IB
    /// globals released); 00995C70 (the recovery textures' surfaces released); 00A07D10 -&gt; 00A07E60 (the shader types'
    /// device shutdowns); C006A4 = 0; the device's Reset(00C005B8) (+0x38, its result not read), call count + 1; 00A07D00
    /// -&gt; 00A07E00 (the shader types' device inits); the vertex-shader constant cache 00BFFEF0 (0x180 dwords) and the
    /// pixel-shader constant cache 00BFAF38 (0x20 dwords) zeroed; 00995CB0 (the recovery textures recreated); 00921C20
    /// (the state caches invalidated); 00921880 (the global render-state defaults).</summary>
    private void ResetLostDevice()
    {
        InvalidateTextures();
        for (int stream = 0; stream < 2; stream++) SetVertexBuffer(null, stream);
        SetIndexBuffer(null, 0);
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
        ReleaseTextureRecoveryResources();
        PresentedFrames = 0;
        Device.Reset(in PresentParameters);
        CallCount++;
        ClearShaderConstantCaches();
        RecreateTextureRecoveryResources();
        InvalidateStateCaches();
        SetDefaultGlobalRenderStates();
    }

    /// <summary>EnbWW3DInvalidateTextures 009179F0: with an asset manager (DAT_00BFAEE0; none: nothing), the loader
    /// flush 009497B0, then 0094BA10 (Invalidate) on every texture of its name table (bucket 0 .. capacity - 1, each
    /// chain), as the texture reduction set 00918CB0 walks it.</summary>
    public void InvalidateTextures()
    {
        var manager = EnbW3DAssetManager.Instance;
        if (manager is null) return;
        EnbTextureLoader.FlushPendingLoadTasks();
        foreach (var texture in manager.WalkTextures()) texture.Invalidate();
    }

    /// <summary>EnbTextureRecoveryReleaseResources 00995C70: for each entry of the registry C0BA54 from its first node,
    /// the entry's texture (+0x14) surface (+0x34), when set, released (IUnknown +8) and cleared.</summary>
    public void ReleaseTextureRecoveryResources()
    {
        foreach (var entry in TextureRecovery)
            entry.Texture.ReleaseSurface();
    }

    /// <summary>EnbTextureRecoveryRecreateResources 00995CB0: for each entry of the registry C0BA54 from its first node, the entry's vt+4 (0094B360
    /// for 00B119E8, 0094D120 for 00B11A08: the surface made again), then its texture's +0x48 = 1.</summary>
    public void RecreateTextureRecoveryResources()
    {
        foreach (var entry in TextureRecovery)
        {
            entry.Recreate();
            entry.Texture.RecoveryRegistered = true;
        }
    }

    /// <summary>00995BD0, at the end of WW3D (00917730): each entry that is left out of the registry, and its vt+0(1).</summary>
    public void ClearTextureRecovery()
    {
        while (TextureRecovery.PopFirst() is { } entry) entry.Destroy();
    }

    /// <summary>00995C20(texture) (cdecl), from the texture destructor 0094B1C0: from the registry's first node, the first
    /// entry whose texture (+0x14) is it; none: nothing. Its node removed from the registry (009D13A0), then the entry's
    /// vt+0(1) (0094B390: unlinked from any other list through 009D0F50, freed).</summary>
    public void RemoveTextureRecovery(EnbTextureBaseClass texture)
    {
        foreach (var entry in TextureRecovery)
        {
            if (!ReferenceEquals(entry.Texture, texture)) continue;
            TextureRecovery.Remove(entry);
            entry.Destroy();
            return;
        }
    }
}
