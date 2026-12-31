using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the screen of the name and the galaxy has of the login task (tsk_login.cpp).</summary>
public unsafe interface IEnbShardTask : IEnbCharacterViewTask
{
    /// <summary>+0x28: the screen before this one.</summary>
    int ModeBefore28 { get; }
    /// <summary>+0x1D: the characters of the account have come (after one was made, too).</summary>
    bool Answered1D { get; }
    /// <summary>+0x20: 0 no answer, 1 the character is made, else an error; +0x1090: its code.</summary>
    int Answer20 { get; set; }
    int Error1090 { get; set; }
    /// <summary>+0xF70: the servers, a std::list by its own node.</summary>
    EnbGlobalServerNode* Servers { get; }
    /// <summary>vt+0x48 007689E0(looks, ship, server, without the tutorial): asks the server for the character.</summary>
    void Create(EnbClientAvatarData looks, EnbShipData* ship, int server, bool skipsTutorial);
    /// <summary>vt+0x54: the screen after this one.</summary>
    void GoNext();
    /// <summary>vt+0x58: the one before.</summary>
    void GoBack();
    /// <summary>vt+0x60(mode, 0).</summary>
    void SetMode(int mode);
    /// <summary>Whether the player has been through the beginner's tutorial: who has can leave it out. Retail keeps it as a file, tutorial.dat, beside the client (006AD4B0, 006AD3E0); Next has it in its
    /// own preferences (IntroductoryTutorialCompleted), and that is what this reads and writes.</summary>
    bool TutorialCompleted { get; set; }
}

/// <summary>The name of a new character and the galaxy it will live in (0xEC bytes, vtable 00AF76A0; ui_shard.cpp 00615A50..00618150), a window on <see
/// cref="EnbCharacterView"/> with the model FE02A: at most six galaxies at once, the emptiest first, each with how full it is. Type: base +0x84, +0xEC. <para>Next's own:
/// the first galaxy is chosen at the start (retail: none).</para> <para>Not called and not ported: 006172A0, 00617660, 006179D0, 00617A10, 00617AA0,
/// 00617B20.</para></summary>
public sealed unsafe class EnbShardInterface : EnbInterfaceWindow
{
    /// <summary>How many galaxies are seen at once.</summary>
    public const int Rows = 6;
    /// <summary>What a button does; 1 to 6 choose a galaxy.</summary>
    public const int ActionSkip = 7, ActionName = 8, ActionAccept = 9, ActionBack = 10, ActionQuit = 12, ActionUp = 13, ActionDown = 14;
    /// <summary>The places of three buttons in <see cref="ButtonsA0"/>.</summary>
    private const int Skip = 6, Name = 7, Accept = 8;
    private const float Dimmed = 0.33f;

    private static ReadOnlySpan<byte> LayoutFile => "fa_fe02a.ini\0"u8;
    /// <summary>00B8909C: what stands in the box before a name does.</summary>
    private static ReadOnlySpan<byte> Prompt => "Click to set Name\0"u8;

    /// <summary>00B8901C, and 00B89090 for the two arrows. (The button that accepts is called button_cancel in the model.)</summary>
    private static readonly string[] s_buttons =
        ["button_shard00", "button_shard01", "button_shard02", "button_shard03", "button_shard04", "button_shard05", "skip", "name", "button_cancel", "exit", "button_up", "button_down"];

    /// <summary>00B89048: the texts of the first ten.</summary>
    private static ReadOnlySpan<byte> ButtonText(int button) => button switch
    {
        0 => "Galaxy00_fe02a\0"u8,
        1 => "Galaxy01_fe02a\0"u8,
        2 => "Galaxy02_fe02a\0"u8,
        3 => "Galaxy03_fe02a\0"u8,
        4 => "Galaxy04_fe02a\0"u8,
        5 => "Galaxy05_fe02a\0"u8,
        Skip => "Skip_fe02a\0"u8,
        Name => "Name_fe02a\0"u8,
        Accept => "Accept_fe02a\0"u8,
        _ => "Back_fe02a\0"u8,
    };

