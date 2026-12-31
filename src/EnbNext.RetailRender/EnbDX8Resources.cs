using System.Runtime.InteropServices;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>D3DSURFACE_DESC (0x20 bytes): +0x00 Format, +0x04 Type, +0x08 Usage, +0x0C Pool, +0x10 Size, +0x14
/// MultiSampleType, +0x18 Width, +0x1C Height. 0094C090 reads Format, Width and Height.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct EnbDX8SurfaceDesc
{
    public uint Format;
    public uint Type;
    public uint Usage;
    public uint Placement;
    public uint Size;
    public uint MultiSampleType;
    public int Width;
    public int Height;
}

/// <summary>An IDirect3DVertexBuffer8 (made by device +0x5C, wrapper 0094F800).</summary>
public interface IEnbDX8VertexBuffer
{
    /// <summary>+0x08 Release (0094F3E0 calls it): the new reference count; the last one destroys the buffer.</summary>
    uint Release();
    /// <summary>+0x2C Lock(offset, size, bits out, flags) (EnbDynamicVBLock 00950BB0): the D3D8 HRESULT; the bits are empty
    /// when it fails.</summary>
    int Lock(int offset, int size, out Span<byte> bits, uint flags);
    /// <summary>+0x30 Unlock (00950C70): the D3D8 HRESULT.</summary>
    int Unlock();
}

/// <summary>An IDirect3DIndexBuffer8 (made by device +0x60, wrapper 009512C0; the static IB written by 00951210/00951280).</summary>
public interface IEnbDX8IndexBuffer
{
    /// <summary>+0x08 Release (009513C0 calls it): the new reference count; the last one destroys the buffer.</summary>
    uint Release();
    /// <summary>+0x2C Lock(offset, size, bits out, flags) (00951210): the D3D8 HRESULT; the bits are empty when it
    /// fails.</summary>
    int Lock(int offset, int size, out Span<byte> bits, uint flags);
    /// <summary>+0x30 Unlock (00951280): the D3D8 HRESULT.</summary>
    int Unlock();
}

/// <summary>An IDirect3DSurface8, as the clear 00924CC0 gets the depth-stencil one (device +0x84).</summary>
public interface IEnbDX8Surface : IEnbRefCounted
{
    /// <summary>+0x20 GetDesc.</summary>
    EnbDX8SurfaceDesc GetDesc();
    /// <summary>+0x08 Release.</summary>
    void Release();
    /// <summary>+0x08 Release again, as <see cref="EnbManagedRef"/> calls it (+0x04 AddRef is <see cref="IEnbRefCounted.AddRef"/>;
    /// SurfaceClass 0094D680 takes its own reference).</summary>
    void IEnbRefCounted.ReleaseRef() => Release();
    /// <summary>+0x24 LockRect(rect, flags) as D3D8: the bits from the rect's first pixel (the whole surface when rect is
    /// absent) and the D3DLOCKED_RECT pitch (D3DX 008E41E3 / 008E3B36).</summary>
    Memory<byte> LockRect(EnbD3DXRect? rect, uint flags, out int pitch);
    /// <summary>+0x28 UnlockRect.</summary>
    void UnlockRect();
}

/// <summary>An IDirect3DBaseTexture8: what a 2D and a cube texture share (device +0x74 takes either).</summary>
public interface IEnbDX8BaseTexture
{
    /// <summary>+0x04 AddRef: the new reference count.</summary>
    uint AddRef();
    /// <summary>+0x08 Release: the new reference count; the last one destroys the texture.</summary>
    uint Release();
    /// <summary>+0x34 GetLevelCount.</summary>
    int GetLevelCount();
}

/// <summary>An IDirect3DCubeTexture8 (made by device +0x58, D3DX 008E4D59).</summary>
public interface IEnbDX8CubeTexture : IEnbDX8BaseTexture
{
    /// <summary>+0x38 GetLevelDesc(level).</summary>
    EnbDX8SurfaceDesc GetLevelDesc(int level);
    /// <summary>+0x3C GetCubeMapSurface(face, level, surface out): the D3D8 HRESULT; on success the face level's surface
    /// with a reference for the caller.</summary>
    int GetCubeMapSurface(uint face, uint level, out IEnbDX8Surface? surface);
}

/// <summary>An IDirect3DTexture8 (made by device +0x50, wrappers 00925980 and 00925DD0; bound by device +0xF4).</summary>
public interface IEnbDX8Texture : IEnbDX8BaseTexture
{
    /// <summary>+0x40 LockRect(level) as D3D8. Retail writes texture levels through their surfaces (GetDesc +0x20,
    /// LockRect +0x24, UnlockRect +0x28 in 0094D610/0094D720/0094D800); no retail caller of this slot yet.</summary>
    Span<byte> LockRect(int level);
    /// <summary>+0x44 UnlockRect(level).</summary>
    void UnlockRect(int level);
    /// <summary>+0x3C GetSurfaceLevel(level), then the surface's +0x20 GetDesc, as 0094C090 calls them.</summary>
    EnbDX8SurfaceDesc GetLevelDesc(int level);
    /// <summary>+0x40 LockRect(level) with the D3DLOCKED_RECT pitch, as 0094A3F0 keeps it: the bits stay valid until
    /// UnlockRect +0x44, so the load task holds them across the copy.</summary>
    Memory<byte> LockRect(int level, out int pitch);
    /// <summary>+0x3C GetSurfaceLevel(level): the level's surface (AddRef; released through its +0x08), as D3DX
    /// 008E4435 takes it.</summary>
    IEnbDX8Surface GetSurfaceLevel(int level);
}
