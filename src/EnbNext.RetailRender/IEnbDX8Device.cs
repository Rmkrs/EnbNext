using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>Retail's device: the IDirect3DDevice8 at DAT_00C00660, as its W3D draw path calls it. One member per vtable
/// slot, in D3D's argument order and meaning. EnbDX8ApplyDirtyState 009254A0 and EnbDX8DrawIndexed 009252A0 make these
/// calls; an adapter outside the wall implements them.</summary>
public interface IEnbDX8Device
{
    /// <summary>+0xC8 SetRenderState(D3DRENDERSTATETYPE, value).</summary>
    void SetRenderState(uint state, uint value);
    /// <summary>+0xCC GetRenderState(D3DRENDERSTATETYPE): the value the device holds.</summary>
    uint GetRenderState(uint state);
    /// <summary>+0xFC SetTextureStageState(stage, D3DTEXTURESTAGESTATETYPE, value).</summary>
    void SetTextureStageState(int stage, uint type, uint value);
    /// <summary>+0xF4 SetTexture(stage, texture or none).</summary>
    void SetTexture(int stage, IEnbDX8BaseTexture? texture);
    /// <summary>+0xA8 SetMaterial(D3DMATERIAL8*) (EnbVertexMaterialApply 00930910).</summary>
    void SetMaterial(in EnbDX8Material material);
    /// <summary>+0xB0 SetLight(index, D3DLIGHT8*) (lights built by 009261C0).</summary>
    void SetLight(int index, in EnbDX8Light light);
    /// <summary>+0xB8 LightEnable(index, enable).</summary>
    void LightEnable(int index, bool enable);
    /// <summary>+0x94 SetTransform(D3DTRANSFORMSTATETYPE, D3DMATRIX*): 0x100 world, 2 view, 3 projection.</summary>
    void SetTransform(uint state, in Matrix4x4 matrix);
    /// <summary>+0x98 GetTransform(D3DTRANSFORMSTATETYPE, D3DMATRIX*): the matrix the device holds for the state (the
    /// screen mapper 00938840 reads the projection, 3).</summary>
    Matrix4x4 GetTransform(uint state);
    /// <summary>+0x14C SetStreamSource(stream, vertex buffer, stride).</summary>
    void SetStreamSource(int stream, IEnbDX8VertexBuffer? buffer, int stride);
    /// <summary>+0x130 SetVertexShader(FVF handle).</summary>
    void SetVertexShader(uint fvf);
    /// <summary>+0x13C SetVertexShaderConstant(register, data, count of 16-byte constants) (00927640).</summary>
    void SetVertexShaderConstant(int register, ReadOnlySpan<Vector4> data);
    /// <summary>+0x160 SetPixelShader(handle) (00927610).</summary>
    void SetPixelShader(uint handle);
    /// <summary>+0x16C SetPixelShaderConstant(register, data, count of 16-byte constants) (009276A0).</summary>
    void SetPixelShaderConstant(int register, ReadOnlySpan<Vector4> data);
    /// <summary>+0x154 SetIndices(index buffer, base vertex index).</summary>
    void SetIndices(IEnbDX8IndexBuffer? buffer, int baseVertexIndex);
    /// <summary>+0x11C DrawIndexedPrimitive(D3DPRIMITIVETYPE, min index, vertex count, start index, primitive count).</summary>
    void DrawIndexedPrimitive(int type, int minIndex, int numVertices, int startIndex, int primitiveCount);
    /// <summary>+0x100 ValidateDevice(passes out); the result code is returned.</summary>
    int ValidateDevice();

