namespace EnbNext.DrawTrace;

/// <summary>One render object of a frame's scene.</summary>
public sealed record class DrawTraceObject(ulong RenderIdentity, string Kind, bool Hidden, int? Lod);
