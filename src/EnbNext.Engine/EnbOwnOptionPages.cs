using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: what stands behind the window of the options in the Modern UI on the ported client (<see cref="EnbOwnOptions"/>). It is there while the client's own menu of the options is, which stays open behind it and is not seen: with that it comes and goes, and with its way out the options go into their file. Each
/// category works on what the client's page of it works on: the player's options, the keys, Next's options (<see cref="EnbNextOptions"/>), the window and the card (<see cref="IEnbNextDisplay"/>), so nothing has two owners. One category is open at a time, and what stands there is seen at once where that can be; another category and OK
/// keep it, Cancel gives back what was. The first row of some says whether its section is one set for all his characters or each character's own (<see cref="IEnbOwnScopes"/>); that holds at once, also with Cancel.</summary> <param name="isModern">The player has the Modern UI. When he switches it off in this window, the window stays until he has
/// said OK or Cancel.</param> <param name="scopes">Which sections are one set for all his characters.</param> <param name="openLogs">Shows him the folder of the chat's logs.</param>
internal sealed unsafe class EnbOwnOptionPages(EnbSClient client, Func<bool> isModern, Action<string>? sound, Action openLogs, IEnbOwnScopes scopes) : IEnbOwnOptions
{
    /// <summary>The button of the credits in the client's menu.</summary>
    private const int CreditsId = 7;
    private const string MenuFile = "fa_opt01a.ini", Click = "fontclick.wav", Turn = "Roll_Select02b.wav", Notch = "slider_bar_1.wav";

    private (string Key, string Label)[]? _categories;
    private Page? _page;
    private List<EnbModernOptionRow> _rows = [];
    private bool _stale;
    private bool? _isForAll;
    private static readonly string[] s_whose = ["Each character", "All characters"];

    // The section that the options of this category belong to.
    private (string Section, string Id, string Label)? Whose => Category switch
    {
        "camera" or "interface" or "chatcolors" => (IEnbOwnScopes.Game, "scope/game", "Game options for"),
        "navigation" => (IEnbOwnScopes.Navigation, "scope/navigation", "Navigation and UI layout for"),
        "modern" => (IEnbOwnScopes.Chat, "scope/chat", "Chat tabs for"),
        _ => null,
    };

    private EnbOptionsMenuWindow? Menu => (client.ChatPanel as EnbChatPanel)?.Page104 is EnbOptionsMenuWindow { Open7C: true } menu ? menu : null;

    public bool IsOpen => _page is not null;
    public nuint Over => _page is null ? 0 : Menu?.Key ?? 0;
    public string Category { get; private set; } = "";
    public string Title => EnbOwnWords.Attached(MenuFile, "help text", "Game Options");
    public string? Error => _page?.Error;
    public (string Text, bool Notice)? Question => _page?.Question;

    public IReadOnlyList<(string Key, string Label)> Categories => _categories ??=
    [
        .. client.AskSetup is null ? Array.Empty<(string, string)>() : [("setup", EnbNextQuickSetup.Title)],
        ("camera", Word("bttn00", "Camera")), ("controls", Word("bttn01", "Control")), ("interface", Word("bttn02", "Interface")), ("graphics", Word("bttn03", "Graphics")), ("advanced", "Advanced Graphics"), ("sound", Word("bttn04", "Sound")), ("chatcolors", "Chat Colors"),
        ("social", "Social"), ("navigation", "Navigation"), ("quality", "Quality of Life"), ("modern", "Modern UI"), ("labels", "Object Labels"), ("credits", Word("bttn05", "Credits")),
    ];

    private static string Word(string bone, string other) => EnbOwnWords.Attached(MenuFile, bone, other);

    public IReadOnlyList<EnbModernOptionRow> Rows
    {
        get
        {
            if (_page is not { } page) return [];
            var whose = Whose;
            bool? all = whose is { } asked ? scopes.IsForAll(asked.Section) : null; // another client of his may say so too
            if (!page.HasChanged() && !_stale && all == _isForAll) return _rows;
            (_stale, _isForAll, _rows) = (false, all, []);
            if (all is { } now) _rows.Add(new(whose!.Value.Id, EnbModernOptionKind.Choice, whose.Value.Label, Value: now ? 1 : 0, ValueText: s_whose[now ? 1 : 0], Choices: s_whose));
            page.List(_rows);
            for (int i = 0; i < _rows.Count; i++) _rows[i] = EnbOptionAbouts.With(_rows[i]);
            return _rows;
        }
    }

    /// <summary>Once a frame, before the window.</summary>
    public void Step()
    {
        var menu = Menu;
        if (_page is not null && menu is null) End(false); // another page of the client's came, or its chat went
        if (_page is not null || menu is null || !isModern()) return;
        Begin("camera");
        sound?.Invoke("SR_scifielectronic40.wav");
    }

    /// <summary>The session ends; its client is still whole.</summary>
    public void Leave() => End(false);

    private void Begin(string category)
    {
        Category = category;
        _stale = true;
        _page = category switch
        {
            "camera" => new Camera(client),
            "interface" => new Interface(client),
            "sound" => new Sounds(client),
            "graphics" => new Graphics(client),
            "advanced" => new Advanced(client),
            "chatcolors" => new ChatColours(client),
            "controls" => new Controls(client),
            "social" => new Nexts(client, EnbOptionNextWindow.Social),
            "navigation" => new Nexts(client, EnbOptionNextWindow.Navigation),
            "quality" => new Nexts(client, EnbOptionNextWindow.Quality),
            "modern" => new Nexts(client, EnbOptionNextWindow.Modern) { OpenLogs = openLogs },
            _ => new Nexts(client, EnbOptionNextWindow.Labels),
        };
    }