    /// <summary>+0x5C CreateVertexBuffer(length, usage, FVF, D3DPOOL, buffer out) (wrapper 0094F800, which tests the result): the
    /// D3D8 HRESULT; on success the buffer with one reference, the caller's.</summary>
    int CreateVertexBuffer(int length, uint usage, uint fvf, int pool, out IEnbDX8VertexBuffer? buffer);
    /// <summary>+0x60 CreateIndexBuffer(length, usage, D3DFORMAT, D3DPOOL, buffer out) (wrapper 009512C0, which tests the
    /// result): the D3D8 HRESULT; on success the buffer with one reference, the caller's.</summary>
    int CreateIndexBuffer(int length, uint usage, uint format, int pool, out IEnbDX8IndexBuffer? buffer);
    /// <summary>+0x50 CreateTexture(width, height, levels, usage, D3DFORMAT, D3DPOOL, texture out) (wrappers 00925980, 00925DD0):
    /// the D3D8 HRESULT; on success the texture with one reference, the caller's.</summary>
    int CreateTexture(int width, int height, int levels, uint usage, uint format, int pool, out IEnbDX8Texture? texture);
    /// <summary>+0x58 CreateCubeTexture(edge, levels, usage, D3DFORMAT, D3DPOOL, texture out) (D3DX 008E4D59): the D3D8
    /// HRESULT; on success the texture with one reference, the caller's.</summary>
    int CreateCubeTexture(uint edge, uint levels, uint usage, uint format, uint pool, out IEnbDX8CubeTexture? texture);
    /// <summary>+0x12C CreateVertexShader(declaration, function tokens, handle out, usage): the D3D8 HRESULT (00A0F3E0 tests
    /// it and retries with usage 0x10; 00467E40 does not look at it); the handle is 0 when it fails.</summary>
    int CreateVertexShader(uint[] declaration, byte[] function, out uint handle, uint usage);
    /// <summary>+0x15C CreatePixelShader(function tokens, handle out): the handle (00A0F5A0 does not look at the result).</summary>
    uint CreatePixelShader(byte[] function);
    /// <summary>+0x138 DeleteVertexShader(handle) (the displacement destructor 00466D40 does not look at the result).</summary>
    void DeleteVertexShader(uint handle);
    /// <summary>+0x168 DeletePixelShader(handle) (00A0F510 does not look at the result).</summary>
    void DeletePixelShader(uint handle);
    /// <summary>+0xA0 SetViewport(D3DVIEWPORT8*) (00924E00; the viewport is built by 00945440).</summary>
    void SetViewport(in EnbDX8Viewport viewport);
    /// <summary>+0x84 GetDepthStencilSurface: the depth-stencil surface, referenced, or none (00924CC0).</summary>
    IEnbDX8Surface? GetDepthStencilSurface();
    /// <summary>+0x7C SetRenderTarget(target, depth-stencil) (00926AD0 / 00926C40).</summary>
    void SetRenderTarget(IEnbDX8Surface target, IEnbDX8Surface? depthStencil);
    /// <summary>+0x80 GetRenderTarget: the bound render-target surface, referenced (00926AD0 / 00926C40).</summary>
    IEnbDX8Surface GetRenderTarget();
    /// <summary>+0x90 Clear over the whole viewport: no rects, as 00924CC0 passes 0/null.</summary>
    void Clear(uint flags, uint color, float z, uint stencil);
    /// <summary>+0x88 BeginScene (00924870).</summary>
    void BeginScene();
    /// <summary>+0x8C EndScene (00924890).</summary>
    void EndScene();
    /// <summary>+0x3C Present(0, 0, 0, 0) (00924890): the D3D8 HRESULT (negative: failed; 00924890 then tests the
    /// cooperative level).</summary>
    int Present();
    /// <summary>+0x0C TestCooperativeLevel (00924890 tests it after Present); the result code is returned.</summary>
    int TestCooperativeLevel();
    /// <summary>+0x14 ResourceManagerDiscardBytes(bytes) (00926E40 passes 0: evict every managed resource from video
    /// memory; D3D reloads each from its system copy when next used). The result code is returned.</summary>
    int ResourceManagerDiscardBytes(uint bytes);
    /// <summary>+0x6C CreateImageSurface(width, height, D3DFORMAT): a lockable system-memory surface (one reference, the
    /// caller's), or null when the call fails (00925F30 keeps the zeroed local).</summary>
    IEnbDX8Surface? CreateImageSurface(int width, int height, uint format);
    /// <summary>+0x40 GetBackBuffer(index, D3DBACKBUFFER_TYPE, surface out) with D3D8 semantics: the swap chain's back
    /// buffer with a reference for the caller, or null when the call fails (00926720 passes type 0, MONO).</summary>
    IEnbDX8Surface? GetBackBuffer(int backBuffer, int type);
    /// <summary>+0x70 CopyRects(source, rects, 1, destination, points) with one rect and its point, as 0094DD30 calls it,
    /// with D3D8 semantics: the rect's pixels of the source copied to the point of the destination (same format).</summary>
    int CopyRects(IEnbDX8Surface source, EnbD3DXRect rect, IEnbDX8Surface destination, int x, int y);
    /// <summary>+0x74 UpdateTexture(source, destination) with D3D8 semantics: every level of a D3DPOOL_SYSTEMMEM source
    /// copied into a D3DPOOL_DEFAULT destination of the same format and size; D3DERR_INVALIDCALL (0x8876086C) otherwise.
    /// The result code is returned (00926110 ignores it).</summary>
    int UpdateTexture(IEnbDX8BaseTexture source, IEnbDX8BaseTexture destination);
    /// <summary>+0x48 SetGammaRamp(flags, D3DGAMMARAMP*) with D3D8 semantics: the ramp for the device's swap chain (flags 1
    /// is D3DSGR_CALIBRATE); the gamma set 00926E80 calls it in full screen with the caps' gamma bit.</summary>
    void SetGammaRamp(uint flags, EnbDX8GammaRamp ramp);
    /// <summary>+0x38 Reset(D3DPRESENT_PARAMETERS*) (00921C50; 00924890 on a lost device, parameters at 00C005B8).</summary>
    /// The D3D8 HRESULT is returned (00924890 does not read it).
    int Reset(in EnbDX8PresentParameters parameters);
    /// <summary>+0x1C GetDeviceCaps(D3DCAPS8*) (the caps object 009AFEF0).</summary>
    EnbD3DCaps8 GetDeviceCaps();
    /// <summary>+0x18 GetDirect3D(IDirect3D8**): the D3D8 object the device was made from, referenced (D3DX 008E3754 asks it for
    /// CheckDeviceFormat, then releases it).</summary>
    IEnbD3D8 GetDirect3D();
    /// <summary>+0x20 GetDisplayMode(D3DDISPLAYMODE*): the mode's Format (+0xC), the adapter format D3DX 008E3754 gives
    /// CheckDeviceFormat.</summary>
    uint GetDisplayModeFormat();
}
