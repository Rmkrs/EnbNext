using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The client-side owner of the walled objects retail keeps as client globals: the asset manager (0x408C, made
/// in RunClient, DAT_00BFAEE0; constructor 0091C2C0 puts the mesh loader first), the mesh renderer (00C07630) and the DX8
/// wrapper over the device. It holds no list, cache or registry of its own: the prototype table is the asset
/// manager's.</summary>
public sealed class EnbRetailStaticMeshes : IDisposable
{
    /// <summary>As RunClient 00526DE0 does: the asset manager is DAT_00BFAEE0 (EnbW3DAssetManager.Instance) and reads the
    /// wrapper's globals (its Dx8); WW3D init 00917660 makes the mesh renderer 00C07630 and the static-sort list
    /// DAT_00BFAE6C (0097CF10); then RunClient sets the static-sort admission byte 00BFAE50 (005270E2).</summary>
    public EnbRetailStaticMeshes(IEnbFileFactory files, IEnbDX8Device device)
    {
        _ = EnbNext.RetailMath.EnbTimerOrigin.GetMilliseconds();     // RunClient 00526FBD (00509F42): the first of the process to ask it
        // RunClient's asset manager is the game's ENBAssetManager (0048B070).
        Assets = new EnbGameAssetManager { FileFactory = files };
        // d3d8.dll as D3DXAssembleShader 008E89DB reaches it (the displacement shader 00467E40): the OpenGL host has none.
        Dx8 = new EnbDX8Wrapper(device) { SystemModules = EnbOpenGlSystemModules.Instance };
        Assets.Dx8 = Dx8;
        EnbW3DAssetManager.Instance = Assets;
        Renderer = new EnbMeshRenderer(Dx8);
        EnbWW3D.MeshRenderer = Renderer;
        // The sorting renderer's globals (00C0B728 and the rest) are the image's bss: there from the start.
        EnbWW3D.SortingRenderer = new EnbSortingRenderer();
        // RunClient 005270AD: WW3D::Init 00917660 with a device (its DAZZLE.INI step, the static-sort list 0097CF10,
        // w3danimsound.ini 00909540, 00BFAE4C = 1); the DX8 init 009211C0 is the wrapper made above over the device. Then
        // the static-sort admission byte (005270E2).
        Device = device;
        try
        {
            if (EnbWW3D.Init(static () => true, static () => EnbNext.RetailMath.EnbSystemTimer.TimeBeginPeriod(1), files, noDevice: false) != 0)
                // RunClient 005270AD on a nonzero 00917660 (5: 009211C0 failed): MessageBox "Unable to initialize WW3D" and
                // FatalExit; retail's own fatal stop, the exception is that exit.
                throw new InvalidOperationException("Unable to initialize WW3D");
            EnbWW3D.EnableStaticSortAdmission();
            // RunClient 00527125: the Render2DClass bias flag DAT_00BFAE4F = 1.
            EnbRender2DRenderer.EnableBias();
            // 00442AC0's tail (00442E56..00442E83) registers the emitter, ring and sphere loaders after WW3D init.
            Assets.RegisterGamePrototypeLoaders();
            // Retail's registry wrapper 009D1580 opens HKLM keys (the land's displacement settings 00468120).
            EnbRegistryClass.LocalMachine ??= new EnbWindowsRegistryHive();
        }
        catch
        {
            Dispose(); // nobody has this object: what the start has made by now goes here
            throw;
        }
    }

    /// <summary>The mode set of the start (00442CB0: 009177E0 -> 00923070(0, width, height, 32, windowed)) with the client area's
    /// size: the present parameters, the depth format, then the device create 00921EF0 over the adapter's D3D8 object, which gives
    /// the device it was made with, and its tail (EnbDX8Wrapper.OnDeviceCreated).
    /// <para>009177E0 then calls 00995DC0, which is not ported: what it writes (00C0BAB8 = 0; 00C0BAD8, 1 for a display of at most
    /// 1024 pixels wide that a texture can hold) is read only by the class of the vtable 00B137C0 (00996180 and the functions up to
    /// 00997C8A), and nothing in client.exe outside that class makes one: no call, jump or pointer leads to its constructor.</para></summary>
    public void CreateDevice(IEnbD3D8 d3d, int width, int height, EnbMissingTexture missingTextureTables)
    {
        Dx8.Direct3D = d3d;
        Dx8.HostWindow = new EnbOpenGlHostWindow();
        Dx8.MissingTextureTables = missingTextureTables;
        if (!Dx8.SetDeviceResolution(0, width, height, 32, 1, false)) throw new InvalidOperationException("The display mode could not be set.");
    }

    /// <summary>The client area's size now; a change resets the device (EnbDX8Wrapper.ResizeBackBuffer).</summary>
    public void Resize(int width, int height)
    {
        if (width == Dx8.ResolutionWidth && height == Dx8.ResolutionHeight) return;
        Dx8.ResizeBackBuffer(width, height);
    }

    /// <summary>The thumbnail part of the package manager 004E4D10, over the path object EnbThumbnailManager.MixfileFiles
    /// (EnbRetailHost.Start sets it): each package "*.MIX" of the installed mixfiles folder in _findfirst / _findnext order (00A28A53 / 00A28B20) is registered as
    /// RegisterAssetPackageIfMissing 0091A990(its name with the last three characters "th6", its name).</summary>
    public static void RegisterThumbnailPackages(string mixFilesDirectory)
    {
        // 004E4D10: _findfirst failing (-1) skips the loop: no package registered.
        if (!EnbNext.Assets.EnbCurrentRetailPackageEnumeration.TryRead(mixFilesDirectory, out var packages)) return;
        foreach (string package in packages)
            EnbThumbnailManager.RegisterPackage(string.Concat(package.AsSpan(0, package.Length - 3), "th6"), package);
    }

    /// <summary>The shutdown 00921DA0's wrapper part (EnbDX8Wrapper.OnDeviceDestroyed), when the device was created; WW3D
    /// shutdown 00917730 deletes the static-sort list and the mesh renderer.
    /// <para>RunClient's order (raw; <see cref="EnbClientStart"/>): the asset manager's vt+0xC 005278BA and its
    /// destructor 005278E2 (vt+0 with 1), then 00442FF0 -> 00917730: the predictive optimizer 0096F620, the dazzles 0096B910, what waits for a lost device 00995BD0, the device, the static-sort list, the animation
    /// events 00909C00 and 00BFAE4C = 0.</para></summary>
    public void Dispose()
    {
        if (!_shutDown)
        {
            _shutDown = true;
            // RunClient 005278BA: the asset manager's vt+0xC 0091D150 ("freeing assets"); 005278E2: its destructor 0091C530.
            Assets.FreeAllAssets();
            Assets.Destroy();
            EnbPredictiveLodOptimizer.Free();
            EnbDazzleTables.Free();
            Dx8.ClearTextureRecovery();
        }
        if (Dx8.Caps is not null)
        {
            Dx8.OnDeviceDestroyed();
            DropTextureTasks();
        }
        Dx8.TextureReport.Free(); // a static of retail's, which goes with the process
        if (ReferenceEquals(EnbWW3D.MeshRenderer, Renderer))
        {
            EnbWW3D.SortingRenderer = null;
            EnbWW3D.MeshRenderer = null;
            EnbWW3D.StaticSortList = null;
            EnbWW3D.DefaultStaticSortList = null;
            EnbAnimationEventTable.Shutdown();
            // 00917730: 00BFAE4C = 0.
            EnbWW3D.Initialized = false;
        }
    }

    // Retail has one device for the whole run, so what the loader's lists 00C01218 and 00C01280 still hold when 00948C70 has stopped
    // it goes with the process. Next can make a host again (another card, a lost device); a task left here would go on there with the
    // old device's texture, whose GL name is by then the name of another one. So the tasks go with their host, as 00948C70 lets the
    // free ones go.
    private static void DropTextureTasks()
    {
        while ((EnbTextureLoader.ToLoader.PopFront() ?? EnbTextureLoader.ToDevice.PopFront()) is { } task)
        {
            task.D3DTexture?.Release();
            task.D3DTexture = null;
            task.Release();
        }
    }

    private bool _shutDown;

    /// <summary>The asset manager (DAT_00BFAEE0).</summary>
    public EnbW3DAssetManager Assets { get; }
    /// <summary>The DX8 wrapper over Device.</summary>
    public EnbDX8Wrapper Dx8 { get; }
    /// <summary>The mesh renderer (00C07630).</summary>
    public EnbMeshRenderer Renderer { get; }
    /// <summary>The device the wrapper draws on.</summary>
    public IEnbDX8Device Device { get; }
    /// <summary>The frame's camera (BeginFrame).</summary>
    public EnbCameraClass? Camera { get; private set; }
    /// <summary>The frame's render info (00930F80, BeginFrame).</summary>
    public ref EnbRenderInfoClass Info => ref _infoFrame.Info;
    private readonly EnbRenderInfoFrame _infoFrame = new();
    /// <summary>BeginFrame has made the render info.</summary>
    public bool HasInfo { get; private set; }

    /// <summary>Render_Obj_Exists 0091D730, else Load_3D_Assets 0091D220 of the file the Engine knows holds the object
    /// (in place of auto-load); then Create_Render_Obj 0091D4B0. Not found, not a mesh (class id != 0) or a load that
    /// stops on a NotSupportedException (its message names the RVA still waiting) give null and a diagnostic.</summary>
    public EnbMeshClass? Create(string name, string fileName, out string? diagnostic)
    {
        diagnostic = null;
        EnbRenderObjClass? created;
        try
        {
            if (!Assets.RenderObjExists(name)) Assets.Load3DAssets(fileName);
            created = Assets.CreateRenderObj(name);
        }
        catch (NotSupportedException e)
        {
            diagnostic = e.Message;
            return null;
        }
        if (created is null)
        {
            diagnostic = $"'{name}' is not in {fileName}";
            return null;
        }
        if (created.GetClassId() != 0 || created is not EnbMeshClass mesh)
        {
            diagnostic = $"'{name}' is not a mesh prototype";
            created.ReleaseRef();
            return null;
        }
        return mesh;
    }

    /// <summary>The sync time of the frame, once for all views: SClientRunFrame 00742B60 (at 00742D8B and 00742DA3), and the frame
    /// functions 00692420, 00767EE0 and 007ECAA0 of the screens before and beside it, hand GetMillisecondsSinceTimerOrigin 004A3B40
    /// to 00918200, which keeps the one before. Mappers, animations and particles go by the two.</summary>
    public void BeginClientFrame() => Dx8.SetSyncTime(EnbNext.RetailMath.EnbTimerOrigin.GetMilliseconds());

    /// <summary>The frame's camera, for a picture of that size: the render info (00930F80) over it; then the camera apply 00945440 (viewport from the render
    /// target's size, retail's projection 00945A60 and the view through the wrapper's cache). First, as
    /// WW3DBeginRender 00917AC0 does, the texture loader's per-frame update 00949990 without a callback and both dynamic
    /// buffers' cursors reset (00950CA0(1), 00951A70(1)). The sync time is not a view's (<see cref="BeginClientFrame"/>).</summary>
    public void BeginFrame(EnbCameraClass camera, int width, int height)
    {
        EnbTextureLoader.Update(null);
        EnbDynamicVBAccess.ResetCursors(true);
        EnbDynamicIBAccess.ResetCursors(true);
        Camera = camera;
        _infoFrame.Construct(Camera);
        HasInfo = true;
        Camera.Apply(Dx8);
        // A view of another size than the window is still a Next layer with a target of its own, whose lowest rows are GL's first.
        // Retail's small views have no target: 005C25C0 gives the scanner's camera its part of the window (+0x90..+0x9C), which
        // the apply above makes the viewport.
        if (width != Dx8.ResolutionWidth || height != Dx8.ResolutionHeight)
            Dx8.Device.SetViewport(new EnbDX8Viewport
            {
                X = 0, Y = (uint)(Dx8.ResolutionHeight - height), Width = (uint)width, Height = (uint)height,
                MinZ = Camera.DepthMin, MaxZ = Camera.DepthMax,
            });
    }

    /// <summary>Set_Transform 00941C20 with the D3D world as the 3x4 (rows 1-3 transposed, the translation M41..M43 into
    /// M14 / M24 / M34: the inverse of 0097A230's write), then Mesh Render 0093F390 with the static-sort byte 00BFAE50: a
    /// mesh with a sort level goes to the static-sort list, which Flush renders.</summary>
    public void Render(EnbMeshClass mesh, in Matrix4x4 world)
    {
        if (!HasInfo) throw new InvalidOperationException("EnbRetailStaticMeshes.Render before BeginFrame.");
        mesh.SetTransform(new EnbMatrix3D
        {
            M11 = world.M11, M12 = world.M21, M13 = world.M31, M14 = world.M41,
            M21 = world.M12, M22 = world.M22, M23 = world.M32, M24 = world.M42,
            M31 = world.M13, M32 = world.M23, M33 = world.M33, M34 = world.M43,
        });
        mesh.Render(ref Info, Renderer, EnbWW3D.StaticSortAdmissionEnabled);
    }

    /// <summary>The tail of WW3DRenderScene 00917C80 for the meshes the host renders: the mesh renderer flush 0097AF40, then
    /// the static-sort list's vt+8 0097D0A0 (bucket 32 down to 1, a flush after each bucket that rendered) with 00BFAE50
    /// cleared around it. The shader-mesh and sorting flushes between and after belong to renderers the host does not make.
    /// This host bypasses WW3DRenderScene 00917C80, the writer of 00C07634, so it stores its frame camera there exactly as
    /// 00917C80 does (EnbWW3D.RenderScene), right before the flush, whose +0x04 gate would otherwise skip every
    /// draw.</summary>
    public void Flush()
    {
        if (!HasInfo) throw new InvalidOperationException("EnbRetailStaticMeshes.Flush before BeginFrame.");
        // 00917C80's 00C07634 = camera store, which this host path bypasses.
        EnbWW3D.CurrentCamera = Camera;
        Renderer.Flush();
        bool admission = EnbWW3D.StaticSortAdmissionEnabled;
        EnbWW3D.StaticSortAdmissionEnabled = false;
        EnbWW3D.StaticSortList!.RenderBuckets(ref Info, Renderer);
        EnbWW3D.StaticSortAdmissionEnabled = admission;
    }
}
