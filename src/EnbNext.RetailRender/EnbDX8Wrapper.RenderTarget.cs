namespace EnbNext.RetailRender;

/// <summary>The render-target switch of the DX8 wrapper (00926A20, 00926AD0, 00926C40): C00664 the bound render-target
/// surface, C00668 its depth-stencil surface, C0066C / C00670 the device's own back buffer and depth-stencil saved on the
/// first switch away from them, C00674 (<see cref="RenderTargetSet"/>).</summary>
public partial class EnbDX8Wrapper
{
    /// <summary>C00664.</summary>
    public IEnbDX8Surface? BoundRenderTarget;
    /// <summary>C00668.</summary>
    public IEnbDX8Surface? BoundDepthStencil;
    /// <summary>C0066C.</summary>
    public IEnbDX8Surface? SavedRenderTarget;
    /// <summary>C00670.</summary>
    public IEnbDX8Surface? SavedDepthStencil;

    /// <summary>00923B80(&amp;width, &amp;height, &amp;bits, &amp;windowed) (cdecl; WW3D's 009178D0 hands on to it), the first two: with
    /// a bound render target (C00664) the size of its GetDesc (vt+0x20), else the resolution 00BB9C48 / 00BB9C4C. The other two are
    /// 00BB9C50 and C0063D either way.</summary>
    public void GetRenderTargetResolution(out int width, out int height)
    {
        if (BoundRenderTarget is { } target)
        {
            var desc = target.GetDesc();
            (width, height) = (desc.Width, desc.Height);
            return;
        }
        (width, height) = (ResolutionWidth, ResolutionHeight);
    }

    /// <summary>0094BBB0(texture, level) (thiscall, RET 4): no D3D texture (+0x34) gives null; else its GetSurfaceLevel
    /// (vt+0x3C; a failure goes to 00921140, which only formats the error text) and the surface returned with the
    /// reference GetSurfaceLevel took (the caller releases it).</summary>
    public static IEnbDX8Surface? SurfaceLevelOf(EnbTextureClass texture, int level) => texture.Surface?.GetSurfaceLevel(level);

    /// <summary>00926A20(target, depth) (cdecl): the target's level-0 surface (0094BBB0); with a depth texture its level-0
    /// surface too, 00926C40(target surface, depth surface), the depth surface released, then the target surface; without one
    /// 00926AD0(target surface, 0) and the target surface released. C00674 = 1 either way.</summary>
    public void SetRenderTarget(EnbTextureClass target, EnbTextureClass? depth)
    {
        var surface = SurfaceLevelOf(target, 0);
        if (depth is not null)
        {
            var depthSurface = SurfaceLevelOf(depth, 0);
            SetRenderTargetWithDepth(surface, depthSurface);
            (depthSurface!).Release();
            (surface!).Release();
            RenderTargetSet = true;
            return;
        }
        SetRenderTargetSurface(surface, false);
        (surface!).Release();
        RenderTargetSet = true;
    }

    /// <summary>00926AD0(surface, use depth) (cdecl): a null surface or the saved back buffer (C0066C) restores: with a
    /// saved back buffer the device SetRenderTarget (+0x7C)(back buffer, saved depth) and the call count + 1, the back
    /// buffer released and cleared, the saved depth released and cleared when set; then the bound target (C00664) and
    /// depth (C00668) released and cleared when set. The bound target itself changes nothing. Any other surface: the
    /// device depth-stencil (+0x84) saved into C00670 when none is (count + 1), the back buffer (+0x80) into C0066C
    /// likewise; the bound target and depth released and cleared when set; C00664 = the surface, referenced (+4); the
    /// device SetRenderTarget(surface, use depth ? C00670: null), count + 1. C00674 = 0 on every path.</summary>
    public void SetRenderTargetSurface(IEnbDX8Surface? surface, bool useDepth)
    {
        if (surface is null || ReferenceEquals(surface, SavedRenderTarget))
        {
            RestoreBackBuffer();
            RenderTargetSet = false;
            return;
        }
        if (ReferenceEquals(surface, BoundRenderTarget))
        {
            RenderTargetSet = false;
            return;
        }
        SaveBackBuffer();
        ReleaseBound();
        BoundRenderTarget = surface;
        surface.AddRef();
        Device.SetRenderTarget(BoundRenderTarget, useDepth ? SavedDepthStencil : null);
        RenderTargetSet = false;
        CountDeviceCall();
    }

    /// <summary>00926C40(surface, depth) (cdecl): as 00926AD0, with the restore and the unchanged target ending in C00674 =
    /// 1; any other surface: the device surfaces saved as there, the bound ones released, C00664 = the surface and C00668 =
    /// the depth, each referenced (+4, the surface first), the device SetRenderTarget(surface, depth), C00674 = 1, count +
    /// 1.</summary>
    public void SetRenderTargetWithDepth(IEnbDX8Surface? surface, IEnbDX8Surface? depth)
    {
        if (surface is null || ReferenceEquals(surface, SavedRenderTarget))
        {
            RestoreBackBuffer();
            RenderTargetSet = true;
            return;
        }
        if (ReferenceEquals(surface, BoundRenderTarget))
        {
            RenderTargetSet = true;
            return;
        }
        SaveBackBuffer();
        ReleaseBound();
        BoundRenderTarget = surface;
        BoundDepthStencil = depth;
        surface.AddRef();
        (depth!).AddRef();
        Device.SetRenderTarget(BoundRenderTarget, BoundDepthStencil);
        RenderTargetSet = true;
        CountDeviceCall();
    }

    private void RestoreBackBuffer()
    {
        if (SavedRenderTarget is { } back)
        {
            Device.SetRenderTarget(back, SavedDepthStencil);
            CountDeviceCall();
            back.Release();
            SavedRenderTarget = null;
            if (SavedDepthStencil is { } savedDepth)
            {
                savedDepth.Release();
                SavedDepthStencil = null;
            }
        }
        ReleaseBound();
    }

    private void SaveBackBuffer()
    {
        if (SavedDepthStencil is null)
        {
            SavedDepthStencil = Device.GetDepthStencilSurface();
            CountDeviceCall();
        }
        if (SavedRenderTarget is null)
        {
            SavedRenderTarget = Device.GetRenderTarget();
            CountDeviceCall();
        }
    }

    private void ReleaseBound()
    {
        if (BoundRenderTarget is { } bound)
        {
            bound.Release();
            BoundRenderTarget = null;
        }
        if (BoundDepthStencil is { } boundDepth)
        {
            boundDepth.Release();
            BoundDepthStencil = null;
        }
    }
}
