using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The window that brings the accounts of the site, over the login window: name and password, what was found, and Apply.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLoginImportTests : IDisposable
{
    private readonly EnbCharacterViewTests _globals = new();
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;
    private readonly EnbInputState? _state = EnbInputHandlers.State;

    public EnbLoginImportTests()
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
        public bool Open7C { get; set; }
        public void Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width) => Asked = "asked";
        public int TakeAnswer(ReadOnlySpan<byte> kind) => 0;
        public void Close() => Open7C = false;
    }

    private sealed class Login : IEnbLoginTask, IEnbNextLogin, IEnbNextImport
    {
        public readonly List<string> Said = [];
        public EnbNextLoginInterface? Window;
        public string Server => "sunrise.net-7.org";
        public void ChooseNextServer() => Said.Add("next server");
        EnbNextServerStatus IEnbNextLogin.Status => EnbNextServerStatus.Online;
        public string StatusText => "ONLINE";
        public void AskStatus() => Said.Add("ask");
        public bool RemembersLogin { get; set; }
        public IEnbNextAccounts? Accounts => null;
        public IEnbNextGroups? Groups => null;
        public IEnbNextImport? Import => this;

        public bool IsBusy { get; set; }
        public string Status { get; set; } = "Use your Net-7.org website/forum credentials.";
        public string SiteUser { get; set; } = "";
        public IReadOnlyList<string>? Found { get; set; }
        public bool IsOver { get; set; }
        public void Begin() => Said.Add("begin");
        public bool Reads = true;

        public void Read(ReadOnlySpan<byte> user, ReadOnlySpan<byte> password)
        {
            if (Reads) Said.Add($"read {Encoding.Latin1.GetString(user)}/{Encoding.Latin1.GetString(password)}");
        }
        public void Apply() => Said.Add("apply");

        public void End()
        {
            Said.Add("end");
            Found = null;
            IsOver = false;
        }

        public IEnbInterfaceMouse? Mouse18 => null;
        public void Quit() => Said.Add("quit");
        public EnbInterfaceWindow? MakeScreen(EnbCharacterView view, IEnbSceneClass scene, int mode, int modeBefore) => Window = mode == 1 ? new EnbNextLoginInterface(view, scene, this, this) : null;
        public void Disconnect() { }
        public void Connect() { }
        public byte* UserName1084 => null;
        public void SetUserName(byte* name) { }
        public void SetPassword(byte* password) { }

        public bool? LogIn()
        {
            Said.Add("log in");
            return false;
        }

        public void GoNext() { }
        public void SetMode(int mode) { }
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
        public EnbNextLoginInterface Login => Task.Window!;
        public EnbNextImportWindow Window => Login.ImportWindow!;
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

        public (string, string) Boxes => (Of(Window.User!.Text30->Text00), Of(Window.Password!.Text30->Text00));
    }

    private static void With(Action<Stage> body) => EnbCharacterViewTests.With(rig =>
    {
        using var stage = new Stage(rig);
        body(stage);
    });

    private static (float, float, float, float) Place(EnbGadget? gadget)
    {
        gadget!.GetBox(out var box);
        return (MathF.Round(320f + box.Center.X - box.Extent.X, 1), MathF.Round(240f - box.Center.Y - box.Extent.Y, 1), MathF.Round(320f + box.Center.X + box.Extent.X, 1), MathF.Round(240f - box.Center.Y + box.Extent.Y, 1));
    }

    /// <summary>What was typed, sent or taken back stands nowhere in the process when the window has gone, neither the name nor the password; the test has them only masked.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatWasTypedIsGoneWithIt()
    {
        const int letters = 128; //
        foreach (string way in (string[])["escape", "sent", "back", "the login goes"])
        {
            var (name, password) = (Made(), Made());
            With(s =>
            {
                s.Task.Reads = false;
                s.Click(s.Login.Import);
                s.Frame();
                Type(s, name);
                s.Key(9);
                Type(s, password);
                if (way == "escape") Assert.True(EnbLoginTaskTests.Find(name).Count != 0 && EnbLoginTaskTests.Find(password).Count != 0); // it can be found
                Assert.Equal((letters, letters), (s.Window.User!.GetLength(), s.Window.Password!.GetLength()));
                if (way == "sent") s.Key(0xD);
                for (int i = 0; way == "back" && i < letters; i++) s.Key(8);
                if (way == "the login goes") return;
                s.Frame();
                s.Key(0x1B);
                Assert.Null(s.Login.ImportWindow);
                Gone();
            });
            Gone();
            Assert.Equal(0, EnbRetailHeap.ClearsFreed);

            void Gone()
            {
                Assert.Empty(EnbLoginTaskTests.Find([.. name[..16], .. password[..16]])); // in one search through the whole process
            }
        }

        static byte[] Made() => [.. Enumerable.Range(0, letters).Select(_ => (byte)((byte)('a' + System.Security.Cryptography.RandomNumberGenerator.GetInt32(26)) ^ EnbLoginTaskTests.Mask))];

        static void Type(Stage s, byte[] masked)
        {
            foreach (byte letter in masked) s.Key((ushort)((letter ^ EnbLoginTaskTests.Mask) - 32));
        }
    }

    /// <summary>"Import Accounts" opens it in the middle, with the name that was used before; the login window waits behind it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItOpensOverTheLogin() => With(s =>
    {
        s.Task.SiteUser = "someone";
        s.Click(350f, 445f);
        var w = s.Window;
        Assert.Equal(["begin"], s.Said);
        Assert.True(w.Open7C);
        Assert.Equal(("Import Accounts from Net-7.org", "Import", "Use your Net-7.org website/forum credentials.", ""), (w.Title, w.GoText, w.StatusText, w.ScrollText));
        Assert.Equal((("someone", ""), true, false), (s.Boxes, w.User!.Active3C, w.Password!.Active3C));
        Assert.Equal(((306f, 198.5f, 454f, 221.5f), (306f, 230.5f, 454f, 253.5f)), (Place(w.GetButton(0)), Place(w.GetButton(1))));
        Assert.Equal(((166f, 298f, 314f, 321f), (326f, 298f, 474f, 321f)), (Place(w.GetButton(2)), Place(w.GetButton(3))));
        Assert.Empty(w.Seen);
        // Of the model of the boxes nothing else is seen.
        var model = w.GetButton(0)!.Object30!.GetContainer()!;
        List<string> seen = [];
        for (int i = 0; i < model.GetNumSubObjects(); i++)
        {
            var part = model.GetSubObject(i)!;
            if (!part.IsHidden()) seen.Add(part.GetName() + " " + part.GetClassId());
            part.ReleaseRef();
        }
        Assert.Equal(["FE01A.BUTTON_NAME 0", "FE01A.BUTTON_PASSWORD 0", "FontSys 65549", "FontSys 65549"], seen.Order());      // and their texts
        Assert.All(s.Login.ButtonsB4, b => Assert.False(b!.IsEnabled()));
        Assert.False(s.Login.Server!.IsEnabled());
        s.Click(100f, 80f);             // the login behind it hears nothing
        s.Click(100f, 445f);
        Assert.Equal(["begin"], s.Said);
        Assert.Equal("", s.Question.Asked);

        s.Click(w.GetButton(2));
        Assert.Equal(["begin", "end"], s.Said);
        Assert.Null(s.Login.ImportWindow);
        Assert.Equal((null, 0), ((object?)w.View48, w.Count3C));
        Assert.All(s.Login.ButtonsB4, b => Assert.True(b!.IsEnabled()));
        s.Frame();
        Assert.True(s.Login.Server.IsEnabled());
        s.Click(100f, 80f);
        Assert.Equal("next server", s.Said[^1]);
        s.Click(350f, 445f);
        s.Key(0x1B);
        Assert.Null(s.Login.ImportWindow);
        Assert.Equal("", s.Question.Asked);     // Escape closes it, and does not leave the game
    });

    /// <summary>Shift+Tab goes back, and the name that was used before stays; a long one is seen no wider than its box.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeGoesBackToTheName() => With(s =>
    {
        s.Task.SiteUser = new string('w', 128);
        s.Click(350f, 445f);
        var w = s.Window;
        s.Key(9);
        s.Type("abc");
        s.Put(9, 0x100, 0f, 0f);
        Assert.Equal(((s.Task.SiteUser, "abc"), true, false), (s.Boxes, w.User!.Active3C, w.Password!.Active3C));
        var text = w.User.Text44!;
        Assert.InRange(text.Field2C4 * 640f / text.DisplayWidth, 100f, 148f);
        w.User.SetActive(false);
        s.Frame();
    });

    /// <summary>Name and password by the keys: Tab, Enter. The password is gone from the box then; while the site is asked nothing can be done but to close it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheSiteIsAsked() => With(s =>
    {
        s.Click(350f, 445f);
        var w = s.Window;
        s.Type("dax");
        s.Key(9);
        Assert.Equal((false, true), (w.User!.Active3C, w.Password!.Active3C));
        s.Type("abc");
        Assert.Equal(("dax", "abc"), s.Boxes);
        Assert.Equal("***", Rig.TextOf(w.Password.Text44!).Trim());
        s.Click(w.GetButton(0));
        Assert.True(w.User.Active3C && !w.Password.Active3C);
        s.Click(w.GetButton(1));
        Assert.True(!w.User.Active3C && w.Password.Active3C);
        s.Said.Clear();
        s.Key(0xD);
        Assert.Equal(["read dax/abc"], s.Said);
        Assert.Equal(("dax", ""), s.Boxes);

        s.Task.IsBusy = true;
        s.Frame();
        Assert.Equal(("Importing accounts...", false, true), (w.StatusText, w.GetButton(3)!.IsEnabled(), w.GetButton(2)!.IsEnabled()));
        s.Said.Clear();
        s.Key(0xD);
        s.Click(w.GetButton(3));
        Assert.Empty(s.Said);
        s.Task.IsBusy = false;
        s.Task.Status = "The site did not take the name and the password that were given to it, which can have more than one reason; look at both of them once more and try it again.";
        s.Frame();
        Assert.Equal((s.Task.Status, true), (w.StatusText, w.GetButton(3)!.IsEnabled()));
        s.Click(w.GetButton(3));
        Assert.Equal(["read dax/"], s.Said);
    });

    /// <summary>Whoever has sent something types on without a click: the password again when the name stands there, else the name.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeTypesOnBehindARefusal() => With(s =>
    {
        s.Click(350f, 445f);
        var w = s.Window;
        s.Key(0xD); // nothing was typed; the App says so at once
        s.Frame();
        Assert.Equal((true, false), (w.User!.Active3C, w.Password!.Active3C));
        s.Type("dax");
        s.Key(9);
        s.Type("abc");
        s.Key(0xD);
        s.Task.IsBusy = true;
        s.Frame();
        s.Type("x");
        Assert.Equal(((false, false), ("dax", "")), ((w.User.Active3C, w.Password.Active3C), s.Boxes));
        s.Task.IsBusy = false;
        s.Task.Status = "refused";
        s.Frame();
        Assert.Equal((false, true), (w.User.Active3C, w.Password.Active3C));
        s.Type("abd");
        s.Key(0xD);
        Assert.Equal("read dax/abd", s.Said[^1]);
        // What was found has no boxes.
        s.Task.Found = ["one"];
        s.Frame();
        s.Frame();
        Assert.Equal((false, false), (w.User.Active3C, w.Password.Active3C));
    });

    /// <summary>The wheel turns the list wherever the pointer stands, also where no button is, and there is nothing to turn at the boxes.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheWheelTurnsTheListFromItsMiddle() => With(s =>
    {
        s.Click(350f, 445f);
        var w = s.Window;
        s.Put(0x102, 0, 320f, 240f);
        Assert.Equal("", w.ScrollText);
        s.Task.Found = [.. Enumerable.Range(1, 19).Select(static i => "account " + i)];
        s.Frame();
        Assert.Equal("Scroll to review (1-14 / 19)", w.ScrollText);
        for (int i = 0; i < 3; i++) s.Put(0x102, 0, 320f, 240f);
        Assert.Equal(("Scroll to review (4-17 / 19)", "account 4"), (w.ScrollText, w.Seen[0]));
        for (int i = 0; i < 9; i++) s.Put(0x102, 0, 320f, 240f);
        Assert.Equal("account 19", w.Seen[^1]);
        s.Put(0x101, 0, 320f, 240f);
        Assert.Equal("Scroll to review (5-18 / 19)", w.ScrollText);
        w.GetButton(3)!.GetBox(out var box);
        s.Put(0x101, 0, 320f + box.Center.X, 240f - box.Center.Y); // over a button once, not twice
        Assert.Equal("Scroll to review (4-17 / 19)", w.ScrollText);
    });

    /// <summary>A button under the pointer is drawn green, and only that.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheButtonUnderThePointerIsGreen() => With(s =>
    {
        s.Click(350f, 445f);
        var texts = (EnbInterfaceTextElementRenderObj?[])typeof(EnbNextImportWindow).GetField("_buttonTexts", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(s.Window)!;
        string plain = Rig.ColourOf(texts[1]!);
        s.Window.GetButton(2)!.GetBox(out var box);
        s.Point(320f + box.Center.X, 240f - box.Center.Y);
        Assert.Equal(("FA_GREEN", plain), (Rig.ColourOf(texts[0]!), Rig.ColourOf(texts[1]!)));
        s.Point(5f, 5f);
        Assert.Equal((plain, plain), (Rig.ColourOf(texts[0]!), Rig.ColourOf(texts[1]!)));
        Assert.NotEqual("FA_GREEN", plain);
    });

    /// <summary>Nothing is drawn over a text of the window, and nothing of the login over the window.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsWrittenIsSeen() => EnbDrawnOverTests.AsInTheClient(() => With(s =>
    {
        s.Click(350f, 445f);
        s.Frame();
        Assert.Empty(EnbDrawnOverTests.Covered(s.View, s.Window, true));
        s.Task.Status = string.Join(" ", Enumerable.Range(1, 60).Select(i => "reason" + i));
        s.Frame();
        Assert.Empty(EnbDrawnOverTests.Covered(s.View, s.Window, true));
    }));

    /// <summary>The window grows for a message of more than two lines, nothing of it is lost, and nothing lies over anything else.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AMessageOfManyLinesIsSeenWhole() => With(s =>
    {
        s.Click(350f, 445f);
        s.Frame();
        var w = s.Window;
        var (cancel, user, password) = (Place(w.GetButton(2)), Place(w.GetButton(0)), Place(w.GetButton(1)));
        s.Task.Status = string.Join(" ", Enumerable.Range(1, 60).Select(i => "reason" + i));
        s.Frame();
        Assert.Equal(s.Task.Status, w.StatusText);
        var (_, up, _, _) = Place(w.GetButton(1));
        float down = Place(w.GetButton(2)).Item2 - cancel.Item2;
        Assert.True(down >= 16f && down % 8f == 0f, down.ToString());
        Assert.Equal((user.Item2 - down, password.Item2 - down), (Place(w.GetButton(0)).Item2, up));
        s.Task.Status = "Short.";
        s.Frame();
        Assert.Equal((cancel, user, password, "Short."), (Place(w.GetButton(2)), Place(w.GetButton(0)), Place(w.GetButton(1)), w.StatusText));
    });

    /// <summary>What was found, a line for each account; more than there is room for goes by with the wheel. Apply saves it, and the window goes.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatWasFound() => With(s =>
    {
        s.Click(350f, 445f);
        var w = s.Window;
        s.Task.Found = [.. Enumerable.Range(1, 17).Select(i => $"account{i}: Pilot{i}")];
        s.Task.Status = "Apply saves these accounts. Existing game passwords are kept.";
        s.Frame();
        Assert.Equal(("Review imported accounts", "Apply", s.Task.Status, "Scroll to review (1-14 / 17)"), (w.Title, w.GoText, w.StatusText, w.ScrollText));
        Assert.Equal((14, "account1: Pilot1", "account14: Pilot14"), (w.Seen.Length, w.Seen[0], w.Seen[^1]));
        Assert.True(w.GetButton(0)!.Object30!.IsHidden() && w.GetButton(1)!.Object30!.IsHidden() && w.User!.Text44!.IsHidden() && !w.User.Active3C);
        w.GetButton(3)!.GetBox(out var box);
        for (int i = 0; i < 5; i++) s.Put(0x102, 0, 320f + box.Center.X, 240f - box.Center.Y);
        Assert.Equal(("account4: Pilot4", "account17: Pilot17", "Scroll to review (4-17 / 17)"), (w.Seen[0], w.Seen[^1], w.ScrollText));
        s.Put(0x101, 0, 320f + box.Center.X, 240f - box.Center.Y);
        Assert.Equal("account3: Pilot3", w.Seen[0]);
        s.Task.Found = [.. Enumerable.Range(1, 17).Select(i => $"other{i}: Pilot{i}")];
        s.Frame();
        Assert.Equal("other1: Pilot1", w.Seen[0]);          // another list begins with its first line
        s.Said.Clear();
        s.Key(9);
        s.Key(0xD);
        Assert.Equal(["apply"], s.Said);
        s.Task.IsBusy = true;
        s.Frame();
        Assert.Equal("Saving accounts...", w.StatusText);
        s.Task.IsBusy = false;
        s.Task.IsOver = true;
        s.Frame();
        s.Frame();
        Assert.Equal(["apply", "end"], s.Said);
        Assert.Null(s.Login.ImportWindow);

        // None; and one with more characters than a line has room for.
        s.Click(350f, 445f);
        s.Task.Found = [];
        s.Frame();
        Assert.Equal(("No game accounts were found on this website login.", ""), (string.Join("|", s.Window.Seen), s.Window.ScrollText));
        string all = "someone: " + string.Join(", ", Enumerable.Range(1, 20).Select(i => "Character" + i));
        s.Task.Found = [all];
        s.Frame();
        Assert.True(s.Window.Seen.Length > 1);
        Assert.Equal(all, string.Join(" ", s.Window.Seen));
        s.Said.Clear();
        s.Key(0x1B);        // no box is there to take it
        Assert.Null(s.Login.ImportWindow);
        Assert.Equal(["end"], s.Said);
    });

    /// <summary>A hundred of them leave no block and no handle; one that is open makes nothing in a quiet picture; it goes with the login window, too.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredWindowsLeaveNothing() => With(s =>
    {
        (int, int, int, int, uint, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count,
            EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        s.Click(350f, 445f);
        for (int i = 0; i < 10; i++) s.Frame();
        EnbAllocations.None(300, () =>
        {
            s.Rig.Now += 16;
            s.View.UpdateView();
        });
        s.Key(0x1B);

        (int, int, int, int, uint, int, uint) before = default;
        for (int i = 0; i < 100; i++)
        {
            Assert.True(s.Login.OnAction(EnbNextLoginInterface.ActionImport));
            s.View.UpdateView();
            Assert.True(s.Window.OnAction(EnbNextImportWindow.ActionGo));
            s.Task.Found = ["one: Pilot"];
            s.View.UpdateView();
            s.Window.Close();
            s.View.UpdateView();
            Assert.Null(s.Login.ImportWindow);
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
            s.Rig.Assets.FreeAssets();
            if (i == 9) before = Now();
            if (i > 9 && i % 10 == 9) Assert.Equal((i, before), (i, Now()));
        }

        Assert.True(s.Login.OnAction(EnbNextLoginInterface.ActionImport));
        s.Said.Clear();
        s.View.DropScreen();
        Assert.Equal(["end"], s.Said);
    });
}
