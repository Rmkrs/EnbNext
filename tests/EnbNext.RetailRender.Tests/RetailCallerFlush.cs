namespace EnbNext.RetailRender.Tests;

/// <summary>The mesh renderer flush 0097AF40 as its retail caller WW3DRenderScene 00917C80 reaches it: 00C07634
/// (EnbWW3D.CurrentCamera) holds the scene camera before the flush, so Flush's +0x04 gate passes. A test that set its
/// own camera keeps it.</summary>
internal static class RetailCallerFlush
{
    public static void Flush(EnbMeshRenderer renderer)
    {
        EnbWW3D.CurrentCamera ??= new EnbCameraClass();
        renderer.Flush();
    }
}
