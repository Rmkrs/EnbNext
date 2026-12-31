using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The groups of accounts on the login screen: "Account" and "Group", their list, and the chosen one in the place of the two boxes.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLoginGroupsTests : IDisposable
{
    private readonly EnbCharacterViewTests _globals = new();
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;
    private readonly EnbInputState? _state = EnbInputHandlers.State;

    public EnbLoginGroupsTests()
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

    private sealed class Login : IEnbLoginTask, IEnbNextLogin, IEnbNextAccounts, IEnbNextGroups
    {
        public readonly List<string> Said = [];
        // Each name has an Id of its own, wherever it stands.
        private static Guid[] IdsOf(string[] names) => [.. names.Select(n => new Guid(System.Security.Cryptography.SHA256.HashData(Encoding.Latin1.GetBytes(n)).AsSpan(0, 16)))];
        public string[] Names { get; set { field = value; _ids = IdsOf(value); } } = [];
        private Guid[] _ids = [];
        public (string Name, string Password)? Comes;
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
            return true;
        }

        public string Server => "sunrise.net-7.org";
        public void ChooseNextServer() => Said.Add("next server");
        public EnbNextServerStatus Status => EnbNextServerStatus.Online;
        public string StatusText => "ONLINE";
        public void AskStatus() => Said.Add("ask");
        public bool RemembersLogin { get; set; }
        public IEnbNextAccounts? Accounts => this;
        public IEnbNextImport? Import => null;
        public IEnbNextGroups? Groups => this;

        public string[] GroupNames { get; set { field = value; GroupIds = IdsOf(value); } } = [];
        public Guid[] GroupIds = [];
        public bool GroupMode { get; set; }
        int IEnbNextGroups.Count => GroupNames.Length;
        string IEnbNextGroups.GetName(int index) => GroupNames[index];
        Guid IEnbNextGroups.GetId(int index) => GroupIds[index];
        public Guid Selected { get; set; }
        public IReadOnlyList<string> Members { get; set; } = [];
        public void Refresh() => Said.Add("refresh");

        public void Select(Guid id)
        {
            int index = Array.IndexOf(GroupIds, id);
            Said.Add("select " + GroupNames[index]);
            Selected = id;
            Members = ["dax: " + GroupNames[index], "kira: Two"];
        }

        public void Delete(Guid id)
        {
            int index = Array.IndexOf(GroupIds, id);
            Said.Add("delete " + GroupNames[index]);
            GroupNames = [.. GroupNames.Where((_, i) => i != index)];
            Selected = Guid.Empty;
        }


        // Its window is EnbLoginComposeTests'.
        public IEnbNextComposer? Compose(Guid id)
        {
            Said.Add("compose " + Array.IndexOf(GroupIds, id));
            return null;
        }

        public void Start() => Said.Add("start " + GroupNames[Array.IndexOf(GroupIds, Selected)]);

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

        public Stage(Rig rig, int groups)
        {
            Rig = rig;
            EnbRslSoundSystem.LoadAudioResource = (_, _) => null;
            Task.Names = ["One", "Two"];
            Task.GroupNames = [.. Enumerable.Range(0, groups).Select(i => "Group" + i)];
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

        public void Put(ushort key, ushort flags, float x, float y)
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

        /// <summary>Who is in the chosen group, as it is seen.</summary>
        public string Members() => string.Join("|", Enumerable.Range(0, EnbNextLoginInterface.MostMembers).Select(i => Window.GetMember(i)!).Where(t => t.IsNotHiddenAtAll()).Select(Rig.TextOf));
    }

    private static void With(int groups, Action<Stage> body) => EnbCharacterViewTests.With(rig =>
    {
        using var stage = new Stage(rig, groups);
        body(stage);
    });

    private static (float, float, float, float) Place(EnbGadget? gadget)
    {
        gadget!.GetBox(out var box);
        return (MathF.Round(320f + box.Center.X - box.Extent.X, 1), MathF.Round(240f - box.Center.Y - box.Extent.Y, 1), MathF.Round(320f + box.Center.X + box.Extent.X, 1), MathF.Round(240f - box.Center.Y + box.Extent.Y, 1));
    }

    private const float ArrowX = 219f, Name = 116.5f;

    private static bool Seen(EnbButtonGadget? gadget) => !gadget!.Object30!.IsHidden();

    /// <summary>Nothing is drawn over a text or a small part, with the list of the groups open and with a chosen one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsWrittenIsSeen() => EnbDrawnOverTests.AsInTheClient(() => With(3, s =>
    {
        s.Click(ArrowX, Name);
        s.Click(180f, Name);
        s.Point(320f, 240f);
        Assert.True(s.Window.ListOpen && Seen(s.Window.GetEdit(0)) && Seen(s.Window.Create));
        Assert.Empty(EnbDrawnOverTests.Covered(s.View, s.Window, false, "EXIT", "CLICK_DOWN", "CLICK_UP", "OPTIONS_BUT", "ICON06", "CHECK00"));
        s.Click(140f, 140f);
        s.Frame();
        Assert.Contains("dax", s.Members(), StringComparison.Ordinal);
        Assert.Empty(EnbDrawnOverTests.Covered(s.View, s.Window, false, "EXIT", "CLICK_DOWN", "CLICK_UP", "OPTIONS_BUT", "ICON06", "CHECK00"));
    }));

    /// <summary>"Account" and "Group" stand over the list, the one that is on in green; the other brings its own list.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AccountsOrGroups() => With(2, s =>
    {
        var w = s.Window;
        Assert.False(Seen(w.GetMode(0)) || Seen(w.GetMode(1)) || Seen(w.Create) || Seen(w.GetEdit(EnbNextLoginInterface.ClosedRow)) || Seen(w.DeleteChosen));
        for (int i = 0; i <= EnbNextLoginInterface.ClosedRow; i++) Assert.True(!Seen(w.GetEdit(i)) && w.GetPencil(i)!.IsHidden() && w.GetPencil(i)!.IsInScene());
        s.Click(ArrowX, Name);
        Assert.Equal("One* Two", s.List());
        Assert.True(Seen(w.GetMode(0)) && Seen(w.GetMode(1)) && !Seen(w.ButtonsB4[0]) && w.NameA4!.Text44!.IsHidden() && !Seen(w.Create) && !Seen(w.GetEdit(0)));
        Assert.Equal(((78.5f, 105f, 144.5f, 128f), (145.5f, 105f, 211.5f, 128f)), (Place(w.GetMode(0)), Place(w.GetMode(1))));
        Assert.Equal(("Account", "Group", "FA_GREEN", "FA_WHITE"), (Rig.TextOf(w.GetModeText(0)!), Rig.TextOf(w.GetModeText(1)!), Colour(w.GetModeText(0)), Colour(w.GetModeText(1))));
        s.Click(180f, Name);
        s.Point(320f, 240f);
        Assert.Equal((true, "refresh"), (s.Task.GroupMode, string.Join(";", s.Said)));
        Assert.True(w.ListOpen);
        Assert.Equal("Group0* Group1", s.List());
        Assert.Equal(("FA_WHITE", "FA_GREEN"), (Colour(w.GetModeText(0)), Colour(w.GetModeText(1))));
        Assert.Equal(((198f, 134.5f, 208f, 144.5f), (184f, 134.5f, 194f, 144.5f), (78f, 174f, 212f, 197f)), (Place(w.GetForget(0)), Place(w.GetEdit(0)), Place(w.Create)));
        Assert.True(Seen(w.GetEdit(1)) && !Seen(w.GetEdit(2)) && Seen(w.Create));
        s.Click(110f, Name);
        s.Point(320f, 240f);
        Assert.False(s.Task.GroupMode);
        Assert.Equal("One* Two", s.List());
        Assert.False(Seen(w.GetEdit(0)) || Seen(w.Create));
        s.Key(0x1B);
        Assert.True(!w.ListOpen && Seen(w.ButtonsB4[0]) && Seen(w.ButtonsB4[1]) && !w.NameA4.Text44.IsHidden() && !Seen(w.GetMode(0)));
    });

    private static string Colour(EnbInterfaceTextElementRenderObj? text) => Rig.ColourOf(text!);

    /// <summary>The chosen group stands in the box of the name, its members below; the boxes and their words are away. Enter and "Accept" start it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheChosenGroup() => With(3, s =>
    {
        var w = s.Window;
        s.Task.GroupMode = true;
        s.Frame();
        s.Frame();
        var texts = EnbAttachedTexts.Instance!;
        Assert.Equal(("Choose group", ""), (Rig.TextOf(w.GroupName!), s.Members()));
        Assert.True(Seen(w.ButtonsB4[0]) && !Seen(w.ButtonsB4[1]) && w.NameA4!.Text44!.IsHidden() && w.PasswordA8!.Text44!.IsHidden() && !Seen(w.Remember) && w.RememberText!.IsHidden() && !Seen(w.DeleteChosen) && !Seen(w.GetEdit(EnbNextLoginInterface.ClosedRow)));
        Assert.True(texts.Get("N_fe01a\0"u8, s.View.Models1B8[0]).IsHidden() && texts.Get("P_fe01a\0"u8, s.View.Models1B8[0]).IsHidden());
        s.Key(0xD);
        s.Key(9);
        Assert.Empty(s.Said);                     // no group, no boxes
        Assert.Equal("OK_SMALL|Choose or create a group first.|320", s.Question.Asked);
        s.Question.Close();
        s.Frame();
        s.Frame();
        s.Click(100f, Name);                      // the name is pressed like the arrow
        Assert.True(w.ListOpen);
        Assert.Equal(("Delete this group.", "Edit this group."), (Of(w.GetForget(0)!.GetTooltip()), Of(w.GetEdit(0)!.GetTooltip())));
        s.Click(ArrowX, Name);
        Assert.False(w.ListOpen);
        Assert.Equal(("Delete this group.", "Edit this group."), (Of(w.DeleteChosen!.GetTooltip()), Of(w.GetEdit(EnbNextLoginInterface.ClosedRow)!.GetTooltip())));
        Assert.True(w.Arrow!.GetTooltip() == null);
        s.Task.Names = [];                        // without an account the groups are no less there
        s.Frame();
        Assert.True(w.Arrow.GetTooltip() == null);
        s.Task.Names = ["One", "Two"];
        s.Said.Clear();
        Assert.False(w.NameA4.Active3C || w.PasswordA8.Active3C);

        s.Click(ArrowX, Name);
        s.Click(120f, 162f);
        Assert.Equal("select Group1", s.Said[^1]);
        s.Frame();
        Assert.Equal((false, "Group1", "dax: Group1|kira: Two"), (w.ListOpen, Rig.TextOf(w.GroupName!), s.Members()));
        Assert.Equal((78f, 143f), (MathF.Round(320f + w.GetMember(0)!.Transform.M14, 1), MathF.Round(240f - w.GetMember(0)!.Transform.M24, 1)));
        Assert.True(Seen(w.DeleteChosen) && Seen(w.GetEdit(EnbNextLoginInterface.ClosedRow)));
        Assert.Equal((198f, 111.5f, 208f, 121.5f), Place(w.DeleteChosen));
        s.Said.Clear();
        s.Key(0xD);
        s.Click(556f, 445f);
        Assert.Equal(["start Group1", "start Group1"], s.Said);
        s.Said.Clear();
        s.Click(189f, Name);
        Assert.Equal(["compose 1"], s.Said);
        s.Task.Members = ["only: One"];
        s.Frame();
        Assert.Equal("only: One", s.Members());

        // The list begins with it; it is away as long.
        s.Said.Clear();
        s.Click(ArrowX, Name);
        s.Point(320f, 240f);
        Assert.Equal(("Group0 Group1* Group2", ""), (s.List(), s.Members()));
        Assert.True(w.GroupName!.IsHidden() && !Seen(w.DeleteChosen));
        s.Key(0x28);
        s.Key(0xD);
        Assert.Equal(["select Group2"], s.Said);
        s.Task.GroupMode = false;
        s.Frame();
        Assert.True(Seen(w.ButtonsB4[1]) && !w.NameA4.Text44.IsHidden() && w.GroupName.IsHidden() && s.Members().Length == 0 && Seen(w.Remember));
        Assert.False(texts.Get("N_fe01a\0"u8, s.View.Models1B8[0]).IsHidden());
    });

    /// <summary>Shift+Tab goes to the box before and leaves what stands there, Enter logs in from the name, too.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ShiftTabGoesBackAndEnterLogsIn() => With(2, s =>
    {
        const ushort shift = 0x100;
        var w = s.Window;
        // Without a last login these words stand there: they are no name.
        w.LogsInAC = false;
        w.ShowName("Click to enter name");
        s.Put(9, shift, 0f, 0f);
        s.Put(9, shift, 0f, 0f);
        Assert.Equal((true, ""), (w.NameA4!.Active3C, Of(w.NameA4.Text30->Text00)));
        w.LogsInAC = false;
        w.ShowName("dax");                        // not typed
        s.Put(9, shift, 0f, 0f);
        Assert.Equal((false, true), (w.NameA4.Active3C, w.PasswordA8!.Active3C));
        s.Put('B', 0, 0f, 0f);
        s.Put(9, shift, 0f, 0f);
        Assert.Equal((true, false, "dax", "b"), (w.NameA4.Active3C, w.PasswordA8.Active3C, Of(w.NameA4.Text30->Text00), Of(w.PasswordA8.Text30->Text00)));
        s.Said.Clear();
        s.Key(0xD);
        Assert.Equal(("log in", "dax", "b"), (string.Join(";", s.Said), s.Task.SentName, s.Task.SentPassword));
    });

    /// <summary>The pencil and "Create group" compose one, the X asks and deletes it, in the list and of the chosen one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AGroupIsComposedAndDeleted() => With(2, s =>
    {
        var w = s.Window;
        s.Task.GroupMode = true;
        s.Frame();
        s.Click(ArrowX, Name);
        s.Click(189f, 162.5f);
        Assert.Equal(["select Group1", "compose 1"], s.Said);
        Assert.False(w.ListOpen || Seen(w.GetEdit(0)) || !w.GetPencil(0)!.IsHidden());
        s.Said.Clear();
        s.Click(ArrowX, Name);
        s.Click(120f, 185f);
        Assert.Equal(["compose -1"], s.Said);
        s.Said.Clear();
        s.Click(ArrowX, Name);
        s.Click(203f, 139.5f);
        Assert.Equal("YES_NO|Delete group 'Group0'? Saved accounts and passwords will be kept.|320", s.Question.Asked);
        s.Frame();
        Assert.False(w.GetEdit(EnbNextLoginInterface.ClosedRow)!.IsEnabled());
        s.Key(0x1B); // Escape is no
        Assert.False(s.Question.Open7C);
        for (int i = 0; i < 4; i++) s.Frame();
        Assert.Empty(s.Said);
        s.Click(ArrowX, Name);
        s.Click(203f, 139.5f);
        Assert.True(s.Question.Open7C);
        s.Frame();
        s.Question.Answer = 1;
        s.Frame();
        Assert.Equal(["delete Group0"], s.Said);
        s.Task.Selected = s.Task.GroupIds[0];
        s.Said.Clear();
        for (int i = 0; i < 4; i++) s.Frame();
        s.Click(203f, Name);
        Assert.Equal("YES_NO|Delete group 'Group1'? Saved accounts and passwords will be kept.|320", s.Question.Asked);
        s.Question.Answer = 1;
        s.Frame();
        Assert.Equal(["delete Group1"], s.Said);
        for (int i = 0; i < 4; i++) s.Frame();
        s.Click(ArrowX, Name);
        Assert.Equal("", s.List());
        Assert.Equal((78f, 128f, 212f, 151f), Place(w.Create));
        Assert.True(w.NoAccounts!.IsHidden());
    });

    /// <summary>A long name stays clear of the pencil of its row, and in the box.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ALongNameStaysClearOfThePencil() => With(3, s =>
    {
        var w = s.Window;
        string longest = new('W', 40);
        s.Task.GroupNames = [longest, "The wing of nineteen", "Group2"];
        s.Task.GroupMode = true;
        s.Task.Selected = s.Task.GroupIds[0];
        for (int i = 0; i < 3; i++) s.Frame();
        void Clear(EnbInterfaceTextElementRenderObj of, EnbGadget? pencil, float left)
        {
            ref readonly var text = ref of.GetBoundingBox();
            Assert.True(text.Extent.X > 5f);
            Assert.InRange(320f + text.Center.X - text.Extent.X, left, 300f);
            Assert.InRange(320f + text.Center.X + text.Extent.X, left, Place(pencil).Item1 - 1f);
        }

        Clear(w.GroupName!, w.GetEdit(EnbNextLoginInterface.ClosedRow), Place(w.ButtonsB4[0]).Item1 + 1f);
        Assert.EndsWith("W...", Rig.TextOf(w.GroupName!));
        s.Click(ArrowX, Name);
        s.Frame();
        for (int i = 0; i < 3; i++) Clear(w.GetRowText(i)!, w.GetEdit(i), Place(w.GetRow(i)).Item1 + 1f);
        Assert.Contains("W...* The", s.List(), StringComparison.Ordinal);
    });

    /// <summary>The groups change meanwhile. The one that was seen is meant; when it has gone, nothing happens.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void GroupsThatChangeMeanwhile() => With(3, s =>
    {
        var w = s.Window;
        s.Task.GroupMode = true;
        void Without(string name) => s.Task.GroupNames = [.. s.Task.GroupNames.Where(n => n != name)];
        void All()
        {
            s.Task.GroupNames = ["Group0", "Group1", "Group2"];
            for (int i = 0; i < 4; i++) s.Frame();
        }

        // The question, asked in the list and for the chosen one.
        foreach (bool chosen in new[] { false, true })
            foreach (string gone in new[] { "Group0", "Group1" })
            {
                All();
                s.Task.Selected = s.Task.GroupIds[1];
                s.Frame();
                if (!chosen) s.Click(ArrowX, Name);
                s.Click(203f, chosen ? Name : 162.5f);
                Assert.StartsWith("YES_NO|Delete group 'Group1'?", s.Question.Asked, StringComparison.Ordinal);
                s.Said.Clear();
                Without(gone);
                s.Question.Answer = 1;
                s.Frame();
                Assert.Equal(gone == "Group0" ? "delete Group1" : "", string.Join(";", s.Said));
                Assert.False(s.Question.Open7C);
                s.Question.Answer = 0;
            }

        // A row and its pencil.
        foreach (string gone in new[] { "Group0", "Group1" })
            foreach (int action in new[] { EnbNextLoginInterface.ActionRow + 1, EnbNextLoginInterface.ActionEdit + 1 })
            {
                All();
                s.Click(ArrowX, Name);
                s.Said.Clear();
                Without(gone);
                w.OnAction(action);
                Assert.False(w.ListOpen);
                Assert.Equal(gone == "Group1" ? "" : action == EnbNextLoginInterface.ActionRow + 1 ? "select Group1" : "select Group1;compose 0", string.Join(";", s.Said));
            }

        // The chosen one stays chosen when another goes, and goes itself.
        All();
        s.Task.Selected = s.Task.GroupIds[1];
        Without("Group0");
        s.Frame();
        Assert.Equal("Group1", Rig.TextOf(w.GroupName!));
        s.Said.Clear();
        s.Key(0xD);
        Assert.Equal(["start Group1"], s.Said);
        Without("Group1");
        s.Said.Clear();
        s.Key(0xD);
        Assert.Equal("OK_SMALL|Choose or create a group first.|320", s.Question.Asked);
        s.Question.Close();
        s.Frame();
        s.Frame();
        Assert.Equal(("Choose group", "", false, false), (Rig.TextOf(w.GroupName!), s.Members(), Seen(w.DeleteChosen), Seen(w.GetEdit(EnbNextLoginInterface.ClosedRow))));
        w.OnAction(EnbNextLoginInterface.ActionEdit + EnbNextLoginInterface.ClosedRow);
        w.OnAction(EnbNextLoginInterface.ActionForget + EnbNextLoginInterface.ClosedRow);
        Assert.Empty(s.Said);
        Assert.False(s.Question.Open7C);
    });

    /// <summary>A quiet picture makes nothing, with the list and with a chosen group; sixty windows leave no block and no handle.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void SixtyWindowsLeaveNothing() => With(12, s =>
    {
        (int, int, int, int, uint, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count,
            EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        void Quiet()
        {
            for (int i = 0; i < 10; i++) s.Frame();
            EnbAllocations.None(200, () =>
            {
                s.Rig.Now += 16;
                s.View.UpdateView();
            });
        }

        s.Task.GroupMode = true;
        s.Task.Select(s.Task.GroupIds[3]);
        Quiet();
        s.Click(ArrowX, Name);
        Assert.True(s.Window.ListOpen);
        Quiet();
        (int, int, int, int, uint, int, uint) before = default;
        for (int i = 0; i < 60; i++)
        {
            s.View.DropScreen();
            s.View.DropNarrator();
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
            s.Rig.Assets.FreeAssets();
            if (i == 9) before = Now();
            if (i > 9 && i % 10 == 9)
            {
                // What a test before this one had may still go meanwhile: fewer blocks are nothing left behind.
                var now = Now();
                Assert.True(now.Item7 <= before.Item7, $"{i}: {before.Item7} blocks, then {now.Item7}");
                Assert.Equal((i, before), (i, now with { Item7 = before.Item7 }));
            }

            s.View.SetMode(1);
            s.View.UpdateView();
            s.Window.ComesCA = s.Window.WaitsC9 = false;
            Assert.True(s.Window.OnAction(EnbNextLoginInterface.ActionList) && s.Window.ListOpen);
            s.View.UpdateView();
        }
    });
}