    /// <summary>00B89074: how full each is.</summary>
    private static ReadOnlySpan<byte> LoadText(int row) => row switch
    {
        0 => "Pop00_fe02a\0"u8,
        1 => "Pop01_fe02a\0"u8,
        2 => "Pop02_fe02a\0"u8,
        3 => "Pop03_fe02a\0"u8,
        4 => "Pop04_fe02a\0"u8,
        _ => "Pop05_fe02a\0"u8,
    };

    /// <summary>+0x84.</summary>
    public readonly EnbCharacterView View84;
    /// <summary>+0x88.</summary>
    public readonly IEnbShardTask Task88;
    /// <summary>+0x8C: the galaxy in the first row; +0x90: the one that is chosen, -1 none.</summary>
    public int First8C, Chosen90 = -1;
    /// <summary>+0x94: where the way out leads: <see cref="ActionAccept"/> or <see cref="ActionBack"/>.</summary>
    public int WayOut94;
    /// <summary>+0x98: the box of the name.</summary>
    public EnbTextGadget? Name98;
    /// <summary>+0x9C: there is a name; +0x9D: the tutorial is left out; +0x9E: that may be chosen.</summary>
    public bool Named9C, Skips9D, MaySkip9E;
    /// <summary>+0xA0: the ten buttons; +0xC8: up and down.</summary>
    public readonly EnbUiButtonGadget?[] ButtonsA0 = new EnbUiButtonGadget?[10];
    public readonly EnbUiButtonGadget?[] ArrowsC8 = new EnbUiButtonGadget?[2];
    /// <summary>+0xD1: a question is on the screen; +0xD2: the window comes in; +0xD3: it goes. (+0xD0, +0xD4 and +0xD5 are never set.)</summary>
    public bool AskedD1, ComesD2, GoesD3;
    /// <summary>+0xD8: the galaxies, the emptiest first.</summary>
    private EnbHeapVector<EnbGlobalServerInfo> _galaxiesD8;
    /// <summary>+0xE8: the character was asked for.</summary>
    public bool WaitsE8;

    /// <summary>How many galaxies there are to choose from.</summary>
    public int GalaxyCount => _galaxiesD8.Count;
    /// <summary>For tests: for how many it has room; 0 once it is freed.</summary>
    internal int GalaxyRoom => _galaxiesD8.Room;

    /// <summary>00615A50(view, layer) (RET 8; raw). From the screen of the characters (mode 2) it comes with the narrator's stage.</summary>
    public EnbShardInterface(EnbCharacterView view, IEnbSceneClass? scene, IEnbShardTask task) : base(view, scene, 0xEC)
    {
        View84 = view;
        Task88 = task;
        _galaxiesD8.Construct();
        var layer = new EnbRenderLayer();
        layer.SetScene(scene);
        layer.SetCamera(view.GetUiCamera());
        var sort = new EnbLocalInterfaceSort(this);
        try { Make(in layer); }
        finally
        {
            sort.Close();
            layer.Release();
        }
    }

