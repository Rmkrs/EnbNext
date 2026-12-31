namespace EnbNext.RetailRender;

/// <summary>The PrototypeLoaderClass slots Load_Prototype 0091D370 calls (the mesh loader's vtable is 00B11144:
/// Chunk_Type 0093E570, Load_W3D 0093E690).</summary>
public interface IEnbPrototypeLoader
{
    /// <summary>vt+0 Chunk_Type: the W3D chunk id it loads.</summary>
    uint ChunkType();
    /// <summary>vt+4 Load_W3D: the prototype the chunk makes, or null on failure.</summary>
    EnbPrototypeClass? Load(EnbChunkLoadClass loader);
}