    private void End(bool keeps)
    {
        if (_page is not { } page) return;
        (_page, Category) = (null, "");
        if (keeps) page.Keep();
        else page.Drop();
    }

    public void Select(string category)
    {
        if (_page is null || category == Category) return;
        End(true);
        if (category == "credits")
        {
            Menu?.OnAction(CreditsId); // it closes, and the page of the browser comes
            return;
        }

        if (category == "setup")
        {
            Menu?.OnAction(EnbOptionsMenuWindow.FirstOwn + EnbOptionsMenuWindow.Setup); // likewise, and the question
            return;
        }

        Begin(category);
        sound?.Invoke(Turn);
    }

    public void Ok() => Close(true);
    public void Cancel() => Close(false);

    private void Close(bool keeps)
    {
        var menu = Menu;
        End(keeps);
        menu?.OnAction(EnbOptionPage.ExitId);
    }

    private void Do(string? file)
    {
        _stale = true;
        if (file is not null) sound?.Invoke(file);
    }

    public void Toggle(string row) => Do(_page?.Toggle(row) == true ? Click : null);
    public void Slide(string row, int value) => Do(_page?.Slide(row, value) == true ? Notch : null);
    public void Choose(string row, int choice)
    {
        if (_page is null || Whose is not { } whose || row != whose.Id) Do(_page?.Choose(row, choice));
        else if (choice is 0 or 1)
        {
            scopes.SetForAll(whose.Section, choice == 1);
            Do(Click);
        }
    }

    public void Press(string button) => Do(_page?.Press(button));

    public void Paint(string row, EnbRgb colour)
    {
        _page?.Paint(row, colour);
        _stale = true;
    }

    public void WaitForKey(string row, int slot)
    {
        if (_page is Controls controls && controls.WaitFor(row, slot)) Do(Turn);
    }

    public void Answer(bool yes)
    {
        if (_page is Controls controls && controls.Answer(yes)) Do(Turn);
    }

    public bool Take(in EnbInputEvent e)
    {
        if (_page is not Controls controls) return false;
        if (controls.Question is not null)
        {
            if ((e.Flags & 0x1000) == 0 && e.Key is 0x0D or 0x1B) Answer(e.Key == 0x0D);
            return true;
        }

        if (!controls.Take(in e)) return false;
        _stale = true;
        return true;
    }

    private static string Number(int value, string unit = "") => value.ToString(CultureInfo.InvariantCulture) + unit;
    private static int IdOf(string row) => int.Parse(row.AsSpan(row.LastIndexOf('/') + 1), NumberStyles.None, CultureInfo.InvariantCulture);

    // ---- a category

    private abstract class Page
    {
        public virtual string? Error => null;
        public virtual (string Text, bool Notice)? Question => null;
        /// <summary>Something its rows show is another one, though nobody did anything here.</summary>
        public virtual bool HasChanged() => false;
        public abstract void List(List<EnbModernOptionRow> rows);
        /// <summary>True: it did something.</summary>
        public virtual bool Toggle(string row) => false;
        public virtual bool Slide(string row, int value) => false;
        /// <summary>The sound of it; null: it did nothing.</summary>
        public virtual string? Choose(string row, int choice) => null;
        public virtual string? Press(string button) => null;
        public virtual void Paint(string row, EnbRgb colour) { }
        public abstract void Keep();
        public abstract void Drop();
    }

    // Options of retail's by their names: how they were, and how they stand here.
    private sealed class Values
    {
        private readonly EnbOptionsManager? _options;
        private readonly byte[][] _numbers, _switches;
        private readonly float[] _numbersBefore, _own, _defaults;
        private readonly byte[] _switchesBefore;
        public readonly float[] Number;
        public readonly bool[] On;

        /// <summary>The steps of a slider of retail's.</summary>
        private const int Steps = 100;

        /// <param name="usual">With the first switch on the numbers without a choice are used, so they are shown; those in his file are of the day it was written.</param>
        public Values(EnbSClient client, string[] numbers, string[] switches, bool usual = false)
        {
            _options = client.Options;
            (_numbers, _switches) = (Array.ConvertAll(numbers, Encoding.ASCII.GetBytes), Array.ConvertAll(switches, Encoding.ASCII.GetBytes));
            _numbersBefore = new float[numbers.Length];
            _switchesBefore = new byte[switches.Length];
            for (int i = 0; i < numbers.Length; i++) if (_options is not null && _options.FindFloat(_numbers[i]) is var its && its != null) _numbersBefore[i] = its->Value;
            for (int i = 0; i < switches.Length; i++) if (_options is not null && _options.FindBoolean(_switches[i]) is var its && its != null) _switchesBefore[i] = its->Value;
            Number = Array.ConvertAll(_numbersBefore, static value => Math.Clamp(value, 0f, Steps - 1)); // as the client's slider takes it
            On = Array.ConvertAll(_switchesBefore, static value => value != 0);
            _defaults = Array.ConvertAll(_numbers, name => _options is not null && _options.FindFloat(name) is var its && its != null ? Math.Clamp(its->Default, 0f, Steps - 1) : 0f);
            if (usual && On[0]) _defaults.CopyTo(Number, 0);
            _own = [.. Number];
        }

