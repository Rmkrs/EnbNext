namespace EnbNext.RetailRender;

/// <summary>Retail's 12-byte poly task {+0 range record, +4 mesh, +8 next}, taken from EnbPolyTaskPool.</summary>
public sealed unsafe class EnbPolyTask
{
    /// <summary>Which one it is, from 1 on, for who names it from the retail heap (<see cref="EnbPolyTaskPool.At"/>).</summary>
    public int Number { get; internal init; }
    /// <summary>+0.</summary>
    public EnbRangeRecord* Record;
    /// <summary>+4: the mesh (retail adds a reference; a .NET reference here).</summary>
    public EnbMeshClass? Mesh;
    /// <summary>+8, by its number; 0: none.</summary>
    public int Next;
}
