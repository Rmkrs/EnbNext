using System.Reflection;
using System.Text;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>The store under the Modern UI's chat beside what the Modern UI has now (EnbChatUi.Modern*.cs): the same lines give the same rows, the same history and the same file; and it makes nothing.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbModernChatStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-chat-store-" + Guid.NewGuid().ToString("N"));

    public EnbModernChatStoreTests() => Directory.CreateDirectory(_folder);
    public void Dispose()
    {
        Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
        Directory.Delete(_folder, true);
    }

    /// <summary>As the Modern UI measures without a font: 7 for a letter.</summary>
    private sealed class Sevens : IEnbModernChatFont
    {
        public int Asked;
        public double Measure(ReadOnlySpan<char> text)
        {
            Asked++;
            return text.Length * 7;
        }
    }

    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    private sealed record Told(byte Type, string Text, string? RoutingIdentity = null, string? DisplayIdentity = null, string? Channel = null);

    private static readonly Told[] s_said =
    [
        new(0, "ctx"), new(0, "You looted 5 credits"), new(5, "Shield damage taken"), new(0, "Current target canceled."), new(6, "  a tip with room before it"), new(20, "hit for 20"), new(17, "no\r\n"), new(19, "an error"), new(21, "warn"),
        new(22, "attention"), new(16, "echo"), new(23, "debug"), new(12, "odd"), new(5, "\tline\none\ttwo\u0001 \r\n"), new(4, "Group message"), new(3, "a reward"),
        new(3, "Dax (private): hello & <welcome> \"there\" + 'you' `x` \\ é ÿ", RoutingIdentity: "Dax", DisplayIdentity: "Dax"),
        new(2, "over the sector", RoutingIdentity: "Ann", DisplayIdentity: "Ann"),
        new(10, "[General] Ann: words that are so many that they do not fit into one row of the window, and not into two either, not even without theirveryveryverylongwordattheendofit", RoutingIdentity: "Ann", DisplayIdentity: "Ann", Channel: "General"),
        new(12, "[Market] Bob: WTS", RoutingIdentity: "Bob", DisplayIdentity: "Bob", Channel: "Market"), new(15, "[7] Cid: in the private one", RoutingIdentity: "", DisplayIdentity: "", Channel: "7"),
        new(8, "[Guild] Eva: hi", RoutingIdentity: "Eva", DisplayIdentity: "Eva"), new(1, "[OOC] Fay: brb", RoutingIdentity: "Fay", DisplayIdentity: "Fay"), new(7, "[Local] Gus: here", RoutingIdentity: "Gus", DisplayIdentity: "Gus"),
        new(0, "Hal: a mention of loot is no loot", RoutingIdentity: "Hal", DisplayIdentity: "Hal"),
    ];

    private static void Add(EnbModernChatStore store, Told line)
        => store.Add(line.Type, line.Text, line.RoutingIdentity, line.RoutingIdentity is not null, line.Channel, line.Channel is not null);

    private EnbModernChatStore Make(string folder, uint character = 555, string name = "Me: gan") => Began(new EnbModernChatStore { HistoryPath = who => Path.Combine(folder, who + ".history.jsonl"), LogDirectory = Path.Combine(folder, "logs") }, character, name);

    private static EnbModernChatStore Began(EnbModernChatStore store, uint character, string name)
    {
        store.SetCharacter(character, name);
        return store;
    }

    private static string[] Shown(EnbModernChatStore store, EnbModernChatView view)
    {
        var rows = new List<string>();
        Span<char> letters = stackalloc char[64];
        foreach (ref readonly var row in view.Rows)
        {
            string beside = row.Separator || row.ShowsTime ? new string(letters[..view.Write(in row, letters)]) : "";
            rows.Add(row.Separator ? $"0||True|{beside}" : $"{row.Indent}|{beside}|False|{view.TextOf(in row)}");
        }
        return [.. rows];
    }

    private void SameFiles(string one, string other)
    {
        Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
        string[] Files(string folder) => [.. Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(folder, file)).Where(static file => !file.EndsWith("555.json")).Order()];
        Assert.Equal(Files(one), Files(other));
        foreach (string file in Files(one)) Assert.Equal(File.ReadAllText(Path.Combine(one, file)), File.ReadAllText(Path.Combine(other, file)));
        foreach (string file in Files(one)) Assert.Equal(File.ReadAllBytes(Path.Combine(one, file)), File.ReadAllBytes(Path.Combine(other, file)));
    }

    private static List<(DateTime Time, DateTime Session, string Text, long Id)> Lines(EnbModernChatStore store)
    {
        List<(DateTime, DateTime, string, long)> lines = [];
        for (long i = store.First; i < store.End; i++) lines.Add((store[i].Time, store[i].Session, store[i].Text.ToString(), store[i].Id));
        return lines;
    }

    [Fact]
    public void The_options_and_another_character()
    {
        var now = new DateTime(2026, 12, 23, 23, 59, 58, DateTimeKind.Local);
        string history = Path.Combine(_folder, "555.history.jsonl"), other = Path.Combine(_folder, "777.history.jsonl");
        var store = Make(_folder);
        long ticks = 0;
        store.Clock = () => now;
        store.Ticks = () => ticks;
        // The files are written, and a second later they are closed.
        void Rest()
        {
            for (int i = 0; i < 2; i++) // one more for what came while the writer was busy
            {
                store.Update();
                EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10));
            }
            ticks += 1000;
            store.Update();
            EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10));
        }
        store.StartSession();
        Add(store, s_said[0]);
        store.Update();
        EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10));
        Assert.Empty(Directory.GetFileSystemEntries(_folder)); // both off: no file

        // Switched on: all that is there, then what comes.
        (store.KeepHistory, store.SaveLog) = (true, true);
        Add(store, s_said[1]);
        store.Update();
        now = now.AddSeconds(3);
        Add(store, s_said[2]);
        Rest();
        Assert.Equal(3, File.ReadAllLines(history).Length);
        string log = Path.Combine(_folder, "logs", "2026-12-23 23-59-58 Me_ gan.txt");
        Assert.Equal("Earth & Beyond chat log: Me: gan, 2026-12-23 23:59:58\n\n[23:59:58] [Notice] ctx\n[23:59:58] [Loot] You looted 5 credits\n[00:00:01] [Combat] Shield damage taken\n", File.ReadAllText(log));

        // Another character has his own; the first one's comes back with him.
        store.SetCharacter(777, "Dax");
        Assert.Equal(0, store.Count);
        store.StartSession();
        Add(store, s_said[3]);
        store.Update();
        store.SetCharacter(555, "Me: gan");
        EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)); // his history is read when all is written
        store.Update();
        Assert.Equal([(-3L, "ctx"), (-2, "You looted 5 credits"), (-1, "Shield damage taken")], Lines(store).Select(static line => (line.Id, line.Text)));
        EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10));
        Assert.Single(File.ReadAllLines(other));

        // Off: it is gone, of this one alone.
        store.KeepHistory = false;
        EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10));
        Assert.Equal((false, true), (File.Exists(history), File.Exists(other)));
        Add(store, s_said[4]);
        store.StartSession(); // without a history the next login begins empty, but for what was read
        Assert.Equal(3, store.Count);
        store.Dispose();

        // The history of one whose option is off when he comes.
        store = Make(_folder, 777, "Dax");
        store.Update();
        Assert.True(File.Exists(other)); // nobody has said yet what he wants
        store.KeepHistory = false;
        store.Update();
        EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10));
        Assert.False(File.Exists(other));
        store.Dispose();
        Assert.Null(store.TakeError());
    }

    /// <summary>The disk does not answer while the character changes twice, the first one comes back and the client ends: nobody waits for it, and each line comes into the file of him who heard it, in its order, however late.</summary>
    [Fact]
    public void A_disk_that_sleeps_gets_each_line_into_the_file_of_him_who_heard_it()
    {
        string Of(int who) => Path.Combine(_folder, who + ".history.jsonl");
        static string[] Rows(string file)
        {
            using var text = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)); // while the store has it open
            return text.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        }
        static string[] Texts(string file) => [.. Rows(file).Select(static row => System.Text.Json.JsonDocument.Parse(row).RootElement.GetProperty("X").GetString()!)];
        using var awake = new ManualResetEventSlim();
        var store = Make(_folder);
        (store.KeepHistory, store.SaveLog) = (true, true);
        var began = new DateTime(2026, 12, 23, 20, 0, 0, DateTimeKind.Local);
        store.Clock = () => began;
        void Say(string text)
        {
            Hear(store, 3, "Dax (private): " + text);
            store.Update();
        }
        try
        {
            store.StartSession();
            Say("one of 555");
            Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
            long start = Environment.TickCount64; // behind this wait, which is as long as the machine is busy: the writer's thread stands below the others
            EnbFileWriteQueue.Post(() => awake.Wait(60_000)); // no answer from the disk
            Say("two of 555");          // the writer's thread has it
            Say("three of 555");        // waits in the other buffer
            store.SetCharacter(777, "Ann");
            began = began.AddMinutes(1);
            store.StartSession();
            Say("one of 777");          // the third
            Say("two of 777");
            store.SetCharacter(888, "Bob");
            began = began.AddMinutes(1);
            store.StartSession();
            Say("one of 888");
            store.SetCharacter(555, "Me: gan");
            began = began.AddMinutes(1);
            store.StartSession();
            Say("four of 555");
            Assert.Equal(1, store.Count); // his history cannot be read yet
            for (int i = 0; i < 2100; i++) Hear(store, 0, "more " + i); // more than there is room for
            store.SetCharacter(777, "Ann");
            Say("three of 777");
            store.Dispose();
            Assert.InRange(Environment.TickCount64 - start, 0, 5000);
            Assert.Equal(["one of 555"], Texts(Of(555)).Select(static text => text[15..]));
            Assert.False(File.Exists(Of(777)) || File.Exists(Of(888)));
        }
        finally { awake.Set(); }
        Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
        string[] first = Texts(Of(555));
        Assert.Equal(["one of 555", "two of 555", "three of 555", "four of 555"], first[..4].Select(static text => text[15..]));
        Assert.Equal(Enumerable.Range(0, 2100).Select(static i => "more " + i), first[4..]);
        Assert.Equal(["one of 777", "two of 777", "three of 777"], Texts(Of(777)).Select(static text => text[15..]));
        Assert.Equal(["one of 888"], Texts(Of(888)).Select(static text => text[15..]));
        // The files of what was said too.
        string Log(string name) => string.Join("|", File.ReadLines(Directory.GetFiles(Path.Combine(_folder, "logs"), "*" + name + ".txt").Order().First()).Skip(2));
        Assert.Equal("[20:00:00] [Private] Dax (private): one of 555|[20:00:00] [Private] Dax (private): two of 555|[20:00:00] [Private] Dax (private): three of 555", Log("Me_ gan"));
        Assert.Equal("[20:02:00] [Private] Dax (private): one of 888", Log("Bob"));
        Assert.Null(store.TakeError());

        // Awake again: his history is there, and two buffers are enough.
        store = Make(_folder);
        store.KeepHistory = true;
        store.StartSession();
        store.Update();
        Assert.Equal((2000, "more 2099"), (store.Count, store[store.End - 1].Text.ToString()));
        store.Dispose();
    }

    /// <summary>The character changes in the frame in which the first lines of his session came, before anything opened his files: they go into his own, and not into those of the next one. What was heard before anybody played goes to the first one who does.</summary>
    [Fact]
    public void The_first_lines_of_a_session_go_to_him_who_heard_them_and_not_to_the_next_one()
    {
        string[] Log(string name) => [.. File.ReadLines(Assert.Single(Directory.GetFiles(Path.Combine(_folder, "logs"), "*" + name + ".txt"))).Skip(2)];
        var store = new EnbModernChatStore { HistoryPath = who => Path.Combine(_folder, who + ".history.jsonl"), LogDirectory = Path.Combine(_folder, "logs"), KeepHistory = true, SaveLog = true, Clock = static () => new DateTime(2026, 12, 23, 20, 0, 0, DateTimeKind.Local) };
        store.StartSession();
        Hear(store, 0, "before anybody");
        store.SetCharacter(555, "Megan");
        store.StartSession();
        Hear(store, 0, "one of 555");
        Hear(store, 0, "two of 555");
        store.SetCharacter(777, null);
        store.SetCharacter(777, "Ann"); // his name comes later
        store.StartSession();
        Hear(store, 0, "one of 777");
        store.SetCharacter(888, "Bob");
        store.Dispose();
        Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
        Assert.Equal(["[20:00:00] [Notice] before anybody", "[20:00:00] [Notice] one of 555", "[20:00:00] [Notice] two of 555"], Log("Megan"));
        Assert.Equal(["[20:00:00] [Notice] one of 777"], Log("Ann"));
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder, "logs"), "*Bob.txt"));
        Assert.Equal(2, File.ReadLines(Path.Combine(_folder, "555.history.jsonl")).Count());
        Assert.Single(File.ReadLines(Path.Combine(_folder, "777.history.jsonl")));
    }

    /// <summary>A write that failed (here somebody else has the end of the file) may have left a part of a line behind: the next line, a moment later, stands alone.</summary>
    [Fact]
    public void A_write_that_failed_takes_no_later_line_with_it()
    {
        if (!OperatingSystem.IsWindows()) return; // nobody can hold a part of a file there
        string history = Path.Combine(_folder, "555.history.jsonl");
        var store = Make(_folder);
        store.KeepHistory = true;
        store.StartSession();
        void Say(string text)
        {
            Hear(store, 0, text);
            store.Update();
            Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
        }
        store.Update();
        Say("one");
        Say("two");
        using (var other = new FileStream(history, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete))
        {
            long end = other.Length;
            other.Lock(end, 0x100000);
            Say("lost");
            other.Unlock(end, 0x100000);
            Assert.NotNull(store.TakeError());
            Assert.Equal(end, other.Length);
            other.Seek(0, SeekOrigin.End);
            other.Write("{\"T\":\"2026"u8);
        }
        Say("three");
        store.Dispose();
        Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
        string[] rows = File.ReadAllLines(history);
        Assert.Equal("{\"T\":\"2026", rows[^2]);
        Assert.Equal("three", System.Text.Json.JsonDocument.Parse(rows[^1]).RootElement.GetProperty("X").GetString());
        store = Make(_folder);
        store.KeepHistory = true;
        store.StartSession();
        store.Update();
        Assert.Equal(["one", "two", "three"], Lines(store).Select(static line => line.Text.ToString()));
        store.Dispose();
    }

    /// <summary>The PC went off while a line was written: that one is lost, and none of the lines that come behind it. Cut at the text, in the middle of a letter beyond ASCII, and at the end of the line.</summary>
    [Theory]
    [InlineData("\"X\":\"to", 0, false)]
    [InlineData("caf", 1, false)]
    [InlineData("\"C\":null}", 0, true)]
    public void A_line_that_was_cut_short_takes_no_other_with_it(string behind, int more, bool whole)
    {
        string history = Path.Combine(_folder, "555.history.jsonl");
        const string Row = "{\"T\":\"2026-12-01T10:00:00.5+01:00\",\"S\":\"2026-12-01T09:00:00+01:00\",\"Y\":3,\"X\":\"to the café\",\"P\":\"Dax\",\"C\":null}";
        byte[] row = Encoding.UTF8.GetBytes(Row);
        int cut = row.AsSpan().IndexOf(Encoding.UTF8.GetBytes(behind)) + behind.Length + more; // é has two bytes
        File.WriteAllBytes(history, [.. row, (byte)'\n', .. row[..cut]]);
        string[] expected = whole ? ["to the café", "to the café", "first", "second"] : ["to the café", "first", "second"];
        for (int session = 0; session < 2; session++)
        {
            var store = Make(_folder);
            store.KeepHistory = true;
            store.StartSession();
            store.Update();
            Assert.Equal(expected[..^(2 - session * 2)], Lines(store).Select(static line => line.Text));
            if (session == 0)
            {
                Hear(store, 0, "first");
                store.Update();
                Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
                Hear(store, 0, "second");
            }
            store.Dispose();
            Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
            Assert.Equal(4, File.ReadAllLines(history).Length); // and no line without anything in it
        }
    }

    /// <summary>A line without a word has a row. However far it is scrolled back, the oldest line stops at the top.</summary>
    [Fact]
    public void A_line_without_a_word_has_a_row_and_the_oldest_stops_at_the_top()
    {
        var store = new EnbModernChatStore();
        store.StartSession();
        for (int i = 0; i < 12; i++) Hear(store, 0, i == 3 ? "" : "line " + i);
        var view = new EnbModernChatView(store);
        var filter = new EnbModernChatFilter { Kinds = 0x3FFF, AllChannels = true, Scroll = 100 };
        string Shown()
        {
            var rows = new List<string>();
            foreach (ref readonly var row in view.Rows) rows.Add(view.TextOf(in row).ToString());
            return string.Join("|", rows);
        }
        view.Fill(filter, new Sevens(), 400, 5, 0, 0, 12f);
        Assert.Equal(("line 0|line 1|line 2||line 4", 7), (Shown(), filter.Scroll));
        filter.Scroll = 9;
        view.Fill(filter, new Sevens(), 400, 5, 0, 0, 12f);
        Assert.Equal(("line 0|line 1|line 2||line 4", 7), (Shown(), filter.Scroll));
        filter.Scroll = 50;
        view.Fill(filter, new Sevens(), 400, 20, 0, 0, 12f);
        Assert.Equal((12, 0), (view.Rows.Length, filter.Scroll));
        filter.Scroll = 7;
        view.Fill(filter, new Sevens(), 400, 5, 0, 0, 12f);
        Assert.Equal(("line 0|line 1|line 2||line 4", 7), (Shown(), filter.Scroll));
        filter.Scroll = 0;
        view.Fill(filter, new Sevens(), 400, 5, 0, 0, 12f);
        Assert.Equal("line 7|line 8|line 9|line 10|line 11", Shown());
        Assert.Equal(12, view.CountRows(filter, new Sevens()));
        view.Dispose();
        store.Dispose();
    }

    [Fact]
    public void A_new_login_without_a_history_lets_the_lines_go()
    {
        var store = new EnbModernChatStore();
        store.StartSession();
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        for (int i = 0; i < 50; i++) Hear(store, 0, "line " + i);
        store.StartSession();
        Assert.Equal((0, blocks), (store.Count, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks()));
        store.Dispose();
    }

    [Fact]
    public void Damaged_long_and_forbidden_files()
    {
        string history = Path.Combine(_folder, "555.history.jsonl");
        var row = "{\"T\":\"2026-12-01T10:00:00.5+01:00\",\"S\":\"2026-12-01T09:00:00+01:00\",\"Y\":3,\"X\":\"NUMBER\",\"P\":\"Dax\",\"C\":null}";
        File.WriteAllText(history, string.Join("\n", Enumerable.Range(0, 2600).Select(i => row.Replace("NUMBER", "n" + i))) + "\n\n{\"T\":\"2026-12-01T10:0\n{\"Y\":3}\n[]\nnull\n{\"Y\":900,\"X\":\"a\"}\n" + row.Replace("NUMBER", "last")[..40]);
        var store = Make(_folder);
        store.KeepHistory = true;
        store.StartSession();
        for (int i = 0; i < 3; i++) Add(store, new Told(0, "before " + i)); // came before the file was read
        store.Update();
        var lines = Lines(store);
        Assert.Equal((2000, "n603", "n2599", "before 0", "before 2"), (lines.Count, lines[0].Text, lines[1996].Text, lines[1997].Text, lines[^1].Text));
        Assert.Equal((-1997L, -1L, 1L), (lines[0].Id, lines[1996].Id, lines[1997].Id));
        Assert.Equal((EnbModernChatKind.Private, "Dax", false), (store[store.First].Kind, store[store.First].Sender.ToString(), store[store.First].HasChannel));
        EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10));
        store.Update();
        store.Dispose();
        EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10));
        string[] kept = File.ReadAllLines(history);
        Assert.Equal((2000, true, true), (kept.Length, kept[0].Contains("\"n603\"") || kept[0].Contains("\"n600\""), kept[^1].Contains("before 2")));

        // A folder where a file should be: told once, and the chat goes on.
        Directory.CreateDirectory(Path.Combine(_folder, "777.history.jsonl"));
        File.WriteAllText(Path.Combine(_folder, "logs"), "");
        store = Make(_folder, 777, "Dax");
        (store.KeepHistory, store.SaveLog) = (true, true);
        store.StartSession();
        for (int i = 0; i < 4; i++)
        {
            Add(store, s_said[0]);
            store.Update();
            EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10));
        }
        List<string> errors = [];
        while (store.TakeError() is { } error) errors.Add(error.Split(':')[0]);
        Assert.Equal((true, true, 4), (errors.Contains("Could not save the chat history"), errors.Contains("Could not save the chat log"), store.Count));
        store.Dispose();
    }

    private static void Hear(EnbModernChatStore store, int kind, string text)
    {
        EnbHeapString line = default;
        line.Construct();
        line.AssignManaged(text);
        store.Add(kind, in line);
        line.Destruct();
    }

    [Fact]
    public void What_the_client_says_has_its_name_and_channel()
    {
        using var store = new EnbModernChatStore();
        string Last()
        {
            ref readonly var line = ref store[store.End - 1];
            return $"{line.Kind} {(line.HasSender ? line.Sender.ToString() : "-")} {(line.HasChannel ? line.Channel.ToString() : "-")} {line.Text}";
        }
        foreach (var (kind, text, heard) in new[]
        {
            (0, "COMPUTER: You looted it", "Loot - - "), (3, "Dax (private): loot?", "Private Dax - "), (3, "a reward", "Loot - - "), (10, "[General] Ann: a: b", "OutOfCharacter Ann General "), (4, "[Group] Bob: attacks!", "Group Bob - "),
            (8, "[Guild] Eva: hi", "Guild Eva - "), (8, "Guild : no such name", "Guild - - "), (10, "[General] no name", "Notices - - "), (9, "", "Notices - - "), (15, "[7] Cid: \u00FF\u00E9", "Notices Cid 7 "),
        })
        {
            Hear(store, kind, text);
            Assert.Equal((heard.StartsWith("OutOf") ? "Notices" + heard[14..] : heard) + text, Last());
        }
        string longest = new('x', 3000);
        Hear(store, 10, "[General] Ann: " + longest);
        Assert.Equal("Notices Ann General [General] Ann: " + longest, Last());

        // The answer to a target that the player let go, once and only soon after it.
        var all = new EnbModernChatFilter { Kinds = uint.MaxValue, AllChannels = true };
        using var view = new EnbModernChatView(store);
        var font = new Sevens();
        string Newest()
        {
            view.Fill(all, font, 1e6, 1, 0, 10, 12f);
            return view.TextOf(in view.Rows[0]).ToString();
        }
        Hear(store, 5, "Current target canceled.");
        Assert.Equal("Current target canceled.", Newest());
        Hear(store, 5, "one");
        store.QuietTargetCanceled();
        Hear(store, 5, "Current target canceled.");
        Assert.Equal("one", Newest());
        Hear(store, 5, "Current target canceled.");
        Assert.Equal("Current target canceled.", Newest());

        // What the player does not want to see, and what he has not seen.
        store.HiddenTypes = 1u << 5;
        Assert.StartsWith("[General] Ann", Newest());
        Hear(store, 13, "13");
        store.HiddenTypes |= 1u << 13;
        Assert.Equal("13", Newest());
        all.Seen = store.LastId;
        Assert.False(store.HasUnread(all));
        Hear(store, 5, "hidden");
        Assert.False(store.HasUnread(all));
        Hear(store, 0, "seen");
        Assert.True(store.HasUnread(all));
        Assert.False(store.HasUnread(new EnbModernChatFilter { Kinds = 1u << (int)EnbModernChatKind.Say, Seen = all.Seen }));
    }

    /// <summary>Through the client: its chat listener is the store, and hears the line that the player sees in retail's chat.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void It_hears_the_ported_client() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var s = new EnbChatPanelTests.Stage(rig, "Broadcast");
        using var store = new EnbModernChatStore();
        s.Client.AddChatMessage(0, "before"u8, false);
        s.Client.ChatListener = store;
        s.Client.AddChatMessage(0, "hello"u8, false);
        s.Client.AddChatMessage(3, "Dax (private): you"u8, false);
        s.Client.ChatListener = null;
        s.Client.AddChatMessage(0, "after"u8, false);
        Assert.Equal(["COMPUTER: hello", "Dax (private): you"], Lines(store).Select(static line => line.Text));
        Assert.Equal("Dax", store[store.End - 1].Sender.ToString());
    });

    /// <summary>What it has to carry: 10,000 lines at 100 in a second, four windows of three tabs each, history and file on.</summary>
    [Fact]
    public void Ten_thousand_lines_make_nothing()
    {
        var store = Make(_folder);
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        (store.KeepHistory, store.SaveLog) = (true, true);
        // The computer's own clock takes 32 bytes about every five minutes, whoever asks it (seen with nothing but DateTime.Now in a loop): this one goes on by itself.
        var time = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Local);
        store.Clock = () => time = time.AddMilliseconds(5);
        store.StartSession();
        var font = new Sevens();
        var views = Enumerable.Range(0, 4).Select(_ => new EnbModernChatView(store)).ToArray();
        var tabs = Enumerable.Range(0, 12).Select(static i => new EnbModernChatFilter { Kinds = i % 3 == 0 ? 0x3FFFu : 1u << i, AllChannels = i % 2 == 0, Channels = { "General", "Market" } }).ToArray();
        EnbHeapString[] said = new EnbHeapString[100];
        for (int i = 0; i < said.Length; i++)
        {
            said[i].Construct();
            said[i].AssignManaged(i % 4 == 0 ? $"[General] Somebody{i}: {new string('w', 20 + i)} and more words {i}" : i % 4 == 1 ? $"Dax{i} (private): hello" : $"You looted {i} credits and what else there is in a line of the usual length");
        }
        Span<char> letters = stackalloc char[64];
        int shown = 0;
        void Frame(Span<char> to, int from, int lines)
        {
            for (int i = from; i < from + lines; i++) store.Add(i % 4 == 0 ? 10 : i % 4 == 1 ? 3 : 0, in said[i % said.Length]);
            store.Update();
            for (int window = 0; window < views.Length; window++)
            {
                var tab = tabs[window * 3 + from / 100 % 3];
                views[window].Fill(tab, font, 200 + window * 60, 14, window % 2 * 41, 10, 12f);
                shown += views[window].CountRows(tab, font);
                foreach (ref readonly var row in views[window].Rows) shown += views[window].TextOf(in row).Length + (row.ShowsTime ? views[window].Write(in row, to) : 0);
                for (int i = 0; i < 3; i++) if (store.HasUnread(tabs[window * 3 + i])) shown++;
            }
        }
        // 60 frames in a second, with the lines in some of them.
        void Second(Span<char> to, int second)
        {
            for (int frame = 0; frame < 60; frame++) Frame(to, second * 100 + frame * 2 % 100, frame < 50 ? 2 : 0);
            EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)); // the seconds go by faster here than the disk writes
        }
        for (int second = 0; second < 40; second++) Second(letters, second); // the ring is full after 20
        Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
        uint Filled()
        {
            Assert.Equal(2000, store.Count);
            return heap->GetUsedBlocks();
        }
        uint blocks = Filled();
        long mine = GC.GetAllocatedBytesForCurrentThread();
        for (int second = 40; second < 140; second++) Second(letters, second);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - mine);
        Assert.Equal(blocks, Filled());
        // Quiet frames.
        mine = GC.GetAllocatedBytesForCurrentThread();
        int asked = font.Asked;
        for (int i = 0; i < 300; i++) store.Update();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - mine);
        Assert.Equal(asked, font.Asked);
        foreach (var view in views) view.Dispose();
        store.Dispose();
        EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10));
        Assert.Equal(14_000, File.ReadLines(Path.Combine(_folder, "555.history.jsonl")).Count());
        Assert.Equal(14_002, File.ReadLines(Directory.GetFiles(Path.Combine(_folder, "logs")).Single()).Count());
        Assert.True(shown > 0);
        foreach (ref var text in said.AsSpan()) text.Destruct();
    }

    [Fact]
    public void A_hundred_stores_leave_nothing_and_only_what_changed_is_measured()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint before = heap->GetUsedBlocks();
        for (int round = 0; round < 100; round++)
        {
            using var store = new EnbModernChatStore();
            using var view = new EnbModernChatView(store);
            for (int i = 0; i < (round == 0 ? 2100 : 30); i++) Hear(store, 0, "a line of words " + i);
            var filter = new EnbModernChatFilter { Kinds = uint.MaxValue };
            var font = new Sevens();
            view.Fill(filter, font, 60, 10, 0, 10, 12f);
            int rows = view.CountRows(filter, font), asked = font.Asked;
            Assert.Equal(rows, view.CountRows(filter, font));
            Assert.Equal(asked, font.Asked);
            Hear(store, 0, "one");
            int gone = round == 0 ? RowsOf("a line of words 100") : 0; // a full store lets its oldest line go
            Assert.Equal(rows + 1 - gone, view.CountRows(filter, font));
            Assert.InRange(font.Asked - asked, 1, 2 + (round == 0 ? 10 : 0));
            filter.Kinds = 0;
            filter.Changed();
            Assert.Equal(0, view.CountRows(filter, font));
            filter.Kinds = uint.MaxValue;
            filter.Changed();
            view.Fill(filter, font, 6000, 10, 0, 10, 12f);
            Assert.Equal(store.Count, view.CountRows(filter, font));
        }
        Assert.Equal(before, heap->GetUsedBlocks());

        int RowsOf(string text)
        {
            using var alone = new EnbModernChatStore();
            using var view = new EnbModernChatView(alone);
            Hear(alone, 0, text);
            var filter = new EnbModernChatFilter { Kinds = uint.MaxValue };
            view.Fill(filter, new Sevens(), 60, 10, 0, 10, 12f);
            return view.Rows.Length;
        }
    }
}