        /// <summary>True: the numbers are those without a choice; false: those of before.</summary>
        public void ShowDefaults(bool on)
        {
            if (on) Number.CopyTo(_own, 0);
            (on ? _defaults : _own).CopyTo(Number, 0);
        }

        public void Write() => Write(Number, Array.ConvertAll(On, static on => on ? (byte)1 : (byte)0));
        public void Restore() => Write(_numbersBefore, _switchesBefore);

        private void Write(float[] numbers, byte[] switches)
        {
            if (_options is null) return;
            for (int i = 0; i < numbers.Length; i++) if (_options.FindFloat(_numbers[i]) is var its && its != null) its->Value = numbers[i];
            for (int i = 0; i < switches.Length; i++) if (_options.FindBoolean(_switches[i]) is var its && its != null) its->Value = switches[i];
        }

        /// <summary>ClientOptionsSaveToIni.</summary>
        public void Save()
        {
            Write();
            if (_options is not null && EnbIniClass.WritingFiles is { } files) _options.Save(EnbGameFiles.Factory, files);
        }

        public EnbModernOptionRow Slider(string id, int i, string label, bool enabled = true)
        {
            int value = (int)Math.Round(Number[i]);
            return new(id + EnbOwnOptionPages.Number(i), EnbModernOptionKind.Slider, label, Enabled: enabled, Value: value, Steps: Steps, ValueText: EnbOwnOptionPages.Number(value));
        }

        public bool Slide(int i, int value)
        {
            if ((int)Math.Round(Number[i]) == value) return false;
            Number[i] = value;
            return true;
        }
    }

    private sealed class Camera(EnbSClient client) : Page
    {
        private static readonly string[] s_names = ["Always Keep Ship in View", "Warping Camera", "Looting Camera", "Gating Camera", "Landing Camera", "Docking Camera", "Bridge Camera"];
        private static readonly Line[] s_turn = [new("camera/turn", EnbOptionNextWindow.TurnSpeed)];
        private readonly Nexts _turn = new(client, s_turn);
        private readonly Values _values = new(client, [], ["Camera_Ship", "Camera_Warp", "Camera_Loot", "Camera_Gate", "Camera_Land", "Camera_Dock", "Camera_Bridge"]);

        public override void List(List<EnbModernOptionRow> rows)
        {
            for (int i = 0; i < s_names.Length; i++) rows.Add(new("camera/" + Number(i), EnbModernOptionKind.Check, EnbOwnWords.Attached("fa_opt03a-camera.ini", "text0" + Number(i), s_names[i]), On: _values.On[i]));
            _turn.List(rows);
        }

        public override bool Toggle(string row)
        {
            _values.On[IdOf(row)] ^= true;
            return true;
        }

        public override bool Slide(string row, int value) => _turn.Slide(row, value);

        public override void Keep()
        {
            _values.Save();
            _turn.Keep();
        }

        public override void Drop() => _turn.Drop(); // of the others nothing was seen yet
    }

    private sealed class Interface(EnbSClient client) : Page
    {
        private readonly Values _values = new(client, ["Interface_Tooltip_Delay"], []);
        public override void List(List<EnbModernOptionRow> rows) => rows.Add(_values.Slider("interface/", 0, EnbOwnWords.Attached("fa_opt04a-interface.ini", "text01", "Tool Tip Delay")));
        public override bool Slide(string row, int value) => _values.Slide(0, value);
        public override void Keep() => _values.Save();
        public override void Drop() { }
    }

    private sealed class Sounds(EnbSClient client) : Page
    {
        private const string File = "fa_opt04a-sound.ini";
        private static readonly Line[] s_mute = [new("sound/mute", EnbOptionNextWindow.Q("Mute audio in background", 0, static q => q.MuteBackgroundAudio, static q => q with { MuteBackgroundAudio = !q.MuteBackgroundAudio }))];
        private readonly Values _values = new(client, ["Sound_Music", "Sound_SFX", "Sound_Dialog"], ["Doppler_Enabled"]);
        private readonly Nexts _mute = new(client, s_mute);

        public override void List(List<EnbModernOptionRow> rows)
        {
            rows.Add(_values.Slider("sound/", 0, EnbOwnWords.Attached(File, "text01", "Music Volume")));
            rows.Add(_values.Slider("sound/", 1, EnbOwnWords.Attached(File, "text02", "Sound Effects")));
            rows.Add(_values.Slider("sound/", 2, EnbOwnWords.Attached(File, "text03", "Dialog Volume")));
            rows.Add(new("sound/doppler", EnbModernOptionKind.Check, EnbOwnWords.Attached(File, "text00", "Doppler Enabled"), On: _values.On[0]));
            _mute.List(rows);
        }

        public override bool Toggle(string row)
        {
            if (row != "sound/doppler") return _mute.Toggle(row);
            _values.On[0] ^= true;
            _values.Write();
            return true;
        }

        public override bool Slide(string row, int value)
        {
            if (!_values.Slide(IdOf(row), value)) return false;
            _values.Write();
            return true;
        }

