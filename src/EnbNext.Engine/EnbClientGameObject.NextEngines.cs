using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Next's own, not as in retail: the engine of a player's ship looks and sounds as its hull upgrade asks for. The game has seven engines and seven sounds for each race, one for each step of the upgrade
/// (0 to 6); the emulator sends the engine with the number of the wing, so 1 to 3, and the sound 10 for everybody. The higher one is taken, the server's or that of the step, for his own ship and all others.
/// What the server sent stays beside it: <see cref="SentParts"/>, and the number of the sound in the ship's data. <para>The step is what the hull, the wing and the part of the profession have above their first
/// ones. Their names say it, "S%c%c%d%d" (00621530): the race, the kind, the style, the level. With a part that is not known all stays as it was sent.</para></summary>
public unsafe partial class EnbClientGameObject
{
    private const int Upgrades = 7, NotKnown = -1;

    /// <summary>The assets of the last packet 0xB4 as the server sent them, each beside its chain in <see cref="PartChains0B8"/>.</summary>
    public IReadOnlyList<int> SentParts => _sentParts;
    private readonly List<int> _sentParts = [];

    // The race and the step that the ship's parts say; not known: -1.
    private (int Race, int Step) _upgrade = (NotKnown, NotKnown);
    private bool _loopsAnew;

    /// <summary>The step of the hull upgrade, 0 to 6, or -1.</summary>
    public int UpgradeStep => _upgrade.Step;

    // After the parts or the hull have changed.
    private void FindUpgrade()
    {
        var now = ReadUpgrade();
        if (now == _upgrade) return;
        _upgrade = now;
        _loopsAnew = true;
    }

    private (int, int) ReadUpgrade()
    {
        (int, int) none = (NotKnown, NotKnown);
        if (_objectType != 1 || PartChains0B8 is not { } chains) return none;
        string? hull = RenderObject is EnbRslRenderObjClass states ? states.CurrentState?.GetRenderObj()?.GetName() : RenderObject?.GetName();
        if (!EnbShipPartNames.Read(hull, 'h', out int race, out int level)) return none;
        int step = level - 1;
        for (int which = 1; which <= 2; which++)        // "~01" the profession's part, "~02" the wing
        {
            int at = -1;
            for (int i = 0; i < chains.Count && at < 0; i++)
                if (chains[i].Count == 1 && chains[i][0] == (which == 1 ? "~01" : "~02")) at = i;
            if (at < 0 || !EnbShipPartNames.Read(EnbShipPartNames.Of(_sentParts[at]), which == 1 ? 'p' : 'w', out int its, out level) || its != race) return none;
            step += level - 1;
        }

        return step < Upgrades ? (race, step) : none;
    }

    // The engines hang on the places "~03..." of a part. Those of a player's ship take nothing from what the others may have of polygons.
    private void TakeOutOfBudget(EnbStdVector<string> chain, EnbLegoNode lego)
    {
        if (_objectType == 1 && chain.Count > 0 && chain[chain.Count - 1].StartsWith("~03", StringComparison.OrdinalIgnoreCase) && lego.RenderObject is { } engine) engine.IsOutsideBudget = true;
    }

    // The asset to show for one that was sent: another engine when the step asks for a higher one.
    private int EngineFor(int sent)
    {
        if (_upgrade.Step < 0 || !EnbShipPartNames.Read(EnbShipPartNames.Of(sent), 'e', out int race, out int level) || race != _upgrade.Race || level > _upgrade.Step) return sent;
        return EnbShipPartNames.FindEngine(race, _upgrade.Step + 1) is > 0 and var better ? better : sent;
    }

    // The same for "EngineTrailType": the race times seven and the step (sounds.ini).
    private int TrailFor(int sent)
    {
        if (_upgrade.Step < 0) return sent;
        int first = _upgrade.Race * Upgrades, own = first + _upgrade.Step;
        return sent > own && sent < first + Upgrades ? sent : own;
    }

    /// <summary>Another hull (0x26): the parts stay, and the engines are looked at anew.</summary>
    private void RenewEngines()
    {
        if (PartChains0B8 is not { } chains) return;
        var before = _upgrade;
        FindUpgrade();
        if (before == _upgrade || Client is null || AttachmentController is not EnbLegoNode controller) return;
        for (int i = 0; i < chains.Count; i++)
        {
            int asset = EngineFor(_sentParts[i]);
            if (controller.FindChild(chains[i]) is not { } shown) continue;
            bool same = shown.BaseId == asset;
            shown.Release();
            if (same || EnbLegoFactory.CreateLego(chains[i], 1, asset, Client, 1f) is not { } lego) continue;
            TakeOutOfBudget(chains[i], lego);
            controller.RemoveChild(chains[i])?.Release();
            controller.AddChild(lego);
            lego.Release();
        }
    }
}

/// <summary>The names of the parts of a player's ship, by the numbers of basset.ini.</summary>
internal static class EnbShipPartNames
{
    private static EnbRetailIniDocument? s_from;
    private static readonly int[] s_engines = new int[3 * 9];

    /// <summary>The name of a base asset, or null.</summary>
    public static string? Of(int asset) => EnbBaseAssetRenderObjectFactory.Basset is { } basset && basset.NumberedSection("BASE-", asset) is { } section && basset.TryGetSection(section, out var values)
        && values.TryGetValue("NAME", out string? name) ? name : null;

    /// <summary>"spw23" as 'w': race 2, level 3. An engine has the style 0, the others 1 to 3.</summary>
    public static bool Read(string? name, char kind, out int race, out int level)
    {
        (race, level) = (-1, 0);
        if (name is not { Length: 5 } || (name[0] | 0x20) != 's' || (name[2] | 0x20) != kind || kind == 'e' != (name[3] == '0') || !char.IsAsciiDigit(name[3]) || name[4] is < '1' or > '9') return false;
        race = (name[1] | 0x20) switch { 't' => 0, 'j' => 1, 'p' => 2, _ => -1 };
        level = name[4] - '0';
        return race >= 0;
    }

    /// <summary>The number of an engine, 0: there is none. The file is looked through once.</summary>
    public static int FindEngine(int race, int level)
    {
        if (EnbBaseAssetRenderObjectFactory.Basset is not { } basset) return 0;
        if (!ReferenceEquals(basset, s_from))
        {
            Array.Clear(s_engines);
            foreach (string section in basset.SectionNames)
                if (section.StartsWith("BASE-", StringComparison.Ordinal) && int.TryParse(section.AsSpan(5), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int asset)
                    && Read(Of(asset), 'e', out int its, out int number) && number < 10)
                    s_engines[its * 9 + number - 1] = asset;
            s_from = basset;
        }

        return s_engines[race * 9 + level - 1];
    }
}
