using EnbNext.Assets;

namespace EnbNext.Engine;

internal enum EnbModernOptionKind { Heading, Check, Slider, Choice, Button, Keys, Colour }

/// <summary>
/// One line of the Next Modern UI Options window: a heading, a check, a stepped slider, a choice from a list
/// (<see cref="Choices"/>, the chosen one at <see cref="Value"/>, shown as <see cref="ValueText"/>), a button or a row of
/// buttons (their labels in <see cref="Choices"/>, the tooltip in <see cref="ValueText"/>), or a control's two keys
/// (<see cref="Choices"/>: primary and alternate; <see cref="Value"/>: the slot waiting for a new key). A heading with
/// <see cref="Choices"/> names the key columns. A check can carry a second check at the right of its line
/// (<see cref="SideId"/>, <see cref="SideLabel"/>, <see cref="SideEnabled"/>, <see cref="SideOn"/>). A color of the chat is
/// its name in that color (<see cref="Colour"/>), with a button beside it while <see cref="SideEnabled"/>. What the tooltip of a row says
/// is <see cref="About"/>, that of its second check <see cref="SideAbout"/>, and while one of them is dim, under it, <see cref="Needs"/> and <see cref="SideNeeds"/>; of several buttons each has its own in <see cref="Tips"/>.
/// </summary>
internal sealed record EnbModernOptionRow(string Id, EnbModernOptionKind Kind, string Label, int Indent = 0, bool Enabled = true, bool On = false,
    int Value = 0, int Steps = 0, string ValueText = "", IReadOnlyList<string>? Choices = null,
    string? SideId = null, string SideLabel = "", bool SideEnabled = false, bool SideOn = false, EnbRgb? Colour = null,
    string? About = null, string? SideAbout = null, string? Needs = null, string? SideNeeds = null, IReadOnlyList<string>? Tips = null);