        public override void Keep()
        {
            _values.Save();
            _mute.Keep();
        }

        public override void Drop()
        {
            _values.Restore();
            _mute.Drop();
        }
    }

    // ---- the graphics

    /// <summary>Both pages of the graphics: what they ask of the host is seen at once, and kept or given back with the page.</summary>
    private abstract class Screen : Page
    {
        protected readonly IEnbNextDisplay? Display;
        private (EnbDisplayChoice Size, bool IsOwn, string Character, string? Card, bool AtRestart, string? Fault) _seen;

        protected Screen(EnbSClient client)
        {
            Display = client.OwnDisplay;
            Display?.Begin();
        }

        public override string? Error => Display?.Fault;

        // The player may drag the window to another screen, or take its edge, meanwhile; and another card is taken between two frames.
        public override bool HasChanged()
        {
            if (Display is not { } display) return false;
            var now = (display.Size, display.IsOwn, display.Character, display.Card, display.IsCardAtRestart, display.Fault);
            if (now == _seen) return false;
            _seen = now;
            return true;
        }

        public override void Keep() => Display?.Commit();
        public override void Drop() => Display?.Cancel();

        /// <param name="without">Which one is shown when that of now is none of them; -1: none.</param>
        protected static EnbModernOptionRow Choice<T>(string id, string label, IReadOnlyList<T> all, Func<T, string> says, T now, int without)
        {
            int at = without;
            for (int i = all.Count - 1; i >= 0; i--) if (EqualityComparer<T>.Default.Equals(all[i], now)) at = i;
            return new(id, EnbModernOptionKind.Choice, label, Value: at, ValueText: at >= 0 && at < all.Count ? says(all[at]) : says(now), Choices: [.. all.Select(says)]);
        }
    }

    private sealed class Graphics(EnbSClient client) : Screen(client)
    {
        private const string File = "fa_opt04a-graphics.ini";
        private static readonly string[] s_names = ["Gamma Control", "Land Poly Budget", "Land Detail Level", "Space Poly Budget", "Texture Size"];
        private readonly IEnbInterfaceClient _client = client;
        private readonly Values _values = new(client, ["Graphics_Gamma", "Graphics_Land_Poly", "Graphics_Land_Detail", "Graphics_Space_Poly", "Graphics_Texture_Size"], ["Graphics_Default"], true);

        public override void List(List<EnbModernOptionRow> rows)
        {
            rows.Add(new("graphics/recommended", EnbModernOptionKind.Check, EnbOwnWords.Attached(File, "text00", "Use recommended values"), On: _values.On[0]));
            for (int i = 0; i < s_names.Length; i++) rows.Add(_values.Slider("graphics/", i, EnbOwnWords.Attached(File, "text0" + Number(i + 1), s_names[i]), !_values.On[0]));
            if (Display is not { } display) return;
            rows.Add(Choice("graphics/size", EnbOwnWords.Attached(File, "resolution", "Resolution"), display.Sizes, static size => size.Label, display.Size, 0));
            string character = display.Character.Length > 0 ? display.Character : "Character";
            rows.Add(new("graphics/whose", EnbModernOptionKind.Choice, "Display settings for", Value: display.IsOwn ? 1 : 0, ValueText: display.IsOwn ? character : "System", Choices: ["System", character]));
            if (display.Cards.Count <= 2) return; // the system's choice, and the one there is
            var card = Choice("graphics/card", "Graphics card", display.Cards, static its => its.Name, display.Cards.FirstOrDefault(c => c.Key == display.Card), 0);
            rows.Add(display.IsCardAtRestart ? card with { ValueText = card.ValueText + " (after restart)" } : card);
        }

        private void Show()
        {
            _values.Write();
            _client.TakeGraphicsOptions();
        }

        public override bool Toggle(string row)
        {
            _values.On[0] ^= true;
            _values.ShowDefaults(_values.On[0]);
            Show();
            return true;
        }

        public override bool Slide(string row, int value)
        {
            if (!_values.Slide(IdOf(row), value)) return false;
            Show();
            return true;
        }

        public override string? Choose(string row, int choice)
        {
            if (Display is not { } display) return null;
            switch (row)
            {
                case "graphics/size": display.Size = display.Sizes[choice]; break;
                case "graphics/card": display.Card = display.Cards[choice].Key; break;
                default:
                    if (display.CanChoose) display.IsOwn = choice == 1;
                    break;
            }

            return Click;
        }

        public override void Keep()
        {
            _values.Save();
            base.Keep();
        }

        public override void Drop()
        {
            _values.Restore();
            _client.TakeGraphicsOptions();
            base.Drop();
        }
    }

    private sealed class Advanced(EnbSClient client) : Screen(client)
    {
        private static readonly string[] s_names = ["Enhanced Graphics", "Bloom", "HDR & Tone Mapping", "Supersampling (200%)", "Anisotropic Filtering (16x)"];

