using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>WW3D's globals the scene render reads, each set by its owner (the host stands for WW3D init 00917660 and
/// shutdown 00917730).</summary>
public static class EnbWW3D
{
    /// <summary>00BFAE4C: 1 at the end of 00917660 when its no-device argument is 0, 0 in 00917730.</summary>
    public static bool Initialized;
    /// <summary>00C07630: the mesh renderer.</summary>
    public static EnbMeshRenderer? MeshRenderer;
    /// <summary>00BFAE50: the static-sort admission byte; 0 in the image until RunClient sets it (005270E2).</summary>
    public static bool StaticSortAdmissionEnabled;
    /// <summary>00C07634: the camera WW3DRenderScene 00917C80 stores before the scene render (the single-object render
    /// 00917F70 stores it too); 0097A230's camera-facing models read it.</summary>
    public static EnbCameraClass? CurrentCamera;
    /// <summary>00C0CBE8 (bss, 0): 0097A230's draw skip for meshes with +0xA4 set. Its only reference in the image is that
    /// read, so nothing sets it.</summary>
    public static bool SkipFlaggedMeshes;
    /// <summary>00BBAEE0: 1 in the image's data; the pass draw 0093F620 is its only reference (no writer), so a pass with a
    /// projector box always takes the projected path.</summary>
    public static bool MaterialPassProjection = true;
    /// <summary>DAT_00BFAE6C: the static-sort list 0097CF10 makes in 00917660.</summary>
    public static EnbStaticSortListClass? StaticSortList;
    /// <summary>DAT_00BFAE68: the list 00917660 makes (0097CF10) and also stores in DAT_00BFAE6C; 00917730 deletes it.</summary>
    public static EnbStaticSortList? DefaultStaticSortList;

    /// <summary>WW3D::Init 00917660(window, p2, no device): 00BFAE7C = the window, 00BFAE8C = the no-device
    /// byte; 00995A20 fills the format table 00C0B948 (EnbDX8Wrapper.FromD3DFormat builds it on first use); the DX8 init
    /// 009211C0(window, no device) - 5 returned when it fails (dx8Init: the owner makes the wrapper over its device);
    /// timeBeginPeriod(1) (the host's timer seam); without the no-device byte the DAZZLE.INI step through the file factory
    /// (00BB9640, 009C7DA0 / 0096AC30); the 0x324 list 0097CF10 into 00BFAE68 and 00BFAE6C; without the no-device byte
    /// 00909540(null) (w3danimsound.ini) and 00BFAE4C = 1. 0 returned.</summary>
    public static int Init(Func<bool> dx8Init, Action timeBeginPeriod1, IEnbFileFactory files, bool noDevice)
    {
        if (!dx8Init()) return 5;
        timeBeginPeriod1();
        if (!noDevice) EnbDazzleTables.Load(files);
        DefaultStaticSortList = new EnbStaticSortList();
        StaticSortList = DefaultStaticSortList;
        if (!noDevice)
        {
            EnbAnimationEventTable.Load(files);
            Initialized = true;
        }
        return 0;
    }

    /// <summary>00919070(list) (cdecl): a non-null list becomes DAT_00BFAE6C; null changes nothing.</summary>
    public static void SetStaticSortList(EnbStaticSortListClass? list)
    {
        if (list is not null) StaticSortList = list;
    }

    /// <summary>00919080: DAT_00BFAE6C = DAT_00BFAE68.</summary>
    public static void ResetStaticSortList() => StaticSortList = DefaultStaticSortList;

    /// <summary>009179D0 (its one caller is the scheduler Tick 00443820 at 004439B6): the readiness recovery
    /// 00921C50; true -&gt; 0, false -&gt; 5 (NEG AL / SBB / AND 0xFB / ADD 5).</summary>
    public static int RecoverDevice(EnbDX8Wrapper dx8) => dx8.RecoverLostDevice() ? 0 : 5;

