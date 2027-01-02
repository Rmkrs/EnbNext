using System.Globalization;

namespace EnbNext.Engine;

/// <summary>Measures and names that all of the Modern UI's own parts share.</summary>
internal static class EnbModernMeasures
{
    /// <summary>The Modern UI option that turns the gutter rail off: the built-in places then keep only the small margin
    /// from the screen edge, as there is no band to stay clear of.</summary>
    internal static bool EdgeRailHidden { get; set; }
    /// <summary>The screen-edge gutter band (none while the rail is off) plus a small margin, in modern units; Modern UI
    /// elements stay inside it.</summary>
    internal static double GutterDesign => (EdgeRailHidden ? 0 : EnbGutterMeasures.Band) + 3;

    internal static string DebtLine(int debt) => "XP Debt: " + debt.ToString("N0", CultureInfo.InvariantCulture);

    /// <summary>Panel layout options for the micro menu: how many lines (rows, or columns when upright) it takes, and
    /// upright; with no line count chosen, two lines on screens narrower than 16:9.</summary>
    internal const string MicroLinesOption = "Utility/Lines=", MicroVerticalOption = "Utility/Vertical";

    /// <summary>How solid the ground behind the small buttons is, in whole per cent ("Utility/Background=50"); with none chosen it is as its frame is.</summary>
    internal const string MicroBackgroundOption = "Utility/Background=";

    /// <summary>Panel layout options for the action bar (one row of twelve, two rows of six, or two halves with the engine between them); with none chosen,
    /// two rows on screens narrower than 16:9, where one row leaves the chat and the micro menu no room.</summary>
    internal const string BarOneRowOption = "ActionBar/Rows=1", BarTwoRowsOption = "ActionBar/Rows=2", BarHalvesOption = "ActionBar/Rows=6+6", BarSixOption = "ActionBar/Rows=3+3";
    /// <summary>Target frame panel option: its action buttons enlarged ("TargetFrame/Verbs=125" ... "=200", percent).</summary>
    internal const string VerbSizeOption = "TargetFrame/Verbs=";
    // Bottom-right micro menu: small square buttons with Modern UI symbols drawn in code (EnbModernSymbols).
    public const double Micro = 20, MicroGap = 0;
}
