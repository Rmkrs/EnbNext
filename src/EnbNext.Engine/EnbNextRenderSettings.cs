using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a character has whose options say "default graphics", and what the options begin with.</summary>
internal static class EnbNextRenderSettings
{
    private const string Key = @"Software\Westwood Studios\Earth and Beyond\Render";      // 00B6FA3C

    /// <summary>What a player has when nothing was measured: 30,000 polygons in space, 28,000 on a planet and the detail 7 of the land, which E&amp;BConfig finds on a fast computer; client.exe has 10,000, 10,000 and 1, and stations lose parts with them. The rest as client.exe has it without its registry, but the filter of the textures: 2 (anisotropic), the best of retail's three (0 to 2), where client.exe starts with 0.</summary>
    public static EnbRetailRenderBudgetSourceSettings Current { get; set; } =
        EnbRetailRenderBudgetSourceSettings.RetailExecutableDefaults with { PolyBudget = 30_000, LandPolyBudget = 28_000, LandLod = 7, TextureFilter = 2 };

    /// <summary>0075A280: the polygons in space and on a planet and the detail of the land, as E&amp;BConfig wrote them after its measuring; what is not there stays as it is. The key is only read; retail makes it when there is none, and never puts one of these values in it.
    /// <para>Left with "OK" without its test, E&amp;BConfig writes what it began with, 10,000, 10,000 and 1, and "SettingsTested" 0 (its 004040E0 and 00405660; 1 only comes from the test, 0040533B). Such a value was not measured either.</para>
    /// <para>Not taken: "TextureReduction". E&amp;BConfig writes 2 for a card with more memory than it can count, and the textures would be a quarter as wide; and "StarBudget" and "TextureFilter", which are no options and are at their best here.</para></summary>
    public static void Read(IEnbRegistryHive? machine)
    {
        if (machine?.Open(Key, 0x20019) is not { } key) return;
        try
        {
            bool tested = key.TryQueryDword("SettingsTested", out int test) && test != 0;
            int Value(string name, int untested, int otherwise) => key.TryQueryDword(name, out int value) && (tested || value != untested) ? value : otherwise;
            var (now, untested) = (Current, EnbRetailRenderBudgetSourceSettings.RetailExecutableDefaults);
            Current = now with
            {
                PolyBudget = Value("PolyBudget", untested.PolyBudget, now.PolyBudget),
                LandPolyBudget = Value("LandPolyBudget", untested.LandPolyBudget, now.LandPolyBudget),
                LandLod = Value("LandLOD", untested.LandLod, now.LandLod),
            };
        }
        finally { key.Close(); }
    }
}