    /// <summary>00918220(mode) (cdecl): 00923450, the presentation interval. No caller is located in
    /// client.exe.</summary>
    public static void SetPresentationInterval(EnbDX8Wrapper dx8, uint mode) => dx8.SetPresentationInterval(mode);

    /// <summary>EnbWW3DSetNPatchLevel 00917600(level) (cdecl), the only writer of 00BB965C (EnbDX8Wrapper.PatchSegments): the
    /// level clamped to 8 above (CMP / JBE) and to 1 below (JNC); with the old level 1 and the new above 1, or the old above
    /// 1 and the new 1, the mesh renderer 00C07630 is invalidated (0097B2D0) first; then the level stored.</summary>
    public static void SetNPatchLevel(EnbDX8Wrapper dx8, uint level)
    {
        if (level > 8) level = 8;
        else if (level < 1) level = 1;
        uint old = dx8.PatchSegments;
        if (old == 1 ? level > 1 : old > 1 && level == 1) MeshRenderer!.Invalidate();
        dx8.PatchSegments = level;
    }
    /// <summary>The sorting renderer's globals (DAT_00C0B72C and the rest).</summary>
    public static EnbSortingRenderer? SortingRenderer;

    /// <summary>00BFAE28: the allocation count WW3DBeginRender took; its store there is the one reference in client.exe.</summary>
    public static uint LastFrameAllocations;
    /// <summary>00BFAE24: the free count WW3DBeginRender took; likewise.</summary>
    public static uint LastFrameFrees;
    /// <summary>00BFAE4D: 1 between WW3DBeginRender and WW3DEndRender.</summary>
    public static bool InRender;
    /// <summary>00BFAE58: the frames WW3DEndRender ended.</summary>
    public static int FrameCount;

    /// <summary>WW3DBeginRender 00917AC0(clear target, clear z, colour, callback): nothing before init (00BFAE4C), 0 returned either way. The memory counters: 00BFAE28 = 009EDF00, 00BFAE24 = 009EDF10, then 009EDEF0 (00917AEA..00917AFE). EnbTextureLoaderUpdate
    /// 00949990(callback); the dynamic VB and IB cursors reset (00950CA0(1), 00951A70(1)); the capture of the pictures into a film (00918B20) is left out, for nothing begins one: only 00918900 writes its switch 00BFAE4E, and its one caller 007422EE turns it off; 00BFAE4D =
    /// 1; with either clear flag the render-target size (00923B80) as the viewport (0, 0, width, height, 0, 1.0) through 00924E00 and the clear 00924CC0(target, z, colour, 1.0, 0); then BeginScene 00924870.</summary>
    public static int BeginRender(bool clearTarget, bool clearZ, Vector3 clearColour, Action? callback)
    {
        if (!Initialized) return 0;
        var dx8 = MeshRenderer!.Dx8;
        LastFrameAllocations = EnbMemoryStatistics.GetAllocationCount();
        LastFrameFrees = EnbMemoryStatistics.GetFreeCount();
        EnbMemoryStatistics.ResetFrameCounters();
        EnbTextureLoader.Update(callback);
        EnbDynamicVBAccess.ResetCursors(true);
        EnbDynamicIBAccess.ResetCursors(true);
        dx8.BeginRendererStatistics(); // 00917B1E
        InRender = true;
        if (clearTarget || clearZ)
        {
            dx8.GetRenderTargetResolution(out int width, out int height);
            dx8.Device.SetViewport(new EnbDX8Viewport
            {
                X = 0, Y = 0, Width = (uint)width, Height = (uint)height, MinZ = 0f, MaxZ = 1f,
            });
            dx8.CountDeviceCall();
            dx8.Clear(clearTarget, clearZ, clearColour, 1f, 0);
        }
        dx8.BeginScene();
        return 0;
    }