        public override void List(List<EnbModernOptionRow> rows)
        {
            if (Display is not { } display) return;
            var better = display.Enhanced;
            for (int i = 0; i < s_names.Length; i++)
            {
                rows.Add(new("advanced/" + Number(i), EnbModernOptionKind.Check, s_names[i], i == 0 ? 0 : 1, i == 0 || better.Enabled, i switch { 0 => better.Enabled, 1 => better.Bloom, 2 => better.Hdr, 3 => better.Supersampling, _ => better.AnisotropicFiltering }));
                int strength = EnbOptionDisplayWindow.StrengthOf(better);
                if (i == 1) rows.Add(new("advanced/strength", EnbModernOptionKind.Slider, "Bloom strength", 2, better.Enabled && better.Bloom, Value: strength, Steps: EnbOptionDisplayWindow.Strengths, ValueText: Number(strength * EnbOptionDisplayWindow.StrengthStep) + "%"));
            }

            var (capped, most) = display.Foreground;
            int rate = EnbOptionDisplayWindow.RateOf(most);
            rows.Add(new("advanced/capped", EnbModernOptionKind.Check, capped ? "Frame rate cap" : "Frame rate cap: " + EnbOptionDisplayWindow.NoLimit, On: capped));
            rows.Add(new("advanced/cap", EnbModernOptionKind.Slider, "Frames per second", 1, capped, Value: rate, Steps: EnbOptionDisplayWindow.Rates.Length, ValueText: Number(EnbOptionDisplayWindow.Rates[rate])));
            var (limited, perSecond) = display.Background;
            int cap = EnbOptionDisplayWindow.CapOf(perSecond);
            rows.Add(new("advanced/limited", EnbModernOptionKind.Check, "Background frame rate cap", On: limited));
            rows.Add(new("advanced/limit", EnbModernOptionKind.Slider, "Frames per second", 1, limited, Value: cap, Steps: EnbOptionDisplayWindow.Caps.Length, ValueText: Number(EnbOptionDisplayWindow.Caps[cap])));
            rows.Add(Choice("advanced/scale", "UI Scale", display.UiScales, EnbDisplayWords.Of, display.UiScale, -1));
            rows.Add(Choice("advanced/textures", "Textures", display.TexturePacks, EnbDisplayWords.OfPack, display.Textures, -1));
        }

        public override bool Toggle(string row)
        {
            if (Display is not { } display) return false;
            var its = display.Enhanced;
            if (row == "advanced/capped") display.Foreground = (!display.Foreground.On, EnbOptionDisplayWindow.Rates[EnbOptionDisplayWindow.RateOf(display.Foreground.PerSecond)]);
            else if (row == "advanced/limited") display.Background = (!display.Background.On, EnbOptionDisplayWindow.Caps[EnbOptionDisplayWindow.CapOf(display.Background.PerSecond)]);
            else
                display.Enhanced = IdOf(row) switch
                {
                    0 => its with { Enabled = !its.Enabled }, 1 => its with { Bloom = !its.Bloom }, 2 => its with { Hdr = !its.Hdr }, 3 => its with { Supersampling = !its.Supersampling }, _ => its with { AnisotropicFiltering = !its.AnisotropicFiltering },
                };
            return true;
        }

        public override bool Slide(string row, int value)
        {
            if (Display is not { } display) return false;
            if (row == "advanced/cap")
            {
                if (value == EnbOptionDisplayWindow.RateOf(display.Foreground.PerSecond)) return false;
                display.Foreground = (display.Foreground.On, EnbOptionDisplayWindow.Rates[value]);
                return true;
            }

            if (row == "advanced/strength")
            {
                if (value == EnbOptionDisplayWindow.StrengthOf(display.Enhanced)) return false;
                display.Enhanced = display.Enhanced with { BloomStrength = value * EnbOptionDisplayWindow.StrengthStep };
                return true;
            }

            if (value == EnbOptionDisplayWindow.CapOf(display.Background.PerSecond)) return false;
            display.Background = (display.Background.On, EnbOptionDisplayWindow.Caps[value]);
            return true;
        }

        public override string? Choose(string row, int choice)
        {
            if (Display is not { } display) return null;
            if (row == "advanced/scale") display.UiScale = display.UiScales[choice];
            else display.Textures = display.TexturePacks[choice];
            return Click;
        }
    }

    // ---- the colors of the chat

    /// <summary>The kinds of lines that /setcolor knows, each in its color. What is chosen is the client's color at once, and goes into the options when it is kept. A color that something else changes meanwhile (/setcolor, /resetcolor, another client) is shown, and is the one that Cancel leaves.</summary>
    private sealed class ChatColours(EnbSClient client) : Page
    {
        private const string Id = "chatcolors/", All = "chatcolors/default";

        // By how much a player reads of them: who he plays with, the channels, what is said in character and not, what the game says.
        private static readonly (int Kind, string Name)[] s_kinds =
        [
            (8, "Guild"), (4, "Group"), (3, "Tell & Reply"), (7, "Local"), (2, "Broadcast"), (12, "Market"), (9, "General Channel"), (11, "New Players"), (13, "Private Channel"), (14, "Race Channel"), (15, "Class Channel"), (10, "OOC Channel"),
            (0, "Say (in character)"), (1, "Out of character"), (20, "Combat"), (5, "NPC"), (6, "Tip"), (21, "Warning"), (19, "System Error"), (17, "Say (in character) error"), (18, "Out of character error"), (16, "Echo"),
        ];

        private readonly Vector3[] _before = [.. client.ChatColours13CC], _here = [.. client.ChatColours13CC];

