using System.Text;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailRender;
using static EnbNext.Net7.Tests.EnbChatPanelTests;
using static EnbNext.Net7.Tests.EnbOptionPagesTests;

namespace EnbNext.Net7.Tests;

/// <summary>What stands behind the window of the options in the Modern UI on the ported client (EnbOwnOptionPages), each category beside the earlier client's (EnbOptionsUi), from the same state and after the same clicks; what is seen at once, what OK keeps and what Cancel gives back.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernOptionsTests : IDisposable
{
    private readonly EnbOptionPagesTests _around = new();
    private const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
    private readonly IEnbFontOptions? _fonts = EnbTextStyleManager.Options;

    public void Dispose()
    {
        EnbTextStyleManager.Options = _fonts;
        _around.Dispose();
    }

    private sealed class Keeper(EnbNextChoices first) : IEnbNextChoicesKeeper
    {
        public EnbNextChoices Kept { get; set; } = first;
        public void Keep(EnbNextChoices now) => Kept = now;
    }

    private sealed class Display : IEnbNextDisplay
    {
        public readonly List<string> Did = [];
        public void Begin() => Did.Add("begin");
        public void Commit() => Did.Add("commit");
        public void Cancel() => Did.Add("cancel");
        public bool CanChoose { get; set; } = true;
        public bool IsOwn { get; set; }
        public string Character { get; set; } = "Somebody";
        public EnbDisplayChoice Size { get; set; } = s_sizes[1];
        public IReadOnlyList<EnbDisplayChoice> Sizes => s_sizes;
        public double? UiScale { get; set; }
        public IReadOnlyList<double?> UiScales => [null, 1, 1.25, 1.5]; // the earlier client says by itself which have room in this window
        public string? Textures { get; set; }
        public IReadOnlyList<string?> TexturePacks => s_packs;
        public string? Card { get; set; }
        public IReadOnlyList<(string? Key, string Name)> Cards { get; set; } = [(null, "Automatic"), ("a", "One card"), ("b", "Another card")];
        public bool IsCardAtRestart { get; set; }
        public string? Fault { get; set; }
        public EnbEnhancedGraphicsOptions Enhanced { get; set; } = EnbEnhancedGraphicsOptions.Default;
        public (bool On, int PerSecond) Foreground { get; set; } = (true, 360);
        public (bool On, int PerSecond) Background { get; set; } = (false, 60);
    }

    private static readonly EnbDisplayChoice[] s_sizes = [new(2560, 1440, EnbDisplayMode.BorderlessFullscreen), new(1280, 720, EnbDisplayMode.Windowed), new(1024, 768, EnbDisplayMode.Windowed)];
    private static readonly string?[] s_packs = ["", null, "Better"];
    private static readonly EnbNextChoices s_some = new(new(ModernUi: true, MapMarkers: true, WaypointArrow: true, WaypointArrowSize: 150, MissionTracker: true, ModernChatTextSize: 15, AlwaysShowLabels: true, LabelKinds: 5, HiddenIconKinds: 4, StationFreeMovement: true, StationLookSpeed: 150, ChatTimes: true, LagReports: true),
        new() { Enabled = true }, new() { EnableDamageMeter = true, EncounterPauseSeconds = 25 }, false, false);

    private sealed class Both : IDisposable
    {
        public readonly Stage S;
        public readonly Keeper Keeper = new(s_some);
        public readonly Display Display = new();
        public readonly EnbNextOptions Own;
        public readonly EnbOwnOptionPages Here;
        public readonly List<string> Sounds = [];
        public readonly Disk Disk = new();
        public bool Modern = true;
        public int Logs;
        public readonly Scopes Whose = new();

        /// <summary>Which sections are one set for all his characters; both windows have it here.</summary>
        internal sealed class Scopes : IEnbOwnScopes
        {
            private readonly HashSet<string> _all = [];
            public bool Plays;
            public bool? IsForAll(string section) => Plays ? _all.Contains(section) : null;
            public void SetForAll(string section, bool all) => _ = all ? _all.Add(section) : _all.Remove(section);
        }

        public Both(Stage s)
        {
            S = s;
            Own = new(Keeper);
            (s.Client.OwnOptions, s.Client.OwnDisplay) = (Own, Display);
            Here = new(s.Client, () => Modern, Sounds.Add, () => Logs++, Whose);
            var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        }

        public void Dispose() { }

        public EnbOptionsMenuWindow Menu => Assert.IsType<EnbOptionsMenuWindow>(S.Panel.Page104);

        public void Open()
        {
            Page<EnbOptionsMenuWindow>(S, 1);
            Here.Step();
            Assert.True(Here.IsOpen);
        }

        /// <summary>Both at this category; what the player's options say in the ported client is what the earlier client's page shows.</summary>
        public void Open(string category)
        {
            switch (category)
            {
                case "camera": break;
                case "interface": break;
                case "sound":
                    break;
                case "graphics":
                    break;
            }

            if (Here.IsOpen) Here.Cancel();
            Open();
            Here.Select(category);
            Assert.Equal(category, Here.Category);
            Sounds.Clear();
        }

        private static string Say(EnbModernOptionRow row) => $"{row.Kind} \"{row.Label}\" in {row.Indent} {(row.Enabled ? "" : "off ")}{(row.On ? "[x] " : "")}{row.Value}/{row.Steps} \"{row.ValueText}\" ({string.Join(" | ", row.Choices ?? [])}) {(row.SideId is null ? "" : $"+ \"{row.SideLabel}\" {row.SideEnabled} {row.SideOn}")}";

        /// <summary>The rows the earlier client has too: the limit in front is new, and so is the black box.</summary>
        public IReadOnlyList<EnbModernOptionRow> Shared => [.. Here.Rows.Where(static r => r.Id is not ("advanced/capped" or "advanced/cap"))];

        public void Same(string what)
        {
            string[] here = [.. Shared.Select(Say)];
            NextFixed.Is(here);
        }

        /// <summary>The same click on that row of both.</summary>
        public void Click(int row, Action<EnbOwnOptionPages, EnbModernOptionRow> here, string what)
        {
            var its = Shared[row];
            here(Here, its);
            Sounds.Clear();
        }

        public void Toggle(int row) => Click(row, static (h, r) => h.Toggle(r.Id), "toggle");
        public void ToggleSide(int row) => Click(row, static (h, r) => h.Toggle(r.SideId!), "toggle beside");
        public void Slide(int row, int value) => Click(row, (h, r) => h.Slide(r.Id, value), "slide to " + value);
        public void Choose(int row, int choice) => Click(row, (h, r) => h.Choose(r.Id, choice), "choose " + choice);
        public int Row(string label) => Here.Rows.Select(static (r, i) => (r.Label, i)).Single(r => r.Label == label).i;
        public float Number(string name) => S.Client.Options!.GetFloat(Encoding.ASCII.GetBytes(name));
        public bool Is(string name) => S.Client.Options!.GetBoolean(Encoding.ASCII.GetBytes(name));
    }

    /// <summary>With the Modern UI switched off in the window: what belongs to it can no longer be changed.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("labels")]
    [InlineData("modern")]
    public void WithoutTheModernUi(string category) => With(both =>
    {
        both.Open("modern");
        both.Toggle(both.Row("Enable Modern UI"));
        both.Same(category);
        if (category == "modern") return;
        both.Here.Select(category);
        both.Same(category);
        Assert.Contains(both.Here.Rows, static r => r is { SideId: not null, On: true, SideEnabled: false });
    });

    /// <summary>Each row of each category says what it does, or is known to need no words; nothing is left over, and no text sends the player to another one. A dim row says what it needs.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachRowSaysWhatItDoes() => WithKeys(both =>
    {
        both.Whose.Plays = true;
        var left = EnbOptionAbouts.Rows.Keys.ToHashSet();
        int beside = 0;
        void Look()
        {
            foreach (var row in both.Here.Rows)
            {
                if (row.Kind is EnbModernOptionKind.Heading or EnbModernOptionKind.Colour) continue;
                if (row.Kind == EnbModernOptionKind.Button)
                {
                    Assert.All(row.Tips ?? [row.ValueText], Assert.NotEmpty);
                    Assert.Equal(row.Choices?.Count ?? 1, row.Tips?.Count ?? 1);
                    continue;
                }

                var its = EnbOptionAbouts.Of(row);
                Assert.True(its is not null || row.Kind == EnbModernOptionKind.Keys, row.Id + " " + row.Label);
                left.Remove(row.Id);
                left.Remove(row.Label);
                Assert.Equal(its?.Says(row.Enabled) ?? default, (row.About, row.Needs));
                if (row.SideId is null) continue;
                beside++;
                Assert.Equal(EnbOptionAbouts.Icon.Says(row.SideEnabled), (row.SideAbout, row.SideNeeds));
            }
        }

        foreach (var (category, _) in both.Here.Categories)
        {
            if (category is "setup" or "credits") continue;
            both.Open(category);
            Look();
            if (category != "controls") continue;
            for (int group = 1; group < 6; group++)
            {
                both.Here.Choose("controls/group", group);
                Look();
            }
        }

        Assert.Empty(left);
        Assert.Equal(EnbObjectLabels.Count, beside);
        Assert.All(EnbOptionAbouts.Rows.Values.Select(static a => a.Text).Concat(EnbOptionAbouts.Multibox.Values).OfType<string>(), static text => Assert.DoesNotMatch("(?i)as (on|the first|above|below)\\b", text));
        Assert.Equal(EnbOwnMultiboxMenu.Rows.Where(static r => !r.IsHeading).Select(static r => r.Key).Order(StringComparer.Ordinal), EnbOptionAbouts.Multibox.Keys.Order(StringComparer.Ordinal));

        both.Open("navigation");
        EnbModernOptionRow Of(string label) => both.Here.Rows[both.Row(label)];
        Assert.Equal("Needs Enable Route Planner.", Of("Enable Auto Pilot").Needs);
        both.Toggle(both.Row("Enable waypoint arrow"));
        Assert.Equal(("Needs Enable waypoint arrow.", null), (Of("Arrow size").About, Of("Arrow size").Needs));
        both.Toggle(both.Row("Enable Route Planner"));
        Assert.Null(Of("Enable Auto Pilot").Needs);
    });

    /// <summary>"Bloom strength" under the bloom: a slider in steps of 5%, that is dim without the bloom and without the better graphics.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheStrengthOfTheBloom() => With(both =>
    {
        both.Open("advanced");
        EnbModernOptionRow Its() => both.Here.Rows[both.Row("Bloom strength")];
        Assert.Equal(both.Row("Bloom") + 1, both.Row("Bloom strength"));
        Assert.Equal((false, 20, 21, "100%", "Needs Bloom."), (Its().Enabled, Its().Value, Its().Steps, Its().ValueText, Its().Needs));
        both.Here.Toggle("advanced/0");
        Assert.True(Its().Enabled);
        foreach (int place in new[] { 10, 0, 1, 20, 7 })
        {
            both.Here.Slide("advanced/strength", place);
            Assert.Equal((place * 5, place + 0, place * 5 + "%"), (both.Display.Enhanced.BloomStrength, Its().Value, Its().ValueText));
        }

        both.Here.Toggle("advanced/1");
        Assert.Equal((false, 35, false), (both.Display.Enhanced.Bloom, both.Display.Enhanced.BloomStrength, Its().Enabled));
    });

    /// <summary>All windows stand under one heading by their titles, retail's with the keys they had, and those without a key of retail's empty; what asks about a key calls them so too.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AllWindowsStandTogether() => WithKeys(both =>
    {
        both.Open("controls");
        both.Here.Press("controls/default/0");
        both.Here.Choose("controls/group", 4);
        var rows = both.Here.Rows.ToArray();
        int first = Array.FindIndex(rows, static r => r.Id == "controls/windows"), last = Array.FindIndex(rows, static r => r.Id == "controls/others");
        Assert.Equal(EnbNextControls.Windows.Select(static w => w.Title), rows[(first + 1)..last].Select(static r => r.Label));
        Assert.Equal(("I", "O", "B", "G", "U", "Y"), (Key("Equipment"), Key("Inventory"), Key("Local"), Key("Galaxy Map"), Key("Missions"), Key("Skills")));
        foreach (string none in new[] { "Factions", "Music", "Item catalogue", "Friends List", "Guild Information", "Group Finder", "Captain's Log", "Commands", "Net-7 Wiki", "Net-7 Database", "Game Options", "Damage meter", "Multibox", "My characters" })
            Assert.Equal(["", ""], rows[both.Row(none)].Choices);
        Assert.True(rows.Length > last + 5);
        Assert.All(rows[(last + 1)..], static r => Assert.Equal(EnbModernOptionKind.Keys, r.Kind));

        both.Here.WaitForKey(rows[both.Row("Factions")].Id, 1);
        foreach (ushort up in new ushort[] { 0, 0x1000 }) both.Here.Take(new EnbInputEvent { Key = 'I', Flags = up });
        Assert.Equal("I is already tied to:\nEquipment\nDo you want to change it to:\nFactions?", both.Here.Question?.Text);

        string Key(string title) => rows[both.Row(title)].Choices![0];
    });

    /// <summary>For whom a page is: the row is the earlier client's, with its sound, and what follows it moves down.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ForWhomAPageIs() => With(both =>
    {
        foreach (string category in new[] { "camera", "interface", "navigation", "modern", "controls", "sound", "quality" })
        {
            both.Whose.Plays = false;
            both.Open(category);
            if (category == "controls") both.Click(1, static (h, _) => h.Press("controls/default/0"), "default"); // not what this PC's player has
            int rows = both.Here.Rows.Count;
            both.Whose.Plays = true;
            both.Same(category + ", he plays");
            Assert.Equal((category, category is "controls" or "sound" or "quality" ? 0 : 1), (category, both.Here.Rows.Count - rows));
            if (both.Here.Rows.Count == rows) continue;
            both.Choose(0, 1);
            both.Choose(0, 1);
            both.Choose(0, 0);
        }
    });

    /// <summary>Each switch and slider of retail's is its own option; the file is written when the category is left; the view takes the graphics with each change, and as they were with Cancel.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachOptionOfRetailsIsItsOwn() => With(both =>
    {
        var options = both.S.Client.Options!;
        for (int i = 0; i < s_cameras.Length; i++)
        {
            foreach (string name in s_cameras) options.FindBoolean(Encoding.ASCII.GetBytes(name))->Value = 0;
            both.Open();
            both.Here.Toggle(both.Here.Rows[i].Id);
            both.Here.Ok();
            Assert.Equal([s_cameras[i]], s_cameras.Where(both.Is));
        }

        options.FindFloat("Interface_Tooltip_Delay"u8)->Value = 100f;
        both.Open();
        both.Here.Select("interface");
        Assert.Equal((99, "99"), (both.Here.Rows[0].Value, both.Here.Rows[0].ValueText)); // the last step of the slider
        both.Here.Slide(both.Here.Rows[0].Id, 43);
        Assert.DoesNotContain("43.000000", both.Disk.Text);
        both.Here.Select("sound");
        Assert.Contains("43.000000", both.Disk.Text);

        bool doppler = both.Is("Doppler_Enabled");
        both.Here.Toggle(both.Here.Rows[3].Id);
        Assert.Equal(!doppler, both.Is("Doppler_Enabled"));
        both.Here.Cancel();
        Assert.Equal(doppler, both.Is("Doppler_Enabled"));

        var view = both.S.Client.MainView1354!;
        EnbOptionPagesTests.TakeDefaults(both.S.Client);
        options.FindBoolean("Graphics_Default"u8)->Value = 0;
        options.FindFloat("Graphics_Gamma"u8)->Value = 20f;
        ((IEnbInterfaceClient)both.S.Client).TakeGraphicsOptions();
        both.Open();
        both.Here.Select("graphics");
        both.Here.Slide(both.Here.Rows[1].Id, 60);
        Assert.Equal((60f, false), (view.GraphicsGamma, view.GraphicsDefault));
        both.Here.Slide(both.Here.Rows[4].Id, 50);
        Assert.Equal(24000, view.AppliedSpacePoly);
        var graphics = both.S.Client.Graphics;
        int usual = (int)Math.Round((graphics.PolyBudget - 8000) / 320f);
        foreach (bool on in (bool[])[true, false, true]) // the defaults are shown and used at once, and his own again
        {
            both.Here.Toggle(both.Here.Rows[0].Id);
            Assert.Equal((on, !on, on ? usual : 50, on ? graphics.PolyBudget : 24000), (view.GraphicsDefault, both.Here.Rows[4].Enabled, both.Here.Rows[4].Value, view.AppliedSpacePoly));
        }

        both.Here.Cancel();
        Assert.Equal((20f, false), (view.GraphicsGamma, view.GraphicsDefault));

        // The default of the day his file was written is not the one that is used.
        options.FindBoolean("Graphics_Default"u8)->Value = 1;
        options.FindFloat("Graphics_Space_Poly"u8)->Value = 6.25f;
        both.Open();
        both.Here.Select("graphics");
        Assert.Equal(usual, both.Here.Rows[4].Value);
        both.Here.Cancel();
        Assert.Equal(6.25f, both.Number("Graphics_Space_Poly"));
    });

    private static readonly string[] s_cameras = ["Camera_Ship", "Camera_Warp", "Camera_Loot", "Camera_Gate", "Camera_Land", "Camera_Dock", "Camera_Bridge"], s_sounds = ["Sound_Music", "Sound_SFX", "Sound_Dialog"],
        s_graphics = ["Graphics_Gamma", "Graphics_Land_Poly", "Graphics_Land_Detail", "Graphics_Space_Poly", "Graphics_Texture_Size"];

    private static void With(Action<Both> body) => EnbOptionPagesTests.With(s =>
    {
        using var both = new Both(s);
        body(both);
        both.Here.Leave();
        Assert.Empty(s.Rig.Said);
    });

    /// <summary>The categories, and in each the rows of the earlier client's, as it opens and after each row was clicked, moved or chosen from.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("camera")]
    [InlineData("interface")]
    [InlineData("sound")]
    [InlineData("graphics")]
    [InlineData("advanced")]
    [InlineData("social")]
    [InlineData("navigation")]
    [InlineData("quality")]
    [InlineData("modern")]
    [InlineData("labels")]
    public void EachCategoryIsTodays(string category) => With(both =>
    {
        (both.Display.Cards, both.Display.Character) = ([(null, "Automatic"), ("a", "One card")], "");
        both.Open(category);
        NextFixed.Is(both.Here.Title);
        NextFixed.Is(both.Here.Categories);
        both.Same(category);
        for (int round = 0; round < 2; round++) // there and back
            for (int i = 0; i < both.Shared.Count; i++)
            {
                var row = both.Shared[i];
                if (row.SideId is not null && row.SideEnabled) both.ToggleSide(i);
                if (!row.Enabled) continue;
                if (row.Kind == EnbModernOptionKind.Check) both.Toggle(i);
                else if (row.Kind == EnbModernOptionKind.Slider)
                {
                    both.Slide(i, row.Steps - 1);
                    both.Slide(i, row.Steps - 1); // it is there already
                    both.Slide(i, round);
                }
                else if (row.Kind == EnbModernOptionKind.Choice && category != "graphics") both.Choose(i, round == 0 ? row.Choices!.Count - 1 : 1);
            }
    });

    private static void WithKeys(Action<Both> body)
    {
        string root = Path.Combine(Path.GetTempPath(), "enb-option-keys-" + Guid.NewGuid().ToString("N"));
        var (own, directory) = (EnbControlKeysManager.Own, EnbNextControls.Directory);
        EnbControlKeysManager.Forget();
        EnbNextControls.Directory = root;
        EnbControlKeysManager.Own = new NextKeyFile(root, static () => true, static _ => { });
        try
        {
            With(both =>
            {
                both.Open("controls");
                both.Click(1, static (h, _) => h.Press("controls/default/0"), "default"); // not what this PC's player has
                body(both);
            });
        }
        finally
        {
            EnbControlKeysManager.Forget();
            (EnbControlKeysManager.Own, EnbNextControls.Directory) = (own, directory);
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    private static void Key(Both both, ushort key, ushort flags = 0)
    {
        bool taken = both.Here.Take(new EnbInputEvent { Key = key, Flags = flags });
        NextFixed.Is(taken);
        // Of a key that is not allowed the earlier client says the same in one line of its own.
        static (string, bool)? Said((string Text, bool Notice)? question) => question is { Notice: true } notice ? (notice.Text.Replace("\nis not", " is not", StringComparison.Ordinal).TrimEnd('!', '.'), true) : question;
        NextFixed.Is(Said(both.Here.Question));
        both.Same($"key {key:X} {flags:X}");
    }

    private static void Wait(Both both, int row, int slot) => both.Click(row, (h, r) => h.WaitForKey(r.Id, slot), "wait " + slot);

    /// <summary>The keys: each group, both defaults, and what a key does that is free, taken, not allowed or none: the same rows, questions and sounds as the earlier client's.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheKeysAreTodays() => WithKeys(both =>
    {
        both.Same("controls");
        for (int simulator = 1; simulator >= 0; simulator--)
        {
            string id = "controls/default/" + simulator;
            both.Click(1, (h, _) => h.Press(id), id);
            for (int group = 5; group >= 0; group--) both.Choose(0, group);
        }

        Assert.Contains(both.Here.Rows, static r => r.Kind == EnbModernOptionKind.Keys && r.Enabled);
        both.Choose(0, 4);
        int[] rows = [.. Enumerable.Range(0, both.Here.Rows.Count).Where(i => both.Here.Rows[i] is { Kind: EnbModernOptionKind.Keys, Enabled: true })];
        Assert.False(both.Here.Take(new EnbInputEvent { Key = 'K' })); // nothing waits

        // A free one, shown while it is held; it holds with what is held at the end.
        Wait(both, rows[0], 2);
        Assert.Equal("Press a key", both.Here.Rows[rows[0]].Choices![1]);
        Key(both, 0x78, 0x700);
        Key(both, 0x78, 0x1700);
        Assert.Equal((0, "Ctrl-Alt-Shift-F9"), (both.Here.Rows[rows[0]].Value, both.Here.Rows[rows[0]].Choices![1]));

        // Another one's: asked, no, and yes, by the mouse and by the keys.
        foreach (bool yes in (bool[])[false, true])
            foreach (bool byKey in (bool[])[false, true])
            {
                var (row, slot) = yes ? (rows[byKey ? 3 : 2], 1) : (rows[1], byKey ? 1 : 2);
                Wait(both, row, slot);
                Key(both, 0x78, 0x700);
                Key(both, 0x78, 0x1700);
                Assert.False(both.Here.Question!.Value.Notice);
                Key(both, 'A');       // waits for the answer
                Key(both, 'A', 0x1000);
                Key(both, 0x0D, 0x1000); // it went down before the question
                Assert.NotNull(both.Here.Question);
                both.Here.WaitForKey(both.Here.Rows[rows[0]].Id, 1);
                Assert.NotNull(both.Here.Question);
                if (byKey) Key(both, (ushort)(yes ? 0x0D : 0x1B));
                else both.Click(row, (h, _) => h.Answer(yes), "answer " + yes);
                Assert.Null(both.Here.Question);
                Assert.Equal(yes, both.Here.Rows[row].Choices![slot - 1] == "Ctrl-Alt-Shift-F9");
                both.Sounds.Clear();
            }

        // Escape takes it off, after a question; where there is none it is no key.
        foreach (bool there in (bool[])[true, false])
        {
            Wait(both, rows[3], 1);
            Key(both, 0x1B);
            Key(both, 0x1B, 0x1000);
            Assert.Equal(!there, both.Here.Question!.Value.Notice);
            both.Click(rows[3], static (h, _) => h.Answer(true), "answer");
            Assert.Equal("", both.Here.Rows[rows[3]].Choices![0]);
        }

        // Not allowed: a letter with alt alone. And twice the same: it waits no longer; another one: that one waits.
        Wait(both, rows[0], 1);
        Key(both, 'K', 0x400);
        Key(both, 'K', 0x1400);
        Assert.True(both.Here.Question!.Value.Notice);
        both.Click(rows[0], static (h, _) => h.Answer(false), "read");
        Wait(both, rows[0], 1);
        Wait(both, rows[0], 1);
        Assert.Equal(0, both.Here.Rows[rows[0]].Value);
        Wait(both, rows[0], 1);
        Wait(both, rows[0], 2);
        Wait(both, rows[1], 2);
        both.Choose(0, 4);
        Assert.DoesNotContain(both.Here.Rows, static r => r.Value != 0 && r.Kind == EnbModernOptionKind.Keys);
    });

    /// <summary>Shift, control and alt are shown while they are held, and let go alone they are refused with the client's words; with a key they belong to it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ShiftControlAndAltAlone() => WithKeys(both =>
    {
        int row = Enumerable.Range(0, both.Here.Rows.Count).First(i => both.Here.Rows[i] is { Kind: EnbModernOptionKind.Keys, Enabled: true });
        void Press(ushort key, ushort flags) => Assert.True(both.Here.Take(new EnbInputEvent { Key = key, Flags = flags }));
        string Shown() => both.Here.Rows[row].Choices![0];
        both.Here.WaitForKey(both.Here.Rows[row].Id, 1);
        Press(0x11, 0x200);
        Assert.Equal("Ctrl-", Shown().TrimEnd());
        Press(0x10, 0x300);
        Assert.Equal("Ctrl-Shift-", Shown().TrimEnd());
        Press(0x11, 0x1100);
        Assert.Equal("Shift-", Shown().TrimEnd());
        Assert.Null(both.Here.Question);
        Press(0x10, 0x1000);
        Assert.Equal(("Ctrl, Alt, and Shift cannot be used alone.  They can be used as modifiers to other keys.", true), both.Here.Question);
        both.Here.Answer(true);
        both.Here.WaitForKey(both.Here.Rows[row].Id, 1);
        Press(0x12, 0x400);
        Press(0x77, 0x400);
        Press(0x12, 0x1000); // let go first: the key alone
        Assert.Null(both.Here.Question);
        Press(0x77, 0x1000);
        both.Here.Answer(true);
        Assert.Equal("F8", Shown());
    });

    /// <summary>Cancel gives the keys back, OK writes them into the player's file.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheKeysAreKeptWithOk() => WithKeys(both =>
    {
        string Now() => both.Here.Rows.First(static r => r is { Kind: EnbModernOptionKind.Keys, Enabled: true }).Choices![1];
        void Give()
        {
            both.Here.WaitForKey(both.Here.Rows.First(static r => r is { Kind: EnbModernOptionKind.Keys, Enabled: true }).Id, 2);
            both.Here.Take(new EnbInputEvent { Key = 0x78, Flags = 0x700 });
            both.Here.Take(new EnbInputEvent { Key = 0x78, Flags = 0x1700 });
            Assert.Equal("Ctrl-Alt-Shift-F9", Now());
        }

        Give();
        both.Here.Cancel();
        Assert.DoesNotContain("F9", both.Disk.Text);
        both.Open();
        both.Here.Select("controls");
        Assert.NotEqual("Ctrl-Alt-Shift-F9", Now());
        Give();
        both.Here.Ok();
        Assert.Contains("^$@F9", both.Disk.Text);
        both.Open();
        both.Here.Select("controls");
        Assert.Equal("Ctrl-Alt-Shift-F9", Now());
    });

    /// <summary>It comes with the client's own menu, stands for it and goes with it, and its ways out are that menu's: the options go into their file, and the credits come.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItComesAndGoesWithTheClientsMenu() => With(both =>
    {
        both.Here.Step();
        Assert.Equal((false, 0u, ""), (both.Here.IsOpen, (uint)both.Here.Over, both.Here.Category));
        Assert.Empty(both.Here.Rows);
        both.Modern = false;
        Page<EnbOptionsMenuWindow>(both.S, 1);
        both.Here.Step();
        Assert.False(both.Here.IsOpen);
        both.Modern = true;
        both.Here.Step();
        Assert.Equal((true, both.Menu.Key, "camera", "SR_scifielectronic40.wav"), (both.Here.IsOpen, both.Here.Over, both.Here.Category, string.Join(" ", both.Sounds)));
        both.Modern = false; // he switches it off in the window itself
        both.Here.Step();
        Assert.True(both.Here.IsOpen);
        both.Modern = true;

        both.Sounds.Clear();
        both.Here.Select("camera"); // it is there
        Assert.Empty(both.Sounds);
        both.Here.Select("labels");
        Assert.Equal(("labels", "Roll_Select02b.wav"), (both.Here.Category, string.Join(" ", both.Sounds)));

        foreach (bool ok in (bool[])[true, false])
        {
            if (!both.Here.IsOpen) both.Open();
            var menu = both.Menu;
            both.S.Sounds.Clear();
            if (ok) both.Here.Ok();
            else both.Here.Cancel();
            Assert.False(both.Here.IsOpen);
            both.Here.Step(); // the menu has closed, and the chat lets go of it with its next step
            Assert.False(both.Here.IsOpen);
            Done(both.S, menu, 0);
            Assert.Equal(1, both.Disk.Written);
        }

        both.Open();
        var last = both.Menu;
        both.S.Sounds.Clear();
        both.Here.Select("credits");
        Assert.False(both.Here.IsOpen);
        Done(both.S, last, 11);

        // Another page of the client's comes in its place, or the session ends: what was not kept is gone.
        foreach (bool ends in (bool[])[true, false])
        {
            both.Open();
            both.Here.Select("sound");
            float before = both.Number("Sound_Music");
            both.Here.Slide(both.Here.Rows[0].Id, before > 50 ? 7 : 77);
            Assert.NotEqual(before, both.Number("Sound_Music"));
            if (ends) both.Here.Leave();
            else
            {
                both.S.Panel.CloseOptionsPage();
                both.Here.Step();
            }

            Assert.False(both.Here.IsOpen);
            Assert.Equal(before, both.Number("Sound_Music"));
        }
    });

    /// <summary>What is seen at once, what Cancel gives back, and what OK or another category keeps, of retail's options.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void RetailsOptionsAreKeptWithOk() => With(both =>
    {
        void Change()
        {
            for (int i = 0; i < both.Here.Rows.Count; i++)
                if (both.Here.Rows[i] is { Enabled: true } row)
                {
                    if (row.Kind == EnbModernOptionKind.Check) both.Here.Toggle(row.Id);
                    else if (row.Kind == EnbModernOptionKind.Slider) both.Here.Slide(row.Id, 40 + i);
                }
        }

        foreach (var (category, numbers, switches, atOnce) in new (string, string[], string[], bool)[] { ("camera", [], s_cameras, false), ("interface", ["Interface_Tooltip_Delay"], [], false), ("sound", s_sounds, ["Doppler_Enabled"], true), ("graphics", s_graphics, ["Graphics_Default"], true) })
        {
            string State() => string.Join(" ", numbers.Select(n => both.Number(n).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Concat(switches.Select(n => both.Is(n).ToString())));
            both.S.Client.Options!.FindBoolean("Graphics_Default"u8)->Value = 1; // its switch first, then its sliders
            for (int i = 0; i < numbers.Length; i++) both.S.Client.Options!.FindFloat(Encoding.ASCII.GetBytes(numbers[i]))->Value = 20.25f + i; // no whole number: as it was, not as the slider shows it
            string before = State();
            both.Open();
            both.Here.Select(category);
            Change();
            Assert.Equal((category, atOnce), (category, before != State()));
            both.Here.Cancel();
            Assert.Equal((category, before), (category, State()));

            both.Open();
            both.Here.Select(category);
            Change();
            both.Here.Select(category == "camera" ? "social" : "camera"); // keeps it, and its file is written now
            string kept = State();
            Assert.NotEqual(before, kept);
            Assert.DoesNotContain("20.25", kept);
            both.Here.Cancel();
            Assert.Equal(kept, State());
        }

        Assert.Contains("Interface_Tooltip_Delay", both.Disk.Text);
        Assert.Contains("40.000000", both.Disk.Text);
    });

    /// <summary>The graphics card, the window and the better graphics: begun, seen at once, and kept or given back with their page; what changes meanwhile is shown, and a quiet frame gives the same list.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheDisplay() => With(both =>
    {
        var display = both.Display;
        both.Open();
        both.Here.Select("graphics");
        Assert.Equal(["begin"], display.Did);
        int size = both.Row("Resolution"), whose = both.Row("Display settings for"), card = both.Row("Graphics card");
        both.Here.Choose(both.Here.Rows[size].Id, 2);
        both.Here.Choose(both.Here.Rows[whose].Id, 1);
        both.Here.Choose(both.Here.Rows[card].Id, 2);
        Assert.Equal((s_sizes[2], true, "b"), (display.Size, display.IsOwn, display.Card));
        Assert.Equal(("Windowed 1024 x 768", "Somebody", "Another card"), (both.Here.Rows[size].ValueText, both.Here.Rows[whose].ValueText, both.Here.Rows[card].ValueText));
        both.Here.Choose(both.Here.Rows[whose].Id, 0);
        display.CanChoose = false;
        both.Here.Choose(both.Here.Rows[whose].Id, 1);
        Assert.False(display.IsOwn);

        var rows = both.Here.Rows;
        Assert.Same(rows, both.Here.Rows);
        display.IsCardAtRestart = true;
        Assert.Equal("Another card (after restart)", both.Here.Rows[card].ValueText);
        display.Size = new(1111, 700, EnbDisplayMode.Windowed); // he took its edge; the first of the list then
        Assert.Equal("Borderless fullscreen", both.Here.Rows[size].ValueText);
        display.Character = "";
        Assert.Equal(["System", "Character"], both.Here.Rows[whose].Choices!);
        Assert.Null(both.Here.Error);
        display.Fault = "It does not work";
        Assert.NotSame(rows, both.Here.Rows);
        Assert.Equal("It does not work", both.Here.Error);
        both.Here.Select("advanced");
        Assert.Equal(["begin", "commit", "begin"], display.Did);

        both.Here.Toggle(both.Here.Rows[0].Id);
        Assert.Equal(!EnbEnhancedGraphicsOptions.Default.Enabled, display.Enhanced.Enabled);
        // The limit in front: a number of his own, and off, which says what it is then.
        both.Here.Slide(both.Here.Rows[7].Id, EnbOptionDisplayWindow.RateOf(144));
        Assert.Equal(((true, 144), "144"), (display.Foreground, both.Here.Rows[7].ValueText));
        both.Here.Toggle(both.Here.Rows[6].Id);
        Assert.Equal(((false, 144), "Frame rate cap: " + EnbOptionDisplayWindow.NoLimit, false, (false, 60)), (display.Foreground, both.Here.Rows[6].Label, both.Here.Rows[7].Enabled, display.Background));
        both.Here.Toggle(both.Here.Rows[8].Id);
        both.Here.Slide(both.Here.Rows[9].Id, 0);
        Assert.Equal((true, 10), display.Background);
        both.Here.Choose(both.Here.Rows[10].Id, 2);
        both.Here.Choose(both.Here.Rows[11].Id, 2);
        Assert.Equal((1.25, "Better"), (display.UiScale, display.Textures));
        Assert.Equal("System", both.Here.Rows[10].Choices![0]);
        both.Here.Cancel();
        Assert.Equal(["begin", "commit", "begin", "cancel"], display.Did);
        display.Cards = [(null, "Automatic"), ("a", "One card")];
        both.Open();
        both.Here.Select("graphics");
        Assert.DoesNotContain(both.Here.Rows, static r => r.Label == "Graphics card");
        both.Here.Ok();
        Assert.Equal("commit", display.Did[^1]);
    });

    /// <summary>Not in the original client: they hold as soon as they are clicked, Cancel gives them back, and what is kept lies over what others changed meanwhile.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NextsOptionsAreKeptWithOk() => With(both =>
    {
        both.Open();
        both.Here.Select("quality");
        // What hangs on the mouse in a station stands below it, and can be changed only with it.
        int look = both.Row("Mouse look and strafing in stations");
        (string, int, bool, bool) Letters() => both.Here.Rows[look + 2] is var its ? (its.Label, its.Indent, its.Enabled, its.On) : default;
        Assert.Equal(look + 1, both.Row("Mouse look speed"));
        Assert.Equal(("Walk with W, A, S and D", 1, true, true), Letters());
        both.Here.Toggle(both.Here.Rows[look].Id);
        Assert.Equal(("Walk with W, A, S and D", 1, false, true), Letters());
        both.Here.Toggle(both.Here.Rows[look].Id);
        both.Here.Toggle(both.Here.Rows[look + 2].Id);
        Assert.Equal((("Walk with W, A, S and D", 1, true, false), false), (Letters(), both.Own.Now.StationLetterKeys));
        both.Here.Toggle(both.Here.Rows[both.Row("Auto-accept trade")].Id);
        both.Here.Slide(both.Here.Rows[both.Row("Mouse look speed")].Id, 0);
        both.Here.Slide(both.Here.Rows[both.Row("Encounter pause")].Id, 9);
        Assert.Equal((true, 25, false, 25), (both.Own.Now.AutoAcceptTrade, both.Own.Now.LookSpeedPercent, both.Own.Kept.Quality.AutoAcceptTrade, both.Own.Kept.Multibox.EncounterPauseSeconds));
        both.Here.Cancel();
        Assert.Equal((s_some.Quality, s_some), (both.Own.Now, both.Own.Kept));

        both.Open();
        both.Here.Select("quality");
        both.Here.Toggle(both.Here.Rows[both.Row("Auto-accept trade")].Id);
        both.Here.Slide(both.Here.Rows[both.Row("Mouse look speed")].Id, 0);
        both.Here.Slide(both.Here.Rows[both.Row("Encounter pause")].Id, 9);
        both.Keeper.Kept = both.Keeper.Kept with { AutoPilot = true, Multibox = both.Keeper.Kept.Multibox with { ShowDamageMeter = true } }; // the button of the meter
        both.Here.Select("labels");
        Assert.Equal(s_some with { AutoPilot = true, Quality = s_some.Quality with { AutoAcceptTrade = true, StationLookSpeed = 25 }, Multibox = s_some.Multibox with { ShowDamageMeter = true, EncounterPauseSeconds = 10 } }, both.Own.Kept);
        both.Here.Select("quality");
        both.Here.Toggle(both.Here.Rows[both.Row("Auto form up")].Id);
        both.Keeper.Kept = both.Keeper.Kept with { Quality = both.Keeper.Kept.Quality with { StationLookSpeed = 200, MissionTracker = false } }; // another client of his
        both.Here.Select("labels");
        Assert.True(both.Own.Kept.Quality is { StationLookSpeed: 200, MissionTracker: false, AutoFormUp: true });
        both.Here.Toggle(both.Here.Rows[1].SideId!);
        both.Here.Select("modern");
        Assert.Equal(s_some.Quality.HiddenIconKinds ^ 1, both.Own.Kept.Quality.HiddenIconKinds);
        foreach (string label in (string[])["Gutter rail at the screen edges", "Show the time of each message", "Keep chat history between sessions", "Save a chat log of every session", "Enable Modern UI"]) both.Here.Toggle(both.Here.Rows[both.Row(label)].Id);
        Assert.True(both.Own.Now is { HideGutterRail: true, ChatTimes: false, ChatKeepHistory: true, ChatSaveLogs: true, ModernUi: false });
        Assert.True(both.Own.Kept.Quality.ModernUi);
        both.Here.Press(both.Here.Rows[^1].Id);
        Assert.Equal(1, both.Logs);
        both.Here.Select("sound");
        Assert.True(both.Own.Kept.Quality is { HideGutterRail: true, ChatTimes: false, ChatKeepHistory: true, ChatSaveLogs: true, ModernUi: false });
        both.Here.Toggle(both.Here.Rows[^1].Id);
        Assert.True(both.Own.Now.MuteBackgroundAudio);
        both.Here.Cancel();
        Assert.False(both.Own.Now.MuteBackgroundAudio);
        both.Open();
        both.Here.Select("sound");
        both.Here.Toggle(both.Here.Rows[^1].Id);
        both.Here.Ok();
        Assert.True(both.Own.Kept.Quality.MuteBackgroundAudio);
    });
}