    /// <summary>00918260(width, height, &amp;fx, &amp;fy) (cdecl): width below 0 -&gt; 0, above 00BB9C48 -&gt; 00BB9C48;
    /// height the same against 00BB9C4C (signed); fx = FILD width FIDIV 00BB9C48 and fy = FILD height FIDIV 00BB9C4C,
    /// each rounded once to a float (FSTP).</summary>
    public static void ResolutionFractions(EnbDX8Wrapper dx8, int width, int height, out float fx, out float fy)
    {
        if (width < 0) width = 0;
        else if (width > dx8.ResolutionWidth) width = dx8.ResolutionWidth;
        if (height < 0) height = 0;
        else if (height > dx8.ResolutionHeight) height = dx8.ResolutionHeight;
        fx = (float)width / dx8.ResolutionWidth;
        fy = (float)height / dx8.ResolutionHeight;
    }

    /// <summary>WW3DEndRender 00918120(present): nothing before init; the sorting flush 00984120; 00BFAE4D = 0;
    /// DX8WrapperEndSceneAndPresent 00924890(present); 00BFAE58 + 1; the statistics 00993450 (009181A6); the
    /// device-check byte 00BFAE75 = 0. 0 returned.</summary>
    public static int EndRender(bool present)
    {
        if (!Initialized) return 0;
        var dx8 = MeshRenderer!.Dx8;
        SortingRenderer!.Flush(dx8);
        InRender = false;
        dx8.EndSceneAndPresent(present);
        FrameCount++;
        dx8.FinishRendererStatistics(); // 009181A6
        dx8.ValidateBeforeDraw = false;
        return 0;
    }

    /// <summary>WW3D::Render 00917F70(render object, render info) (cdecl; decompile and raw cam104): nothing before init
    /// (00BFAE4C), 0 returned either way. The info's camera vt+0x2C; the camera apply 00945440; the cull mode (RS 8) = 3
    /// through the render-state cache 00BFF458 (the 00BFAE75 debug text is not render code); with the info's light
    /// environment (+0x10) Set_Light_Environment 00926460(env, 1); 00C07634 = the camera; the object's vt+0x24(info) (no
    /// hook); the mesh renderer flush 0097AF40; the shader-mesh flush 00A07D20; the static-sort list's vt+8 with 00BFAE50
    /// cleared around it; the sorting flush 00984120; the pending deletes 0097AB50. The profiler scopes are not render
    /// code.</summary>
    public static int RenderObject(EnbRenderObjClass obj, ref EnbRenderInfoClass rinfo)
    {
        if (!Initialized) return 0;
        var renderer = MeshRenderer!;
        var dx8 = renderer.Dx8;
        var camera = rinfo.Camera;
        camera.OnFrameUpdate();
        camera.Apply(dx8);
        dx8.SetRenderState(8, 3u);
        if (!rinfo.LightEnvironment.IsNull) dx8.ApplyLightEnvironment(rinfo.LightEnvironment, true);
        CurrentCamera = camera;
        obj.Render(ref rinfo);
        renderer.Flush();
        StatesBehindTheMeshes(dx8);
        bool admission = StaticSortAdmissionEnabled;
        StaticSortAdmissionEnabled = false;
        StaticSortList!.RenderBuckets(ref rinfo, renderer);
        StaticSortAdmissionEnabled = admission;
        SortingRenderer!.Flush(dx8);
        renderer.DrainPendingDeletes();
        return 0;
    }

    /// <summary>RunClient 00526DE0 at 005270E2: `MOV byte ptr [00BFAE50], 1`, unconditional at startup (RunClient sets
    /// 00BFAE51, EnbMeshModelClass.ShaderSortLevels, at 005270F5).</summary>
    public static void EnableStaticSortAdmission() => StaticSortAdmissionEnabled = true;

