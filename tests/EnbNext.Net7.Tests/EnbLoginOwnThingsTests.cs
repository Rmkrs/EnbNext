using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>What Next has of its own on the login screen, on the ported window with the installed model: the server, its status, "Check", "Import Accounts" and "Remember login". The window of retail beside it is held by <see cref="EnbLoginInterfaceTests"/>.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLoginOwnThingsTests : IDisposable
{
    private readonly EnbCharacterViewTests _globals = new();
    private readonly IEnbInputHost? _host = EnbInputHandlers.Host;
    private readonly EnbInputState? _state = EnbInputHandlers.State;

    public EnbLoginOwnThingsTests()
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
        public bool Open7C { get; set; }
        public void Ask(ReadOnlySpan<byte> kind, ReadOnlySpan<byte> text, int width) => Open7C = true;
        public int TakeAnswer(ReadOnlySpan<byte> kind) => 0;
        public void Close() => Open7C = false;
    }

    private sealed class Own(List<string> said) : IEnbNextLogin, IEnbNextImport
    {
        private static readonly string[] s_servers = ["sunrise.net-7.org", "ptr.net-7.org", "dev.net-7.org"];
        private int _at;
        public string Server => s_servers[_at];

        public void ChooseNextServer()
        {
            said.Add("next server");
            _at = (_at + 1) % 3;
            AskStatus();
        }

        public EnbNextServerStatus Status { get; private set; }
        public string StatusText { get; private set; } = "";

        public void Say(EnbNextServerStatus status, string text) => (Status, StatusText) = (status, text);

        public void AskStatus()
        {
            said.Add("ask " + Server);
            Say(EnbNextServerStatus.Checking, "CHECKING...");
        }

        public bool RemembersLogin { get; set; }
        // The import that is over as soon as it begins; its window is EnbLoginImportTests'.
        public IEnbNextImport? Import => this;
        public bool IsBusy => false;
        public string SiteUser => "";
        public IReadOnlyList<string>? Found => null;
        public bool IsOver => true;
        string IEnbNextImport.Status => "";
        public void Begin() => said.Add("import");
        public void Read(ReadOnlySpan<byte> user, ReadOnlySpan<byte> password) { }
        public void Apply() { }
        public void End() { }
        public IEnbNextAccounts? Accounts => null;
        public IEnbNextGroups? Groups => null;
    }

    private sealed class Login : IEnbLoginTask
    {
        public readonly List<string> Said = [];
        public readonly Own Own;
        public EnbNextLoginInterface? Window;
        public Login() => Own = new Own(Said);
        public IEnbInterfaceMouse? Mouse18 => null;
        public void Quit() { }
        public EnbInterfaceWindow? MakeScreen(EnbCharacterView view, IEnbSceneClass scene, int mode, int modeBefore) => Window = mode == 1 ? new EnbNextLoginInterface(view, scene, this, Own) : null;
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

        public void GoNext() => Said.Add("next");
        public void SetMode(int mode) => Said.Add("mode " + mode);
        public bool Answered1D { get; set; }
        public bool HasCharacter(int slot) => false;
        public int ServerTime1130 => 0;
        public ReadOnlySpan<byte> EndsOn1100 => "\0"u8;
        public void OpenAccountPage() => Said.Add("page");
    }

    private sealed class Stage : IDisposable
    {
        public readonly Rig Rig;
        public readonly Login Task = new();
        public readonly Question Question = new();
        public readonly EnbCharacterView View;
        public EnbNextLoginInterface Window => Task.Window!;
        public List<string> Said => Task.Said;

        public Stage(Rig rig)
        {
            Rig = rig;
            EnbRslSoundSystem.LoadAudioResource = (sound, _) =>
            {
                int end = sound.IndexOf((byte)0);
                string name = Encoding.Latin1.GetString(end < 0 ? sound : sound[..end]);
                if (name == "Login_Mouse_Click") Said.Add(name);       // and nothing of the room, of the narrator and of the mouse that passes
                return null;
            };
            View = new EnbCharacterView(Task, 0) { Object34 = Question };
            View.SetMode(1);
        }

        public void Dispose() => EnbCharacterViewTests.Drop(View);

        public void Frame(uint time = 50)
        {
            Rig.Pass(time);
            View.UpdateView();
            View.Render(true);
        }

        public void ComeIn()
        {
            for (int i = 0; i < 2000 && Window.ComesCA; i++) Frame();
            Assert.False(Window.ComesCA);
            Said.Clear();
        }

        /// <summary>The mouse on a place of the screen of 640 x 480.</summary>
        public void Point(float x, float y)
        {
            EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(x / 640f, y / 480f);
            Frame();
        }

        /// <summary>A press and its end there, through the input of the view.</summary>
        public void Click(float x, float y)
        {
            Point(x, y);
            foreach (ushort flags in new ushort[] { 0, 0x1000 })
            {
                var e = new EnbInputEvent { Key = 1, Flags = flags, X = x / 640f, Y = y / 480f };
                EnbInputHandlers.PutEvent(ref e);
                var got = EnbGadget.RunInput(View.Gadgets2C!);
                View.Dispatcher04.Dispatch(ref got);
                Frame();
            }
        }
    }

    private static void With(Action<Stage> body) => EnbCharacterViewTests.With(rig =>
    {
        using var stage = new Stage(rig);
        body(stage);
    });

    // Left, top, right, bottom on a screen of 640 x 480.
    private static (float, float, float, float) Place(EnbGadget? gadget)
    {
        gadget!.GetBox(out var box);
        return (MathF.Round(320f + box.Center.X - box.Extent.X, 1), MathF.Round(240f - box.Center.Y - box.Extent.Y, 1), MathF.Round(320f + box.Center.X + box.Extent.X, 1), MathF.Round(240f - box.Center.Y + box.Extent.Y, 1));
    }

    private static (string, float, float, bool) Text(EnbInterfaceTextElementRenderObj? text) => (Rig.TextOf(text!), MathF.Round(320f + text!.Transform.M14, 1), MathF.Round(240f - text.Transform.M24, 1), text.IsNotHiddenAtAll() && text.IsInScene());

    private static string Colour(EnbInterfaceTextElementRenderObj? text) => Rig.ColourOf(text!);

    private static float Wide(EnbInterfaceTextElementRenderObj? text) => text!.Field2C4 * 640f / text.DisplayWidth;

    /// <summary>Each at its place, as wide as its text needs; before the server was asked there is no word about it and no button to ask.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachAtItsPlace() => With(s =>
    {
        s.ComeIn();
        var w = s.Window;
        Assert.Equal((78f, 70f, 226f, 93f), Place(w.Server));
        Assert.Equal(("sunrise.net-7.org", 152f, 81.5f, true), Text(w.ServerText));
        Assert.True(w.Check!.Object30!.IsHidden() && w.CheckText!.IsHidden() && w.StatusText!.IsHidden() && !w.Check.IsEnabled());

        s.Task.Own.Say(EnbNextServerStatus.Checking, "CHECKING...");
        s.Frame();
        Assert.Equal((78f, 70f, 182f, 93f), Place(w.Server));
        Assert.Equal(("sunrise.net-7.org", 130f, 81.5f, true), Text(w.ServerText));
        Assert.Equal((186f, 70f, 226f, 93f), Place(w.Check));
        Assert.Equal(("Check", 206f, 81.5f, true), Text(w.CheckText));
        Assert.Equal(("CHECKING...", 260f, 81.5f, true), Text(w.StatusText));
        Assert.False(w.Check.Object30.IsHidden() || w.Check.IsEnabled());

        // The place of the account's button of retail is 253.5 to 401.5.
        Assert.Equal((253.5f, 433.8f, 308.6f, 456.8f), Place(w.Register));
        Assert.Equal((311.6f, 433.8f, 401.5f, 456.8f), Place(w.Import));
        Assert.Equal(("Register", "Import Accounts"), (Rig.TextOf(w.RegisterText!), Rig.TextOf(w.ImportText!)));
        Assert.True(w.ButtonsB4[3]!.Object30!.IsHidden());
        Assert.Equal((78f, 167f, 88f, 177f), Place(w.Remember));
        Assert.Equal(("Remember login", 92f, 172f, true), Text(w.RememberText));

        foreach (var (gadget, text) in new[] { (w.Server, w.ServerText), (w.Check, w.CheckText), (w.Register, w.RegisterText), (w.Import, w.ImportText) })
        {
            var (left, _, right, _) = Place(gadget);
            Assert.True(Wide(text) + 4f < right - left, $"{Rig.TextOf(text!)}: {Wide(text)} in {right - left}");
        }

        var texts = EnbAttachedTexts.Instance!;
        Assert.Equal(("<< Enter Net7 Member Name", "<< Enter Net7 Password"), (Rig.TextOf(texts.Get("N_fe01a\0"u8, s.View.Models1B8[0])), Rig.TextOf(texts.Get("P_fe01a\0"u8, s.View.Models1B8[0]))));
        Assert.True(texts.Get("Banner_fe01a\0"u8, s.View.Models1B8[0]).IsHidden()); // no running line at the top
        Assert.True(texts.Get("Register_fe01a\0"u8, s.View.Models1B8[0]).IsHidden());
    });

    /// <summary>What is said of the server, in its colour, and when it can be asked again.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheStatus() => With(s =>
    {
        s.ComeIn();
        var w = s.Window;
        foreach (var (status, text, colour) in new[]
        {
            (EnbNextServerStatus.Checking, "CHECKING...", "FA_YELLOW"), (EnbNextServerStatus.Online, "ONLINE - 42 PLAYERS", "FA_GREEN"), (EnbNextServerStatus.Starting, "STARTING", "FA_RED"),
            (EnbNextServerStatus.Offline, "OFFLINE", "FA_RED"), (EnbNextServerStatus.Online, "ONLINE", "FA_GREEN"),
        })
        {
            s.Task.Own.Say(status, text);
            s.Frame();
            Assert.Equal((text, colour, status != EnbNextServerStatus.Checking), (Rig.TextOf(w.StatusText!), Colour(w.StatusText), w.Check!.IsEnabled()));
        }

        s.Task.Own.Say(EnbNextServerStatus.Unknown, "");
        s.Frame();
        Assert.True(w.StatusText!.IsHidden() && w.Check!.Object30!.IsHidden() && !w.Check.IsEnabled());
        Assert.Equal((78f, 70f, 226f, 93f), Place(w.Server));
    });

    /// <summary>Each does what it says, by the mouse; a text is green under it. Retail's buttons do what they did.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ThePlayerPressesThem() => With(s =>
    {
        s.ComeIn();
        var w = s.Window;
        s.Click(100f, 80f);
        Assert.Equal(["next server", "ask ptr.net-7.org", "Login_Mouse_Click"], s.Said);
        Assert.Equal(("ptr.net-7.org", "CHECKING..."), (Rig.TextOf(w.ServerText!), Rig.TextOf(w.StatusText!)));
        s.Said.Clear();
        s.Click(200f, 80f);         // it is asked already
        Assert.Empty(s.Said);
        s.Task.Own.Say(EnbNextServerStatus.Offline, "OFFLINE");
        s.Click(200f, 80f);
        Assert.Equal(["ask ptr.net-7.org", "Login_Mouse_Click"], s.Said);
        s.Said.Clear();
        s.Click(280f, 445f);
        Assert.Equal(["page", "Login_Mouse_Click"], s.Said);
        s.Said.Clear();
        s.Click(350f, 445f);
        Assert.Equal(["import", "Login_Mouse_Click"], s.Said);
        s.Said.Clear();
        foreach (bool on in new[] { true, false, true })
        {
            s.Click(83f, 172f);
            Assert.Equal((on, on), (s.Task.Own.RemembersLogin, w.Remember!.On64));
        }
        Assert.Equal(["Login_Mouse_Click", "Login_Mouse_Click", "Login_Mouse_Click"], s.Said);
        s.Task.Own.RemembersLogin = false;      // the store says so: a login that was forgotten
        s.Frame();
        Assert.False(w.Remember!.On64);

        foreach (var (text, x, y) in new[] { (w.ServerText, 100f, 80f), (w.CheckText, 200f, 80f), (w.RegisterText, 280f, 445f), (w.ImportText, 350f, 445f) })
        {
            s.Task.Own.Say(EnbNextServerStatus.Online, "ONLINE");
            s.Point(x, y);
            Assert.Equal("FA_GREEN", Colour(text));
            s.Point(320f, 240f);
            Assert.Equal("FA_WHITE", Colour(text));
        }
        Assert.False(w.OnAction(105));
    });

    /// <summary>They are off while the window comes, waits or goes, and move with the model.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheyComeAndGoWithTheWindow() => With(s =>
    {
        var w = s.Window;
        EnbButtonGadget?[] All() => [w.Server, w.Register, w.Import, w.Remember];
        s.Task.Own.Say(EnbNextServerStatus.Online, "ONLINE");
        s.Frame();
        Assert.True(w.ComesCA);
        Assert.All(All(), g => Assert.False(g!.IsEnabled()));
        Assert.False(w.Check!.IsEnabled() || w.OnAction(EnbNextLoginInterface.ActionServer));
        Beside();
        s.ComeIn();
        Beside();
        Assert.All(All(), g => Assert.True(g!.IsEnabled()));
        Assert.True(w.Check.IsEnabled());
        Assert.Equal(1f, w.ServerText!.Field2FC);

        s.Question.Open7C = true;
        s.Frame();
        s.Frame();
        Assert.All(All(), g => Assert.False(g!.IsEnabled()));
        Assert.False(w.Check.IsEnabled() || w.OnAction(EnbNextLoginInterface.ActionImport));
        Assert.All(new[] { w.ServerText, w.CheckText, w.RegisterText, w.ImportText, w.RememberText }, t => Assert.Equal(0.33f, t!.Field2FC));
        s.Question.Open7C = false;
        s.Frame();
        s.Frame();
        Assert.All(All(), g => Assert.True(g!.IsEnabled()));

        var before = Place(w.Server);
        s.Task.Answered1D = true;
        bool moved = false;
        for (int i = 0; i < 2000 && !s.Said.Contains("mode 3"); i++)
        {
            s.Frame();
            if (s.Said.Contains("mode 3")) break;
            Beside();
            moved |= Place(w.Server) != before;
        }
        Assert.Equal((true, true, true), (moved, w.GoesCB, s.Said.Contains("mode 3")));
        Assert.All(All(), g => Assert.False(g!.IsEnabled()));

        void Beside()
        {
            w.ButtonsB4[0]!.GetBox(out var name);
            w.Server!.GetBox(out var server);
            Assert.Equal((MathF.Round(name.Center.X - name.Extent.X, 1), MathF.Round(name.Center.Y + 35f, 1)), (MathF.Round(server.Center.X - server.Extent.X, 1), MathF.Round(server.Center.Y, 1)));
        }
    });

    /// <summary>A hundred of them leave no block and no handle, and a quiet picture makes nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredWindowsLeaveNothing() => With(s =>
    {
        (int, int, int, int, uint, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count,
            EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        s.ComeIn();
        s.Task.Own.Say(EnbNextServerStatus.Online, "ONLINE - 42 PLAYERS");
        for (int i = 0; i < 10; i++) s.Frame();
        EnbAllocations.None(300, () =>
        {
            s.Rig.Now += 16;
            s.View.UpdateView();
        });

        (int, int, int, int, uint, int, uint) before = default;
        for (int i = 0; i < 100; i++)
        {
            s.View.DropScreen();
            s.View.DropNarrator();
            s.Task.Own.Say((EnbNextServerStatus)(i % 5), "a " + i % 5);
            s.View.SetMode(1);
            s.View.UpdateView();
            s.View.DropScreen();
            s.View.DropNarrator();
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
            s.Rig.Assets.FreeAssets();
            Assert.Null(s.View.AfterPlays);
            if (i == 9) before = Now();
            if (i > 9 && i % 10 == 9) Assert.Equal((i, before), (i, Now()));
            s.View.SetMode(1);
        }
    });
}