        public override bool HasChanged()
        {
            bool changed = false;
            for (int i = 0; i < _here.Length; i++)
            {
                if (_here[i] == client.ChatColours13CC[i]) continue;
                _before[i] = _here[i] = client.ChatColours13CC[i];
                changed = true;
            }

            return changed;
        }

        private static bool IsFirst(int kind, Vector3 colour) => Vector3.DistanceSquared(colour, EnbSClient.FirstChatColours[kind]) < 1e-9f; // the file has six digits

        public override void List(List<EnbModernOptionRow> rows)
        {
            bool any = false;
            for (int i = 0; i < _here.Length; i++) any |= !IsFirst(i, _here[i]);
            rows.Add(new(All, EnbModernOptionKind.Button, "Default for all", Enabled: any, ValueText: "Restore the default color of every kind of line."));
            foreach (var (kind, name) in s_kinds)
                rows.Add(new(Id + Number(kind), EnbModernOptionKind.Colour, name, SideId: All + "/" + Number(kind), SideLabel: "Default", SideEnabled: !IsFirst(kind, _here[kind]), Colour: new(_here[kind].X, _here[kind].Y, _here[kind].Z)));
        }

        private void Take(int kind, Vector3 colour) => client.ChatColours13CC[kind] = _here[kind] = colour;

        public override void Paint(string row, EnbRgb colour) => Take(IdOf(row), new(colour.R, colour.G, colour.B));

        public override bool Toggle(string row)
        {
            int kind = IdOf(row);
            Take(kind, EnbSClient.FirstChatColours[kind]);
            return true;
        }

        public override string? Press(string button)
        {
            for (int i = 0; i < _here.Length; i++) Take(i, EnbSClient.FirstChatColours[i]);
            return Click;
        }

        public override void Keep()
        {
            client.KeepChatColours();
            new Values(client, [], []).Save();
        }

        // Into the options too, which have them already unless /resetcolor wrote the defaults meanwhile.
        public override void Drop()
        {
            HasChanged();
            _before.CopyTo(client.ChatColours13CC, 0);
            client.KeepChatColours();
        }
    }

    // ---- the keys

    private sealed class Controls(EnbSClient client) : Page
    {
        private const string File = "tsi31a.ini";
        private static readonly string[] s_groups = ["Targeting", "Activation", "Chat", "Navigation", "General", "Camera"];
        private readonly EnbClientKeys? _keys = EnbControlKeysManager.Find(client);
        private int _group;

        // The key that waits (-1: none) and which of its two; what is held of shift, control and alt; whether a key went down; what "yes" gives it.
        private int _waits = -1, _slot;
        private ushort _held;
        private bool _pressed;
        private EnbInputEvent _key;
        private (string Text, bool Notice)? _question;

        public override (string Text, bool Notice)? Question => _question;

        // They lie on the retail heap.
        private EnbKeyMapping* At(int index) => (EnbKeyMapping*)Unsafe.AsPointer(ref _keys!.Keys[index]);

        private static string Words(string bone, string other) => EnbOwnWords.Attached(File, bone, other);

        public override void List(List<EnbModernOptionRow> rows)
        {
            if (_keys is null) return;
            var groups = new string[s_groups.Length];
            for (int i = 0; i < groups.Length; i++) groups[i] = Words("TOP_BUTTON0" + Number(i), s_groups[i]);
            rows.Add(new("controls/group", EnbModernOptionKind.Choice, Words("LABEL_TITLEL", "Key Controls"), Value: _group, ValueText: groups[_group], Choices: groups));
            rows.Add(new("controls/default", EnbModernOptionKind.Button, "", Choices: [Words("BUTTON01", "Default PSW"), Words("BUTTON02", "Default FPS")],
                Tips: ["Replaces all your keys with the game's standard set.", "Replaces all your keys with the set that flies with W, A, S and D."]));
            rows.Add(new("controls/columns", EnbModernOptionKind.Heading, "", Choices: [Words("LABEL_TITLEM", "Primary"), Words("LABEL_TITLER", "Alternate")]));
            EnbHeapVector<nint> list = default;
            list.Construct();
            _keys.GetKeysOf(EnbOptionKeysWindow.Groups[_group], &list);
            // The windows stand together, before the rest of their group.
            var windows = new EnbModernOptionRow?[EnbNextControls.Windows.Length];
            var others = new List<EnbModernOptionRow>();
            foreach (nint its in list.Entries)
            {
                var row = RowOf((EnbKeyMapping*)its);
                if (EnbControlKeysManager.WindowOf(((EnbKeyMapping*)its)->Definition) is >= 0 and var window) windows[window] = row;
                else others.Add(row);
            }

            list.Destruct();
            bool has = Array.Exists(windows, static w => w is not null);
            if (has) rows.Add(new("controls/windows", EnbModernOptionKind.Heading, "Windows"));
            foreach (var row in windows) if (row is not null) rows.Add(row);
            if (has) rows.Add(new("controls/others", EnbModernOptionKind.Heading, "Other"));
            rows.AddRange(others);
        }

