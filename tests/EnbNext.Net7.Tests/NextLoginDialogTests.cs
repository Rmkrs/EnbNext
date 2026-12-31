using System.Text;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using static EnbNext.Net7.Tests.EnbLoginTaskTests;

namespace EnbNext.Net7.Tests;

/// <summary>What the login screen says about the game's files, in retail's dialog, and the news over it: with the real keys and mouse. The browser is a stand-in, and nothing is asked of a server.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextLoginDialogTests : IDisposable
{
    private readonly EnbLoginTaskTests _around = new();
    private readonly IEnbBrowserLinks? _before = IEnbBrowserLinks.Instance;

    public void Dispose()
    {
        IEnbBrowserLinks.Instance = _before;
        _around.Dispose();
    }

    private sealed class Up(string title, string text, bool over, Action closed) : IEnbNextUpdate
    {
        public bool EndsProgram { get; init; }
        public string Title => title;
        public string Text => text;
        public bool IsOver => over;
        public bool CanTryAgain => false;
        public void TryAgain() { }
        public void Close() => closed();
    }

    private sealed class Own : IEnbNextLogin, IEnbNextImport
    {
        public Up? Now;
        public int Repairs;
        public bool CanRepair => true;
        public void Repair() => Repairs++;
        public int Closed;
        public void Says(string title, string text, bool over) => Now = new(title, text, over, () => { Closed++; Now = null; });
        public IEnbNextUpdate? Update => Now;
        public string Server => "sunrise.net-7.org";
        public void ChooseNextServer() { }
        public EnbNextServerStatus Status => EnbNextServerStatus.Unknown;
        public string StatusText => "";
        public void AskStatus() { }
        public bool RemembersLogin { get; set; }
        public IEnbNextAccounts? Accounts => null;
        public IEnbNextImport? Import => this;
        public string SiteUser => "";
        string IEnbNextImport.Status => "";
        public IReadOnlyList<string>? Found => null;
        public bool IsBusy => false;
        public bool IsOver => false;
        public void Begin() { }
        public void Read(ReadOnlySpan<byte> user, ReadOnlySpan<byte> password) { }
        public void Apply() { }
        public void End() { }
        public IEnbNextGroups? Groups => null;
    }

    private static void Frames(Stage stage)
    {
        for (int i = 0; i < 4; i++) stage.Frame();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheDialogHasAllKeysAndClicks()
    {
        var own = new Own();
        With(stage =>
        {
            var login = (EnbNextLoginInterface)stage.ComeIn();
            stage.Click(login.ButtonsB4[0]!);
            Assert.True(login.NameA4!.Active3C);
            own.Says("Title.", "1 of 2\n5%", false);
            Frames(stage);
            // It has no answer: no key does anything, here or behind it.
            stage.Key(0x1B);
            stage.Key(0xD);
            stage.Type("ab");
            Assert.Equal(("NEXT_UPDATE|Title. 1 of 2 5%", 0, false), (stage.Asked, own.Closed, login.LoggingInD9));
            // It gets a button where it stands, also when the window has another size meanwhile; and the button works.
            own.Says("Done.", "", true);
            Frames(stage);
            ((IEnbFontUser)stage.Question).FontsChosenAgain();
            Frames(stage);
            stage.Click(stage.Question.AnswerGadget(0)!);
            Frames(stage);
            Assert.Equal(("", 1, true), (stage.Asked, own.Closed, login.NameA4.Active3C)); // he goes on where he typed
            foreach (int key in new[] { 0x1B, 0xD })
            {
                own.Says("Done.", "", true);
                Frames(stage);
                Assert.Equal("NEXT_UPDATE|Done.", stage.Asked);
                stage.Key(key);
                Frames(stage);
                Assert.Equal("", stage.Asked); // closed, and he is not asked whether he wants to quit
            }

            Assert.Equal((3, false), (own.Closed, login.LoggingInD9));
            Assert.Empty(stage.Told);
        }, world: new World { Own = own });
    }

    /// <summary>The box of the password is open when he presses "Repair Game": the keys are the question's, and nobody is logged in by them.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheQuestionOfTheRepairHasTheKeys()
    {
        var own = new Own();
        With(stage =>
        {
            var login = (EnbNextLoginInterface)stage.ComeIn();
            stage.Click(login.ButtonsB4[0]!);
            stage.Type("ab");
            stage.Key(9);
            stage.Until(() => login.PasswordA8!.Active3C, "the box of the password");
            stage.Type("cd");
            int did = stage.World.Did.Count;
            foreach (int key in new[] { 0x1B, 0xD })
            {
                stage.Click(login.Repair!);
                Frames(stage);
                Assert.Equal("NEXT_REPAIR|Check and repair the game files?", stage.Asked);
                stage.Type("xy");
                stage.Key(key);
                Frames(stage);
                Assert.Equal(("", key == 0xD ? 1 : 0), (stage.Asked, own.Repairs));
                Assert.Equal((false, true, 2), (login.LoggingInD9, login.PasswordA8!.Active3C, login.PasswordA8.GetLength())); // he goes on where he typed
            }

            // The dialog of an update, and the question of whoever closes the program: the same.
            foreach (int key in new[] { 0x1B, 0xD })
            {
                own.Closed = 0;
                own.Says("Done.", "", true);
                Frames(stage);
                stage.Type("xy");
                stage.Key(key);
                Frames(stage);
                Assert.Equal(("", 1), (stage.Asked, own.Closed));
                Assert.Equal((false, true, 2), (login.LoggingInD9, login.PasswordA8!.Active3C, login.PasswordA8.GetLength()));
            }

            stage.View.AskToQuit();
            stage.Frame();
            stage.Key(0xD);
            Assert.Equal((false, "YES_NO|Are you sure you want to quit?"), (login.LoggingInD9, stage.Asked));
            stage.Answer('N');
            Frames(stage);
            Assert.Equal(("", true, 2), (stage.Asked, login.PasswordA8!.Active3C, login.PasswordA8.GetLength()));
            Assert.Equal(did, stage.World.Did.Count); // no login was sent
        }, world: new World { Own = own });
    }

    /// <summary>The update is done while he types in the window of the import: he reads it over that window, loses nothing of what he typed, and the program starts anew when he has closed it. Over the news it does at once.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnUpdateThatEndsUnderAWindowIsToldOverIt()
    {
        var own = new Own();
        void Ends() => own.Now = new("Done.", "", true, () => { own.Closed++; own.Now = null; }) { EndsProgram = true };
        With(stage =>
        {
            var login = (EnbNextLoginInterface)stage.ComeIn();
            stage.Click(login.Import!);
            Frames(stage);
            stage.Type("abc");
            string Typed() => EnbInstalledInterfaceRig.TextOf(login.ImportWindow!.User!.Text44!).TrimEnd('_', ' ');
            string typed = Typed();
            Assert.StartsWith("abc", typed, StringComparison.OrdinalIgnoreCase);
            Ends();
            Frames(stage);
            Assert.Equal("NEXT_UPDATE|Done. EnbNext starts again when you are done here.", stage.Asked);
            Assert.True(login.SaysUpdate && login.HasForm);
            stage.Type("xy"); // not behind it
            stage.Key(0xD);
            Frames(stage);
            Assert.Equal(("", 0, typed), (stage.Asked, own.Closed, Typed()));
            stage.Type("d"); // he goes on where he was
            Assert.StartsWith("abcd", Typed(), StringComparison.OrdinalIgnoreCase);
            Assert.True(login.ImportWindow!.OnAction(EnbNextImportWindow.ActionCancel));
            Frames(stage);
            Assert.Equal((true, 1), (login.ImportWindow is null, own.Closed));
            IEnbBrowserLinks.Instance = new Browser();
            stage.Click(login.News!);
            Frames(stage);
            Ends();
            Frames(stage);
            Assert.Equal((true, "NEXT_UPDATE|Done."), (login.NewsWindow is null, stage.Asked));
            stage.Key(0xD);
            Frames(stage);
            Assert.Equal((2, ""), (own.Closed, stage.Asked));
            Assert.Empty(stage.Told);
        }, world: new World { Own = own });
    }

    private sealed class Browser : IEnbBrowserLinks
    {
        public readonly List<string> Did = [];
        public bool Fails, Left;
        public bool Open34 => false;
        public void Open(int number, in EnbAABoxClass box, ReadOnlySpan<byte> page) => Did.Add(number + " " + Encoding.Latin1.GetString(page).TrimEnd('\0'));
        public void Close(int number) => Did.Add("close " + number);
        public bool IsActive(int number) => true;
        public bool Keep(int number, out bool failed) => !(failed = Fails) && !Left;
        public void Put(int number, int x, int y, int width, int height) { }
        public void Show(ReadOnlySpan<byte> page, bool always) { }
        public void SetCharacter(long id) { }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheNewsAreAskedForWhenHePressesAndAtNoOtherTime() => With(stage =>
    {
        var web = new Browser();
        IEnbBrowserLinks.Instance = web;
        var login = (EnbNextLoginInterface)stage.ComeIn();
        Assert.Empty(web.Did);
        stage.Click(login.News!);
        Frames(stage);
        Assert.Equal(["8 https://www.net-7.org/LauncherUpdates/"], web.Did);
        Assert.False(login.News!.IsEnabled()); // the login waits behind it
        stage.Key(0x1B);
        Frames(stage);
        Assert.Equal((true, true, "", "close 8"), (login.NewsWindow is null, login.News.IsEnabled(), stage.Asked, web.Did[^1]));
        // It does not come: once more as the launcher does, then a line.
        web.Did.Clear();
        web.Fails = true;
        stage.Click(login.News);
        Frames(stage);
        Assert.Equal(["8 https://www.net-7.org/LauncherUpdates/", "8 http://www.net-7.org/LauncherUpdates/"], web.Did);
        Assert.Equal("The news could not be loaded. Please try again later.", login.NewsWindow!.Words);
        stage.Click(login.NewsWindow.Exit!);
        Frames(stage);
        Assert.Null(login.NewsWindow);
        // Escape in the page itself.
        web.Fails = false;
        stage.Click(login.News);
        Frames(stage);
        Assert.NotNull(login.NewsWindow);
        web.Left = true;
        Frames(stage);
        Assert.Null(login.NewsWindow);
        Assert.Empty(stage.Told);
    }, world: new World { Own = new Own() });

    [Fact]
    public void AnAddressInAComplaintOfAPageIsNotWrittenDown() => Assert.Equal("Failed at (address) in line 3", EnbHostPages.WithoutAddresses("Failed at https://a.example/x?key=1\nin line 3"));
}
