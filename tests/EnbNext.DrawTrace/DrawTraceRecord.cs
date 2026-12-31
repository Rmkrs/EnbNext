namespace EnbNext.DrawTrace;

/// <summary>One draw submission of a frame, in submission order (plain data; no renderer type).</summary>
public sealed record class DrawTraceRecord(
    int Ordinal,
    int Layer,
    string? Pass,
    string? Blend,
    string? SortDisposition,
    int SortLevel,
    ulong RenderIdentity,
    string? MeshName,
    string? RenderObjectName,
    string? HierarchyName,
    int? PivotIndex,
    string? InstancePath,
    int MaterialPass,
    int BindingOrdinal,
    int? Lod,
    bool Hidden,
    float[] World);
