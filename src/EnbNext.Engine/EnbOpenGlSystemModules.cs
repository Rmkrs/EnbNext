using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The wall's system modules (IEnbSystemModules) on the OpenGL host: no Direct3D 8 runtime is loaded or loaded
/// here, so GetModuleHandleA / LoadLibraryA of d3d8.dll give 0 and D3DXAssembleShader (008F15CE) takes retail's own
/// branch that skips the system shader validation.</summary>
public sealed class EnbOpenGlSystemModules : IEnbSystemModules
{
    public static readonly EnbOpenGlSystemModules Instance = new();

    public nint GetModuleHandle(string name) => 0;

    public nint LoadLibrary(string name) => 0;

    public EnbD3DXSystemValidator? GetProcAddress(nint module, string name) => null;
}
