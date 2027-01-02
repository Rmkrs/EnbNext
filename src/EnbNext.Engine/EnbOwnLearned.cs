using System.Globalization;
using EnbNext.Assets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: what the player has learned, of fight, exploration and trade: the levels, how far it is to the next ones, what he owes, and how that is shown: the bars, what stands on them and what is said about them.</summary>
internal sealed unsafe class EnbOwnLearned
{
    private static readonly string[] s_bars = ["COMBAT_BAR", "EXPLORE_BAR", "TRADE_BAR"], s_names = ["Combat", "Exploration", "Trade"];
    internal static readonly EnbRgb[] Colours = [new(.35f, .9f, .9f), new(.45f, .6f, 1), new(.8f, .5f, 1)]; // those of the bars
    private static readonly byte*[] s_levels = [EnbInternedText.Intern("RPGInfo.CombatLevel"u8), EnbInternedText.Intern("RPGInfo.ExploreLevel"u8), EnbInternedText.Intern("RPGInfo.TradeLevel"u8)];
    private static readonly byte*[] s_parts = [EnbInternedText.Intern("RPGInfo.CombatExp"u8), EnbInternedText.Intern("RPGInfo.ExploreExp"u8), EnbInternedText.Intern("RPGInfo.TradeExp"u8)];

    public readonly int[] Levels = new int[3];
    private readonly float[] _values = new float[3];
    private int _debt;

    /// <summary>Once a frame: true when something is another number.</summary>
    public bool Read(EnbAuxDataObject* tree)
    {
        bool changed = EnbOwnHud.Keep(ref _debt, Find<int>(tree, EnbAuxDataNames.XPDebt));
        for (int i = 0; i < 3; i++)
        {
            float value = Find<float>(tree, s_parts[i]);
            changed |= EnbOwnHud.Keep(ref Levels[i], Find<int>(tree, s_levels[i])) | EnbOwnHud.Keep(ref _values[i], float.IsFinite(value) ? Math.Clamp(value, 0, 1) : 0);
        }
        return changed;
    }

    private static T Find<T>(EnbAuxDataObject* tree, byte* name) where T : unmanaged
    {
        if (tree == null) return default;
        EnbAuxDataName key = default;
        key.Construct(name);
        var found = EnbAuxDataTrees.FindValidValue<T>(tree, &key);
        return found == null ? default : found->Value;
    }

    /// <summary>One of the bars, so full; false when the installation has none.</summary>
    public bool Put(EnbOwnWindow window, int i, EnbUiRect bar)
    {
        if (window.Desk.Models["tsi14a", s_bars[i]] is not { } art) return false;
        window.Model(art, bar).Filled = _values[i];
        return true;
    }

    private readonly char[] _text = new char[48];

    // What was earned and what is needed, the percentage, or both. Letters never get smaller: on a bar too short for it the numbers are short ones (12.3k, 4.56M), then without the percentage, and at last it is that alone. The tooltip has all of it.
    public ReadOnlySpan<char> OnTheBar(EnbOwnWindow window, int i, double room, double size, bool showsPercent, bool showsValues)
    {
        if (showsValues && EnbNet7Progression.Step(Levels[i], _values[i]) is { } step)
            for (int way = 0; way < 3; way++)
            {
                bool isShort = way > 0, percent = showsPercent && way < 2;
                int length = 0;
                Write(step.Earned, ref length, " / ", isShort);
                Write(step.Required, ref length, percent ? " (" : "", isShort);
                if (percent) Write((int)Math.Floor(_values[i] * 100), ref length, "%)");
                if (window.Measure(_text.AsSpan(0, length), size) + size / 9 <= room) return _text.AsSpan(0, length);
            }

        int alone = 0;
        Write((int)Math.Floor(_values[i] * 100), ref alone, "%");
        return _text.AsSpan(0, alone);
    }

    // A short number is cut, not rounded, so that what was earned never looks like more than it is.
    private void Write(int value, ref int length, string behind, bool isShort = false)
    {
        int digits;
        if (isShort && value >= 10_000)
        {
            bool millions = value >= 1_000_000;
            double unit = millions ? 1e6 : 1e3, parts = millions ? value < 10_000_000 ? 100 : 10 : value < 100_000 ? 10 : 1;
            (Math.Floor(value / unit * parts) / parts).TryFormat(_text.AsSpan(length), out digits, "0.##", CultureInfo.InvariantCulture);
            _text[length + digits++] = millions ? 'M' : 'k';
        }
        else value.TryFormat(_text.AsSpan(length), out digits, "N0", CultureInfo.InvariantCulture);
        length += digits;
        behind.CopyTo(_text.AsSpan(length));
        length += behind.Length;
    }

    private string? _said;
    private (int Kind, int Level, float Value, int Debt) _saidOf;

    /// <summary>What is said about a bar.</summary>
    public string Tip(int index)
    {
        var of = (index, Levels[index], _values[index], _debt);
        if (_said is not null && _saidOf == of) return _said;
        _saidOf = of;
        int level = Levels[index];
        float value = _values[index];
        string text = $"{s_names[index]} level {level}\n";
        // The server says the part alone; how much a level needs is known (EnbNet7Progression).
        text += EnbNet7Progression.Step(level, value) is { } step
            ? $"{Number(step.Earned)} / {Number(step.Required)} XP ({Math.Floor(value * 100)}%)\n{Number(step.Required - step.Earned)} XP to level {level + 1}" : $"{value * 100:0}% to the next level";
        return _said = _debt > 0 ? text + "\n" + EnbModernMeasures.DebtLine(_debt) : text;
    }

    private static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);
}

/// <summary>Not in the original client: the face of a person the client knows, in a window: he breathes and looks round.</summary>
internal sealed class EnbOwnFace
{
    private EnbAvatarPip? _pip;
    private uint _id;

    public EnbClientAvatarObject? Person => _pip?.Person2C;
    /// <summary>It follows somebody.</summary>
    internal bool IsUsed => _pip?.Client00 is not null;

    /// <summary>Once a frame, the person of that id; false when the client has none.</summary>
    public bool Read(IEnbInterfaceClient? client, uint id)
    {
        if (client is null) return false;
        if (_pip is null || _pip.Client00 != client || _id != id)
        {
            _pip ??= new EnbAvatarPip();
            _pip.InitAlone(client, true);
            _id = id;
        }
        // The one who is shown is not the client's any more: he has other looks, or the sector is another one.
        if (_pip.Person2C is { } shown && !client.HasAvatar(id, shown)) _pip.Leave();
        _pip.Show(null, id, null);
        return _pip.Person2C is not null;
    }

    public void Leave()
    {
        if (_pip is { Client00: not null }) _pip.Clear();
    }

    public void Put(EnbOwnWindow window, EnbUiRect r)
    {
        if (_pip is { Person2C: not null, Scene0C: { } scene, Camera08: { } camera }) window.SceneView(scene, camera, r, _pip.Polygons);
    }

    public void Release()
    {
        _pip?.Release();
        _pip = null;
    }
}
