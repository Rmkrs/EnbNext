namespace EnbNext.Presentation;

// Unmet: 00538350 appends _UNUSABLE (FA_RED) when the row's requirement predicate fails.
public readonly record struct EnbItemSpecial(string Text, string Tooltip, bool Unmet = false);