    private void Make(in EnbRenderLayer layer)
    {
        var view = View84;
        view.DropMarkedModels();
        view.SetModel(0, "FE02A");
        view.Camera68!.SetClipPlanes(1f, 1000f);
        if (Task88.ModeBefore28 == 2)
        {
            view.SetModel(3, "comp00a");
            view.SetRace(view.Looks88.ReadInt32(0x10), true);
            view.SetModel(4, "FE_NAR_AGG");
            view.ShowPlatform(false);
        }
        view.ShowNarrator();
        if (view.Narrator198?.IsBodyHidden() == true) view.SetNarratorAway(false);
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
        // Not as in retail, which goes on without the model and ends: SetModel has told it, the window stays empty.
        if (view.Models1B8[0] is { } model)
        {
            EnbAttachedTexts.Instance!.Add(model);
            for (int i = 0; i < s_buttons.Length; i++)
            {
                if (model.GetSubObjectByName(s_buttons[i]) is not { } part) continue; // retail does not ask
                EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
                var button = new EnbUiButtonGadget(part, in layer, 0x55, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
                if (i < 10) ButtonsA0[i] = button;
                else ArrowsC8[i - 10] = button;
                Gadgets64.Add(button, i < 10 ? i + 1 : i + 3, View48, true, true);
                part.ReleaseRef();
            }
            // Letters only: 00B08CAC and 00B08C9C.
            Name98 = new EnbTextGadget(this, 0x14, ButtonText(Name), model, EnbTextGadget.Centred | 8, null);
            SetName(Prompt);
            Name98.SetView(in layer);
            Gadgets64.Add(Name98, 0xF, View48, true, true);
        }
        AddKey(0x1B, ActionQuit);
        AddKey(0xD, ActionAccept);
        FindGalaxies();
        if (view.SetPlay(0, "FE02A.FE02A-1")) view.PlayOnce(0, false);
        EnbRslSoundSystem.LoadAudioResource("fontshoosh.wav"u8, 2);
        ComesD2 = true;
        Dim();
        Task88.Answer20 = 0;
        Task88.Error1090 = 0;
        MaySkip9E = Task88.TutorialCompleted;
    }

    private void AddKey(ushort key, int action)
    {
        var e = new EnbInputEvent { Key = key };
        Keys4C.Add(in e, action);
    }

    /// <summary>vt+0 00616060 -> 00616090 (raw).</summary>
    protected override void Destruct()
    {
        CloseBase();
        Let(ButtonsA0);
        Let(ArrowsC8);
        if (Name98 is not null) EnbGadget.Destroy(Name98);
        Name98 = null;
        EnbAttachedTexts.Instance!.Remove(View84.Models1B8[0]);
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, LayoutFile);
        View84.DropModel(0);
        _galaxiesD8.Destruct();
        base.Destruct();
    }

    private static void Let(EnbUiButtonGadget?[] buttons)
    {
        foreach (ref var button in buttons.AsSpan())
        {
            if (button is null) continue;
            EnbGadget.Destroy(button);
            button = null;
        }
    }

    // ---- the galaxies ----

    /// <summary>006176F0 (raw): the servers that can be chosen (+0x5C), by how many are on them (+0x54), those with as many in the order they came. (Retail goes over a copy of the list.)</summary>
    private void FindGalaxies()
    {
        _galaxiesD8.Clear();
        var head = Task88.Servers;
        for (var node = head == null ? null : head->Next; node != head; node = node->Next)
        {
            if (node->Server.Field5C == 0) continue;
            int at = 0;
            while (at < _galaxiesD8.Count && (uint)_galaxiesD8.Entries[at].Field54 <= (uint)node->Server.Field54) at++;
            _galaxiesD8.Insert(at, &node->Server);
        }
        if (_galaxiesD8.Count != 0) Chosen90 = 0; // Next's own
        ShowGalaxies();
    }

    /// <summary>00616DA0 (raw): the six rows from +0x8C on: the name, how full it is ("FULL" from nine tenths of its room on), the chosen one flashes; the rows that are left are empty.</summary>
    private void ShowGalaxies()
    {
        if (View84.Models1B8[0] is not { } model) return;
        var texts = EnbAttachedTexts.Instance!;
        Span<byte> full = stackalloc byte[0x20];
        for (int row = 0; row < Rows; row++)
        {
            int at = First8C + row;
            bool chosen = false;
            if (at < _galaxiesD8.Count)
            {
                ref var galaxy = ref _galaxiesD8.Entries[at];
                fixed (byte* name = galaxy.Name) texts.SetText(ButtonText(row), new ReadOnlySpan<byte>(name, 0x41), model, 0);
                float room = (float)((uint)galaxy.Field58 * (double)0.9f);
                if (room == 0f) room = 1f;
                float percent = (float)(galaxy.Field54 / (double)room) * 100f;
                full.Clear();
                if (percent < 100f)
                {
                    var line = new EnbCrtSnprintf(full, "%.0f%% full"u8);
                    line.Float(percent);
                    line.End();
                }
                else "FULL"u8.CopyTo(full);
                texts.SetText(LoadText(row), full, model, 0);
                chosen = at == Chosen90;
            }
            else
            {
                texts.SetText(ButtonText(row), "\0"u8, model, 0);
                texts.SetText(LoadText(row), "\0"u8, model, 0);
            }
            if (ButtonsA0[row] is not { } button) continue;
            if (chosen)
            {
                button.StartFlash(false, null);
                button.Flags2C |= 0x800;
            }
            else
            {
                button.StopFlash();
                button.Flags2C &= ~0x800u;
            }
        }
        ShowArrows();
    }

