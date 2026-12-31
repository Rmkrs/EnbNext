namespace EnbNext.DrawTrace;

/// <summary>A golden's "# reason:" line (why it was corrected against retail), with its line index (0-based) in the
/// file; it is written back where it stood and never compared.</summary>
public sealed record class DrawTraceReason(int Line, string Text);