    /// <summary>00A07D20 -&gt; 00A08060, on every scene render: 00921C20, 009270D0, ApplyDirtyState 009254A0, the shader meshes (none: no installed file has one), then 00921C20 and 009270D0 again. So what is drawn
    /// behind the meshes, the static-sort lists and the sorted triangles, begins with the default states and without a texture, whatever the last mesh left.</summary>
    private static void StatesBehindTheMeshes(EnbDX8Wrapper dx8)
    {
        dx8.InvalidateStateCaches();
        dx8.SetDefaultStates();
        dx8.ApplyDirtyState();
        dx8.InvalidateStateCaches();
        dx8.SetDefaultStates();
    }

    /// <summary>WW3DRenderScene 00917C80(scene, camera, clear target, clear z, clear colour): nothing before init (00BFAE4C);
    /// camera vt+0x2C; the render info 00930F80; the camera apply 00945440; only with a clear flag the clear
    /// 00924CC0(target, z, colour, 1.0, 0); RS 8 (fill mode) from scene +0x14 (0 -> 1, 1 -> 2, 2 -> 3, any other value no
    /// state) through the cache 00BFF458; the ambient from scene vt+0x20 (00C00530.., RS 0x8B); 00C07634 =
    /// camera; the scene render 00965460; the mesh renderer flush 0097AF40; 00A07D20 (<see cref="StatesBehindTheMeshes"/>); the
    /// static-sort list's vt+8 0097D0A0 with 00BFAE50 cleared around it; the sorting flush 00984120; the pending deletes
    /// 0097AB50; the RenderInfo teardown 00930FC0 is empty.</summary>
    public static void RenderScene(EnbSimpleSceneClass scene, EnbCameraClass camera, bool clearTarget, bool clearZ, Vector3 clearColour)
    {
        if (!Initialized) return;
        var renderer = MeshRenderer!;
        var dx8 = renderer.Dx8;
        camera.OnFrameUpdate();
        if (s_renderSceneDepth == s_renderSceneFrames.Length) Array.Resize(ref s_renderSceneFrames, s_renderSceneDepth + 1);
        var frame = s_renderSceneFrames[s_renderSceneDepth++] ??= new EnbRenderInfoFrame();
        var outer = SceneInRender;
        try
        {
            SceneInRender = scene;
            frame.Construct(camera);
            ref var rinfo = ref frame.Info;
            camera.Apply(dx8);
            if (clearTarget || clearZ) dx8.Clear(clearTarget, clearZ, clearColour, 1f, 0);
            uint? fillMode = scene.FillMode switch { 0 => 1u, 1 => 2u, 2 => 3u, _ => null };
            if (fillMode is uint value) dx8.SetRenderState(8, value);
            dx8.SetSceneAmbient(scene.GetAmbient());
            CurrentCamera = camera;
            scene.Render(ref rinfo, dx8);
            renderer.Flush();
            StatesBehindTheMeshes(dx8);
            bool admission = StaticSortAdmissionEnabled;
            StaticSortAdmissionEnabled = false;
            try { StaticSortList!.RenderBuckets(ref rinfo, renderer); }
            finally { StaticSortAdmissionEnabled = admission; }     // or nothing would be sorted any more
            SortingRenderer!.Flush(dx8);
            renderer.DrainPendingDeletes();
        }
        catch
        {
            renderer.Empty();       // or the next scene would draw what is left, with its camera
            throw;
        }
        finally
        {
            SceneInRender = outer;
            s_renderSceneDepth--;
        }
    }

    /// <summary>Not in retail: the scene that <see cref="RenderScene"/> draws now; the static-sort list asks it when an object throws.</summary>
    public static EnbSimpleSceneClass? SceneInRender { get; private set; }

    // The render info on 00917C80's stack: one slot a call depth, constructed at entry and given up when the call is
    // left, by its return or by unwinding.
    private static EnbRenderInfoFrame?[] s_renderSceneFrames = new EnbRenderInfoFrame?[1];
    private static int s_renderSceneDepth;
}