    /// <summary>00617190 (raw): up when there are some above, down when there are some below.</summary>
    private void ShowArrows()
    {
        Show(ArrowsC8[0], First8C != 0);
        Show(ArrowsC8[1], First8C < _galaxiesD8.Count - Rows);

        static void Show(EnbUiButtonGadget? arrow, bool on)
        {
            arrow?.SetEnabled(on);
            arrow?.SetHidden(!on);
        }
    }

    // ---- the frame ----

    /// <summary>vt+0x60 00616220 (raw): whether there is a name (its box turns green, the button that accepts comes on when a galaxy is chosen too); the screen; and what is typed has one capital
    /// and small letters after it. (Retail loses the copies of the name it makes.)</summary>
    public override void Step()
    {
        if (!AskedD1 && !ComesD2 && !GoesD3 && !WaitsE8 && Name98 is { } box && ButtonsA0[Accept] is { } accept)
        {
            bool typed = box.GetLength() != 0;
            if (accept.IsEnabled() && !typed) NoName();
            if (!accept.IsEnabled() && typed && EnbTextStyleManager.StrCmp(new ReadOnlySpan<byte>(box.Text30->Text00, box.GetLength() + 1), Prompt) != 0)
            {
                Named9C = true;
                PaintName("co0102nw_gd.tga");
                MakeReady();
            }
        }
        StepScreen();
        if (Name98 is not { } name) return;
        if (name.Active3C)
        {
            Span<byte> text = stackalloc byte[0x11];
            Normalize(new ReadOnlySpan<byte>(name.Text30->Text00, name.GetLength()), text);
            SetName(text);
        }
        name.Update();
    }

    private void NoName()
    {
        Named9C = false;
        PaintName("co0102nw.tga");
        MakeReady();
    }

    private void SetName(ReadOnlySpan<byte> text)
    {
        fixed (byte* p = text) Name98?.SetText(p, false);
    }

    private void PaintName(string file)
    {
        if (EnbW3DAssetManager.Instance!.GetTexture(file, 0, 0, true) is not { } texture) return;
        EnbClientAvatarObject.ReplaceMaterialTexture(ButtonsA0[Name]?.Object30, texture, 0);
        texture.ReleaseRef();
    }

    /// <summary>004BE9D0(name) (raw): at most 16 letters, the first a capital, the others small. The place has 17.</summary>
    public static void Normalize(ReadOnlySpan<byte> name, Span<byte> to)
    {
        int end = name.IndexOf((byte)0);
        if (end >= 0) name = name[..end];
        if (name.Length > 0x10) name = name[..0x10];
        to.Clear();
        for (int i = 0; i < name.Length; i++)
            to[i] = i == 0 ? (byte)(name[i] is >= (byte)'a' and <= (byte)'z' ? name[i] - 0x20 : name[i]) : (byte)(name[i] is >= (byte)'A' and <= (byte)'Z' ? name[i] + 0x20 : name[i]);
    }

    // The model's movement is through; one that has none is (retail waits for good).
    private bool IsThrough() => View84.Plays1D4[0].Animation is null || View84.TakeEnded(0);

