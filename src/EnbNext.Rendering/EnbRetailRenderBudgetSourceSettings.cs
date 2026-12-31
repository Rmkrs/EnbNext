namespace EnbNext.Rendering;

/// <summary>
/// Current-retail graphics-settings values that exist before per-player options
/// are applied. A Windows migration layer may populate these from the installed
/// retail registry; other platforms may supply the migrated values. Rendering
/// never reads the Windows registry directly.
/// </summary>
public readonly record struct EnbRetailRenderBudgetSourceSettings(
    int PolyBudget,
    int StarBudget,
    int LandPolyBudget,
    int LandLod,
    int TextureReduction,
    int TextureFilter)
{
    public static EnbRetailRenderBudgetSourceSettings RetailExecutableDefaults =>
        new(
            PolyBudget: 10_000,
            StarBudget: 2_000,
            LandPolyBudget: 10_000,
            LandLod: 1,
            TextureReduction: 0,
            TextureFilter: 0);

    public EnbRetailRenderBudgetSourceSettings ClampLikeRetail()
        => new(
            Math.Clamp(PolyBudget, 8_000, 40_000),
            Math.Clamp(StarBudget, 500, 2_000),
            Math.Clamp(LandPolyBudget, 8_000, 40_000),
            Math.Clamp(LandLod, 0, 7),
            Math.Clamp(TextureReduction, 0, 3),
            Math.Clamp(TextureFilter, 0, 2));
}
