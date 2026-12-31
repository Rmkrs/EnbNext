namespace EnbNext.DrawTrace;

/// <summary>One frame: the scene's render objects, then its draws in submission order.</summary>
public sealed record class DrawTraceFrame(int Number, IReadOnlyList<DrawTraceObject> Objects, IReadOnlyList<DrawTraceRecord> Draws);