    /// <summary>00616A10 (raw): it is there: the narrator tells what to do. He has said that all is good: the way out. The answer of the server: good, or what is wrong with the name, which is taken
    /// away. A question on the screen: the window waits, and can be used again after it.</summary>
    private void StepScreen()
    {
        var narrator = View84.Narrator198;
        if (ComesD2 && IsThrough())
        {
            ComesD2 = false;
            MakeReady();
            if (Chosen90 is >= 0 and < Rows) ButtonsA0[Chosen90]?.StartFlash(false, null); // Next's own, too: Dim has ended the flash of the first one
            narrator?.Narrate("ChooseShard\0"u8, false);
        }
        if (EnbTutorialManager.Current?.TakeFinished("AllGood\0"u8) == true)
        {
            if (View84.SetPlay(0, "FE02A.FE02A-2")) View84.PlayOnce(0, false);
            EnbRslSoundSystem.LoadAudioResource("fontshoosh.wav"u8, 2);
            GoesD3 = true;
            View84.SetNarratorAway(true);
        }
        if (GoesD3 && IsThrough())
        {
            GoesD3 = false;
            if (WayOut94 == ActionBack)
            {
                if (Task88.ModeBefore28 == 2) Task88.SetMode(2);
                else Task88.GoBack();
                View84.DropNarrator();
            }
            else if (WayOut94 == ActionAccept)
            {
                Task88.GoNext();
                Task88.TutorialCompleted = true;
            }
        }
        if (Task88.Answer20 == 1)
        {
            if (Task88.Answered1D)
            {
                Task88.Answer20 = 0;
                Task88.Error1090 = 0;
                narrator?.Narrate("AllGood\0"u8, true);
            }
        }
        else if (Task88.Answer20 != 0)
        {
            SetName(Prompt);
            PaintName("co0102nw.tga");
            Named9C = false;
            var wrong = Task88.Error1090 switch
            {
                8 => "NameTaken\0"u8,
                9 => "NameWithNumbers\0"u8,
                10 => "NameTooShort\0"u8,
                11 => "NameNoVowels\0"u8,
                12 => "NameRepeatCharacters\0"u8,
                13 => "NameRestricted\0"u8,
                _ => default,
            };
            if (!wrong.IsEmpty) narrator?.Narrate(wrong, true);
            Task88.Answer20 = 0;
            Task88.Error1090 = 0;
        }
        if (View84.StepQuitQuestion()) WaitsE8 = false;
        if (View84.Object34 is IEnbViewQuestion { Open7C: true })
        {
            if (AskedD1) return;
            AskedD1 = true;
            Dim();
        }
        else if (AskedD1)
        {
            AskedD1 = false;
            MakeReady();
            WaitsE8 = false;
        }
    }

    // ---- what the player does ----

    /// <summary>vt+0x68 006164E0(action) (RET 4; raw): nothing while the window comes, waits or goes; each with a click, those that are none too.</summary>
    public override bool OnAction(int action)
    {
        if (AskedD1 || ComesD2 || GoesD3 || WaitsE8) return false;
        EnbRslSoundSystem.LoadAudioResource("ButtonClick02.wav"u8, 2);
        switch (action)
        {
            case >= 1 and <= Rows:
                Chosen90 = First8C + action - 1;
                ShowGalaxies();
                MakeReady();
                break;
            case ActionSkip:
                Skips9D = !Skips9D;
                if (View84.Models1B8[0] is { } model)
                    EnbAttachedTexts.Instance!.Get(ButtonText(Skip), model).SetTextWidgetText(Skips9D ? "Skipping Beginner Tutorial\0"u8 : "Playing with Beginner Tutorial\0"u8, 0);
                break;
            case ActionName:
                Name98?.SetActive(true);
                Name98?.SetText(null, false);
                NoName();
                break;
            case ActionAccept:
                AskForTheCharacter();
                break;
            case ActionBack:
                WayOut94 = ActionBack;
                if (View84.SetPlay(0, "FE02A.FE02A-1")) View84.PlayOnce(0, true);
                Name98?.SetActive(false);
                GoesD3 = true;
                View84.Narrator198?.StopTalking();
                View84.SetNarratorAway(true);
                Dim();
                break;
            case ActionQuit:
                View84.AskToQuit();
                AskedD1 = true;
                break;
            case ActionUp:
                if (First8C == 0) break;
                First8C--;
                ShowGalaxies();
                break;
            case ActionDown:
                if (First8C >= _galaxiesD8.Count - Rows) break;
                First8C++;
                ShowGalaxies();
                break;
            default:
                return false;
        }
        return true;
    }

