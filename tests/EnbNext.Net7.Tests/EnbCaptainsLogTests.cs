using EnbNext.App;
using EnbNext.Net7.Retail;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The captain's log (005AAE40..005ACB70), opened from the menu of the chat of a client that made itself, with files of a player that are only the test's; its pages are files of the player (EnbPlayerFolder), and those that are there from before are read where older versions have them.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbCaptainsLogTests : IDisposable
{
    private const int Exit = 1, Back = 2, On = 3, Date = 4, Number = 5;
    private readonly EnbSClientSequenceTests _globals = new();
    private readonly IEnbFileFactory? _writing = EnbIniClass.WritingFiles;
    private readonly TimeProvider _clock = EnbCaptainsLogWindow.Clock;
    private readonly EnbInputState? _state = EnbInputHandlers.State;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enb-log-" + Guid.NewGuid().ToString("N"));
    // Next's own folder for the player; _folder is the older place.
    private string Own => Path.Combine(_folder, "own");

    public EnbCaptainsLogTests()
    {
        Directory.CreateDirectory(Own);
        EnbInputHandlers.State = new EnbInputState();
    }

    public void Dispose()
    {
        EnbIniClass.WritingFiles = _writing;
        EnbCaptainsLogWindow.Clock = _clock;
        EnbInputHandlers.State = _state;
        _globals.Dispose();
        Directory.Delete(_folder, true);
    }

    // The player's own before all others, as the host has them.
    internal sealed class First(EnbPlayerFolder own, IEnbFileFactory rest) : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name) => own.Find(name) ?? rest.GetFile(name);
        public void ReturnFile(IEnbFileClass file)
        {
            if (file is EnbBytesFile) file.Close();
            else rest.ReturnFile(file);
        }
    }

    private sealed class Mine(string folder, IEnbFileFactory game) : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name) => File.Exists(Path.Combine(folder, name)) ? new EnbRawFileClass(Path.Combine(folder, name)) : game.GetFile(name);
        public void ReturnFile(IEnbFileClass file)
        {
            if (file is EnbRawFileClass raw && raw.Path.StartsWith(folder, StringComparison.Ordinal)) file.Close();
            else game.ReturnFile(file);
        }
    }

    private sealed class None : IEnbFileFactory
    {
        public IEnbFileClass? GetFile(string name) => null;
        public void ReturnFile(IEnbFileClass file) { }
    }

    private sealed class Noon : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 3, 7, 12, 0, 0, TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private void With(Action<EnbSClient> body) => EnbSClientSequenceTests.WithClientFiles(() =>
    {
        var files = new Mine(_folder, EnbGameFiles.Factory);
        EnbGameFiles.StartOver();
        var own = new EnbPlayerFolder(Own, files, static write => write());
        EnbGameFiles.Start(new First(own, files));
        EnbIniClass.WritingFiles = own;
        var client = NewClient();
        try { body(client); }
        finally { if (client.Connection1124 != null) End(client); }
    });

    private static EnbSClient NewClient()
    {
        var client = new EnbSClient { FrameTime = 1000, PlayerObjectId = 9, ShipObjectId = 9, Options = EnbSClientSequenceTests.OwnOptions(), Connection1124 = EnbPacketCacheConnection.Create(EnbConnection.CreateNothing()) };
        client.MakeParts();
        client.IsLoading = false;
        client.AddGameObject(EnbClientGameObject.Create(client, 1, 9));
        client.SetMode(0);
        for (int i = 0; i < 4; i++) Frame(client);
        return client;
    }

    private static void End(EnbSClient client)
    {
        EnbSClientSequenceTests.EndClient(client);
        EnbConnection.Delete(&client.Connection1124->Base.Base);
        client.Connection1124 = null;
    }

    private static void Frame(EnbSClient client)
    {
        client.RunFrame(client.FrameTime + 16, true);
        client.UpdatePicture();
    }

    // The player opens the menu that has it, and takes it.
    private static EnbCaptainsLogWindow Open(EnbSClient client)
    {
        var chat = (EnbChatPanel)client.ChatPanel!;
        for (int menu = 0; menu < chat.MenusC0.Length; menu++)
        {
            Assert.True(chat.OnAction(8 + menu));
            var box = chat.MenusC0[menu]!;
            for (int i = 0; box.GetText(i).Length > 1; i++)
            {
                if (Encoding.ASCII.GetString(box.GetText(i)[..^1]) != "Captain's Log") continue;
                box.Select(i);
                Frame(client);
                var log = Assert.IsType<EnbCaptainsLogWindow>(chat.PageF8);
                Assert.True(log.Open7C);
                return log;
            }
        }
        throw new InvalidOperationException("no menu has it");
    }

    private static string TextOf(EnbCaptainsLogWindow log)
    {
        log.TextBC!.GetText(out var text);
        string s = text.ToString();
        text.Destruct();
        return s;
    }

    private static string NumberOf(EnbCaptainsLogWindow log) => Encoding.ASCII.GetString(EnbGadget.TextOf(log.PageC0!.Text30->Text00));

    private static void Write(EnbCaptainsLogWindow log, string text)
    {
        EnbHeapString said = default;
        fixed (byte* p = Encoding.Latin1.GetBytes(text + "\0")) said.Construct(p);
        log.TextBC!.InsertText(in said);
        said.Destruct();
    }

    private static void Type(EnbCaptainsLogWindow log, string number)
    {
        fixed (byte* p = Encoding.ASCII.GetBytes(number + "\0")) log.PageC0!.SetText(p, false);
    }

    private string Page(int page) => Path.Combine(Own, $"player1_log-{page}.ini");
    private string Read(int page) => File.ReadAllText(Page(page), Encoding.Latin1);

    /// <summary>The number of a page is typed: digits, and nothing else.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ANumberIsTypedWithTheKeys() => With(client =>
    {
        var host = EnbInputHandlers.Host;
        EnbInputHandlers.Host = new EnbInputGadgetTests.Window(); // each key is its letter
        try
        {
            var log = Open(client);
            log.OnAction(Number);
            foreach (char key in "4A27")
            {
                var e = new EnbInputEvent { Key = key };
                Assert.True(log.PageC0!.HandleInput(ref e, 0f, 0f, 0x100));
            }
            Assert.Equal("427", NumberOf(log));
            var enter = new EnbInputEvent { Key = 0xD };
            log.PageC0!.HandleInput(ref enter, 0f, 0f, 0x100);
            Frame(client);
            Assert.Equal((427, "427"), (log.ShownC4, NumberOf(log)));
        }
        finally { EnbInputHandlers.Host = host; }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ThePlayerWritesAndTurnsThePages() => With(client =>
    {
        var log = Open(client);
        Assert.Equal((1, "1", "<blank>", true), (log.ShownC4, NumberOf(log), TextOf(log), log.TextBC!.Untouched60));
        Assert.Equal((false, true), (log.ButtonsA4[1]!.IsEnabled(), log.ButtonsA4[2]!.IsEnabled()));

        // What nobody touched is not written.
        log.OnAction(On);
        Assert.Equal((2, "2", "<blank>"), (log.ShownC4, NumberOf(log), TextOf(log)));
        log.OnAction(Back);
        Assert.Empty(Directory.GetFiles(_folder, "*_log-*", SearchOption.AllDirectories));

        Write(log, "Ore: 5; tin/copper\n\n[x] = 1  y\n");
        Assert.False(log.TextBC.Untouched60);
        log.OnAction(On);
        Assert.Equal("[NUM_LINES]\r\nLINES=4\r\n\r\n[LINE-0000]\r\nTEXT=Ore: 5/:, tin/copper\r\n\r\n[LINE-0001]\r\n\r\n[LINE-0002]\r\nTEXT=[x] = 1  y\r\n\r\n[LINE-0003]\r\n\r\n", Read(1));
        Assert.Equal([Page(1)], Directory.GetFiles(_folder, "*_log-*", SearchOption.AllDirectories));
        Assert.Equal((2, "<blank>", true), (log.ShownC4, TextOf(log), log.TextBC.Untouched60));
        log.OnAction(Back);
        Assert.Equal((1, "Ore: 5; tin/copper\n\n[x] = 1  y\n", false), (log.ShownC4, TextOf(log), log.TextBC.Untouched60));

        // One line less: the file says how many, and what is behind them stays, as in retail.
        log.TextBC.Editor64->Clear();
        Write(log, "one");
        log.OnAction(On);
        Assert.StartsWith("[NUM_LINES]\r\nLINES=1\r\n", Read(1));
        Assert.Contains("TEXT=[x] = 1  y", Read(1));
        log.OnAction(Back);
        Assert.Equal("one", TextOf(log));

        // The pages have an end on both sides.
        log.OnAction(Back);
        Assert.Equal(1, log.ShownC4);
        for (int i = 0; i < 1; i++) Frame(client);
        Assert.False(log.ButtonsA4[1]!.IsEnabled());
        End(client);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ANumberIsTyped() => With(client =>
    {
        var log = Open(client);
        Write(log, "first");
        foreach (var (typed, page) in new[] { ("42", 42), ("0", 1), ("999", 999), ("", 1), ("7x", 7) })
        {
            Assert.True(log.OnAction(Number));
            Assert.True(log.PageC0!.Active3C);
            Assert.Equal("", NumberOf(log));
            Frame(client);
            Type(log, typed);
            Frame(client);
            Assert.NotEqual(page.ToString() + "!", NumberOf(log) + (log.PageC0.Active3C ? "" : "!"));   // still typing
            log.PageC0.SetActive(false);
            Frame(client);
            Assert.Equal((page, page.ToString()), (log.ShownC4, NumberOf(log)));
            Frame(client);
            Assert.Equal((page > 1, page < 999), (log.ButtonsA4[1]!.IsEnabled(), log.ButtonsA4[2]!.IsEnabled()));
        }
        Assert.Contains("TEXT=first", Read(1));
        log.OnAction(Number);
        log.OnAction(On);           // only ends the typing, and so does the text
        Assert.Equal((7, false), (log.ShownC4, log.PageC0!.Active3C));
        Type(log, "999");
        Frame(client);
        Assert.Equal(999, log.ShownC4);
        log.OnAction(On);
        Assert.Equal(999, log.ShownC4);
        foreach (int other in new[] { Back, Date, 7 })
        {
            log.OnAction(Number);
            log.OnAction(other);
            Assert.False(log.PageC0.Active3C);
            Type(log, "5");
            Frame(client);
            Assert.Equal((5, "<blank>"), (log.ShownC4, TextOf(log)));
        }
        // The number is done with: what he writes now is not written into the file with each frame.
        Write(log, "fifth");
        Frame(client);
        Assert.False(File.Exists(Page(5)));
        End(client);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheDateIsPutIn() => With(client =>
    {
        EnbCaptainsLogWindow.Clock = new Noon();
        var log = Open(client);
        Assert.True(log.OnAction(Date));
        Assert.Equal("March 07, 2026: ", TextOf(log));
        Assert.True(log.TextBC!.IsActive);
        log.TextBC.Deactivate();
        Frame(client);
        Assert.True(log.TextBC.IsActive);       // and he types on
        log.TextBC.Deactivate();
        Frame(client);
        Assert.False(log.TextBC.IsActive);
        Write(log, "a day");
        log.OnAction(Date);
        Assert.Equal("March 07, 2026: a dayMarch 07, 2026: ", TextOf(log));
        End(client);
    });

    /// <summary>Closed, opened again, and closed with the client: nothing that was written is lost, and it opens where it was left.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItOpensWhereItWasLeft() => With(client =>
    {
        var chat = (EnbChatPanel)client.ChatPanel!;
        var log = Open(client);
        log.OnAction(On);
        log.OnAction(On);
        Write(log, "third");
        Assert.True(log.OnAction(Exit));
        Assert.False(log.Open7C);
        Assert.Contains("TEXT=third", Read(3));
        Assert.Equal(3, client.Options!.GetInteger("Current_Log_Page"u8));
        Assert.Matches("OptionName=Current_Log_Page\\s+OptionValue=3\\s", File.ReadAllText(Path.Combine(Own, "player1_options.ini")));
        Frame(client);
        Assert.Null(chat.PageF8);
        log = Open(client);
        Assert.Equal((3, "3", "third"), (log.ShownC4, NumberOf(log), TextOf(log)));
        log.TextBC!.Editor64->Clear();
        Write(log, "third again");
        chat.ClosePage();
        Assert.Contains("TEXT=third again", Read(3));
        log = Open(client);
        Write(log, "and ");
        End(client);
        Assert.Contains("and ", Read(3));
        Assert.Empty(Directory.GetFiles(Own, "*.tmp"));
    });

    /// <summary>The notes that Next's log has written are read, and it reads those of this one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheOldNotesStayReadable() => With(client =>
    {
        const string Old = "June 01, 2003: found it; near Ceres\n\nhull 80%; shield = 0\nthe end";
        // As the client before this one wrote them, for the player with the number 1.
        const string Page = "[NUM_LINES]\r\nLINES=4\r\n\r\n[LINE-0000]\r\nTEXT=June 01, 2003: found it/:, near Ceres\r\n\r\n[LINE-0001]\r\nTEXT=\r\n\r\n[LINE-0002]\r\nTEXT=hull 80%/:, shield = 0\r\n\r\n[LINE-0003]\r\nTEXT=the end\r\n";
        File.WriteAllText(Path.Combine(_folder, "player1_log-1.ini"), Page);
        var log = Open(client);
        Assert.Equal((Old, false), (TextOf(log), log.TextBC!.Untouched60));
        log.OnAction(On);
        Assert.Contains("LINES=4", Read(1));       // written again, and nothing of it is lost
        Assert.Contains("TEXT=June 01, 2003: found it/:, near Ceres", Read(1));
        Assert.Contains("TEXT=hull 80%/:, shield = 0", Read(1));
        Write(log, "new; one\nand two");
        log.OnAction(Back);
        Assert.Contains("TEXT=new/:, one", Read(2));
        Assert.Contains("TEXT=and two", Read(2));

        // A page as long as it can be, all of it signs that are written as three.
        log.TextBC.Editor64->Clear();
        Write(log, new string(';', 0x500));
        string all = TextOf(log);
        Assert.InRange(all.Length, 0x3FF, 0x400);
        log.OnAction(On);
        log.OnAction(Back);
        Assert.Equal(all, TextOf(log));

        // A file that is no good.
        File.WriteAllText(Path.Combine(_folder, "player1_log-5.ini"), "[NUM_LINES]\r\nLINES=2000000000\r\n[LINE-0000]\r\nTEXT=a\r\n");
        log.OnAction(Number);
        Type(log, "5");
        log.PageC0!.SetActive(false);
        Frame(client);
        Assert.StartsWith("a\n", TextOf(log));
        File.WriteAllText(Path.Combine(_folder, "player1_log-6.ini"), "nothing");
        log.OnAction(On);
        Assert.Equal((6, "<blank>"), (log.ShownC4, TextOf(log)));
        End(client);
    });

    /// <summary>A crash in the middle of a write leaves the note as it was.</summary>
    [Fact]
    public void AFileIsWrittenWholeOrNotAtAll()
    {
        var files = new EnbPlayerFolder(Own, new Mine(_folder, new None()), static write => write());
        string path = Path.Combine(Own, "note.ini");
        string There() => File.ReadAllText(path).Replace("\r\n", "|", StringComparison.Ordinal);
        var file = files.GetFile("note.ini")!;
        Assert.False(file.IsOpen);
        Assert.Equal(1, file.Open(2));
        Assert.True(file.IsOpen);
        Assert.Equal(14, file.Write("[A]\r\nold=1\r\n\r\n"u8));
        Assert.False(File.Exists(path));
        file.Close();
        Assert.Equal((false, "[A]|old=1||"), (file.IsOpen, There()));

        // The program ends here: nobody closes it.
        var broken = files.GetFile("note.ini")!;
        broken.Open(2);
        broken.Write("[A]\r\no"u8);
        Assert.Equal("[A]|old=1||", There());

        // Without Open, as the first write of retail's pipe.
        var second = files.GetFile("note.ini")!;
        Assert.Equal(12, second.Write("[A]\r\nold=2\r\n"u8));
        Assert.Equal((false, "[A]|old=2||"), (second.IsOpen, There()));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredOfThemLeaveNothing() => With(client =>
    {
        var chat = (EnbChatPanel)client.ChatPanel!;
        void Once(int i)
        {
            var log = Open(client);
            Assert.NotNull(log.TextBC);
            Write(log, "word " + i % 7);
            log.OnAction(On);
            log.OnAction(Back);
            if (i % 2 == 0) log.OnAction(Exit);
            else chat.ClosePage();
            Frame(client);
            Assert.Null(chat.PageF8);
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
        }
        (long, long, long, long, long, long) Now() => (EnbRuntimeHeap.LiveOfThread, EnbManagedHandles.Live, EnbSignalMap.Interface.Count, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread,
            EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        for (int i = 0; i < 14; i++) Once(i);
        var before = Now();
        for (int i = 0; i < 98; i++) Once(i);
        Assert.Equal(before, Now());

        Open(client);
        for (int i = 0; i < 5; i++) Frame(client);
        EnbAllocations.None(300, () => Frame(client));
        End(client);
    });
}
