using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>"Compose group" over the login screen. The accounts and characters are made up.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLoginComposeTests : IDisposable
{
    private const int Name = EnbNextComposeWindow.ActionName, Clear = EnbNextComposeWindow.ActionClear, Cancel = EnbNextComposeWindow.ActionCancel, Save = EnbNextComposeWindow.ActionSave,
        Previous = EnbNextComposeWindow.ActionPrevious, Next = EnbNextComposeWindow.ActionNext, Up = EnbNextComposeWindow.ActionUp, Down = EnbNextComposeWindow.ActionDown;

    private readonly EnbCharacterViewTests _globals = new();
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;
    private readonly EnbInputState? _state = EnbInputHandlers.State;

    public EnbLoginComposeTests()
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
            Asked = Encoding.Latin1.GetString(kind[..kind.IndexOf((byte)0)]) + "|" + Encoding.Latin1.GetString(text[..text.IndexOf((byte)0)]);
            Open7C = true;
        }

        public int TakeAnswer(ReadOnlySpan<byte> kind) => (Answer, Answer = 0).Item1;
        public void Close() => Open7C = false;
    }

    private static Guid Id(int account) => new(account + 100, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    private static int NumberOf(Guid id) => id == Guid.Empty ? -1 : BitConverter.ToInt32(id.ToByteArray()) - 100;

    private sealed class Login : IEnbLoginTask, IEnbNextLogin, IEnbNextAccounts, IEnbNextGroups, IEnbNextComposer
    {
        public readonly List<string> Said = [];
        public EnbNextLoginInterface? Window;

        // The composer. Each account has as many characters as its number says, five at most here but one that has six.
        public int Accounts = 3;
        public readonly HashSet<int> Without = [];
        public int AccountCount => Accounts;
        Guid IEnbNextComposer.GetId(int account) => Id(account);
        public string GetLogin(int account) => "login" + account;
        public bool HasPassword(int account) => !Without.Contains(account);
        public int GetCharacterCount(int account) => account == 2 ? 6 : account % 5 + 1;
        public string GetCharacter(int account, int index) => $"C{account}{(char)('a' + index)}";
        public string Name { get; set; } = "";
        public IReadOnlyList<EnbNextMember> Members { get; set; } = [];
        public bool IsBusy { get; set; }
        public string Status { get; set; } = "";
        public bool IsOver { get; set; }
        public string Taken = "";
        public bool IsTaken(string name) => name == Taken;
        public bool Anew;
        public void BeginAnew() => Anew = true;
        public void Save(string name, ReadOnlySpan<EnbNextMember> members) => Said.Add($"save{(Anew ? " a new one" : "")} [{name}] {Text(members)}");

        public void End()
        {
            Said.Add("end");
            IsOver = false;
        }

        // The login.
        bool IEnbNextAccounts.IsBusy => false;
        int IEnbNextAccounts.Count => 1;
        string IEnbNextAccounts.GetName(int index) => "One";
        Guid IEnbNextAccounts.GetId(int index) => Id(index);
        public void Choose(Guid id) => Said.Add("choose");
        public void Forget(Guid id) { }
        public bool TakeLogin(Span<byte> name, Span<byte> password) => false;
        public string Server => "sunrise.net-7.org";
        public void ChooseNextServer() => Said.Add("next server");
        EnbNextServerStatus IEnbNextLogin.Status => EnbNextServerStatus.Online;
        public string StatusText => "ONLINE";
        public void AskStatus() { }
        public bool RemembersLogin { get; set; }
        IEnbNextAccounts? IEnbNextLogin.Accounts => this;
        public IEnbNextImport? Import => null;
        public IEnbNextGroups? Groups => this;
        public bool GroupMode { get; set; } = true;
        int IEnbNextGroups.Count => 1;
        string IEnbNextGroups.GetName(int index) => "Wing";
        Guid IEnbNextGroups.GetId(int index) => Id(index);
        public Guid Selected { get; set; } = Id(0);
        IReadOnlyList<string> IEnbNextGroups.Members => [];
        public void Refresh() { }
        public void Select(Guid id) => Selected = id;
        public void Delete(Guid id) { }
        public bool Now = true;

        public IEnbNextComposer? Compose(Guid id)
        {
            Said.Add("compose " + NumberOf(id));
            Anew = false;
            return Now ? this : null;
        }

        public void Start() => Said.Add("start");
        public IEnbInterfaceMouse? Mouse18 => null;
        public void Quit() => Said.Add("quit");
        public EnbInterfaceWindow? MakeScreen(EnbCharacterView view, IEnbSceneClass scene, int mode, int modeBefore) => Window = mode == 1 ? new EnbNextLoginInterface(view, scene, this, this) : null;
        public void Disconnect() { }
        public void Connect() { }
        public byte* UserName1084 => null;
        public void SetUserName(byte* name) { }
        public void SetPassword(byte* password) { }
        public bool? LogIn() => false;
        public void GoNext() { }
        public void SetMode(int mode) { }
        public bool Answered1D { get; set; }
        public bool HasCharacter(int slot) => false;
        public int ServerTime1130 => 0;
        public ReadOnlySpan<byte> EndsOn1100 => "\0"u8;
        public void OpenAccountPage() { }
    }

    private static string Text(ReadOnlySpan<EnbNextMember> members)
    {
        var text = new StringBuilder();
        foreach (var member in members) text.Append(NumberOf(member.Account)).Append(':').Append(member.Character).Append(' ');
        return text.ToString().TrimEnd();
    }

    private sealed class Stage : IDisposable
    {
        public readonly Rig Rig;
        public readonly Login Task = new();
        public readonly Question Question = new();
        public readonly EnbCharacterView View;
        public EnbNextLoginInterface Login => Task.Window!;
        public EnbNextComposeWindow Window => Login.ComposeWindow!;
        public List<string> Said => Task.Said;

        public Stage(Rig rig)
        {
            Rig = rig;
            EnbRslSoundSystem.LoadAudioResource = (_, _) => null;
            View = new EnbCharacterView(Task, 0) { Object34 = Question };
            View.SetMode(1);
            for (int i = 0; i < 2000 && Login.ComesCA; i++) Frame();
            Frame();
        }

        public void Dispose() => EnbCharacterViewTests.Drop(View);

        public void Frame()
        {
            Rig.Pass(50);
            View.UpdateView();
            View.Render(true);
        }

        /// <summary>The pencil of the chosen group.</summary>
        public EnbNextComposeWindow Open()
        {
            Click(Login.GetEdit(EnbNextLoginInterface.ClosedRow));
            Assert.Equal("compose 0", Said[^1]);
            Said.Clear();
            return Window;
        }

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

        public void Click(EnbGadget? gadget)
        {
            gadget!.GetBox(out var box);
            Click(320f + box.Center.X, 240f - box.Center.Y);
        }

        public void Click(int action) => Click(Window.GetButton(action));
        public void Pick(int card, int character) => Click(EnbNextComposeWindow.ActionCharacter + card * EnbNextComposeWindow.Characters + character);

        public void Put(ushort key, ushort flags, float x, float y)
        {
            var e = new EnbInputEvent { Key = key, Flags = flags, X = x / 640f, Y = y / 480f };
            EnbInputHandlers.PutEvent(ref e);
            var got = EnbGadget.RunInput(View.Gadgets2C!);
            View.Dispatcher04.Dispatch(ref got);
            Frame();
        }

        public void Key(ushort key) => Put(key, 0, 0f, 0f);

        public void Type(string text)
        {
            foreach (char c in text) Key(char.ToUpperInvariant(c));
        }

        public void Answer(int answer)
        {
            Question.Answer = answer;
            Frame();
        }

        /// <summary>Who is in it, as it is kept and as it is seen; both are the same.</summary>
        public string Members()
        {
            string members = Text(Window.Members);
            string[] seen = [.. Enumerable.Range(0, EnbNextComposeWindow.MostMembers).Select(Window.GetOrderText).Where(t => t.Length != 0)];
            Assert.Equal(members.Length == 0 ? [] : members.Split(' ').Select((m, i) => $"{i + 1}. {m.Split(':')[1]}"), seen);
            return members;
        }

        public string NameText => Encoding.Latin1.GetString(System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(Window.Name!.Text30->Text00));
        public bool Can(int action) => Window.GetButton(action)!.IsEnabled();
        public bool Green(int action) => Rig.ColourOf(Window.GetText(action)!) == "FA_GREEN";
        public string Card(int card) => Window.GetLoginText(card) + ": " + string.Join(" ", Enumerable.Range(0, EnbNextComposeWindow.Characters)
            .Select(c => EnbNextComposeWindow.ActionCharacter + card * EnbNextComposeWindow.Characters + c).Where(a => !Window.GetText(a)!.IsHidden())
            .Select(a => Encoding.Latin1.GetString(Window.GetText(a)!.Text.Text) + (Green(a) ? "*" : "") + (Can(a) ? "" : "-")));
    }

    private static void With(Action<Stage> body) => EnbCharacterViewTests.With(rig =>
    {
        using var stage = new Stage(rig);
        body(stage);
    });

    private static (float, float, float, float) Place(EnbGadget? gadget)
    {
        gadget!.GetBox(out var box);
        return (MathF.Round(320f + box.Center.X - box.Extent.X), MathF.Round(240f - box.Center.Y - box.Extent.Y), MathF.Round(box.Extent.X * 2f), MathF.Round(box.Extent.Y * 2f));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ItOpensOverTheLoginWithTheGroupAsItIs() => With(s =>
    {
        s.Task.Name = "Wing";
        s.Task.Members = [new(Id(2), "C2b"), new(Id(0), "C0a")];
        var w = s.Open();
        Assert.True(w.Open7C && w.Name!.Active3C);
        Assert.Equal(("Wing", "2:C2b 0:C0a", "Select 2 to 6 characters, one per account."), (s.NameText, s.Members(), w.StatusText));
        w.Name.SetActive(false);
        s.Click(Name);
        Assert.Equal(("Wing", true), (s.NameText, w.Name.Active3C)); // it stays when the box is taken again
        Assert.Equal(["login0: C0a*", "login1: C1a C1b", "login2: C2a C2b* C2c C2d C2e", ": "], Enumerable.Range(0, 4).Select(s.Card));
        Assert.Equal([true, true, true, false, false], Enumerable.Range(0, 5).Select(w.HasCard));
        Assert.Equal(((160f, 59f, 240f, 16f), (430f, 59f, 130f, 16f), (80f, 411f, 230f, 19f), (320f, 411f, 240f, 19f)), (Place(w.GetButton(Name)), Place(w.GetButton(Clear)), Place(w.GetButton(Cancel)), Place(w.GetButton(Save))));
        Assert.Equal(((507f, 134f, 23f, 20f), (532f, 134f, 28f, 20f), (190f, 114f, 94f, 13f)), (Place(w.GetButton(Up + 1)), Place(w.GetButton(Down + 1)), Place(w.GetButton(EnbNextComposeWindow.ActionCharacter + EnbNextComposeWindow.Characters + 1))));
        Assert.Equal((84f, 201f, 94f, 13f), Place(w.GetButton(EnbNextComposeWindow.ActionCharacter + 3 * EnbNextComposeWindow.Characters))); // the second row
        Assert.Equal((false, true, true, false), (s.Can(Up), s.Can(Down), s.Can(Up + 1), s.Can(Down + 1)));
        Assert.True(w.GetText(Up + 2)!.IsHidden() && w.GetText(Previous)!.IsHidden() && w.GetText(Next)!.IsHidden());
        // A button that is not seen is not there for the mouse: the first account has one character.
        foreach (var (index, there) in new[] { (0, true), (1, false) })
        {
            var button = w.GetButton(EnbNextComposeWindow.ActionCharacter + index)!;
            button.GetBox(out var box);
            Assert.Equal((index, there), (index, button.HitTest((320f + box.Center.X) / 640f, (240f - box.Center.Y) / 480f)));
        }

        // Its letters stand in its box.
        var letters = w.Name!.Text44!;
        Assert.False(letters.IsHidden());
        ref readonly var at = ref letters.GetBoundingBox();
        Assert.InRange(at.Center.X + 320f, 160f, 400f);
        Assert.InRange(240f - at.Center.Y, 59f, 75f);

        // Of the model they are from nothing else is seen.
        var model = letters.GetContainer()!;
        for (int i = 0; i < model.GetNumSubObjects(); i++)
        {
            var part = model.GetSubObject(i)!;
            Assert.True(part.IsHidden() || part is EnbInterfaceTextElementRenderObj, part.GetName());
            part.ReleaseRef();
        }

        // The login behind it hears nothing.
        Assert.False(s.Login.Server!.IsEnabled());
        s.Click(100f, 25f);
        s.Click(600f, 445f);
        Assert.Empty(s.Said);
        s.Point(400f, 420f);
        Assert.True(s.Green(Save) && !s.Green(Cancel));

        w.Name.SetActive(false); // the key is the window's too, not only that of the box
        s.Key(0x1B);
        Assert.Equal(["end"], s.Said);
        Assert.Null(s.Login.ComposeWindow);
        Assert.True(s.Login.Server!.IsEnabled());
        Assert.All(s.Login.ButtonsB4, b => Assert.True(b!.IsEnabled()));
        // Not now: nothing opens. And a new one, from the list.
        s.Task.Now = false;
        s.Click(s.Login.GetEdit(EnbNextLoginInterface.ClosedRow));
        Assert.Null(s.Login.ComposeWindow);
        s.Task.Now = true;
        s.Task.Name = "";
        s.Task.Members = [];
        s.Click(s.Login.Arrow);
        s.Click(s.Login.Create);
        Assert.Equal("compose -1", s.Said[^1]);
        Assert.Equal(("", ""), (s.NameText, s.Members()));
        Assert.Same(s.Window.Name, EnbInputGadget.ActiveUI);
        s.Click(Cancel);
        Assert.Equal((null, "end", null), (s.Login.ComposeWindow, s.Said[^1], EnbInputGadget.ActiveUI));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AGroupIsPutTogether() => With(s =>
    {
        s.Task.Accounts = 8;
        s.Task.Without.Add(7);
        var w = s.Open();
        Assert.Equal("login7 (save password): C7a- C7b- C7c-", s.Card(7));
        Assert.Equal((0.33f, 1f), (w.GetText(EnbNextComposeWindow.ActionCharacter + 7 * EnbNextComposeWindow.Characters)!.Field2FC, w.GetText(EnbNextComposeWindow.ActionCharacter)!.Field2FC));
        s.Pick(7, 0);
        w.OnAction(EnbNextComposeWindow.ActionCharacter + 7 * EnbNextComposeWindow.Characters);
        Assert.Equal("", s.Members());
        s.Pick(1, 0);
        Assert.Equal("1:C1a", s.Members());
        s.Pick(1, 1);
        Assert.Equal("1:C1b", s.Members());      // one of each account
        s.Pick(0, 0);
        s.Pick(2, 4);
        Assert.Equal("1:C1b 0:C0a 2:C2e", s.Members());
        Assert.False(s.Can(Save)); // without a name
        s.Click(Down);
        Assert.Equal("0:C0a 1:C1b 2:C2e", s.Members());
        s.Click(Up + 2);
        Assert.Equal("0:C0a 2:C2e 1:C1b", s.Members());
        s.Click(Down + 1);
        Assert.Equal("0:C0a 1:C1b 2:C2e", s.Members());
        s.Click(Up + 2);
        s.Click(Up);
        s.Click(Down + 2);
        Assert.Equal("0:C0a 2:C2e 1:C1b", s.Members());
        Assert.False(w.OnAction(Up) || w.OnAction(Down + 2) || w.OnAction(Up + 3) || w.OnAction(Previous) || w.OnAction(Next) || w.OnAction(9));
        s.Pick(2, 4);
        Assert.Equal("0:C0a 1:C1b", s.Members()); // and out of it

        s.Click(Name);
        s.Type(" my wing ");
        Assert.True(s.Can(Save));
        s.Pick(0, 0);
        Assert.False(s.Can(Save)); // one is no group
        s.Click(Save);
        Assert.True(w.OnAction(Save));
        Assert.Empty(s.Said);
        foreach (int account in (int[])[0, 2, 3, 4, 5]) s.Pick(account, 0);
        Assert.Equal("1:C1b 0:C0a 2:C2a 3:C3a 4:C4a 5:C5a", s.Members());
        Assert.Equal(("login6: C6a- C6b-", "login5: C5a*"), (s.Card(6), s.Card(5))); // no room for a seventh, the others can still be changed
        w.OnAction(EnbNextComposeWindow.ActionCharacter + 6 * EnbNextComposeWindow.Characters);
        s.Pick(3, 2);
        Assert.Equal("1:C1b 0:C0a 2:C2a 3:C3c 4:C4a 5:C5a", s.Members());
        s.Click(Save);
        Assert.Equal(["save [my wing] 1:C1b 0:C0a 2:C2a 3:C3c 4:C4a 5:C5a"], s.Said);
        Assert.Equal("", s.Question.Asked);

        // It is saved: nothing can be changed, but it can be left; then it closes by itself.
        s.Task.IsBusy = true;
        s.Frame();
        Assert.Equal("Saving group...", w.StatusText);
        Assert.False(s.Can(Save) || s.Can(Clear) || s.Can(Name) || s.Can(Up + 1) || s.Can(Down) || s.Can(EnbNextComposeWindow.ActionCharacter) || w.Name!.Active3C);
        Assert.True(w.OnAction(Clear) && w.OnAction(Up + 1) && s.Can(Cancel));
        s.Task.IsBusy = false;
        s.Task.Status = "It could not be written.";
        s.Frame();
        Assert.Equal(("It could not be written.", true), (w.StatusText, s.Can(Save)));
        Assert.Equal("1:C1b 0:C0a 2:C2a 3:C3c 4:C4a 5:C5a", s.Members());
        s.Task.IsOver = true;
        s.Frame();
        Assert.Null(s.Login.ComposeWindow);
        Assert.Equal("end", s.Said[^1]);
    });

    /// <summary>"Clear form" while a group is edited begins a new one, as the question says; without a yes it is still that group.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClearedFormIsANewGroup() => With(s =>
    {
        s.Task.Name = "Wing";
        s.Task.Members = [new(Id(2), "C2b"), new(Id(0), "C0a")];
        s.Open();
        s.Click(Clear);
        s.Answer(2);
        Assert.False(s.Task.Anew);
        s.Click(Save);
        Assert.Equal(["save [Wing] 2:C2b 0:C0a"], s.Said);
        s.Said.Clear();
        s.Click(Clear);
        Assert.False(s.Task.Anew);
        s.Answer(1);
        Assert.True(s.Task.Anew);
        s.Type("echo");
        s.Pick(0, 0);
        s.Pick(1, 0);
        s.Click(Save);
        Assert.Equal(["save a new one [echo] 0:C0a 1:C1a"], s.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ThePlayerIsAsked() => With(s =>
    {
        s.Task.Name = s.Task.Taken = "Wing";
        s.Task.Members = [new(Id(2), "C2b"), new(Id(0), "C0a")];
        var w = s.Open();
        foreach (int answer in (int[])[2, 1])
        {
            s.Click(Save);
            Assert.Equal(("YES_NO|Overwrite group 'Wing'?", true), (s.Question.Asked, s.Question.Open7C));
            Assert.False(s.Can(Save));
            s.Pick(1, 0);
            Assert.True(w.Open7C);
            Assert.Equal("2:C2b 0:C0a", s.Members());
            Assert.Empty(s.Said);
            s.Answer(answer);
            Assert.False(s.Question.Open7C);
            if (answer == 1) Assert.Equal(["save [Wing] 2:C2b 0:C0a"], s.Said);
            Assert.True(s.Can(Save));
        }

        // Escape is no: the question goes, the window stays.
        s.Said.Clear();
        s.Click(Save);
        Assert.True(s.Question.Open7C);
        s.Key(0x1B);
        s.Frame();
        Assert.Equal((false, true, "2:C2b 0:C0a", 0), (s.Question.Open7C, w.Open7C, s.Members(), s.Said.Count));
        Assert.True(s.Can(Save));
        foreach (int answer in (int[])[2, 1])
        {
            s.Click(Clear);
            Assert.Equal("YES_NO|Clear the group name and selected characters? Saved groups will not be removed.", s.Question.Asked);
            s.Answer(answer);
            Assert.Equal(answer == 1 ? ("", "") : ("Wing", "2:C2b 0:C0a"), (s.NameText, s.Members()));
        }

        // Nothing there: nothing to ask.
        s.Question.Asked = "";
        Assert.False(s.Question.Open7C);
        s.Click(Clear);
        Assert.Equal(("", true), (s.Question.Asked, w.Name!.Active3C));
        // The login goes, and its question with it.
        s.Type("x");
        s.Click(Clear);
        Assert.True(s.Question.Open7C);
        s.Task.IsOver = true;
        s.Frame();
        Assert.False(s.Question.Open7C);
    });

    /// <summary>Nothing is drawn over a text of the window, and nothing of the login over the window.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsWrittenIsSeen() => EnbDrawnOverTests.AsInTheClient(() => With(s =>
    {
        Assert.Empty(EnbDrawnOverTests.Covered(s.View, s.Login, false, "EXIT", "CLICK_DOWN", "CLICK_UP", "OPTIONS_BUT", "ICON06", "CHECK00")); // the chosen group with its members, its pencil and its X
        s.Open();
        s.Frame();
        Assert.Empty(EnbDrawnOverTests.Covered(s.View, s.Window, true));
    }));

    [InstalledRetailFact(windowsOnly: true)]
    public void ManyAccountsHavePages() => With(s =>
    {
        s.Task.Accounts = 21;
        s.Task.Name = "Wing";
        s.Task.Members = [new(Id(-1), "Gone"), new(Id(10), "C10a")];
        var w = s.Open();
        Assert.Equal((false, true), (s.Can(Previous), s.Can(Next)));
        Assert.False(s.Can(Save)); // somebody's account has been forgotten
        s.Click(Next);
        Assert.Equal((true, true, "login10: C10a*"), (s.Can(Previous), s.Can(Next), s.Card(1)));
        s.Pick(0, 1);
        Assert.Equal("-1:Gone 10:C10a 9:C9b", s.Members());
        s.Click(Next);
        Assert.Equal((true, false), (s.Can(Previous), s.Can(Next)));
        Assert.Equal((": ", 3), (s.Card(3), Enumerable.Range(0, 9).Count(w.HasCard)));
        s.Pick(4, 0);
        s.Click(Previous);
        s.Click(Previous);
        Assert.Equal("login0: C0a", s.Card(0));
        Assert.Equal("-1:Gone 10:C10a 9:C9b", s.Members());
        s.Key(0x1B);
        // The accounts of another server, and a member whose password is no longer kept.
        s.Task.Members = [new(Id(0), "C0a"), new(Id(1), "C1a")];
        s.Task.Without.Add(1);
        s.Task.Accounts = 9; // one page full
        w = s.Open();
        Assert.False(s.Can(Save));
        Assert.True(w.HasCard(8) && w.GetText(Next)!.IsHidden() && !w.OnAction(Next));
    });

    /// <summary>A quiet frame makes nothing, and a hundred windows leave no block and no handle.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothing() => With(s =>
    {
        s.Task.Accounts = 12;
        s.Task.Name = "Wing";
        s.Task.Members = [new(Id(2), "C2b"), new(Id(0), "C0a")];
        (int, int, int, int, uint, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbSignalMap.Interface.Count, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        (int, int, int, int, uint, uint) before = default;
        uint last = 0;
        int more = 0;
        for (int round = 0; round < 110; round++)
        {
            var w = s.Open();
            s.Pick(1, 0);
            if (round == 5) EnbAllocations.None(50, w.Step);
            s.Click(Next);
            s.Key(0x1B);
            Assert.Null(s.Login.ComposeWindow);
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
            if (round < 9) continue;
            // The people of the screen load a movement the first time they pick it, by chance: some rounds add blocks. A window that leaves one adds it in every round.
            var now = Now();
            uint blocks = now.Item6;
            now.Item6 = 0;
            if (round > 9)
            {
                if (blocks > last) more++;
                Assert.Equal((round, before), (round, now));
            }

            (last, before) = (blocks, now);
        }
        Assert.True(more < 25, $"{more} of 100");
    });
}
