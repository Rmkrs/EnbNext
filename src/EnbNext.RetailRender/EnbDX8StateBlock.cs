using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The wrapper's live state block, &amp;EnbDX8CachedShader (00BFFC80) .. 00BFFEEC, in the shape a sorting node keeps
/// a copy of it at node +0xC: 00982F00 assigns such a copy over the live block, 00983300 releases its references.</summary>
public sealed class EnbDX8StateBlock
{
    /// <summary>+0 (00BFFC80, EnbDX8CachedShader): the packed shader.</summary>
    public uint Shader;
    /// <summary>+4 (EnbDX8CachedMaterial): the vertex material, reference counted (+4 of the material).</summary>
    public EnbVertexMaterialClass? Material;
    /// <summary>+8..+0x24 (EnbDX8CachedTextureStage0..7): the stage textures, reference counted.</summary>
    public EnbTextureClass?[] Textures = new EnbTextureClass?[8];
    /// <summary>+0x28 / +0x90 / +0xF8 / +0x160 (00BFFCA8 + i*0x68): four D3DLIGHT8 blocks.</summary>
    public EnbDX8Light[] Lights = new EnbDX8Light[4];
    /// <summary>+0x1C8..+0x1CB (00BFFE48): the light-enable bytes.</summary>
    public bool[] LightEnabled = new bool[4];
    /// <summary>+0x1CC (00BFFE4C): the world matrix.</summary>
    public Matrix4x4 World;
    /// <summary>+0x20C (00BFFE8C): the view matrix.</summary>
    public Matrix4x4 View;
    /// <summary>+0x24C / +0x250 (00BFFECC): the two stream buffer modes (node +0x258 / +0x25C).</summary>
    public int[] StreamModes = new int[2];
    /// <summary>+0x254 (00BFFED4): the index buffer mode (node +0x260).</summary>
    public int IndexMode;
    /// <summary>+0x258 (00BFFED8 low word): the dynamic range's base vertex.</summary>
    public ushort DynamicBaseVertex;
    /// <summary>+0x25A (00BFFED8 high word): the dynamic range's length.</summary>
    public ushort DynamicLength;
    /// <summary>+0x25C (00BFFEDC, a word): the start index.</summary>
    public ushort IndexStart;
    /// <summary>+0x260 / +0x264 (00BFFEE0): the two stream VertexBufferClass objects, each holding a reference (none when
    /// the stream held a bare device buffer).</summary>
    public EnbVertexBufferClass?[] StreamClasses = new EnbVertexBufferClass?[2];
    /// <summary>+0x268 (00BFFEE8): the IndexBufferClass, holding a reference.</summary>
    public EnbIndexBufferClass? IndexClass;
    /// <summary>The device buffer of each stream object (VertexBufferClass +0x18), carried with it as the wrapper keeps it.</summary>
    public IEnbDX8VertexBuffer?[] StreamBuffers = new IEnbDX8VertexBuffer?[2];
    /// <summary>The index object's device buffer (IndexBufferClass +0x14), carried with it.</summary>
    public IEnbDX8IndexBuffer? IndexBuffer;
    /// <summary>+0x26C (00BFFEEC, a word): the index base vertex.</summary>
    public ushort IndexBaseVertex;
    /// <summary>The stride of each stream: retail reads it from the bound VertexBufferClass (+0x14 FVF info); the port's
    /// wrapper keeps it beside the device buffer, so the copy carries it with the buffer.</summary>
    public int[] StreamStrides = new int[2];
    /// <summary>The FVF of each stream (VertexBufferClass +0x14 [0]), carried with the buffer as for the stride.</summary>
    public uint[] StreamFvfs = new uint[2];
    /// <summary>Stream 0's vertex count (VertexBufferClass +0xC), carried with the buffer as for the stride.</summary>
    public int VertexCount;
}
