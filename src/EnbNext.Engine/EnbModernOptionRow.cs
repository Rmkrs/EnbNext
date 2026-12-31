namespace EnbNext.Engine;

internal enum EnbModernOptionKind { Heading, Check, Slider, Choice, Button, Keys }

/// <summary>
/// One line of the Next Modern UI Options window: a heading, a check, a stepped slider, a choice from a list
/// (<see cref="Choices"/>, the chosen one at <see cref="Value"/>, shown as <see cref="ValueText"/>), a button or a row of
/// buttons (their labels in <see cref="Choices"/>, the tooltip in <see cref="ValueText"/>), or a control's two keys
/// (<see cref="Choices"/>: primary and alternate; <see cref="Value"/>: the slot waiting for a new key). A heading with
/// <see cref="Choices"/> names the key columns. A check can carry a second check at the right of its line
/// (<see cref="SideId"/>, <see cref="SideLabel"/>, <see cref="SideEnabled"/>, <see cref="SideOn"/>).
/// </summary>
internal sealed record EnbModernOptionRow(string Id, EnbModernOptionKind Kind, string Label, int Indent = 0, bool Enabled = true, bool On = false,
    int Value = 0, int Steps = 0, string ValueText = "", IReadOnlyList<string>? Choices = null,
    string? SideId = null, string SideLabel = "", bool SideEnabled = false, bool SideOn = false);
