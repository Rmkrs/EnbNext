using System.Runtime.InteropServices;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbDX8DeviceShapeTests
{
    [Fact]
    public void LightIsD3DLight8()
    {
        Assert.Equal(0x68, Marshal.SizeOf<EnbDX8Light>());
        (string Field, int Offset)[] layout = [("Type", 0), ("Diffuse", 4), ("Specular", 0x14), ("Ambient", 0x24), ("Position", 0x34),
            ("Direction", 0x40), ("Range", 0x4C), ("Falloff", 0x50), ("Attenuation0", 0x54), ("Attenuation1", 0x58),
            ("Attenuation2", 0x5C), ("Theta", 0x60), ("Phi", 0x64)];
        foreach (var (field, offset) in layout) Assert.Equal(offset, (int)Marshal.OffsetOf<EnbDX8Light>(field));
    }

    [Fact]
    public void MaterialIsD3DMaterial8()
    {
        Assert.Equal(0x44, Marshal.SizeOf<EnbDX8Material>());
        (string Field, int Offset)[] layout = [("Diffuse", 0), ("Ambient", 0x10), ("Specular", 0x20), ("Emissive", 0x30), ("Power", 0x40)];
        foreach (var (field, offset) in layout) Assert.Equal(offset, (int)Marshal.OffsetOf<EnbDX8Material>(field));
    }

    [Fact]
    public void ViewportIsD3DViewport8()
    {
        Assert.Equal(0x18, Marshal.SizeOf<EnbDX8Viewport>());
        (string Field, int Offset)[] layout = [("X", 0), ("Y", 4), ("Width", 8), ("Height", 0xC), ("MinZ", 0x10), ("MaxZ", 0x14)];
        foreach (var (field, offset) in layout) Assert.Equal(offset, (int)Marshal.OffsetOf<EnbDX8Viewport>(field));
    }

    [Fact]
    public void PresentParametersAreD3DPresentParameters()
    {
        Assert.Equal(0x34, Marshal.SizeOf<EnbDX8PresentParameters>());
        Assert.Equal(0x18, (int)Marshal.OffsetOf<EnbDX8PresentParameters>("DeviceWindow"));
        Assert.Equal(0x30, (int)Marshal.OffsetOf<EnbDX8PresentParameters>("FullScreenPresentationInterval"));
    }

    [Fact]
    public void ResourcesDeclareTheirLocks()
    {
        Assert.Equal(["Lock", "Release", "Unlock"], typeof(IEnbDX8VertexBuffer).GetMethods().Select(m => m.Name).Order());
        Assert.Equal(["Lock", "Release", "Unlock"], typeof(IEnbDX8IndexBuffer).GetMethods().Select(m => m.Name).Order());
        Assert.Equal(["AddRef", "GetLevelCount", "Release"], typeof(IEnbDX8BaseTexture).GetMethods().Select(m => m.Name).Order());
        Assert.Equal(["GetCubeMapSurface", "GetLevelDesc"], typeof(IEnbDX8CubeTexture).GetMethods().Select(m => m.Name).Order());
        Assert.Equal(["GetLevelDesc", "GetSurfaceLevel", "LockRect", "LockRect", "UnlockRect"], typeof(IEnbDX8Texture).GetMethods().Select(m => m.Name).Order());
    }

    [Fact]
    public void DeviceDeclaresTheDrawPathCalls()
    {
        string[] expected = ["SetRenderState", "GetRenderState", "SetTextureStageState", "SetTexture", "SetMaterial", "SetLight", "LightEnable",
            "SetTransform", "GetTransform", "SetStreamSource", "SetVertexShader", "SetVertexShaderConstant", "SetPixelShader", "SetPixelShaderConstant", "SetIndices", "DrawIndexedPrimitive", "ValidateDevice",
            "CreateVertexBuffer", "CreateIndexBuffer", "CreateTexture", "CreateCubeTexture", "CreateVertexShader", "DeleteVertexShader", "DeletePixelShader", "SetViewport", "GetDepthStencilSurface", "SetRenderTarget", "GetRenderTarget", "Clear", "BeginScene", "EndScene",
            "Present", "TestCooperativeLevel", "ResourceManagerDiscardBytes", "UpdateTexture", "SetGammaRamp", "Reset", "GetDeviceCaps", "GetDirect3D", "GetDisplayModeFormat",
            "CreateImageSurface", "CopyRects", "GetBackBuffer", "CreatePixelShader"];
        Assert.Equal(expected.Order(), typeof(IEnbDX8Device).GetMethods().Select(m => m.Name).Order());
    }
}