        private EnbModernOptionRow RowOf(EnbKeyMapping* its)
        {
            int index = (int)its->Definition->Index;
            string id = "controls/key/" + Number(index), text = EnbOptionKeysWindow.NameOf(its), always = EnbOptionKeysWindow.TextOf(its->GetFixedKey());
            if (always.Length > 0) return new(id, EnbModernOptionKind.Keys, text, Enabled: false, Choices: [always, ""]);
            string[] keys = [Shown(its->First), Shown(its->Second)];
            if (_waits != index || _question is not null) return new(id, EnbModernOptionKind.Keys, text, Choices: keys);
            keys[_slot - 1] = _pressed ? EnbOptionKeysWindow.TextOf(in _key) : _held == 0 ? "Press a key" : EnbOptionKeysWindow.TextOf(new EnbInputEvent { Flags = _held });
            return new(id, EnbModernOptionKind.Keys, text, Value: _slot, Choices: keys);
        }

        private static string Shown(EnbKeyChord key) => key.Key == 0 ? "" : EnbOptionKeysWindow.TextOf(new EnbInputEvent { Key = key.Key, Flags = key.Flags });

        private void Rest() => (_waits, _slot, _held, _pressed, _key) = (-1, 0, 0, false, default);

        public override string? Choose(string row, int choice)
        {
            Rest();
            _group = choice;
            return Turn;
        }

        public override string? Press(string button)
        {
            Rest();
            _keys?.SetToDefaults(IdOf(button) == 1);
            return Turn;
        }

        /// <summary>A second time: it waits no longer.</summary>
        public bool WaitFor(string row, int slot)
        {
            if (_question is not null) return false;
            var (waits, before) = (_waits, _slot);
            Rest();
            if (IdOf(row) != waits || slot != before) (_waits, _slot) = (IdOf(row), slot);
            return true;
        }

        /// <summary>As the client's own page takes it (<see cref="EnbKeyPressGadget"/>): a key is shown while it is held, and it is the answer when it goes up; shift, control and alt that are let go alone are one too.</summary>
        public bool Take(in EnbInputEvent e)
        {
            if (_waits < 0) return false;
            bool up = (e.Flags & 0x1000) != 0;
            int held = e.Key switch { 0x10 => 0x100, 0x11 => 0x200, 0x12 => 0x400, _ => 0 };
            if (held != 0)
            {
                _held = (ushort)(up ? _held & ~held : _held | held);
                if (up && _held == 0 && !_pressed) TakeKey(default);
                return true;
            }

            _pressed = true;
            _key = new EnbInputEvent { Key = e.Key, Flags = (ushort)(e.Flags & 0x700) };
            if (up) TakeKey(_key);
            return true;
        }

        // In 005CB000: as EnbOptionKeysWindow.TakeKey.
        private void TakeKey(EnbInputEvent key)
        {
            var its = At(_waits);
            if (EnbOptionKeysWindow.IsAllowed(in key))
            {
                if (key.Key != 0x1B || key.Flags != 0)
                {
                    var other = _keys!.SetKey(its, (uint)(_slot - 1), new() { Key = key.Key, Flags = key.Flags }, false);
                    if (other == null) Rest();
                    else _question = (EnbOptionKeysWindow.AsksToTake(in key, other, its), false);
                    return;
                }

                var now = (*its)[_slot - 1];
                if (now.Key != 0)
                {
                    _question = (EnbOptionKeysWindow.AsksToClear(now, its), false);
                    _key = default; // which is what the answer sets
                    return;
                }
            }

            _question = (EnbOptionKeysWindow.Refuses(in key).TrimEnd('\n'), true);
        }

        public bool Answer(bool yes)
        {
            if (_question is not { } question) return false;
            if (yes && !question.Notice) _keys!.SetKey(At(_waits), (uint)(_slot - 1), new() { Key = _key.Key, Flags = _key.Flags }, true);
            _question = null;
            Rest();
            return true;
        }

        public override void Keep()
        {
            if (_keys is not null && EnbIniClass.WritingFiles is { } files) _keys.Save(EnbGameFiles.Factory, files);
        }

        public override void Drop() => _keys?.Restore();
    }

    // ---- Next's own options

    /// <summary>A line of a page of Next's: an option as the client's page has it (<see cref="EnbOptionNextWindow.Row"/>), or a heading or the button of the logs (no option); beside a label whether its icon shows (<paramref name="Icon"/>, with its kind).</summary>
    private sealed record Line(string Id, EnbOptionNextWindow.Row? Option, string Text = "", EnbOptionNextWindow.Row? Icon = null, int Kind = 0);

    private sealed class Nexts : Page
    {
        private const string Folder = "modern/chatfolder";
        private static readonly Line[][] s_pages = [.. Enumerable.Range(0, EnbOptionNextWindow.Pages.Length).Select(LinesOf)];

        private readonly EnbNextOptions? _own;
        private readonly Line[] _lines;
        private readonly EnbNextChoices _first;
        private EnbNextChoices _now;

        public Action? OpenLogs { get; init; }

        public Nexts(EnbSClient client, int what) : this(client, s_pages[what]) { }

        public Nexts(EnbSClient client, Line[] lines)
        {
            (_own, _lines) = (client.OwnOptions, lines);
            _first = _now = _own?.Kept ?? new(new(), new(), new(), false, false);
        }

