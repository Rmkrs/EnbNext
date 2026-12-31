namespace EnbNext.RetailRender;

/// <summary>The mesh prototype loader (vtable 00B11144; the retail global object 00C011A4, first in the asset manager's
/// loader list).</summary>
public sealed class EnbMeshLoader : IEnbPrototypeLoader
{
    /// <summary>The global 00C011A4.</summary>
    public static readonly EnbMeshLoader Instance = new();

    /// <summary>vt+0 Chunk_Type 0093E570: 0 (W3D_CHUNK_MESH).</summary>
    public uint ChunkType() => 0;

    /// <summary>vt+4 Load = EnbMeshLoadPrototype 0093E690: a new mesh (0xA8, 0093E920, which takes the next unique id even
    /// when the load then fails) loads (00940380); non-zero -> the mesh is released and null; else a new prototype (0xC
    /// bytes {vtable 00B11154, chain 0, mesh}) holding it.</summary>
    public EnbPrototypeClass? Load(EnbChunkLoadClass loader)
    {
        var mesh = new EnbMeshClass();
        int result;
        try { result = mesh.LoadW3D(loader); }
        catch // damaged data: nothing of it stays (not in retail); Load3DAssetsFromFile tells it
        {
            mesh.ReleaseRef();
            throw;
        }
        if (result != 0)
        {
            mesh.ReleaseRef();
            return null;
        }
        return new EnbMeshPrototype(mesh);
    }
}
