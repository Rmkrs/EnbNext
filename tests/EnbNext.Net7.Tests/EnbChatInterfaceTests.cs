using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbChatPanelTests;
using static EnbNext.Net7.Tests.EnbSymbolChatTests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The commands (0057BAD0), the calls for help (ui_petition_*.cpp), with their installed models and texts, and every window of the chat (13a to 13i) again and again in one client. The chat makes the windows (its own menu, <see
/// cref="EnbChatPanel.MakePage"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbChatInterfaceTests : IDisposable
{
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;
    public EnbChatInterfaceTests() => EnbInputHandlers.Host = new EnbInputGadgetTests.Window(); // its keys are capitals, its letters small ones
    public void Dispose() => EnbInputHandlers.Host = _host;

    private const string Click = "Roll_Select02b.wav";

    private static T Open<T>(Stage s, string text) where T : EnbChatPanelBase
    {
        s.Panel.Real = true;
        s.Choose(3, text);
        return Assert.IsType<T>(s.Panel.PageF8);
    }

    private static string Line(EnbChatPanelBase window, string name) => Rig.TextOf(EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + "\0"), window.Model84)).Trim();

    /// <summary>What the view does in each frame with the help, its page and what lies on that.</summary>
    private static void Turn(EnbHelpPanel help)
    {
        if (help.PageA8 is EnbHelpPanel inner) Turn(inner);
        else if (help.PageA8 is { } page)
        {
            if (page is EnbPlayerPetitionWindow { NamesB4: { } names }) StepOne(names);
            StepOne(page);
        }
        StepOne(help);
    }

    private static void StepOne(EnbInterfaceWindow window)
    {
        if (window.Open7C) EnbSymbolChatTests.Step(window);
        else window.StepClosed();
    }

    /// <summary>'+' a button that works, '-' one that is hidden, 'o' one that is there and does not work.</summary>
    private static string Works(EnbHelpPanel window, int buttons)
        => string.Concat(Enumerable.Range(1, buttons).Select(id => window.Button(id)!.Object30!.IsHidden() ? '-' : window.Button(id)!.IsEnabled() ? '+' : 'o'));

    private static void Type(EnbInputGadget gadget, string text)
    {
        foreach (char letter in text)
        {
            var e = new EnbInputEvent { Key = char.ToUpperInvariant(letter) };
            gadget.OnEvent(ref e, 0f, 0f, 0x100);
        }
    }

    /// <summary>The player presses the button of the mouse on the text and types.</summary>
    private static void Type(EnbTextEditorGadget editor, string text)
    {
        editor.Activate();
        foreach (char letter in text)
        {
            var e = new EnbInputEvent { Key = char.ToUpperInvariant(letter) };
            editor.OnEvent(ref e, 0f, 0f, 0x100);
        }
        editor.Deactivate();
    }

    private static string Typed(EnbInputGadget gadget)
    {
        byte* text = gadget.CopyText();
        string typed = Encoding.Latin1.GetString(EnbGadget.TextOf(text));
        EnbRetailHeap.FreeMemory(text);
        return typed;
    }

    private static string Typed(EnbTextEditorGadget editor)
    {
        editor.GetText(out var text);
        string typed = text.ToString();
        text.Destruct();
        return typed;
    }

    private static string Asks(EnbPetitionWindow window) => window.QuestionAC is { } question ? Encoding.ASCII.GetString(question.Name18C).TrimEnd('\0') + (question.Open7C ? "" : " shut") : "";

    [InstalledRetailFact(windowsOnly: true)]
    public void The_commands_are_those_of_the_file() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        List<(string Name, string Text)> all = [];
        using (var ini = new EnbIniClass())
        {
            Assert.True(ini.LoadFile(rig.Files, "slash_commands.ini"));
            string Entry(EnbIniSection section, string entry) => Encoding.Latin1.GetString(EnbIniClass.FindEntry(section, Encoding.ASCII.GetBytes(entry))!.Value.Value);
            for (int i = 0; ini.FindSection(Encoding.ASCII.GetBytes($"SLASH-{i:000}")) is { } section; i++) all.Add((Entry(section, "Command"), Entry(section, "Desc")));
        }
        Assert.True(all.Count > 50);
        PutMouseOn(null);
        s.Sounds.Clear();
        var window = Open<EnbCommandsWindow>(s, "Commands");
        Assert.Empty(rig.Said); // every part and every text is in tsi29a and its file
        Assert.Empty(MissingTooltips(s.View));
        string Rows() => string.Join('|', Enumerable.Range(0, 7).Select(i => Rig.TextOf(window.RowText(i)!).TrimEnd()));
        string Lit() => string.Concat(Enumerable.Range(0, 7).Select(i => window.RowText(i)!.Field44C));
        string From(int first) => string.Join('|', all.Skip(first).Take(7).Select(static x => x.Name.TrimEnd()));
        Assert.Equal((true, all.Count, From(0)), (window.Open7C, window.Entries, Rows()));
        Assert.Equal((true, true, all.Count - 7f), (window.Button(1)!.IsEnabled(), window.Button(2)!.IsEnabled(), window.SliderA0!.Largest_C4));
        Assert.Equal(0, window.Button(1)!.Flags5C & 1); // the way out is not dimmed
        Assert.Equal(0x400u, window.Row(3)!.Flags2C & 0x400);
        EnbSymbolChatTests.Step(window);
        Assert.Equal("0000000", Lit());

        // What the chosen one does; only that one is lit, wherever the mouse is.
        s.Sounds.Clear();
        PutMouseOn(window.Row(1));
        Assert.True(Press(s.View, window.Row(4)!));
        EnbSymbolChatTests.Step(window);
        Assert.Equal((4, "0000100", "fontclick.wav"), (window.SelectedA8, Lit(), string.Join(' ', s.Sounds)));
        string text = "";
        for (int i = 0; EnbAttachedTexts.Instance!.Peek(window.Model84)!.Find(Encoding.ASCII.GetBytes($"WRAP_DESC_TSI29A_{i}\0")) is { } line; i++) text += Rig.TextOf(line).Trim() + " ";
        Assert.Equal(all[4].Text.Replace(" ", ""), text.Replace(" ", ""));

        // The slider goes to the last of them, and the light with the command.
        window.SliderA0.SetValue(3f, false);
        EnbSymbolChatTests.Step(window);
        Assert.Equal((From(3), "0100000"), (Rows(), Lit()));
        Assert.True(Press(s.View, window.Row(2)!)); // the row's command, and not the row
        EnbSymbolChatTests.Step(window);
        Assert.Equal((5, "0010000"), (window.SelectedA8, Lit()));
        Assert.True(Press(s.View, window.Row(1)!));
        EnbSymbolChatTests.Step(window);
        Assert.Equal((4, "0100000"), (window.SelectedA8, Lit()));
        window.SliderA0.SetValue(10_000f, false);
        EnbSymbolChatTests.Step(window);
        Assert.Equal((From(all.Count - 7), "0000000"), (Rows(), Lit()));
        Assert.False(window.OnAction(3) || window.OnAction(11) || window.OnAction(12));

        // Opened again it begins with the first one; the choice stays.
        window.Close();
        Assert.Equal((false, false), (window.Button(1)!.IsEnabled(), window.Button(2)!.IsEnabled()));
        window.SliderA0.SetValue(0f, false);
        window.Open();
        Assert.Equal((From(0), 4), (Rows(), window.SelectedA8));

        foreach (int id in new[] { EnbCommandsWindow.Exit, EnbCommandsWindow.Add })
        {
            window = Open<EnbCommandsWindow>(s, "Commands");
            s.Sounds.Clear();
            Assert.True(Press(s.View, window.Button(id)!));
            Assert.Equal((false, Click), (window.Open7C, string.Join(' ', s.Sounds)));
            s.Frame();
            Assert.Equal((null, 0), ((object?)s.Panel.PageF8, window.Count3C));
        }
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_file_without_a_text_says_so_and_the_first_gap_ends_it() => Rig.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var files = EnbGameFiles.Factory;
        try
        {
            Files(new Other(files, "slash_commands.ini", "[SLASH-000]\r\nCommand= /one\r\n[SLASH-001]\r\nDesc= two\r\n[SLASH-003]\r\nCommand= /four\r\n"));
            var window = Open<EnbCommandsWindow>(s, "Commands");
            Assert.Equal((2, "/one|Undefined||"), (window.Entries, string.Join('|', Enumerable.Range(0, 4).Select(i => Rig.TextOf(window.RowText(i)!).Trim()))));
            window.OnAction(EnbCommandsWindow.FirstRow);
            Assert.Equal("No Description available", Line(window, "WRAP_DESC_TSI29A"));
            window.OnAction(EnbCommandsWindow.FirstRow + 1);
            Assert.Equal("two", Line(window, "WRAP_DESC_TSI29A"));
            window.OnAction(EnbCommandsWindow.FirstRow + 2); // nothing there: the text stays
            Assert.Equal((2, "two"), (window.SelectedA8, Line(window, "WRAP_DESC_TSI29A")));
            Files(new Other(files, "slash_commands.ini", null));
            window = Open<EnbCommandsWindow>(s, "Commands");
            Assert.Equal((true, 0), (window.Open7C, window.Entries));
        }
        finally { EnbGameFiles.StartOver(); } // as Rig.With has it: the asset manager's
    });

    private static void Files(IEnbFileFactory files)
    {
        EnbGameFiles.StartOver();
        EnbGameFiles.Start(files);
    }

    /// <summary>One file is another one, or is not there.</summary>
    private sealed class Other(IEnbFileFactory files, string name, string? text) : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string asked)
            => !asked.Equals(name, StringComparison.OrdinalIgnoreCase) ? files.GetFile(asked) : text is null ? null : new EnbIniTestDocs.TextFile(asked, Encoding.ASCII.GetBytes(text));
        public void ReturnFile(IEnbFileClass file)
        {
            if (file is not EnbIniTestDocs.TextFile) files.ReturnFile(file);
        }
    }

    private static Vector3 Emissive(EnbUiButtonGadget button)
    {
        Vector3? found = null;
        void Look(EnbRenderObjClass? obj)
        {
            if (obj is null || found is not null) return;
            var info = obj.GetMaterialInfo();
            if (!info.IsNull)
            {
                if (info.VertexMaterials.Count > 0) found = info.VertexMaterials[0]!.GetEmissive();
                info.ReleaseRef();
                return;
            }
            for (int i = 0; i < obj.GetNumSubObjects(); i++)
            {
                var sub = obj.GetSubObject(i);
                Look(sub);
                sub?.ReleaseRef();
            }
        }
        Look(button.Object30);
        return found ?? new Vector3(-1f);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_question_goes_to_a_game_master() => EnbCharacterViewTests.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Sounds.Clear();
        var help = Open<EnbHelpWindow>(s, "Get Help");
        Assert.Empty(rig.Said); // every part and every text is in hsi01a and its file
        Assert.Empty(MissingTooltips(s.View));
        Assert.Equal((true, "+++++++"), (help.Open7C, Works(help, 7)));
        var red = new Vector3(0.66f, 0f, 0f);
        var yellow = new Vector3(0.99f, 0.99f, 0.33f);
        Assert.Equal([new Vector3(0f, 0.66f, 0f), yellow, yellow, red, red, red], Enumerable.Range(2, 6).Select(id => Emissive(help.Button(id)!)));
        Assert.All(Enumerable.Range(1, 7), id => Assert.Equal((0, EnbButtonGadget.HidesOff), (help.Button(id)!.Flags5C & 8, help.Button(id)!.Looks60 & 7)));
        Assert.Equal(["", "KNOWLEDGE_hsi01a", "BUG_hsi01a", "BILLING_hsi01a", "GAMEPLAY_hsi01a", "STUCK_hsi01a", "PLAYER_hsi01a"],
            Enumerable.Range(1, 7).Select(id => help.Button(id)!.Text34 is { } own ? Encoding.ASCII.GetString(own.Style.Name.Text) : ""));

        // Megan stands in the picture, and moves with each frame.
        Assert.Same(help.PersonA0, help.PictureA4!.Person2C);
        Assert.NotNull(help.PictureA4.Place10);
        var megan = EnbClientAvatarData.Create(2, "Megan");
        Assert.False(megan.Bytes.AsSpan().SequenceEqual(EnbClientAvatarData.Create(1, null).Bytes));
        Assert.True(megan.Bytes.AsSpan().SequenceEqual(help.PersonA0!.AvatarData.Bytes));

        // It is moved by the middle of its frame.
        var frame = help.Model84!.GetSubObjectByName("frame04")!;
        EnbMovableBackGadget? back = null;
        for (var at = new EnbGadgetIterator(s.View.Gadgets2C); back is null && at.Current() is { } gadget; at.Next()) back = gadget as EnbMovableBackGadget;
        Assert.Equal(new Vector3(frame.Transform.M14, frame.Transform.M24, frame.Transform.M34), back!.Middle80);
        Assert.NotEqual(Vector3.Zero, back.Middle80);
        frame.ReleaseRef();
        Turn(help);
        Assert.Same(s.View, help.PictureA4.View04);

        // The question lies on the window, and of its buttons only the one that was pressed is left.
        s.Sounds.Clear();
        Assert.True(Press(s.View, help.Button(EnbHelpWindow.GamePlay)!));
        Assert.Equal(Click, string.Join(' ', s.Sounds));
        var petition = Assert.IsType<EnbStuckPetitionWindow>(help.PageA8);
        Assert.Empty(rig.Said); // hsi02a and its file
        Assert.Equal((true, true, "+---+--"), (help.Open7C, petition.Open7C, Works(help, 7)));
        Assert.Same(help.Local78, petition.Local78);
        Assert.Same(help.Model84, petition.Model84!.GetContainer());
        Assert.Equal(EnbGadgetTextOf(help.Button(EnbHelpWindow.GamePlay)!), Tooltip(rig, "UI_PETITION", "GAMEPLAY2"));
        Assert.Empty(MissingTooltips(s.View));
        // Retail's table of the texts is one off; repaired: each button lights its own.
        Assert.Equal(["EXIT_BUTTON_hsi02a", "BACK_hsi02a", "SUBMIT_hsi02a", ""], Enumerable.Range(1, 4).Select(id => petition.Button(id)!.Text34 is { } own ? Encoding.ASCII.GetString(own.Style.Name.Text) : ""));
        Assert.Equal(("Enter Subject Here", false, 0.95f, 0xFA), (Typed(petition.SubjectA4!), petition.SubjectA4!.Typed3B, petition.SubjectA4.Width58, petition.SubjectA4.Text30->MaxLength08));
        Assert.StartsWith("Click here and enter description", Typed(petition.EditorA8!));
        foreach (int id in new[] { EnbHelpWindow.Knowledge, EnbHelpWindow.Stuck, EnbHelpWindow.Player }) Assert.True(help.OnAction(id)); // nothing while there is one
        Assert.Same(petition, help.PageA8);

        // Nothing written yet: what is missing is said, and the answer brings it back.
        s.Client.Asked.Clear();
        s.Sounds.Clear();
        Assert.True(Press(s.View, petition.Button(EnbPetitionWindow.Submit)!));
        Assert.Equal(("PETITION_ENTRY_NO_DATA", false, true, Click), (Asks(petition), petition.EditorA8!.IsEnabled(), petition.Open7C, string.Join(' ', s.Sounds.Take(1))));
        Assert.True(petition.OnAction(EnbPetitionWindow.Back) && petition.OnAction(EnbPetitionWindow.SubjectButton)); // nothing works while it is asked
        Assert.Equal((false, true), (petition.SubjectA4.Active3C, petition.Open7C));
        Turn(help);
        Assert.NotNull(petition.QuestionAC);
        petition.QuestionAC.OnAction(1);
        Turn(help);
        Assert.Equal(("", true, true), (Asks(petition), petition.EditorA8.IsEnabled(), petition.Open7C));

        // The subject, with Tab to the text. Four letters are what each has to have.
        Assert.True(Press(s.View, petition.Button(EnbPetitionWindow.SubjectButton)!));
        Assert.True(petition.SubjectA4.Active3C);
        Type(petition.SubjectA4, "A B C D");
        Assert.Equal(("A B C D", true), (Typed(petition.SubjectA4).ToUpperInvariant(), petition.SubjectA4.Typed3B));
        Type(petition.SubjectA4, "\t");
        Assert.True(petition.SubjectA4.Tab39);
        Turn(help);
        Assert.Equal((false, false, true), (petition.SubjectA4.Tab39, petition.SubjectA4.Active3C, petition.EditorA8.IsActive));
        Type(petition.EditorA8, "E F G ");
        petition.OnAction(EnbPetitionWindow.Submit);
        Assert.Equal("PETITION_ENTRY_NO_DATA", Asks(petition));
        petition.QuestionAC!.OnAction(1);
        Turn(help);
        Type(petition.EditorA8, "H");
        Assert.Equal("e f g h", Typed(petition.EditorA8));
        Assert.Empty(s.Client.Asked);

        // Sent, all of it goes, and the chat lets the help go.
        Assert.True(Press(s.View, petition.Button(EnbPetitionWindow.Submit)!));
        Assert.Equal(["petition 1 a b c d|e f g h|-|"], s.Client.Asked);
        Assert.Equal((false, 2, true), (petition.Open7C, petition.Value98, help.Open7C));
        Turn(help);
        Assert.Equal((null, false, 2), ((object?)help.PageA8, help.Open7C, help.Value98));
        s.Frame();
        Assert.Equal((null, 0, 0), ((object?)s.Panel.PageF8, help.Count3C, petition.Count3C));
        Assert.Empty(rig.Said);
    });

    private static string Tooltip(Rig rig, string section, string key)
    {
        using var ini = new EnbIniClass();
        Assert.True(ini.LoadFile(rig.Files, "tooltip.ini"));
        return Encoding.Latin1.GetString(EnbIniClass.FindEntry(ini.FindSection(Encoding.ASCII.GetBytes(section))!.Value, Encoding.ASCII.GetBytes(key))!.Value.Value);
    }

    private static string EnbGadgetTextOf(EnbGadget gadget) => Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.Tooltip14));

    /// <summary>What was written so that it can be sent.</summary>
    private static void Write(EnbPetitionWindow window, string subject = "Subject", string text = "details")
    {
        fixed (byte* bytes = Encoding.ASCII.GetBytes(subject + "\0")) window.SubjectA4!.SetText(bytes, false);
        window.SubjectA4.Typed3B = true;
        Type(window.EditorA8!, text);
    }

    private static T Page<T>(Stage s, EnbHelpPanel help, int id) where T : EnbChatPanelBase
    {
        Assert.True(Press(s.View, help.Button(id)!));
        return Assert.IsType<T>(help.PageA8);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void What_is_written_is_not_thrown_away_without_a_question() => EnbCharacterViewTests.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var help = Open<EnbHelpWindow>(s, "Get Help");

        // Nothing written: "Back" goes back to the help, whose buttons and tooltip are as before.
        var petition = Page<EnbStuckPetitionWindow>(s, help, EnbHelpWindow.GamePlay);
        Assert.True(Press(s.View, petition.Button(EnbPetitionWindow.Back)!));
        Assert.Equal((false, 1), (petition.Open7C, petition.Value98));
        Turn(help);
        Assert.Equal((null, 0, true, 0, "+++++++"), ((object?)help.PageA8, petition.Count3C, help.Open7C, help.Value98, Works(help, 7)));
        Assert.Equal(Tooltip(rig, "UI_PETITION", "GAMEPLAY"), EnbGadgetTextOf(help.Button(EnbHelpWindow.GamePlay)!));

        // "Exit" takes all of it away; the window's own way out does it too, by asking the page.
        foreach (bool own in new[] { true, false })
        {
            petition = Page<EnbStuckPetitionWindow>(s, help, EnbHelpWindow.Stuck);
            Assert.Equal("+----+-", Works(help, 7));
            Assert.True(own ? Press(s.View, petition.Button(EnbPetitionWindow.Exit)!) : help.OnAction(EnbHelpWindow.Exit));
            Assert.Equal((false, 2, true), (petition.Open7C, petition.Value98, help.Open7C));
            Turn(help);
            Assert.Equal((false, 2), (help.Open7C, help.Value98));
            s.Frame();
            Assert.Null(s.Panel.PageF8);
            help = Open<EnbHelpWindow>(s, "Get Help");
        }
        s.Sounds.Clear();
        Assert.True(Press(s.View, help.Button(EnbHelpWindow.Exit)!));
        Assert.Equal((false, 2, Click), (help.Open7C, help.Value98, string.Join(' ', s.Sounds)));
        s.Frame();
        Assert.Null(s.Panel.PageF8);

        // Written: it is asked. No: everything stays. Yes: a line in the chat, and it goes back or away.
        foreach (var (id, leaves) in new[] { (EnbPetitionWindow.Back, 1), (EnbPetitionWindow.Exit, 2) })
        {
            help = Open<EnbHelpWindow>(s, "Get Help");
            petition = Page<EnbStuckPetitionWindow>(s, help, EnbHelpWindow.Stuck);
            Write(petition);
            petition.SubjectA4!.SetActive(true);
            Assert.True(petition.OnAction(id));
            Assert.Equal(("PETITION_ENTRY_CANCEL", true, 0, false, false), (Asks(petition), petition.Open7C, petition.Value98, petition.EditorA8!.IsEnabled(), petition.SubjectA4.Active3C));
            var question = petition.QuestionAC!;
            petition.AskToLeave(); // one question is enough
            Assert.Same(question, petition.QuestionAC);
            question.OnAction(2);
            Turn(help);
            Assert.Equal(("", 0, true, 0, "Subject", "details"), (Asks(petition), question.Count3C, petition.Open7C, petition.Value98, Typed(petition.SubjectA4), Typed(petition.EditorA8)));
            Assert.True(petition.OnAction(id));
            petition.QuestionAC!.OnAction(1);
            s.Client.AddChatMessage(0x13, "between"u8, false);
            Assert.Contains("between", s.Lines(1)[0]);
            Turn(help);
            Assert.Contains("Petition canceled.", s.Lines(1)[0]);
            Assert.Equal((null, leaves == 1, leaves == 1 ? 0 : 2, 0), ((object?)help.PageA8, help.Open7C, help.Value98, petition.Count3C));
        }
        Assert.DoesNotContain(s.Client.Asked, static x => x.StartsWith("petition"));

        // Who is stuck is the kind 2.
        help = Open<EnbHelpWindow>(s, "Get Help");
        petition = Page<EnbStuckPetitionWindow>(s, help, EnbHelpWindow.Stuck);
        Write(petition);
        petition.OnAction(EnbPetitionWindow.Submit);
        Assert.Contains("petition 2 Subject|details|-|", s.Client.Asked);
        Assert.False(petition.OnAction(5) || petition.OnAction(9) || petition.OnAction(EnbPetitionWindow.SubjectId) || help.OnAction(0) || help.OnAction(8));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_press_on_the_text_leaves_the_subject_and_the_slider_moves_the_text() => EnbCharacterViewTests.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var help = Open<EnbHelpWindow>(s, "Get Help");
        var petition = Page<EnbStuckPetitionWindow>(s, help, EnbHelpWindow.Stuck);
        petition.SubjectA4!.SetActive(true);
        Assert.True(Press(s.View, petition.EditorA8!));
        Assert.False(petition.SubjectA4.Active3C);
        Assert.True(Press(s.View, petition.EditorA8!)); // no harm when it is left already
        Write(petition, "Subject", string.Concat(Enumerable.Repeat("LINE\r", 30)));
        petition.SliderA0!.SetValue(2f, false);
        Press(s.View, petition.SliderA0);
        Assert.Equal(2, petition.EditorA8!.First90);
        var place = petition.SliderA0.MinPlace88;
        help.Model84!.SetPosition(new Vector3(10f, 0f, 0f));
        Turn(help);
        Assert.NotEqual(place.X, petition.SliderA0.MinPlace88.X); // the window was moved, and the slider with it

        // What the question is drawn with is given back with it.
        petition = Again();
        var view = ((EnbRefCountClass)s.View.GetScene()!, (EnbRefCountClass)s.View.GetUiCamera()!);
        var before = (view.Item1.RefCount, view.Item2.RefCount);
        petition.OnAction(EnbPetitionWindow.Submit);
        Assert.Equal("PETITION_ENTRY_NO_DATA", Asks(petition));

        // A question about something else stands there and nothing is written: it does not go under it.
        petition.AskToLeave();
        Assert.Equal((true, 0, "PETITION_ENTRY_NO_DATA"), (petition.Open7C, petition.Value98, Asks(petition)));
        petition.QuestionAC!.OnAction(1);
        Turn(help);
        Assert.Equal(("", before), (Asks(petition), (view.Item1.RefCount, view.Item2.RefCount)));

        // Only the text, or only the subject, is not enough, though what they were made with is long enough.
        Type(petition.EditorA8!, "details");
        petition.OnAction(EnbPetitionWindow.Submit);
        Assert.Equal("PETITION_ENTRY_NO_DATA", Asks(petition));
        petition = Again();
        fixed (byte* subject = "Subject\0"u8) petition.SubjectA4!.SetText(subject, false);
        petition.SubjectA4.Typed3B = true;
        petition.OnAction(EnbPetitionWindow.Submit);
        Assert.Equal("PETITION_ENTRY_NO_DATA", Asks(petition));
        petition = Again();
        EnbStuckPetitionWindow Again()
        {
            help = Open<EnbHelpWindow>(s, "Get Help");
            return Page<EnbStuckPetitionWindow>(s, help, EnbHelpWindow.Stuck);
        }

        // Opened again a page begins with no question that waits for a way out.
        petition.Close();
        petition.Open();
        Assert.True(petition.Open7C);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_complaint_names_who_it_is_about() => EnbCharacterViewTests.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        s.Add(9, 1);
        SetName(s.Add(20, 1), "Dax");
        SetName(s.Add(21, 1), "Ann");
        s.Add(22, 2);
        var help = Open<EnbHelpWindow>(s, "Get Help");
        rig.Said.Clear();
        s.Sounds.Clear();
        var complaint = Page<EnbComplaintWindow>(s, help, EnbHelpWindow.Player);
        Assert.Empty(rig.Said); // hsi04a and its file
        Assert.Equal((false, true, Click, "++++++"), (help.Open7C, complaint.Open7C, string.Join(' ', s.Sounds), Works(complaint, 6)));
        Assert.Same(help.Local78, complaint.Local78);
        Assert.Empty(MissingTooltips(s.View));
        Assert.Equal(["", "BAD_NAME_hsi04a", "CHAT_HARASS_hsi04a", "GAME_HARASS_hsi04a", "SPAM_hsi04a", "CHEATING_hsi04a"],
            Enumerable.Range(1, 6).Select(id => complaint.Button(id)!.Text34 is { } own ? Encoding.ASCII.GetString(own.Style.Name.Text) : ""));
        Assert.All(Enumerable.Range(1, 6), id => Assert.Equal(new Vector3(0.33f, 0.33f, 0.99f), Emissive(complaint.Button(id)!)));
        Turn(help);
        Assert.Same(complaint.PersonA0, complaint.PictureA4!.Person2C);
        Assert.Null(help.PictureA4!.Person2C); // the help is closed, and so is its picture
        Assert.Same(complaint, help.PageA8);

        s.Sounds.Clear();
        var petition = Page<EnbPlayerPetitionWindow>(s, complaint, EnbComplaintWindow.Harass);
        Assert.Empty(s.Sounds); // retail has none here
        var names = petition.NamesB4!;
        Assert.Empty(rig.Said); // hsi02a and hsi03a
        Assert.Empty(MissingTooltips(s.View));
        Assert.Equal((true, true, "+-+---"), (petition.Open7C, names.Open7C, Works(complaint, 6)));
        Assert.Same(complaint.Model84, names.Model84!.GetContainer());
        Assert.Same(names.Model84, petition.Model84!.GetContainer());
        Assert.Same(help.Local78, names.Local78);
        Assert.Equal(8u, names.LineA0!.Text30->Flags14 & 8u);
        Assert.Same(s.Client, petition.EditorA8!.Client_B8);
        List<EnbGadget> inOrder = [];
        for (var at = new EnbGadgetIterator(s.View.Gadgets2C); at.Current() is { } gadget; at.Next()) inOrder.Add(gadget);
        Assert.InRange(inOrder.IndexOf(petition.Button(EnbPetitionWindow.Submit)!), 0, inOrder.IndexOf(names.ImportButton!)); // the petition is opened first, and gets the mouse first
        Assert.Equal(("Enter name or click Import Name", false, 0.9f), (Typed(names.LineA0!), names.LineA0!.Typed3B, names.LineA0.Width58));
        Assert.True(complaint.OnAction(EnbComplaintWindow.Spam)); // nothing while there is one
        Assert.Same(petition, complaint.PageA8);

        // Without a name it is the name that is asked for, before the rest.
        Assert.True(Press(s.View, petition.Button(EnbPetitionWindow.Submit)!));
        Assert.Equal("PETITION_PLAYER_ENTRY_NO_DATA", Asks(petition));
        petition.QuestionAC!.OnAction(1);
        Turn(help);
        Assert.Equal(("", true), (Asks(petition), petition.EditorA8!.IsEnabled()));

        // The target's name; no target, and one that is no player, is told.
        s.Sounds.Clear();
        foreach (uint target in new uint[] { 0, 22 })
        {
            s.Client.MainView1354!.Interface1D0 = s.Cockpit;
            s.Cockpit.ShownTarget = s.Client.FindClientObjectByObjectId(target);
            Assert.True(Press(s.View, names.ImportButton!));
            Assert.Contains("Player target must be selected!", s.Lines(1)[0]);
            Assert.False(names.LineA0.Typed3B);
        }
        Assert.Equal(2, s.Sounds.Count(static x => x == "failure_1.wav")); // beside those of the line in the chat
        s.Cockpit.ShownTarget = s.Client.FindClientObjectByObjectId(20);
        s.Sounds.Clear();
        Assert.True(Press(s.View, names.ImportButton!));
        Assert.Equal(("Dax", true, "fontclick.wav"), (Typed(names.LineA0), names.LineA0.Typed3B, string.Join(' ', s.Sounds)));
        s.Cockpit.ShownTarget = s.Client.FindClientObjectByObjectId(21);
        names.OnAction(EnbPetitionNamesWindow.Import);
        Assert.Equal("Dax; Ann", Typed(names.LineA0));
        Assert.False(names.OnAction(3) || names.OnAction(0));

        // Now the rest is missing.
        petition.OnAction(EnbPetitionWindow.Submit);
        Assert.Equal("PETITION_ENTRY_NO_DATA", Asks(petition));
        petition.QuestionAC!.OnAction(1);
        Turn(help);
        Assert.Equal(("", "Dax; Ann"), (Asks(petition), Typed(names.LineA0))); // as long as nobody types into it, it stays a list

        // While it is typed into it is written as a name is; Tab goes on to the subject.
        Assert.Same(petition.SubjectA4, names.LineA0.Next40);
        names.LineA0.Typed3B = false;
        Assert.True(names.OnAction(EnbPetitionNamesWindow.Field));
        Assert.True(names.LineA0.Active3C);
        Type(names.LineA0, "me");
        Turn(help);
        Assert.Equal("Me", Typed(names.LineA0));
        petition.OnAction(EnbPetitionWindow.Submit); // two letters are no name
        Assert.Equal("PETITION_PLAYER_ENTRY_NO_DATA", Asks(petition));
        petition.QuestionAC!.OnAction(1);
        Turn(help);
        Assert.True(petition.OnAction(EnbPetitionWindow.Exit)); // two letters are no name, and nothing else is written: no question
        Assert.Equal((false, false, 2), (petition.Open7C, names.Open7C, petition.Value98));
        Turn(help); // each window takes the next one away in its own turn
        Assert.Equal((null, 0, 0, false, 2), ((object?)complaint.PageA8, petition.Count3C, names.Count3C, complaint.Open7C, complaint.Value98));
        Assert.Equal((null, 0, 2), ((object?)help.PageA8, complaint.Count3C, help.Value98));
        s.Frame();
        Assert.Equal((null, 0), ((object?)s.Panel.PageF8, help.Count3C));

        // Each of the five has its number.
        s.Client.Asked.Clear();
        foreach (int id in Enumerable.Range(EnbComplaintWindow.Name, 5))
        {
            help = Open<EnbHelpWindow>(s, "Get Help");
            complaint = Page<EnbComplaintWindow>(s, help, EnbHelpWindow.Player);
            petition = Page<EnbPlayerPetitionWindow>(s, complaint, id);
            petition.NamesB4!.OnAction(EnbPetitionNamesWindow.Import);
            Write(petition);
            petition.OnAction(EnbPetitionWindow.Submit);
            Assert.False(petition.Open7C || petition.NamesB4.Open7C);
        }
        Assert.Equal(Enumerable.Range(3, 5).Select(static kind => $"petition {kind} Subject|details|Ann|"), s.Client.Asked);

        // Back from the petition the complaint is there again; its own way out takes all.
        help = Open<EnbHelpWindow>(s, "Get Help");
        complaint = Page<EnbComplaintWindow>(s, help, EnbHelpWindow.Player);
        petition = Page<EnbPlayerPetitionWindow>(s, complaint, EnbComplaintWindow.Cheating);
        Assert.Equal("+----+", Works(complaint, 6));
        petition.OnAction(EnbPetitionWindow.Back);
        complaint.StepClosed(); // nothing: it waits for its own turn
        Assert.Same(petition, complaint.PageA8);
        Turn(help);
        Assert.Equal((null, true, "++++++", false), ((object?)complaint.PageA8, complaint.Open7C, Works(complaint, 6), help.Open7C));
        petition = Page<EnbPlayerPetitionWindow>(s, complaint, EnbComplaintWindow.Name);
        petition.NamesB4!.OnAction(EnbPetitionNamesWindow.Import);
        Write(petition);
        Assert.True(Press(s.View, complaint.Button(EnbComplaintWindow.Exit)!)); // the page is asked, and it asks the player
        Assert.Equal(("PETITION_ENTRY_CANCEL", true), (Asks(petition), complaint.Open7C));
        petition.QuestionAC!.OnAction(1);
        Turn(help);
        Turn(help);
        Assert.Equal((false, 2), (help.Open7C, help.Value98));
        help = Open<EnbHelpWindow>(s, "Get Help");
        complaint = Page<EnbComplaintWindow>(s, help, EnbHelpWindow.Player);
        s.Sounds.Clear();
        Assert.True(Press(s.View, complaint.Button(EnbComplaintWindow.Exit)!));
        Assert.Equal((false, 2, Click), (complaint.Open7C, complaint.Value98, string.Join(' ', s.Sounds)));
        Assert.False(complaint.OnAction(7) || complaint.OnAction(0));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_letter_is_what_can_be_seen() => EnbCharacterViewTests.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var help = Open<EnbHelpWindow>(s, "Get Help");
        var petition = Page<EnbStuckPetitionWindow>(s, help, EnbHelpWindow.Stuck);
        foreach (var (subject, text, goes) in new[] { ("abcd", "ABCD", true), ("abc", "ABCD", false), ("abcd", "ABC", false), (" a b c ", "ABCD", false), ("abc\u00e9", "ABCD", false), ("a b cd", "A B C D", true) })
        {
            petition.EditorA8!.Untouched60 = true;
            petition.EditorA8.Activate();
            petition.EditorA8.Deactivate();
            EnbHeapString empty = default;
            empty.Construct();
            petition.EditorA8.SetText(in empty);
            empty.Destruct();
            Write(petition, "x", text);
            fixed (byte* bytes = Encoding.Latin1.GetBytes(subject + "\0")) petition.SubjectA4!.SetText(bytes, false);
            s.Client.Asked.Clear();
            petition.OnAction(EnbPetitionWindow.Back);
            Assert.Equal((subject, text, goes), (subject, text, petition.QuestionAC is not null));
            petition.QuestionAC?.OnAction(2);
            EnbSymbolChatTests.Step(petition);
            Assert.Null(petition.QuestionAC);
            petition.Open();
        }
        // What was only offered is not the player's.
        petition.SubjectA4!.Typed3B = false;
        petition.OnAction(EnbPetitionWindow.Submit);
        Assert.Equal("PETITION_ENTRY_NO_DATA", Asks(petition));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Three_of_them_are_pages_of_the_browser() => EnbCharacterViewTests.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        var help = Open<EnbHelpWindow>(s, "Get Help");
        s.Client.Mouse = new EnbInterfaceMouse(s.Client); // the window of the browser hides it
        foreach (var (id, number, title) in new[] { (EnbHelpWindow.Knowledge, 0, "Knowledgebase"), (EnbHelpWindow.Bug, 2, "Bug Submission"), (EnbHelpWindow.Billing, 1, "Tech Support") })
        {
            s.Sounds.Clear();
            var page = Page<EnbPopupBrowserWindow>(s, help, id);
            Assert.Equal((number, title, true, false, Click), (page.PageC8, Rig.TextOf(EnbAttachedTexts.Instance!.Get("TITLE_JWEB01\0"u8, page.Model84)).Trim(), page.Open7C, help.Open7C, string.Join(' ', s.Sounds)));
            Assert.True(help.OnAction(EnbHelpWindow.Knowledge)); // nothing while there is one
            Turn(help);
            Assert.Same(page, help.PageA8);
            Assert.False(help.Open7C);
            Assert.True(page.OnAction(1));
            Turn(help);
            Assert.Equal((0, true, "+++++++", null), (page.Count3C, help.Open7C, Works(help, 7), (object?)help.PageA8));
        }
        // The chat takes both away.
        var last = Page<EnbPopupBrowserWindow>(s, help, EnbHelpWindow.Bug);
        s.Panel.ClosePage();
        Assert.Equal((0, 0), (last.Count3C, help.Count3C));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_frame_makes_nothing() => EnbCharacterViewTests.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        void Quiet(Action frame)
        {
            for (int i = 0; i < 30; i++) frame();
            EnbAllocations.None(300, frame);
        }
        var commands = Open<EnbCommandsWindow>(s, "Commands");
        float at = 0f;
        Quiet(() =>
        {
            commands.SliderA0!.SetValue(at = at > 40f ? 0f : at + 1f, false);
            EnbSymbolChatTests.Step(commands);
        });
        var help = Open<EnbHelpWindow>(s, "Get Help");
        void Frame()
        {
            rig.Pass(16);
            Turn(help);
        }
        for (int i = 0; i < 600; i++) Frame(); // Megan's movements, each for the first time
        Quiet(Frame);
        var petition = Page<EnbStuckPetitionWindow>(s, help, EnbHelpWindow.Stuck);
        Write(petition);
        Quiet(Frame);
        petition.SubjectA4!.SetActive(true);
        Quiet(Frame);
        petition.OnAction(EnbPetitionWindow.Submit);
        help = Open<EnbHelpWindow>(s, "Get Help");
        var complaint = Page<EnbComplaintWindow>(s, help, EnbHelpWindow.Player);
        var about = Page<EnbPlayerPetitionWindow>(s, complaint, EnbComplaintWindow.Spam);
        for (int i = 0; i < 600; i++) Frame();
        Quiet(Frame);
        about.NamesB4!.OnAction(EnbPetitionNamesWindow.Field);
        Type(about.NamesB4.LineA0!, "me");
        Quiet(Frame); // the name is written anew in each of them
    });

    /// <summary>The chat as a whole (13a to 13i, and 13): every window of it, a hundred times, in one client.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void Every_window_of_the_chat_a_hundred_times_leaves_nothing() => EnbCharacterViewTests.With(rig =>
    {
        using var s = new Stage(rig, "Broadcast");
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        s.Add(9, 1);
        s.SetGuild(3);
        SetName(s.Add(20, 1), "Dax");
        s.Client.Asked.Capacity = 100_000;
        s.Panel.Real = true;
        s.Frame();
        (int Menu, string Text, Type Window)[] chosen =
        [
            (0, "Ignore List", typeof(EnbIgnoredWindow)), (0, "Private Channel", typeof(EnbPrivateChannelWindow)), (1, "Find / Leave", typeof(EnbGroupFinderWindow)), (1, "Friends List", typeof(EnbFriendsWindow)),
            (1, "Guild Info", typeof(EnbGuildWindow)), (3, "Commands", typeof(EnbCommandsWindow)), (3, "Get Help", typeof(EnbHelpWindow)),
        ];
        (int Page, Type Window)[] next = [(3, typeof(EnbJoinChannelWindow)), (6, typeof(EnbChannelPasswordWindow)), (10, typeof(EnbChannelMembersWindow))];
        (uint, int, int, int, int, int, int) before = default;
        var names = new List<string>();
        var most = new Dictionary<string, long>();
        long start = 0;
        for (int i = 0; i < 130; i++)
        {
            names.Clear();
            void Round(EnbInterfaceWindow? window, Type type)
            {
                if (i > 29) most[type.Name] = Math.Max(most.GetValueOrDefault(type.Name), GC.GetAllocatedBytesForCurrentThread() - start);
                Assert.IsType(type, window);
                Assert.True(window!.Open7C && window.Objects58.Count + window.Gadgets64.Count > 1, type.Name);
                names.Add(type.Name);
                switch (window)
                {
                    case EnbIgnoredWindow ignored:
                        using (var list = new Names("Dax", "bob")) ((IEnbServerIgnored)ignored).ShowList(&list.List);
                        Assert.Equal(2, ignored.Entries);
                        break;
                    case EnbChannelMembersWindow members:
                        using (var list = new Names("Dax", "Ann", "Cid")) members.ShowList(&list.List);
                        Assert.Equal(3, members.Entries);
                        break;
                    case EnbCommandsWindow commands:
                        Assert.True(commands.Entries > 50);
                        commands.OnAction(EnbCommandsWindow.FirstRow + i % 7);
                        break;
                    case EnbHelpWindow help:
                        Assert.NotNull(help.PersonA0);
                        Turn(help);
                        if (i % 2 == 0)
                        {
                            var stuck = Page<EnbStuckPetitionWindow>(s, help, EnbHelpWindow.Stuck);
                            Write(stuck);
                            stuck.OnAction(i % 4 == 0 ? EnbPetitionWindow.Exit : EnbPetitionWindow.Submit); // the question stays open, or it is sent
                        }
                        else
                        {
                            var complaint = Page<EnbComplaintWindow>(s, help, EnbHelpWindow.Player);
                            var about = Page<EnbPlayerPetitionWindow>(s, complaint, EnbComplaintWindow.Name + i % 5);
                            Assert.True(about.Open7C && about.NamesB4!.Open7C);
                            fixed (byte* name = "Dax\0"u8) about.NamesB4.LineA0!.SetText(name, false);
                            about.NamesB4.LineA0.Typed3B = true;
                            about.NamesB4.OnAction(EnbPetitionNamesWindow.Field);
                            Turn(help); // the name is written anew
                            Write(about);
                            if (i % 4 == 1) about.OnAction(EnbPetitionWindow.Submit);
                        }
                        names.Add(help.PageA8!.GetType().Name);
                        Turn(help);
                        break;
                    default: EnbSymbolChatTests.Step(window); break;
                }
                if (i % 3 == 0) window.Close();
                s.Panel.ClosePage();
                Assert.Equal((type.Name, 0), (type.Name, window.Count3C));
            }
            foreach (var (menu, text, type) in chosen)
            {
                start = GC.GetAllocatedBytesForCurrentThread();
                s.Choose(menu, text);
                Round(s.Panel.PageF8, type);
            }
            foreach (var (page, type) in next)
            {
                start = GC.GetAllocatedBytesForCurrentThread();
                s.Panel.SetNextPage(page);
                s.Frame();
                Round(s.Panel.PageF8, type);
            }
            // The signs, the options of a player and the group are not the chat's own, but of its files.
            var signs = new EnbSymbolChatMenu(s.Client);
            signs.SetView(s.View, false);
            signs.Fill();
            signs.Open();
            Assert.True(signs.Open7C && signs.Count > 5);
            signs.SetView(null, false);
            signs.Release();
            var group = new EnbGroupWindow(s.Client);
            group.Load();
            group.SetView(s.View, true);
            Assert.True(group.Open7C);
            EnbSymbolChatTests.Step(group);
            group.SetView(null, false);
            group.Release();
            Assert.Equal((0, 0), (signs.Count3C, group.Count3C));
            // The two windows with the lines: the chat's panel as a whole.
            Stage.Free(s.Panel);
            Assert.Equal(0, s.Panel.Count3C);
            s.Panel = s.Make();
            s.Panel.Real = true;
            s.Frame();
            Assert.True(s.Panel.Open7C && s.Panel.Window138!.Open7C);
            var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), (int)EnbSignalMap.Interface.Count, (int)EnbSignalMap.Windows.Count, (int)s.View.Dispatcher04.Count, EnbAttachedTexts.Instance!.Count,
                EnbManagedHandles.Live, EnbHAnimComboEntryPool.TotalCount - EnbHAnimComboEntryPool.FreeCount);
            if (i == 29) before = now;
            else if (i > 29) Assert.True(before == now, $"{i}: {before} {now}");
        }
        Assert.Equal(11, names.Count); // ten that the chat makes, and the page of the help
        Assert.All(most, static x => Assert.True(x.Value is > 0 and < 300_000, x.ToString())); // of the player's own click
    });
}
