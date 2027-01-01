using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The saved accounts on the login screen: the arrow in the box of the name and the list below it, by the mouse and by the keys.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLoginAccountsTests : IDisposable
{
    private readonly EnbCharacterViewTests _globals = new();
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;
    private readonly EnbInputState? _state = EnbInputHandlers.State;

    public EnbLoginAccountsTests()
    {
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window();
        EnbInputHandlers.State = new EnbInputState();
        EnbInputGadget.ActiveUI = null;
    }

    public void Dispose()
    {
        EnbInputHandlers.Host = _host;
        EnbInputHandlers.State = _state;
        EnbInputGadget.ActiveUI = null;
        _globals.Dispose();
    }

    private sealed class Question : IEnbViewQuestion
    {
        public string Asked = "";
        public int Answer;
        public bool Open7C { get; set; }

        public void Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width)
        {
            Asked = Encoding.Latin1.GetString(kind[..kind.IndexOf((byte)0)]) + "|" + Encoding.Latin1.GetString(text[..text.IndexOf((byte)0)]) + "|" + width;
            Open7C = true;
        }

        public int TakeAnswer(ReadOnlySpan<byte> kind) => (Answer, Answer = 0).Item1;
        public void Close() => Open7C = false;
    }

    private sealed class Login : IEnbLoginTask, IEnbNextLogin, IEnbNextAccounts
    {
        public readonly List<string> Said = [];
        // Each name has an Id of its own, wherever it stands.
        private static Guid[] IdsOf(string[] names) => [.. names.Select(n => new Guid(System.Security.Cryptography.SHA256.HashData(Encoding.Latin1.GetBytes(n)).AsSpan(0, 16)))];
        public string[] Names { get; set { field = value; _ids = IdsOf(value); } } = [];
        private Guid[] _ids = [];
        public (string Name, string Password)? Comes;
        /// <summary>Behind the two copies on the stack of the login screen: where they lie.</summary>
        public Action<nint, nint>? Took;
        public EnbNextLoginInterface? Window;

        public bool IsBusy { get; set; }
        public int Count => Names.Length;
        public string GetName(int index) => Names[index];
        public Guid GetId(int index) => _ids[index];
        public void Choose(Guid id) => Said.Add("choose " + Names[Array.IndexOf(_ids, id)]);

        public void Forget(Guid id)
        {
            int index = Array.IndexOf(_ids, id);
            Said.Add("forget " + Names[index]);
            Names = [.. Names.Where((_, i) => i != index)];
        }

        public bool TakeLogin(Span<byte> name, Span<byte> password)
        {
            if (Comes is not { } login) return false;
            Comes = null;
            name[Encoding.Latin1.GetBytes(login.Name, name)] = 0;
            password[Encoding.Latin1.GetBytes(login.Password, password)] = 0;
            fixed (byte* a = name, b = password) Took?.Invoke((nint)a, (nint)b);
            return true;
        }

        public string Server => "sunrise.net-7.org";
        public void ChooseNextServer() => Said.Add("next server");
        public EnbNextServerStatus Status => EnbNextServerStatus.Online;
        public string StatusText => "ONLINE";
        public void AskStatus() => Said.Add("ask");
        public bool RemembersLogin { get; set; }
        public IEnbNextImport? Import => null;
        public IEnbNextAccounts? Accounts => this;
        public IEnbNextGroups? Groups => null;

        public IEnbInterfaceMouse? Mouse18 => null;
        public void Quit() => Said.Add("quit");
        public EnbInterfaceWindow? MakeScreen(EnbCharacterView view, IEnbSceneClass scene, int mode, int modeBefore) => Window = mode == 1 ? new EnbNextLoginInterface(view, scene, this, this) : null;
        public void Disconnect() { }
        public void Connect() { }
        public byte* UserName1084 => null;
        public string SentName = "", SentPassword = "";
        public void SetUserName(byte* name) => SentName = Of(name);
        public void SetPassword(byte* password) => SentPassword = Of(password);

        public bool? LogIn()
        {
            Said.Add("log in");
            return false;
        }

        public void GoNext() { }
        public void SetMode(int mode) => Said.Add("mode " + mode);
        public bool Answered1D { get; set; }
        public bool HasCharacter(int slot) => false;
        public int ServerTime1130 => 0;
        public ReadOnlySpan<byte> EndsOn1100 => "\0"u8;
        public void OpenAccountPage() => Said.Add("page");
    }

    private static string Of(byte* text) => Encoding.Latin1.GetString(System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text));

    private sealed class Stage : IDisposable
    {
        public readonly Rig Rig;
        public readonly Login Task = new();
        public readonly Question Question = new();
        public readonly EnbCharacterView View;
        public EnbNextLoginInterface Window => Task.Window!;
        public List<string> Said => Task.Said;

        public Stage(Rig rig, int accounts)
        {
            Rig = rig;
            EnbRslSoundSystem.LoadAudioResource = (_, _) => null;
            Task.Names = [.. Enumerable.Range(0, accounts).Select(i => "Pilot" + i)];
            View = new EnbCharacterView(Task, 0) { Object34 = Question };
            View.SetMode(1);
            for (int i = 0; i < 2000 && Window.ComesCA; i++) Frame();
            Assert.False(Window.ComesCA);
            Frame();
        }

        public void Dispose() => EnbCharacterViewTests.Drop(View);

        public void Frame()
        {
            Rig.Pass(50);
            View.UpdateView();
            View.Render(true);
        }

        /// <summary>The mouse on a place of the screen of 640 x 480.</summary>
        public void Point(float x, float y)
        {
            EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(x / 640f, y / 480f);
            Frame();
        }

        public void Click(float x, float y)
        {
            Point(x, y);
            Put(1, 0, x, y);
            Put(1, 0x1000, x, y);
        }

        public void Wheel(bool down, float x, float y)
        {
            Point(x, y);
            Put(down ? (ushort)0x102 : (ushort)0x101, 0, x, y);
        }

        private void Put(ushort key, ushort flags, float x, float y)
        {
            var e = new EnbInputEvent { Key = key, Flags = flags, X = x / 640f, Y = y / 480f };
            EnbInputHandlers.PutEvent(ref e);
            var got = EnbGadget.RunInput(View.Gadgets2C!);
            View.Dispatcher04.Dispatch(ref got);
            Frame();
        }

        public void Key(ushort key)
        {
            var e = new EnbInputEvent { Key = key };
            EnbInputHandlers.PutEvent(ref e);
            var got = EnbGadget.RunInput(View.Gadgets2C!);
            View.Dispatcher04.Dispatch(ref got);
            Frame();
        }

        /// <summary>The names of the list, the one that is chosen with a star.</summary>
        public string List() => string.Join(" ", Enumerable.Range(0, EnbNextLoginInterface.Rows).Where(i => Window.GetRowText(i) is { } t && t.IsNotHiddenAtAll())
            .Select(i => Rig.TextOf(Window.GetRowText(i)!) + (Rig.ColourOf(Window.GetRowText(i)!) == "FA_GREEN" ? "*" : "")));

        public (string, string) Boxes => (Of(Window.NameA4!.Text30->Text00), Of(Window.PasswordA8!.Text30->Text00));
    }

    private static void With(int accounts, Action<Stage> body) => EnbCharacterViewTests.With(rig =>
    {
        using var stage = new Stage(rig, accounts);
        body(stage);
    });

    private static (float, float, float, float) Place(EnbGadget? gadget)
    {
        gadget!.GetBox(out var box);
        return (MathF.Round(320f + box.Center.X - box.Extent.X, 1), MathF.Round(240f - box.Center.Y - box.Extent.Y, 1), MathF.Round(320f + box.Center.X + box.Extent.X, 1), MathF.Round(240f - box.Center.Y + box.Extent.Y, 1));
    }

    private const float ArrowX = 219f, Name = 116.5f;

    /// <summary>Nothing is drawn over a text or a small part, with the list closed and open.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsWrittenIsSeen() => EnbDrawnOverTests.AsInTheClient(() => With(12, s =>
    {
        s.Frame();
        Assert.Empty(EnbDrawnOverTests.Covered(s.View, s.Window, false, "EXIT", "CLICK_DOWN", "CLICK_UP", "OPTIONS_BUT", "ICON06", "CHECK00"));
        s.Click(ArrowX, Name);
        Assert.True(s.Window.ListOpen);
        Assert.Empty(EnbDrawnOverTests.Covered(s.View, s.Window, false, "EXIT", "CLICK_DOWN", "CLICK_UP", "OPTIONS_BUT", "ICON06", "CHECK00"));
        s.Task.Names = [];
        s.Frame();
        s.Frame();
        Assert.True(s.Window.ListOpen && s.Window.NoAccounts!.IsNotHiddenAtAll());
        Assert.Empty(EnbDrawnOverTests.Covered(s.View, s.Window, false, "EXIT", "CLICK_DOWN", "CLICK_UP", "OPTIONS_BUT", "ICON06", "CHECK00"));
    }));

    /// <summary>The arrow in the box of the name opens the list below it, as wide as the box without the arrow; what it covers is away as long.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachAtItsPlace() => With(3, s =>
    {
        var w = s.Window;
        Assert.Equal((212f, 106f, 226f, 127f), Place(w.Arrow));
        Assert.True(w.GetRow(0)!.Object30!.IsHidden() && w.GetRowText(0)!.IsHidden() && w.GetForget(8)!.Object30!.IsHidden() && w.ScrollUp!.Object30!.IsHidden() && w.ScrollDown!.Object30!.IsHidden() && w.NoAccounts!.IsHidden());
        s.Click(ArrowX, Name);
        Assert.True(w.ListOpen);
        Assert.Equal("Pilot0* Pilot1 Pilot2", s.List());
        Assert.Equal((78f, 128f, 212f, 151f), Place(w.GetRow(0)));
        Assert.Equal((78f, 174f, 212f, 197f), Place(w.GetRow(2)));
        Assert.Equal((198f, 134.5f, 208f, 144.5f), Place(w.GetForget(0)));
        Assert.True(w.GetRow(3)!.Object30!.IsHidden() && w.GetForget(3)!.Object30!.IsHidden() && w.ScrollUp!.Object30!.IsHidden() && w.ScrollDown!.Object30!.IsHidden() && w.NoAccounts!.IsHidden());
        Assert.True(w.ButtonsB4[1]!.Object30!.IsHidden() && w.PasswordA8!.Text44!.IsHidden() && w.Remember!.Object30!.IsHidden() && w.RememberText!.IsHidden());
        s.Click(ArrowX, Name);
        Assert.False(w.ListOpen);
        Assert.Equal("", s.List());
        Assert.True(w.GetRow(0)!.Object30!.IsHidden() && w.GetForget(0)!.Object30!.IsHidden());
        Assert.False(w.ButtonsB4[1]!.Object30!.IsHidden() || w.PasswordA8.Text44.IsHidden() || w.Remember.Object30.IsHidden() || w.RememberText.IsHidden());
        Assert.Empty(s.Said);
    });

    /// <summary>More than nine: arrows, the wheel and the keys bring the others.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void MoreThanNine() => With(12, s =>
    {
        var w = s.Window;
        s.Click(ArrowX, Name);
        Assert.Equal((78f, 128f, 200f, 151f), Place(w.GetRow(0)));
        Assert.Equal((186f, 134.5f, 196f, 144.5f), Place(w.GetForget(0)));
        Assert.Equal((201f, 130f, 211f, 140f), Place(w.ScrollUp));
        Assert.Equal((201f, 323f, 211f, 333f), Place(w.ScrollDown));
        Assert.StartsWith("Pilot0* Pilot1 ", s.List());
        s.Click(206f, 328f);
        Assert.StartsWith("Pilot1 ", s.List());
        for (int i = 0; i < 5; i++) s.Click(206f, 328f);
        Assert.EndsWith(" Pilot11", s.List());
        Assert.StartsWith("Pilot3 ", s.List());
        s.Click(206f, 135f);
        Assert.StartsWith("Pilot2 ", s.List());
        s.Wheel(false, 120f, 162f);
        Assert.Equal("Pilot1 Pilot2 Pilot3* Pilot4 Pilot5 Pilot6 Pilot7 Pilot8 Pilot9", s.List());      // the mouse did not move
        s.Wheel(true, 120f, 162f);
        Assert.StartsWith("Pilot2 ", s.List());
        for (int i = 0; i < 20; i++) s.Key(0x28);
        Assert.EndsWith("Pilot11*", s.List());
        for (int i = 0; i < 9; i++) s.Key(0x26);
        Assert.StartsWith("Pilot2* ", s.List());
        for (int i = 0; i < 9; i++) s.Key(0x26);
        Assert.StartsWith("Pilot0* ", s.List());
        s.Key(0xD);
        Assert.Equal(["choose Pilot0"], s.Said);
        Assert.False(w.ListOpen);

        // A row is the account that stands in it.
        s.Said.Clear();
        s.Click(ArrowX, Name);
        for (int i = 0; i < 3; i++) s.Click(206f, 328f);
        s.Click(120f, 162f);
        Assert.Equal(["choose Pilot4"], s.Said);
    });

    /// <summary>A long name stays clear of the cross of its row, with the arrows of a long list too; one that has no room is cut, and the mouse is told the whole of it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(3)]
    [InlineData(12)]
    public void ALongNameStaysClearOfTheCross(int accounts) => With(accounts, s =>
    {
        var w = s.Window;
        string nineteen = "AdmiralLongbottom19", longest = new('W', 64);
        s.Task.Names = [nineteen, longest, .. s.Task.Names[2..]];
        s.Click(ArrowX, Name);
        s.Frame();
        for (int i = 0; i < 3; i++)
        {
            ref readonly var text = ref w.GetRowText(i)!.GetBoundingBox();
            var (row, cross) = (Place(w.GetRow(i)), Place(w.GetForget(i)));
            Assert.True(text.Extent.X > 5f);
            Assert.InRange(320f + text.Center.X - text.Extent.X, row.Item1 + 1f, cross.Item1);
            Assert.InRange(320f + text.Center.X + text.Extent.X, row.Item1, cross.Item1 - 1f);
        }

        Assert.StartsWith(nineteen + "* WWWW", s.List());
        Assert.EndsWith("W...", Rig.TextOf(w.GetRowText(1)!));
        Assert.Equal(("", longest, ""), (TipOf(w.GetRow(0)), TipOf(w.GetRow(1)), TipOf(w.GetRow(2))));
        // The same name has less room when the list becomes so long that it has arrows.
        string wide = Rig.TextOf(w.GetRowText(1)!);
        s.Task.Names = [.. s.Task.Names, .. Enumerable.Range(0, 12).Select(static i => "More" + i)];
        s.Frame();
        s.Frame();
        Assert.Equal(accounts == 3, Rig.TextOf(w.GetRowText(1)!).Length < wide.Length);
        s.Task.Names = [longest, .. s.Task.Names[2..]];
        s.Frame();
        Assert.Equal((longest, ""), (TipOf(w.GetRow(0)), TipOf(w.GetRow(1)))); // each has its own
    });

    /// <summary>A click on a row, or Enter, takes the account; when its password is there, both stand in the boxes, and Enter logs in. The list begins with the account that stands in the box.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheAccountIsTaken() => With(4, s =>
    {
        var w = s.Window;
        s.Click(ArrowX, Name);
        s.Point(120f, 162f);
        Assert.Equal("Pilot0 Pilot1* Pilot2 Pilot3", s.List());
        s.Click(120f, 185f);
        Assert.Equal(["choose Pilot2"], s.Said);
        Assert.False(w.ListOpen);
        Assert.Equal(("Pilot2", ""), s.Boxes);
        s.Task.Comes = ("pilot2", "abc123");
        s.Frame();
        Assert.Equal((("pilot2", "abc123"), true, true, false), (s.Boxes, s.Task.RemembersLogin, w.PasswordA8!.Active3C, w.NameA4!.Active3C));
        Assert.DoesNotContain("abc123", Rig.TextOf(w.PasswordA8.Text44!));
        s.Point(320f, 240f);
        s.Click(ArrowX, Name);
        Assert.False(w.PasswordA8.Active3C);
        Assert.Equal("Pilot0 Pilot1 Pilot2* Pilot3", s.List());
        s.Said.Clear();
        s.Key(0x1B);        // the list closes, nobody asks whether he wants to quit
        Assert.Equal((false, ""), (w.ListOpen, s.Question.Asked));
        s.Click(ArrowX, Name);
        s.Click(120f, 208f);
        s.Task.Comes = ("Pilot3", "");
        s.Frame();
        Assert.Equal(("Pilot3", ""), s.Boxes);
        s.Click(ArrowX, Name);
        s.Click(120f, 162f);
        s.Task.Comes = ("Pilot1", "xyz");
        s.Frame();
        s.Said.Clear();
        s.Key(0xD);
        Assert.Equal(("Pilot1", "xyz", "log in"), (s.Task.SentName, s.Task.SentPassword, s.Said.Single()));
    });

    /// <summary>The X asks, and then forgets; what is beside the list closes it and does nothing else.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnAccountIsForgotten() => With(3, s =>
    {
        var w = s.Window;
        foreach (var (answer, said) in new[] { (2, ""), (1, "forget Pilot1") })
        {
            s.Click(ArrowX, Name);
            s.Click(203f, 162.5f);
            Assert.False(w.ListOpen);
            Assert.Equal("YES_NO|Forget saved login 'Pilot1'? This removes its saved password from this computer, not the game account.|320", s.Question.Asked);
            Assert.Empty(s.Said);
            s.Frame();
            Assert.False(w.Arrow!.IsEnabled());
            s.Question.Answer = answer;
            s.Frame();
            Assert.False(s.Question.Open7C);
            Assert.Equal(said, string.Join(";", s.Said));
            s.Frame();
            s.Frame();
            Assert.True(w.Arrow.IsEnabled());
        }

        // Escape is no for Next's own question alone.
        s.Question.Ask("OK\0"u8, "made up\0"u8, 0x140);
        s.Frame();
        s.Key(0x1B);
        Assert.True(s.Question.Open7C);
        s.Question.Close();
        for (int i = 0; i < 4; i++) s.Frame();
        // What is answered to another question later is not for it.
        s.Said.Clear();
        s.Question.Answer = 1;
        s.Frame();
        Assert.Empty(s.Said);
        s.Question.Answer = 0;
        s.Click(ArrowX, Name);
        Assert.Equal("Pilot0 Pilot2", s.List().Replace("*", ""));
        foreach (var (x, y) in new[] { (320f, 240f), (350f, 445f), (100f, 80f), (556f, 445f) })
        {
            if (!w.ListOpen) s.Click(ArrowX, Name);
            Assert.True(w.ListOpen);
            s.Click(x, y);
            Assert.False(w.ListOpen, $"{x} {y}");
        }
        Assert.Empty(s.Said);
        s.Click(100f, 80f);         // without the list each button is what it was
        Assert.Equal(["next server"], s.Said);

        // A question closes it.
        s.Click(ArrowX, Name);
        s.Question.Open7C = true;
        s.Frame();
        s.Frame();
        Assert.False(w.ListOpen);
    });

    private static string TipOf(EnbGadget? gadget) => gadget!.GetTooltip() == null ? "" : Of(gadget.GetTooltip());

    /// <summary>With the account that is forgotten its name and its password leave the boxes, whatever the case of what was typed, and "Remember login" goes off; those of another one stay.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoIsForgottenLeavesTheBoxes() => With(3, s =>
    {
        var w = s.Window;
        foreach (var (typed, stays) in new[] { ("Pilot2", true), ("pILOT1", false) })
        {
            fixed (byte* name = Encoding.Latin1.GetBytes(typed + "\0"), password = "notreal1\0"u8)
            {
                w.NameA4!.SetText(name, false);
                w.PasswordA8!.SetText(password, false);
            }
            s.Task.RemembersLogin = true;
            s.Task.Names = ["Pilot0", "Pilot1", "Pilot2"];
            for (int i = 0; i < 4; i++) s.Frame();
            s.Click(ArrowX, Name);
            s.Click(203f, 162.5f);
            s.Question.Answer = 1;
            s.Frame();
            s.Question.Answer = 0;
            Assert.Equal(["Pilot0", "Pilot2"], s.Task.Names);
            Assert.Equal(stays ? (typed, "notreal1", true) : ("", "", false), (Of(w.NameA4.Text30->Text00), Of(w.PasswordA8.Text30->Text00), s.Task.RemembersLogin));
            for (int i = 0; i < 9; i++) Assert.Equal(stays && i < 8 ? (byte)"notreal1"[i] : (byte)0, w.PasswordA8.Text30->Text00[i]); // none of its letters behind the 0
        }
    });

    /// <summary>What comes for an account the player has left again is dropped: another name in the box, a login that runs, a question.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatComesTooLateIsDropped() => With(3, s =>
    {
        var w = s.Window;
        (string, string) Boxes() => (Of(w.NameA4!.Text30->Text00), Of(w.PasswordA8!.Text30->Text00));
        void Choose()
        {
            for (int i = 0; i < 4; i++) s.Frame();
            fixed (byte* old = "older\0"u8) w.PasswordA8!.SetText(old, false);
            s.Click(ArrowX, Name);
            s.Click(120f, 162f);
            Assert.Equal(("Pilot1", ""), Boxes()); // at once: the name, and no password
            s.Task.RemembersLogin = false;
        }

        Choose();
        s.Task.Comes = ("Pilot1", "notreal1");
        s.Frame();
        Assert.Equal((("Pilot1", "notreal1"), true), (Boxes(), s.Task.RemembersLogin));

        Choose();
        fixed (byte* other = "someone\0"u8) w.NameA4!.SetText(other, false);
        s.Task.Comes = ("Pilot1", "notreal1");
        s.Frame();
        Assert.Equal((("someone", ""), false), (Boxes(), s.Task.RemembersLogin));
        Assert.Null(s.Task.Comes);

        // The player has emptied the box: that is another name, too.
        Choose();
        w.NameA4.SetText(null, false);
        s.Task.Comes = ("Pilot1", "notreal1");
        s.Frame();
        Assert.Equal((("", ""), false), (Boxes(), s.Task.RemembersLogin));
        // Nobody was chosen and nothing stands there: the account of the last time comes from the store itself.
        s.Task.Comes = ("Pilot0", "notreal0");
        s.Frame();
        Assert.Equal((("Pilot0", "notreal0"), true), (Boxes(), s.Task.RemembersLogin));

        Choose();
        s.Question.Open7C = true;
        s.Task.Comes = ("Pilot1", "notreal1");
        s.Frame();
        s.Question.Open7C = false;
        s.Frame();
        Assert.Equal((("Pilot1", ""), false), (Boxes(), s.Task.RemembersLogin));

        Choose();
        s.Click(556f, 445f);
        Assert.True(w.WaitsC9);
        s.Task.Comes = ("Pilot1", "notreal1");
        s.Frame();
        Assert.Null(s.Task.Comes);
        Assert.Equal((("Pilot1", ""), false), (Boxes(), s.Task.RemembersLogin));
    });

    /// <summary>The boxes cannot take the text: the two copies on the stack are cleared all the same.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AFaultInTheBoxesLeavesNoPasswordOnTheStack() => With(3, s =>
    {
        var box = s.Window.PasswordA8!;
        var text = box.Text30;
        nint name = 0, password = 0;
        for (int i = 0; i < 4; i++) s.Frame();
        s.Window.NameA4!.SetText(null, false);
        s.Task.Took = (a, b) =>
        {
            (name, password) = (a, b);
            box.Text30 = null;          // the box of the password has no text any more: SetText reads through it
        };
        s.Task.Comes = ("Pilot0", "notreal0");
        bool failed = false;
        int left = 0;
        try { s.Frame(); }
        catch (NullReferenceException) { failed = true; }
        // No call before this is read: the stack below is as the fault has left it.
        for (int i = 0; i < 6; i++) left += (((byte*)name)[i] == "Pilot0"u8[i] ? 1 : 0) + (((byte*)password)[i] == "notreal0"u8[i] ? 1 : 0);
        box.Text30 = text;
        Assert.Equal((true, 0), (failed, left));
    });

    /// <summary>The words of "Remember login" are pressed like its box; the list that opened before the accounts were read lights the first; the tooltips are the earlier client's.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AsTodaysScreenDoes() => With(0, s =>
    {
        var w = s.Window;
        var (left, top, _, _) = Place(w.Remember);
        foreach (var (x, y, hit) in new[] { (5f, 5f, true), (60f, 6f, true), (130f, 11.5f, true), (60f, 13f, false), (60f, -1f, false), (-1f, 5f, false), (149f, 5f, false) })
        {
            bool before = s.Task.RemembersLogin;
            s.Click(left + x, top + y);
            Assert.True(hit == (before != s.Task.RemembersLogin), $"{x} {y}");
        }

        const string none = "No saved accounts for this server. Use Remember login when signing in, or Import Accounts to import from Net-7.org.", import = "Import your game accounts and character names from Net-7.org. Review them before saving.";
        Assert.Equal((none, import), (TipOf(w.Arrow), TipOf(w.Import)));
        s.Task.IsBusy = true;
        s.Click(ArrowX, Name);
        s.Frame();
        Assert.Equal(("Loading saved accounts...", ""), (TipOf(w.Arrow), TipOf(w.Import)));
        s.Task.Names = ["One", "Two"];
        s.Task.IsBusy = false;
        s.Frame();
        Assert.Equal(("One* Two", "", "Forget this login."), (s.List(), TipOf(w.Arrow), TipOf(w.GetForget(0))));
        s.Said.Clear();
        s.Key(0xD);
        Assert.Equal(["choose One"], s.Said);

        // It comes beside the mouse.
        var tooltip = s.View.Tooltip30!;
        w.Import!.GetBox(out var box);
        s.Point(320f + box.Center.X, 240f - box.Center.Y);
        for (int i = 0; i < 100 && !tooltip.IsShown; i++)
        {
            EnbGadget.RunInput(s.View.Gadgets2C!);
            s.Frame();
        }
        Assert.True(tooltip.IsShown);
        Assert.Same(w.Import, tooltip.Gadget04);
        s.Click(556f, 445f);         // a login runs
        Assert.True(w.WaitsC9);
        s.Frame();
        Assert.Equal(("", ""), (TipOf(w.Import), TipOf(w.GetForget(0))));
    });

    /// <summary>Another client of the player changes the list. What the player means is the account whose name was seen, not whoever stands in its row by then; when it has gone, nothing happens.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AListThatChangesMeanwhile() => With(4, s =>
    {
        var w = s.Window;
        void Without(string name) => s.Task.Names = [.. s.Task.Names.Where(n => n != name)];
        void Ask()
        {
            s.Task.Names = ["Pilot0", "Pilot1", "Pilot2", "Pilot3"];
            for (int i = 0; i < 4; i++) s.Frame();
            s.Click(ArrowX, Name);
            s.Click(203f, 162.5f);
            Assert.StartsWith("YES_NO|Forget saved login 'Pilot1'?", s.Question.Asked, StringComparison.Ordinal);
            s.Said.Clear();
        }

        // The question.
        Ask();
        Without("Pilot0");
        s.Question.Answer = 1;
        s.Frame();
        Assert.Equal(["forget Pilot1"], s.Said);
        Assert.Equal(["Pilot2", "Pilot3"], s.Task.Names);
        Ask();
        Without("Pilot1");
        s.Question.Answer = 1;
        s.Frame();
        Assert.Empty(s.Said);
        Assert.False(s.Question.Open7C);
        s.Question.Answer = 0;

        // A row and its X, pressed on what the last picture showed.
        foreach (string gone in new[] { "Pilot0", "Pilot1" })
            foreach (int action in new[] { EnbNextLoginInterface.ActionRow + 1, EnbNextLoginInterface.ActionForget + 1 })
            {
                s.Task.Names = ["Pilot0", "Pilot1", "Pilot2", "Pilot3"];
                for (int i = 0; i < 4; i++) s.Frame();
                s.Click(ArrowX, Name);
                (s.Question.Asked, s.Question.Open7C) = ("", false);
                s.Said.Clear();
                Without(gone);
                w.OnAction(action);
                Assert.False(w.ListOpen);
                bool row = action == EnbNextLoginInterface.ActionRow + 1, there = gone == "Pilot0";
                Assert.Equal(row && there ? "choose Pilot1" : "", string.Join(";", s.Said));
                Assert.Equal(!row && there, s.Question.Asked.Contains("'Pilot1'", StringComparison.Ordinal));
                Assert.Equal(!row && there, s.Question.Open7C);
                if (!s.Question.Open7C) continue;
                s.Question.Answer = 2;
                s.Frame();
                s.Question.Answer = 0;
            }

        // The keys: the light stays with its account; without it nobody is chosen, and the next key begins at the top.
        w.NameA4!.SetText(null, false);
        s.Task.Names = ["Pilot0", "Pilot1", "Pilot2", "Pilot3"];
        for (int i = 0; i < 4; i++) s.Frame();
        s.Click(ArrowX, Name);
        s.Point(320f, 240f);
        s.Key(0x28);
        s.Key(0x28);
        s.Frame();
        Assert.Equal("Pilot0 Pilot1 Pilot2* Pilot3", s.List());
        Without("Pilot0");
        s.Frame();
        Assert.Equal("Pilot1 Pilot2* Pilot3", s.List());
        s.Said.Clear();
        s.Key(0xD);
        Assert.Equal(["choose Pilot2"], s.Said);
        s.Said.Clear();
        w.NameA4.SetText(null, false);
        s.Click(ArrowX, Name);
        s.Point(320f, 240f);
        s.Key(0x28);
        s.Frame();
        Assert.Equal("Pilot1 Pilot2* Pilot3", s.List());
        Without("Pilot2");
        s.Frame();
        Assert.Equal("Pilot1 Pilot3", s.List());
        s.Key(0x28);
        s.Frame();
        Assert.Equal("Pilot1* Pilot3", s.List());
        Without("Pilot1");
        s.Frame();
        s.Key(0xD);
        Assert.False(w.ListOpen);
        Assert.Empty(s.Said);
    });

    /// <summary>None are there, or they are read just now.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NoAccounts() => With(0, s =>
    {
        var w = s.Window;
        s.Task.IsBusy = true;
        s.Click(ArrowX, Name);
        Assert.Equal(("Loading...", true, ""), (Rig.TextOf(w.NoAccounts!), w.NoAccounts!.IsNotHiddenAtAll(), s.List()));
        Assert.True(w.NoAccountsBar!.IsNotHiddenAtAll());
        var bar = w.NoAccountsBar.GetBoundingBox();
        s.Task.IsBusy = false;
        s.Frame();
        Assert.Equal("No saved accounts", Rig.TextOf(w.NoAccounts));
        s.Key(0x28);
        s.Key(0xD);
        Assert.False(w.ListOpen);
        Assert.Empty(s.Said);
        Assert.True(w.NoAccounts.IsHidden() && w.NoAccountsBar.IsHidden());
        s.Click(ArrowX, Name);
        s.Task.Names = ["One"];
        s.Frame();
        Assert.Equal(("One*", true, true), (s.List(), w.NoAccounts.IsHidden(), w.NoAccountsBar.IsHidden()));
        // It stood where the first row stands now.
        var row = w.GetRow(0)!.Object30!.GetBoundingBox();
        foreach (float apart in (float[])[bar.Center.X - row.Center.X, bar.Center.Y - row.Center.Y, bar.Extent.X - row.Extent.X, bar.Extent.Y - row.Extent.Y]) Assert.InRange(apart, -.05f, .05f);
    });

    /// <summary>A hundred lists leave no block and no handle; an open one makes nothing in a quiet picture.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredListsLeaveNothing() => With(12, s =>
    {
        (int, int, int, int, uint, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count,
            EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        s.Click(ArrowX, Name);
        for (int i = 0; i < 10; i++) s.Frame();
        EnbAllocations.None(300, () =>
        {
            s.Rig.Now += 16;
            s.View.UpdateView();
        });

        (int, int, int, int, uint, int, uint) before = default;
        for (int i = 0; i < 60; i++)
        {
            s.View.DropScreen();
            s.View.DropNarrator();
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
            s.Rig.Assets.FreeAssets();
            if (i == 9) before = Now();
            if (i > 9 && i % 10 == 9) Assert.Equal((i, before), (i, Now()));
            s.View.SetMode(1);
            s.Window.ComesCA = s.Window.WaitsC9 = false;
            Assert.True(s.Window.OnAction(EnbNextLoginInterface.ActionList) && s.Window.ListOpen);
            s.View.UpdateView();
        }
    });
}
