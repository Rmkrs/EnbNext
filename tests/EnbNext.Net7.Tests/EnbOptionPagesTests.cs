using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbChatPanelTests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The pages of the options with their installed models and texts, as the chat makes them (<see cref="EnbChatPanel.SetNextOptionsPage"/> and its step).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbOptionPagesTests : IDisposable
{
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;
    private readonly IEnbFileFactory? _writing = EnbIniClass.WritingFiles;

    public void Dispose()
    {
        EnbInputHandlers.Host = _host;
        EnbIniClass.WritingFiles = _writing;
    }

    internal static void With(Action<Stage> body, params string[] on) => Rig.With(rig =>
    {
        using var s = new Stage(rig, on);
        s.Panel.Real = true;
        s.Frame();
        s.Client.Asked.Clear();
        s.Client.MainView1354!.Client = s.Client;
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
        rig.Said.Clear();
        body(s);
    });

    /// <summary>The page the chat brings in its next frame; every part, text and tooltip of it is there.</summary>
    private static T Next<T>(Stage s) where T : EnbInterfaceWindow
    {
        s.Frame();
        var page = Assert.IsType<T>(s.Panel.Page104);
        Assert.True(page.Open7C && page.View48 == s.View);
        Assert.Empty(s.Rig.Said);
        s.Sounds.Clear();
        return page;
    }

    internal static T Page<T>(Stage s, int page) where T : EnbInterfaceWindow
    {
        s.Panel.CloseOptionsPage();
        s.Panel.SetNextOptionsPage(page);
        return Next<T>(s);
    }

    /// <summary>The page has done its work: closed, let go with the next frame, and this one is asked for.</summary>
    internal static void Done(Stage s, EnbChatPanelBase page, int next, string sound = "Roll_Select02b.wav")
    {
        Assert.Equal((false, 1, sound, next), (page.Open7C, page.Value98, string.Join(" ", s.Sounds), s.Panel.NextPage108));
        s.Panel.SetNextOptionsPage(0);
        s.Frame();
        Assert.Null(s.Panel.Page104);
        Assert.Equal(0, page.Count3C);
    }

    internal static string TextOf(EnbChatPanelBase window, string name) => Rig.TextOf(EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), window.Model84)).Trim();
    internal static bool Seen(EnbRenderObjectGadget? gadget) => gadget is { Object30: { } part } && !part.IsHidden();

    /// <summary>A key as the window's own list of keys has it.</summary>
    internal static int ActionOf(EnbInterfaceWindow window, ushort key, ushort flags = 0)
    {
        var e = new EnbInputEvent { Key = key, Flags = flags };
        var (dispatcher, taken) = (new EnbInputDispatcher(), new Taken());
        window.Keys4C.Show(dispatcher, taken, window);
        dispatcher.Dispatch(in e);
        window.Keys4C.Hide(dispatcher, window);
        dispatcher.Destroy();
        return taken.Id;
    }

    private sealed class Taken : IEnbInputAction
    {
        public int Id = -1;

        public bool Do(int id)
        {
            Id = id;
            return true;
        }
    }

    /// <summary>The buttons from the second on have these texts of the page's model; null: none.</summary>
    internal static void Texts(EnbOptionPage window, params string?[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            Assert.False(EnbGadget.TextOf(window.Button(i + 2)!.GetTooltip()).IsEmpty);
            var text = window.Button(i + 2)!.Text34;
            if (names[i] is not { } name) Assert.Null(text);
            else Assert.Same(EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), window.Model84), text);
        }
    }

    /// <summary>What was written, by the name of its file.</summary>
    internal sealed class Disk
    {
        public readonly EnbControlKeysTests.Disk Files = new();
        public Disk() => EnbIniClass.WritingFiles = Files;
        public int Written => Files.Files.Count;
        public string Text => string.Join("\n", Files.Files.Values.Select(Encoding.Latin1.GetString));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheMenuLeadsToEachPageAndSavesWhenItIsLeft() => With(s =>
    {
        var disk = new Disk();
        var menu = Page<EnbOptionsMenuWindow>(s, 1);
        Texts(menu, "Camera_opt01a", "Control_opt01a", "Interface_opt01a", "Graphics_opt01a", "Sound_opt01a", "Credits_opt01a", "Fonts_opt01a");
        Assert.Equal(9, menu.Gadgets64.Count); // and the background
        for (int id = 1; id <= 8; id++) Assert.True(menu.Button(id)!.IsEnabled() && Seen(menu.Button(id)));
        Assert.Equal((1, -1), (ActionOf(menu, 0x1B), ActionOf(menu, 0xD)));
        Assert.False(menu.OnAction(0) || menu.OnAction(9));
        Assert.True(menu.Open7C);
        int[] next = [4, 8, 7, 5, 6, 11, 12];
        for (int id = 2; id <= 8; id++)
        {
            menu = Page<EnbOptionsMenuWindow>(s, 1);
            Assert.True(menu.OnAction(id));
            Done(s, menu, next[id - 2]);
        }
        Assert.Equal(0, disk.Written);
        s.Client.Options!.FindFloat("Sound_Music"u8)->Value = 12f;
        menu = Page<EnbOptionsMenuWindow>(s, 1);
        Assert.True(menu.OnAction(1));
        Done(s, menu, 0);
        Assert.Equal(1, disk.Written);
        Assert.Contains("12.000000", disk.Text);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true)]
    [InlineData(false)]
    public void TheWayOut(bool alone) => With(s =>
    {
        var disk = new Disk();
        EnbQuitWindow Make()
        {
            if (alone) return Page<EnbQuitWindow>(s, 2);
            var made = new EnbQuitWindow(s.Client, false);
            made.Load();
            made.SetView(s.View, true);
            s.Rig.Said.Clear();
            s.Sounds.Clear();
            return made;
        }
        void Gone(EnbQuitWindow window, int next)
        {
            Assert.Equal((false, 1, "Roll_Select02b.wav", next), (window.Open7C, window.Value98, string.Join(" ", s.Sounds), s.Panel.NextPage108));
            s.Panel.SetNextOptionsPage(0);
            s.Frame();
            if (alone) return;
            window.SetView(null, false);
            window.Release();
        }

        var quit = Make();
        Texts(quit, "cancel_opt02a", "Quit_opt02a", "Login_opt02a", null);
        Assert.Equal((1, 3, 4, 5, -1), (ActionOf(quit, 0x1B), ActionOf(quit, 'Q', 0x400), ActionOf(quit, 'C', 0x400), ActionOf(quit, 'L', 0x400), ActionOf(quit, 'Q')));
        Assert.False(EnbAttachedTexts.Instance!.Get("Note_opt02a\0"u8, quit.Model84).IsHidden());
        Assert.False(quit.OnAction(6) || quit.OnAction(0));
        s.Sounds.Clear();
        Assert.True(quit.OnAction(1));
        Gone(quit, 0);
        quit = Make();
        Assert.True(quit.OnAction(2)); // not: back to the menu, if it came from there
        Gone(quit, alone ? 0 : 1);
        Assert.Equal((0, 0), (disk.Written, s.Client.LogoffKind138C));
        foreach (var (id, where) in ((int, int)[])[(3, 1), (4, 3), (5, 2)])
        {
            disk = new Disk();
            s.Client.LogoffKind138C = 0;
            quit = Make();
            Assert.True(quit.OnAction(id));
            Assert.Equal((where, 1), (s.Client.LogoffKind138C, disk.Written));
            Gone(quit, 0);
        }

        // In a station the ship is safe, and nothing is said about it. It is looked at each time the window opens or gets another view.
        s.Dock(true);
        quit = Make();
        var note = EnbAttachedTexts.Instance.Get("Note_opt02a\0"u8, quit.Model84);
        Assert.True(note.IsHidden());
        s.Dock(false);
        quit.Open();
        quit.SetView(s.View, true);
        Assert.True(note.IsHidden()); // open already, and the same view
        quit.Close();
        quit.Open();
        Assert.False(note.IsHidden());
        s.Dock(true);
        quit.SetView(null, false);
        Assert.True(note.IsHidden());
        if (!alone) quit.Release();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatCannotBeChangedHere() => With(s =>
    {
        var account = Page<EnbOptionsQuestionWindow>(s, 9);
        string title = TextOf(account, "title_opt05a");
        Assert.NotEqual("Screen Resolution Info", title);
        Assert.Equal((1, -1), (ActionOf(account, 0x1B), ActionOf(account, 0xD)));
        Assert.False(account.OnAction(3) || account.OnAction(0));
        s.Sounds.Clear();
        account.OnAction(2);
        Done(s, account, 1);
        account = Page<EnbOptionsQuestionWindow>(s, 9);
        account.OnAction(1);
        Done(s, account, 0);

        var resolution = Page<EnbOptionsQuestionWindow>(s, 10);
        Assert.Equal("Screen Resolution Info", TextOf(resolution, "title_opt05a"));
        var lines = new List<string>();
        for (int i = 0; i < 9; i++)
            if (EnbAttachedTexts.Instance!.Peek(resolution.Model84)!.Find(Encoding.ASCII.GetBytes($"WRAP_message_opt05a_{i}\0")) is { } line) lines.Add(Rig.TextOf(line).Trim());
        Assert.True(lines.Count > 1);
        Assert.Equal("Please exit the game and run EBConfig.exe to reconfigure the resolution settings for the game.", string.Join(" ", lines));
        resolution.OnAction(2);
        Done(s, resolution, 5);
    });

    private static readonly string?[] Channels =
    [
        "Channel_Broadcast", "Channel_General", "Channel_Explorers", "Channel_Private", "Channel_OOC", "Channel_Warriors", "Channel_Group", "Channel_Market", "Channel_Traders", "Channel_Guild", "Channel_Newbie", "Channel_Sentinels",
        "Channel_Local", "Channel_Terran", "Channel_Defenders", null, "Channel_Jenquai", "Channel_Enforcers", null, "Channel_Progen", null,
    ];

    /// <summary>The switches show what is heard. With "OK" each channel that was switched is told to the server, and nothing else; what the server does not have is only the client's own.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheChannels() => With(s =>
    {
        var disk = new Disk();
        var options = s.Client.Options!;
        EnbOptionChannelsWindow Open(bool fromChat = true)
        {
            s.Panel.ClosePage();
            if (fromChat)
            {
                s.Choose(0, "Set Channels");
                s.Rig.Said.Clear();
                s.Sounds.Clear();
                return Assert.IsType<EnbOptionChannelsWindow>(s.Panel.PageF8);
            }
            var made = new EnbOptionChannelsWindow(s.Client, false);
            made.Load();
            made.SetView(s.View, true);
            s.Sounds.Clear();
            return made;
        }
        byte* Value(int i) => &options.FindBoolean(Encoding.ASCII.GetBytes(Channels[i]!))->Value;

        // Each place is its own channel: five pictures tell the twenty one apart.
        for (int bit = 0; bit < 5; bit++)
        {
            for (int i = 0; i < 21; i++) if (Channels[i] is not null) *Value(i) = (byte)(i >> bit & 1);
            var one = Open();
            for (int i = 0; i < 21; i++) if (Channels[i] is not null) Assert.Equal((bit, i, (i >> bit & 1) != 0), (bit, i, one.Switch(i)!.On64));
        }

        for (int i = 0; i < 21; i++) if (Channels[i] is not null) *Value(i) = (byte)(i % 3 == 0 ? 1 : 0);
        var window = Open();
        // Open already: what the player has switched stays.
        window.Switch(0)!.SetOn(false);
        window.Open();
        Assert.False(window.Switch(0)!.On64);
        window.Switch(0)!.SetOn(true);
        for (int i = 0; i < 21; i++)
        {
            var check = window.Switch(i)!;
            Assert.Equal((i, Channels[i] is not null, Channels[i] is not null, Channels[i] is not null && i % 3 == 0), (i, check.IsEnabled(), Seen(check), check.On64));
        }
        Texts(window, "OK_opt06a", "CANCEL_opt06a");
        Assert.Equal(1, ActionOf(window, 0x1B));
        Assert.False(window.OnAction(4) || window.OnAction(26) || window.OnAction(0));
        Assert.True(window.OnAction(5) && window.OnAction(25));
        Assert.Equal("fontclick.wav fontclick.wav", string.Join(" ", s.Sounds));
        s.Sounds.Clear();

        // Nothing was switched, then all, but "Cancel" and Escape say no.
        window.OnAction(2);
        Assert.Empty(s.Client.Asked);
        Assert.Equal((false, 1, 0), (window.Open7C, window.Value98, s.Panel.NextPage108));
        foreach (int no in (int[])[1, 3])
        {
            window = Open();
            for (int i = 0; i < 21; i++) window.Switch(i)!.SetOn(!window.Switch(i)!.On64);
            window.OnAction(no);
            Assert.Equal((false, 1, 0, 0, 1), (window.Open7C, window.Value98, s.Panel.NextPage108, s.Client.Asked.Count, *Value(0)));
        }

        window = Open();
        for (int i = 0; i < 21; i++) window.Switch(i)!.SetOn(!window.Switch(i)!.On64);
        window.OnAction(2);
        for (int i = 0; i < 21; i++) if (Channels[i] is not null) Assert.Equal(i % 3 == 0 ? 0 : 1, *Value(i));
        Assert.Equal(
        [
            "6 General| |", "6 Explorers| |", "6 Out of Context| |", "6 Warriors| |", "6 Market| |", "6 Tradesmen| |", "6 New Players| |", "6 Sentinels| |", "6 Terran| |", "6 Defenders| |", "6 Jenquai| |", "6 Enforcers| |",
            "6 Progen| |",
        ], s.Client.Asked);
        Assert.Contains("Market", s.Texts(0));
        s.Client.Asked.Clear();
        window = Open(false);
        window.Switch(7)!.SetOn(false);
        window.OnAction(2);
        Assert.Equal(["7 Market|-|"], s.Client.Asked);
        Assert.DoesNotContain("Market", s.Texts(0));
        Assert.Equal((1, 0), (s.Panel.NextPage108, disk.Written)); // back to the menu; nothing is saved
        window.SetView(null, false);
        window.Release();
        s.Panel.SetNextOptionsPage(0);
    });

    private static readonly string[] Messages = ["Chat_Tell", "Chat_NPC", "Chat_Tips", "Chat_Status_IC", "Chat_Warnings", "Chat_Errors_IC", "Chat_Attention"], Cameras = ["Camera_Ship", "Camera_Warp", "Camera_Loot", "Camera_Gate", "Camera_Land", "Camera_Dock", "Camera_Bridge"];

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(3)]
    [InlineData(4)]
    public void TheMessagesAndTheCameras(int page) => With(s =>
    {
        var disk = new Disk();
        string[] names = page == 3 ? Messages : Cameras;
        EnbOption<byte>* Option(int i) => s.Client.Options!.FindBoolean(Encoding.ASCII.GetBytes(names[i]));
        for (int bit = 1; bit < 3; bit++) // each place is its own option
        {
            for (int i = 0; i < names.Length; i++) Option(i)->Value = (byte)(i >> bit & 1);
            var one = Page<EnbOptionMessagesWindow>(s, page);
            for (int i = 0; i < names.Length; i++) Assert.Equal((bit, i, (i >> bit & 1) != 0), (bit, i, one.Switch(i)!.On64));
            s.Panel.ClosePage();
        }

        for (int i = 0; i < names.Length; i++) Option(i)->Value = (byte)(i % 2);
        var window = Page<EnbOptionMessagesWindow>(s, page);
        int Uses(string file) => EnbInterfaceLayoutMap.Instance!.Files.Find(file) is { } entry ? entry.UseCount : 0;
        Assert.Equal((page == 3, page == 4), (Uses("fa_opt03a-chat.ini") > 0, Uses("fa_opt03a-camera.ini") > 0)); // the texts are its own
        for (int i = 0; i < 12; i++) Assert.Equal((i, i < 7, i < 7, i < 7 && i % 2 == 1), (i, window.Switch(i)!.IsEnabled(), Seen(window.Switch(i)), window.Switch(i)!.On64));
        Texts(window, "ok_opt03a", "cancel_opt03a");
        Assert.Equal(1, ActionOf(window, 0x1B));
        Assert.True(window.OnAction(5) && window.OnAction(16) && !window.OnAction(17) && !window.OnAction(4));
        s.Sounds.Clear();
        window.Switch(0)!.SetOn(true);
        window.Switch(1)!.SetOn(false);
        window.OnAction(3);
        Assert.Equal((0, 1), (Option(0)->Value, Option(1)->Value));
        Done(s, window, 1);
        window = Page<EnbOptionMessagesWindow>(s, page);
        window.Switch(0)!.SetOn(true);
        window.OnAction(1);
        Done(s, window, 0);
        Assert.Equal((0, 0), (Option(0)->Value, disk.Written));
        window = Page<EnbOptionMessagesWindow>(s, page);
        window.Switch(0)!.SetOn(true);
        window.Switch(1)!.SetOn(false);
        var filled = s.Panel.MenusC0[0]!;
        filled.Clear();
        window.OnAction(2);
        Assert.Equal((1, 0, 0, 1, 1), (Option(0)->Value, Option(1)->Value, Option(2)->Value, Option(3)->Value, disk.Written));
        Assert.Equal(page == 3, s.Texts(0).Length != 0); // only for the messages the menu of the channels is made anew
        Done(s, window, 1);
        // The chat's own way: it does not go back to the menu.
        if (page == 4) return;
        s.Panel.OnAction(8);
        s.Choose(0, "Set Messages");
        window = Assert.IsType<EnbOptionMessagesWindow>(s.Panel.PageF8);
        window.OnAction(3);
        Assert.Equal((0, 1), (s.Panel.NextPage108, window.Value98));
    });

    private static readonly string[][] Sliders = [["Graphics_Gamma", "Graphics_Land_Poly", "Graphics_Land_Detail", "Graphics_Space_Poly", "Graphics_Texture_Size"], ["Sound_Music", "Sound_SFX", "Sound_Dialog"], ["Interface_Tooltip_Delay"]];

    private static float Value(Stage s, int what, int place) => s.Client.Options!.GetFloat(Encoding.ASCII.GetBytes(Sliders[what][place]));

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TheSliders(int what) => With(s =>
    {
        var disk = new Disk();
        int page = what switch { 0 => 5, 1 => 6, _ => 7 }, count = Sliders[what].Length;
        for (int i = 0; i < count; i++) s.Client.Options!.FindFloat(Encoding.ASCII.GetBytes(Sliders[what][i]))->Value = 10f + 15f * i;
        s.Client.Options!.FindBoolean("Graphics_Default"u8)->Value = 0;
        s.Client.Options.FindBoolean("Doppler_Enabled"u8)->Value = 1;
        s.Panel.SetNextOptionsPage(1); // from the menu: "Cancel" and "OK" go back to it
        s.Frame();
        var window = Page<EnbOptionSliderWindow>(s, page);
        for (int i = 0; i < 5; i++)
        {
            var slider = window.Slider(i)!;
            Assert.Equal((i, i < count, !(i < count)), (i, slider.IsEnabled(), slider.Thumb6C!.IsHidden()));
            var track = window.Model84!.GetSubObjectByName($"track{i:00}")!;
            Assert.Equal(i >= count, track.IsHidden());
            track.ReleaseRef();
            if (i < count) Assert.Equal((100f, 1f, 10f + 15f * i, 0f, 99f), (slider.Count_C0, slider.Seen_C8, slider.Value_D4, 0f, slider.Largest_C4));
        }
        Assert.Equal((what != 2, what != 2, what == 1), (window.SwitchA8!.IsEnabled(), Seen(window.SwitchA8), window.SwitchA8.On64));
        Assert.Equal((what == 0, what == 0), (window.Button(4)!.IsEnabled(), Seen(window.Button(4))));
        Assert.Equal(-1, ActionOf(window, 0x1B));
        Texts(window, "ok_opt04a", "cancel_opt04a", what == 0 ? "resolution_opt04a" : null);
        Assert.False(window.OnAction(5) || window.OnAction(6) || window.OnAction(0));

        // Only the sound is heard while it is moved, and only until it is left without "OK".
        foreach (int no in (int[])[3, 1])
        {
            window.Slider(0)!.SetValue(77f, false);
            window.Step();
            Assert.Equal(what == 1 ? 77f : 10f, Value(s, what, 0));
            s.Sounds.Clear(); // the slider's own
            window.OnAction(no);
            Assert.Equal(10f, Value(s, what, 0));
            window.Step(); // done: nothing more
            Assert.Equal(10f, Value(s, what, 0));
            Done(s, window, no == 3 ? 1 : 0);
            window = Page<EnbOptionSliderWindow>(s, page);
        }
        for (int i = 0; i < count; i++) window.Slider(i)!.SetValue(20f + i, false);
        window.SwitchA8!.SetOn(what == 0);
        s.Sounds.Clear();
        window.OnAction(2);
        for (int i = 0; i < count; i++) Assert.Equal(20f + i, Value(s, what, i));
        Assert.Equal((what == 0, what != 1), (s.Client.Options.GetBoolean("Graphics_Default"u8), s.Client.Options.GetBoolean("Doppler_Enabled"u8)));
        Assert.Equal(0, disk.Written); // the menu saves
        Done(s, window, 1);
    });

    /// <summary>The options of the rig have no graphics; here those of the client, as the start gives them (EnbClientStart.TakeOptions).</summary>
    internal static void TakeDefaults(EnbSClient client)
    {
        var graphics = client.Graphics;
        var made = EnbOptionsManager.WithoutChoice(new(graphics.PolyBudget, graphics.LandPolyBudget, graphics.LandLod, graphics.TextureReduction));
        foreach (string name in Sliders[0]) client.Options!.FindFloat(Encoding.ASCII.GetBytes(name))->Default = made.FindFloat(Encoding.ASCII.GetBytes(name))->Default;
        made.Destroy();
    }

    /// <summary>"As the card wants it": the sliders are off and their names dim. What was chosen reaches the main view with "OK".</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheGraphicsByThemselves() => With(s =>
    {
        var options = s.Client.Options!;
        var view = s.Client.MainView1354!;
        TakeDefaults(s.Client);
        options.FindBoolean("Graphics_Default"u8)->Value = 1;
        options.FindFloat("Graphics_Space_Poly"u8)->Value = 6.25f; // the default of the day his file was written
        s.Panel.SetNextOptionsPage(1);
        s.Frame();
        var window = Page<EnbOptionSliderWindow>(s, 5);
        Assert.Equal(options.FindFloat("Graphics_Space_Poly"u8)->Default, window.Slider(3)!.Value_D4);
        void Off(bool off)
        {
            for (int i = 0; i < 5; i++)
            {
                Assert.Equal((!off, false, off), (window.Slider(i)!.IsEnabled(), window.Slider(i)!.Thumb6C!.IsHidden(), window.Slider(i)!.MinArrow64!.IsHidden()));
                Assert.Equal(off ? 0.33f : 1f, EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes($"text{i + 1:00}_opt04a\0"), window.Model84).Field2FC);
            }
        }
        Off(true);
        window.SwitchA8!.SetOn(false);
        Assert.True(window.OnAction(12));
        Assert.Equal("fontclick.wav", string.Join(" ", s.Sounds));
        Off(false);
        Assert.True(options.GetBoolean("Graphics_Default"u8)); // not yet
        s.Sounds.Clear();
        window.Slider(3)!.SetValue(50f, false);
        window.Slider(4)!.SetValue(0f, false);
        var before = (view.GraphicsDefault, view.GraphicsSpacePoly);
        s.Sounds.Clear();
        window.OnAction(2);
        Assert.NotEqual(before, (view.GraphicsDefault, view.GraphicsSpacePoly));
        Assert.Equal((false, 50f, 24000, 3), (view.GraphicsDefault, view.GraphicsSpacePoly, view.AppliedSpacePoly, view.AppliedTextureReduction));
        Done(s, window, 1);

        // On: the sliders show the defaults, and with "OK" they are used at once. Off again: what they showed before.
        window = Page<EnbOptionSliderWindow>(s, 5);
        float[] Shown() => [.. Enumerable.Range(0, 5).Select(i => window.Slider(i)!.Value_D4)];
        float[] mine = Shown(), usual = [.. Sliders[0].Select(name => Math.Min(99f, options.FindFloat(Encoding.ASCII.GetBytes(name))->Default))];
        Assert.NotEqual(mine, usual);
        foreach (bool on in (bool[])[true, false, true])
        {
            window.SwitchA8!.SetOn(on);
            s.Sounds.Clear();
            window.OnAction(12);
            Assert.Equal("fontclick.wav", string.Join(" ", s.Sounds));
            Assert.Equal(on ? usual : mine, Shown());
        }

        Off(true);
        s.Sounds.Clear();
        window.OnAction(2);
        var graphics = s.Client.Graphics;
        Assert.Equal((true, graphics.PolyBudget, graphics.LandPolyBudget, graphics.LandLod, 0), (view.GraphicsDefault, view.AppliedSpacePoly, view.AppliedLandPoly, view.AppliedLandDetail, view.AppliedTextureReduction));
        Done(s, window, 1);
        window = Page<EnbOptionSliderWindow>(s, 5);
        window.OnAction(4);
        Done(s, window, 10);
        // Asked for by the chat itself: no way back to the menu.
        s.Panel.CloseOptionsPage();
        var alone = new EnbOptionSliderWindow(s.Client, 0, true);
        alone.Load();
        alone.SetView(s.View, true);
        alone.OnAction(2);
        Assert.Equal((0, 1), (s.Panel.NextPage108, alone.Value98));
        alone.SetView(null, false);
        alone.Release();
    });

    /// <summary>A quiet frame with each page makes nothing, and sixty rounds through all of them leave no block and no handle.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void SixtyRoundsLeaveNothing() => With(s =>
    {
        _ = new Disk();
        (int, int, int, int, uint, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count,
            EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        (int, int, int, int, uint, int, uint) before = default;
        for (int round = 0; round < 60; round++)
        {
            foreach (int page in (int[])[1, 2, 3, 4, 5, 6, 7, 9, 10])
            {
                s.Panel.CloseOptionsPage();
                s.Panel.SetNextOptionsPage(page);
                s.Frame();
                var window = Assert.IsAssignableFrom<EnbOptionPage>(s.Panel.Page104);
                s.Frame();
                if (round == 5) EnbAllocations.None(50, window.Step);
            }
            s.Panel.CloseOptionsPage();
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
            if (round == 9) before = Now();
            if (round > 9 && round % 10 == 9) Assert.Equal((round, before), (round, Now()));
        }
    });
}
