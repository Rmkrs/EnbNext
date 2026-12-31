namespace EnbNext.Engine;

/// <summary>Where the tooltips stand that have a fixed place.</summary>
internal static class EnbTooltipPlace
{
    /// <summary>The area before its placement: right of the screen, above the lower HUD.</summary>
    internal static EnbUiRect DefaultArea(EnbUiSize viewport) => new(viewport.Width - 16 - 200, viewport.Height * .7 - 60, 200, 60);
}