    /// <summary>0061667E..006167B5 (raw), with 004C1460: with a name and a galaxy: the name goes into the looks (+0xD4, 0x14 bytes), and the task asks for the character. (The report of line 0x2C3
    /// cannot come: the choice was looked at before.)</summary>
    private void AskForTheCharacter()
    {
        if (!Named9C || (uint)Chosen90 >= (uint)_galaxiesD8.Count || Name98 is not { } box) return;
        WayOut94 = ActionAccept;
        box.SetActive(false);
        Dim();
        Span<byte> name = stackalloc byte[0x14];
        name.Clear();
        Normalize(new ReadOnlySpan<byte>(box.Text30->Text00, Math.Min(box.GetLength(), 0x13)), name);
        name.CopyTo(View84.Looks88.Bytes.AsSpan(0xD4, 0x14));
        Task88.Create(View84.Looks88, View84.Ship244, _galaxiesD8.Entries[Chosen90].Field48, Skips9D);
        WaitsE8 = true;
    }

    /// <summary>00617310 (raw): the buttons and their texts, but not "skip" before the tutorial was played, not the rows without a galaxy, and the one that accepts only with a name and a galaxy. The
    /// texts of how full they are stay as <see cref="Dim"/> has left them.</summary>
    private void MakeReady()
    {
        if (View84.Models1B8[0] is not { } model) return;
        var texts = EnbAttachedTexts.Instance!;
        for (int i = 0; i < ButtonsA0.Length; i++)
        {
            if (i == Skip && !MaySkip9E || ButtonsA0[i] is not { } button) continue;
            button.SetEnabled(true);
            Show(texts.Get(ButtonText(i), model), 1f);
        }
        for (int row = 0; row < Rows; row++)
        {
            bool there = First8C + row < _galaxiesD8.Count;
            if (!there) ButtonsA0[row]?.SetEnabled(false);
            texts.Get(LoadText(row), model).SetHidden(!there);
        }
        if (Name98?.Text44 is { } name) Show(name, 1f);
        foreach (var arrow in ArrowsC8) arrow?.SetEnabled(true);
        if (Named9C && (uint)Chosen90 < (uint)_galaxiesD8.Count) return;
        ButtonsA0[Accept]?.SetEnabled(false);
        Show(texts.Get(ButtonText(Accept), model), Dimmed);
    }

    /// <summary>00617540 (raw): nothing can be used.</summary>
    private void Dim()
    {
        if (View84.Models1B8[0] is not { } model) return;
        var texts = EnbAttachedTexts.Instance!;
        for (int i = 0; i < ButtonsA0.Length; i++)
        {
            if (ButtonsA0[i] is not { } button) continue;
            button.SetEnabled(false);
            Show(texts.Get(ButtonText(i), model), Dimmed);
        }
        for (int row = 0; row < Rows; row++) Show(texts.Get(LoadText(row), model), Dimmed);
        if (Name98?.Text44 is { } name) Show(name, Dimmed);
        foreach (var arrow in ArrowsC8) arrow?.SetEnabled(false);
    }

    private static void Show(EnbInterfaceTextElementRenderObj text, float part)
    {
        text.Field2FC = part;
        text.Byte4C5 = 0;
    }
}
