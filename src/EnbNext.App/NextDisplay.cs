using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.Rendering;

namespace EnbNext.App;

/// <summary>What <see cref="NextDisplay"/> asks of the card, the textures and the picture of the host; EnbHostProgram gives those of the program.</summary>
internal sealed record NextDisplayParts(Func<(string? Key, string Name)[]> Cards, Func<string?, bool> OnNextStart, Func<string?, string?> ChooseCard, Func<string?[]> Packs, Func<string?> Pack, Action<string?> SelectPack, Action<EnbEnhancedGraphicsOptions> Show, Action<string> Say);

/// <summary>Not in the original client: the window, the card, the textures and the better graphics of the host, for the pages Graphics and Advanced Graphics. All choices are those of startup.json (<see cref="EnbHostWindow"/>), where they are on trial until "Ok". Another card or
/// other textures are taken between two turns (<see cref="Step"/>): a click comes in the middle of one.</summary>
internal sealed class NextDisplay(EnbHostWindow window, IEnbDisplayWindow display, NextDisplayParts parts, Func<string> character) : IEnbNextDisplay
{
    private static readonly double?[] s_scales = [null, 1, 1.25, 1.5, 1.75, 2];
    private EnbStartupPreferences? _seen;
    private EnbDisplayChoice? _size;
    private double? _scaleBefore;
    private string? _packBefore;
    private bool _another = true, _listens;
    private (bool Is, string? Key) _card, _pack;

    private EnbStartupPreferences Now => window.Preferences;

    // As both clients write it: a name, null for the files beside the folders, "" for none.
    private static string? PackOf(EnbStartupPreferences choices) => choices.TexturePack ?? (choices.TextureOverrides ? null : "");

    public void Begin()
    {
        if (!_listens) window.ChoicesChanged += () => _another = true;
        _listens = true;
        window.Begin();
        (Fault, _scaleBefore, _packBefore) = (null, Now.UiScale, Textures);
    }

    public void Commit()
    {
        window.Commit();
        if (Now.UiScale != _scaleBefore) parts.Say("UI scale applied: " + EnbDisplayWords.Of(Now.UiScale, SystemScale) + ".");
        if (Textures != _packBefore) parts.Say("Texture pack applied: " + EnbDisplayWords.OfPack(Textures) + ".");
    }

    public void Cancel()
    {
        var before = Now;
        window.Cancel();
        if (PackOf(before) != PackOf(Now)) _pack = (true, PackOf(Now));
        if (before.GraphicsAdapter != Now.GraphicsAdapter) _card = (true, Now.GraphicsAdapter);
        if (before.EnhancedGraphics != Now.EnhancedGraphics) parts.Show(Enhanced);
    }

    /// <summary>Before each turn.</summary>
    public void Step()
    {
        if (_pack.Is)
        {
            string? pack = _pack.Key;
            _pack = default;
            if (parts.Pack() != pack) parts.SelectPack(pack);
        }

        if (!_card.Is) return;
        string? card = _card.Key;
        _card = default;
        TakeCard(card);
    }

    // By itself: what is taken along is made at the start of a method, and Step comes with each turn.
    private void TakeCard(string? card)
    {
        Fault = parts.ChooseCard(card);
        if (Fault is null) window.Change(p => p with { GraphicsAdapter = card });
    }

    public bool CanChoose => window.CanChoose;
    public bool IsOwn { get => window.IsOwn; set => window.SelectOwn(value); }
    public string Character => character();

    // Asked in each frame: the screen is asked only when something is another.
    public EnbDisplayChoice Size
    {
        get
        {
            if (!_another && ReferenceEquals(_seen, Now) && _size is { } known) return known;
            (_another, _seen) = (false, Now);
            return _size = window.Current();
        }
        set => window.Apply(value);
    }

    public IReadOnlyList<EnbDisplayChoice> Sizes => window.Choices();

    public double? UiScale
    {
        get => Now.UiScale;
        set => Fault = window.SetUiScale(value) ? null : "UI scale does not fit this window.";
    }

    public double SystemScale => display.Screen.Scale;
    public IReadOnlyList<double?> UiScales => [.. s_scales.Where(s => s is not { } scale || display.PixelWidth / scale >= 640 && display.PixelHeight / scale >= 480)];

    /// <summary>What is on, or will be with the next turn: the pack of the choices may not be there, and who never chose one has "the files beside the folders", of which there are often none.</summary>
    public string? Textures
    {
        get => _pack.Is ? _pack.Key : parts.Pack();
        set
        {
            window.Change(p => p with { TexturePack = value, TextureOverrides = value != "" });
            _pack = (true, value);
        }
    }

    public IReadOnlyList<string?> TexturePacks => parts.Packs();

    public string? Card { get => _card.Is ? _card.Key : Now.GraphicsAdapter; set => (_card, Fault) = ((true, value), null); }
    public IReadOnlyList<(string? Key, string Name)> Cards => parts.Cards();
    public bool IsCardAtRestart => parts.OnNextStart(Card);
    public string? Fault { get; private set; }

    public EnbEnhancedGraphicsOptions Enhanced
    {
        get => Now.EnhancedGraphics ?? EnbEnhancedGraphicsOptions.Default;
        set
        {
            window.Change(p => p with { EnhancedGraphics = value });
            parts.Show(value);
        }
    }

    public (bool On, int PerSecond) Foreground { get => (Now.FpsCap, Now.GameplayFps); set => window.Change(p => p with { FpsCap = value.On, GameplayFps = value.PerSecond }); }
    public (bool On, int PerSecond) Background { get => (Now.BackgroundFpsCap, Now.BackgroundGameplayFps); set => window.Change(p => p with { BackgroundFpsCap = value.On, BackgroundGameplayFps = value.PerSecond }); }
}