        // The lines of the client's page, and what only the Modern UI has of that category.
        private static Line[] LinesOf(int what)
        {
            var lines = new List<Line>();
            var options = EnbOptionNextWindow.Pages[what].Rows;
            for (int i = 0; i < options.Length; i++)
            {
                if (options[i] == EnbOptionNextWindow.TurnSpeed) continue; // on the page of the camera
                string id = $"next/{Number(what)}/{Number(i)}";
                int kind = i - 1;
                if (what == EnbOptionNextWindow.Labels && kind >= 0)
                {
                    lines.Add(new(id, options[i], "Show its icon", EnbOptionNextWindow.Q("", 0, q => !EnbObjectLabels.Shows(q.HiddenIconKinds, kind), q => q with { HiddenIconKinds = q.HiddenIconKinds ^ 1 << kind }), kind));
                    continue;
                }

                lines.Add(new(id, options[i]));
                if (options[i].Text != "Mouse look and strafing in stations") continue;
                const int least = EnbQualityOfLifeOptions.LookSpeedMinimum, by = EnbQualityOfLifeOptions.LookSpeedStep;
                lines.Add(new("next/look", EnbOptionNextWindow.Slider("Mouse look speed", static c => c.Quality.StationFreeMovement, new(least, by, (EnbQualityOfLifeOptions.LookSpeedMaximum - least) / by + 1,
                    static c => c.Quality.LookSpeedPercent, static (c, now) => c with { Quality = c.Quality with { StationLookSpeed = now } }, "%"))));
            }

            if (what != EnbOptionNextWindow.Modern) return [.. lines];
            static bool IsModern(EnbQualityOfLifeOptions q) => q.ModernUi;
            lines.Add(new("modern/rail", EnbOptionNextWindow.Q("Gutter rail at the screen edges", 1, static q => !q.HideGutterRail, static q => q with { HideGutterRail = !q.HideGutterRail }, IsModern)));
            lines.Add(new("modern/chat", null, "Chat"));
            lines.Add(new("modern/chattimes", EnbOptionNextWindow.Q("Show the time of each message", 1, static q => q.ChatTimes, static q => q with { ChatTimes = !q.ChatTimes }, IsModern)));
            lines.Add(new("modern/chathistory", EnbOptionNextWindow.Q("Keep chat history between sessions", 1, static q => q.ChatKeepHistory, static q => q with { ChatKeepHistory = !q.ChatKeepHistory }, IsModern)));
            lines.Add(new("modern/chatlogs", EnbOptionNextWindow.Q("Save a chat log of every session", 1, static q => q.ChatSaveLogs, static q => q with { ChatSaveLogs = !q.ChatSaveLogs }, IsModern)));
            lines.Add(new(Folder, null, "Open chat logs folder"));
            return [.. lines];
        }

        public override void List(List<EnbModernOptionRow> rows)
        {
            var quality = _now.Quality;
            foreach (var line in _lines)
            {
                if (line.Option is not { } option)
                {
                    rows.Add(line.Id == Folder ? new(line.Id, EnbModernOptionKind.Button, line.Text, 1, quality.ModernUi, ValueText: "Each session's chat is a text file named after its start and the character.") : new(line.Id, EnbModernOptionKind.Heading, line.Text));
                    continue;
                }

                bool enabled = option.Needs?.Invoke(_now) != false;
                if (option.Slides is { } range)
                {
                    int now = range.Is(_now);
                    rows.Add(new(line.Id, EnbModernOptionKind.Slider, option.Text, option.In, enabled, Value: (now - range.Least) / range.By, Steps: range.Count, ValueText: range.Words is { } words ? words[now] : Number(now, range.Unit == "s" ? " s" : range.Unit)));
                    continue;
                }

                var row = new EnbModernOptionRow(line.Id, EnbModernOptionKind.Check, option.Text, option.In, enabled, option.Is(_now));
                if (line.Icon is { } icon)
                {
                    // Only what has a label can go without its icon.
                    bool labelled = quality.AlwaysShowLabels && EnbObjectLabels.Shows(quality.LabelKinds, line.Kind);
                    row = row with { SideId = "icon/" + Number(line.Kind), SideLabel = line.Text, SideEnabled = quality.ModernUi && labelled, SideOn = !labelled || icon.Is(_now) };
                }

                rows.Add(row);
            }
        }

        private void Take(EnbNextChoices now)
        {
            if (now.Quality != _now.Quality) _own?.Show(now.Quality);
            _now = now;
        }

        private Line Find(string row) => Array.Find(_lines, line => line.Id == row)!;

        public override bool Toggle(string row)
        {
            var option = row.StartsWith("icon/", StringComparison.Ordinal) ? Array.Find(_lines, line => line.Icon is not null && line.Kind == IdOf(row))!.Icon! : Find(row).Option!;
            Take(option.Turn(_now));
            return true;
        }

        public override bool Slide(string row, int value)
        {
            var range = Find(row).Option!.Slides!;
            int now = range.Least + value * range.By;
            if (now == range.Is(_now)) return false;
            Take(range.Set(_now, now));
            return true;
        }

        public override string? Press(string button)
        {
            OpenLogs?.Invoke();
            return Click;
        }

        // What he changed here, over what is kept by then, as with the client's page.
        public override void Keep()
        {
            if (_own is not { } own) return;
            own.Keep(EnbOptionNextWindow.Changed(_lines.SelectMany(static line => new[] { line.Option, line.Icon }).OfType<EnbOptionNextWindow.Row>(), _first, _now, own.Kept));
        }

        public override void Drop() => _own?.Show(null);
    }
}
