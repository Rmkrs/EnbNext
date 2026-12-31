using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>A sorting-list node (0x2A0 bytes): made by 00983270 or taken from the free list 00C0B700 in
/// EnbSortingInsertTriangles 00982C50, drawn or batched by SortingRendererFlush 00984120.</summary>
public sealed class EnbSortingNode
{
    /// <summary>+0: the next node of the list it is in.</summary>
    public EnbSortingNode? Next;
    /// <summary>+4: the previous node of the list it is in.</summary>
    public EnbSortingNode? Prev;
    /// <summary>+8: the list the node is linked into (the free list 00C0B700 or the sorting list 00C0B728), none when
    /// unlinked.</summary>
    public EnbSortingNodeList? Owner;
    /// <summary>+0xC: the copy of the wrapper's state block (00BFFC80 layout): 00982F00 snapshots the live block into it
    /// and assigns it back over the live one; node +0x10 is its material, +0x14 its textures, +0x26C / +0x270 its stream
    /// VBs, +0x274 its IB. 00983270 zeroes the material, textures and buffers and initialises +0xC
    /// (InitializeLineRenderableMaterial), which 00982F00 overwrites before anything reads it.</summary>
    public EnbDX8StateBlock State = new();
    /// <summary>+0x258 = State +0x24C: stream 0's buffer mode.</summary>
    public int StateWord258 { get => State.StreamModes[0]; set => State.StreamModes[0] = value; }
    /// <summary>+0x260 = State +0x254: the index buffer mode.</summary>
    public int StateWord260 { get => State.IndexMode; set => State.IndexMode = value; }
    /// <summary>+0x27C..+0x288: the bounding sphere 00982C50 was given (centre, radius).</summary>
    public EnbSphereClass Sphere;
    /// <summary>+0x28C..+0x294: the sphere centre through world * view (008E5FFC, 008E5971); +0x294 (Z) orders the
    /// sorting list.</summary>
    public Vector3 ViewCenter;
    /// <summary>+0x298.</summary>
    public ushort StartIndex;
    /// <summary>+0x29A.</summary>
    public ushort PolygonCount;
    /// <summary>+0x29C.</summary>
    public ushort MinIndex;
    /// <summary>+0x29E.</summary>
    public ushort VertexCount;

    /// <summary>00984A20 as 00984820 has it inline: the material, the two stream buffers, the index buffer and all eight textures
    /// released when set, and 0.</summary>
    public void DestroyState()
    {
        State.Material?.ReleaseRef();
        State.Material = null;
        for (int stream = 0; stream < 2; stream++)
        {
            State.StreamClasses[stream]?.ReleaseRef();
            State.StreamClasses[stream] = null;
            State.StreamBuffers[stream] = null;
        }
        State.IndexClass?.ReleaseRef();
        State.IndexClass = null;
        State.IndexBuffer = null;
        for (int stage = 0; stage < 8; stage++)
        {
            State.Textures[stage]?.ReleaseRef();
            State.Textures[stage] = null;
        }
    }
}
