using System.Text;
using EnbNext.App;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Pair = EnbNext.Net7.Tests.NextModernSocialTests.Pair;

namespace EnbNext.Net7.Tests;

/// <summary>The captain's log of the Modern UI over the ported one beside the earlier client's (EnbInventoryUi.ModernCaptainLog), each with a folder of its own: the same keys and clicks give the same text, lines, cursor and files. And the window of the wiki.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernLogTests : IDisposable
{
    private readonly NextModernSocialTests _globals = new();
    private readonly IEnbFileFactory? _writing = EnbIniClass.WritingFiles;
    private readonly TimeProvider _clock = EnbCaptainsLogWindow.Clock;
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-own-log-" + Guid.NewGuid().ToString("N"));
    private string Here => Path.Combine(_folder, "here");

    private sealed class Noon : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 3, 7, 12, 0, 0, TimeSpan.Zero);
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    public NextModernLogTests()
    {
        Directory.CreateDirectory(Here);
        EnbCaptainsLogWindow.Clock = new Noon();
    }

    public void Dispose()
    {
        EnbIniClass.WritingFiles = _writing;
        EnbCaptainsLogWindow.Clock = _clock;
        _globals.Dispose();
        Assert.True(EnbFileWriteQueue.Flush(TimeSpan.FromSeconds(10)));
        Directory.Delete(_folder, true);
    }

    private void With(double scale, Action<Pair> body) => EnbInstalledInterfaceRig.With(rig =>
    {
        var before = EnbGameFiles.Factory!;
        var own = new EnbPlayerFolder(Here, before, static write => write());
        EnbGameFiles.StartOver();
        EnbGameFiles.Start(new EnbCaptainsLogTests.First(own, before));
        EnbIniClass.WritingFiles = own;
        try
        {
            using var both = new Pair(rig, _folder, scale);
            body(both);
        }
        finally
        {
            EnbGameFiles.StartOver();
            EnbGameFiles.Start(before);
        }
    });

    private void Open(Pair both)
    {
        both.Panel.Choose("Captain's Log"u8);
        NextModernSocialTests.Pass(both.Stage);
    }

    /// <summary>A key, on both.</summary>
    private static void Key(Pair both, ushort key, ushort flags = 0, char letter = '\0')
    {
        both.Stage.Put(key, flags);
        NextModernSocialTests.Pass(both.Stage);
    }

    /// <summary>Keys that come in one frame, as when the frame is slow, each go by what the one before left.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void KeysOfOneFrameAreAllHeard() => With(1, both =>
    {
        Open(both);
        Put(both, string.Join('\n', Enumerable.Range(0, 60).Select(static i => new string('n', 1 + i % 7) + i)));
        Same(both, "sixty lines");
        void Together(string what, params (ushort Key, char Letter)[] keys)
        {
            foreach (var (key, _) in keys) both.Stage.Put(key);
            NextModernSocialTests.Pass(both.Stage);
            Same(both, what);
        }

        Together("three up", (0x26, '\0'), (0x26, '\0'), (0x26, '\0'));
        Together("a page up and two down", (0x21, '\0'), (0x28, '\0'), (0x28, '\0'));
        Together("a letter and up", ('X', 'x'), (0x26, '\0'), (0x26, '\0'));
        Together("a new line and up", (0xD, '\r'), ('A', 'a'), (0x26, '\0'), ('B', 'b'));
        Together("taken away and down", (8, '\b'), (8, '\b'), (0x28, '\0'), ('C', 'c'));
        Together("left and up", (0x25, '\0'), (0x26, '\0'), (0x25, '\0'), (0x28, '\0'));
        Together("two pages up and one down", (0x21, '\0'), (0x21, '\0'), (0x22, '\0'));
        Together("to the end", (0x22, '\0'), (0x22, '\0'), (0x22, '\0'), (0x22, '\0'), (0x22, '\0'), (0x26, '\0'));
        // The wheel takes the text away from the cursor, and the next key brings it back only as far as it has to.
        both.Point(new(1, 1));
        var area = both.Social.Log.Hits.Single(static h => h.Part == EnbOwnLog.Writing).Bounds;
        both.Point(new(area.X + 5, area.Y + 5));
        for (int i = 0; i < 8; i++)
        {
            both.Stage.Put(0x101);
            NextModernSocialTests.Pass(both.Stage);
        }
        both.Point(new(1, 1));
        Same(both, "scrolled away");
        Together("up twice from there", (0x26, '\0'), (0x26, '\0'));
        // A line that a letter makes too long for the window goes on in the next one.
        Together("the first line", (0x21, '\0'), (0x21, '\0'), (0x21, '\0'), (0x21, '\0'), (0x21, '\0'));
        Together("longer than the window", [.. Enumerable.Repeat(((ushort)'W', 'w'), 90), (0x26, '\0'), ('Y', 'y')]);

        // A click behind a new line, in one frame: what lies there now is meant.
        string? there = both.Point(new(area.X + 60, area.Y + 100));
        both.Stage.Put(0xD);
        both.Click(there!);
        both.Point(new(1, 1));
        Same(both, "a new line and a click");

        // One letter written over the last one, and down: as long as before, and the cursor where it was.
        Together("to the end again", [.. Enumerable.Repeat(((ushort)0x22, '\0'), 8)]);
        Key(both, 0x2D);
        Key(both, 0x25);
        Together("the last letter", ('Q', 'q'));
        Key(both, 0x25);
        Same(both, "before the last letter");
        Together("another last letter", ('Z', 'z'), (0x28, '\0'));
        Together("another once more", (0x25, '\0'), ('V', 'v'), (0x28, '\0'));
    });

    private static void Type(Pair both, string text)
    {
        foreach (char c in text)
        {
            if (c == '\n') Key(both, 13, 0, '\r');
            else Key(both, char.ToUpperInvariant(c), (ushort)(char.IsUpper(c) ? 0x100 : 0), c);
        }
    }

    private static string TextOf(Pair both)
    {
        both.Page<EnbCaptainsLogWindow>().TextBC!.GetText(out var text);
        string s = text.ToString();
        text.Destruct();
        return s == "<blank>" ? "" : s;
    }

    private static void Same(Pair both, string what)
    {
        string here = TextOf(both);
        NextFixed.Is(here);
        NextFixed.Is((what, both.Page<EnbCaptainsLogWindow>().ShownC4));
        both.Compare(what);
    }

    /// <summary>A blank at the end of a line is gone when the page is read again, as in retail, whose ini files drop it; the earlier client's log keeps it. So there are none when a page is left.</summary>
    private static void WithoutBlanks(Pair both)
    {
        string text = string.Join('\n', TextOf(both).Split('\n').Select(static line => line.Trim(' ')));
        if (text != TextOf(both)) Put(both, text);
    }

    private static void Put(Pair both, string text)
    {
        var page = both.Page<EnbCaptainsLogWindow>();
        EnbHeapString said = default;
        fixed (byte* p = Encoding.Latin1.GetBytes(text + "\0")) said.Construct(p);
        page.TextBC!.SetText(in said);
        said.Destruct();
        page.TextBC.Editor64->SetCursor((uint)text.Length);
        NextModernSocialTests.Pass(both.Stage);
    }

    private static readonly string[] s_words = ["ore", "5", "trade route", "wonderfully", "sector", "a", "iiiii", "WWWWWWWWWWWW", "x", "Mercury"];

    [InstalledRetailTheory]
    [InlineData(1, 1, 250)]
    [InlineData(1.25, 2, 250)]
    public void TheLogIsAsToday(double scale, int seed, int steps) => With(scale, both =>
    {
        var random = new Random(seed);
        Open(both);
        var window = both.Social.Log;
        Same(both, "opened");
        both.Everywhere("opened");
        for (int step = 0; step < steps; step++)
        {
            string what = $"step {step}: ";
            switch (random.Next(14))
            {
                case 0 or 1 or 2 or 3:
                    string words = string.Concat(Enumerable.Range(0, 1 + random.Next(4)).Select(_ => s_words[random.Next(s_words.Length)] + " "));
                    Type(both, words);
                    what += "types " + words;
                    break;
                case 4:
                    for (int i = random.Next(1, 4); i > 0; i--) Key(both, 13, 0, '\r');
                    what += "lines";
                    break;
                case 5 or 6:
                    ushort key = new ushort[] { 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2E, 8 }[random.Next(10)];
                    for (int i = random.Next(1, 6); i > 0; i--) Key(both, key);
                    what += $"key {key:X}";
                    break;
                case 7:
                    Key(both, 0x2D);
                    what += "writes over";
                    break;
                case 8:
                    var area = window.Hits.Single(h => h.Part == EnbOwnLog.Writing).Bounds;
                    both.Point(new(1, 1));
                    if (both.Point(new(area.X + random.NextDouble() * (area.Width - 20), area.Y + random.NextDouble() * area.Height)) is { } id) both.Click(id);
                    what += "clicks";
                    break;
                case 9:
                    both.On(window, EnbOwnLog.Press, EnbCaptainsLogWindow.DateId);
                    what += "date";
                    break;
                case 10:
                    WithoutBlanks(both);
                    int turn = random.Next(2) == 0 ? EnbCaptainsLogWindow.PreviousId : EnbCaptainsLogWindow.NextId;
                    both.On(window, EnbOwnLog.Press, turn);
                    what += "turns " + turn;
                    break;
                case 11:
                    WithoutBlanks(both);
                    both.On(window, EnbOwnLog.Number);
                    both.Compare(what + "number");
                    Type(both, new[] { "1", "2", "3", "0", "999", "" }[random.Next(6)]);
                    both.Compare(what + "typed");
                    if (random.Next(3) == 0) both.On(window, EnbOwnLog.Press, EnbCaptainsLogWindow.NextId);
                    else Key(both, new ushort[] { 13, 9, 27 }[random.Next(3)]);
                    what += "number";
                    break;
                case 12:
                    both.Point(new(1, 1));
                    var hit = window.Hits.Single(h => h.Part == EnbOwnLog.Writing);
                    both.Point(new(hit.Bounds.X + 5, hit.Bounds.Y + 5));
                    int by = random.Next(2) == 0 ? 1 : -1;
                    both.Stage.Put((ushort)(by > 0 ? 0x101 : 0x102));
                    NextModernSocialTests.Pass(both.Stage);
                    what += "wheel";
                    break;
                default:
                    if (both.Page<EnbCaptainsLogWindow>().TextBC!.IsActive) Key(both, 27); // when nobody writes it closes the window
                    Same(both, what + "stops writing");
                    both.On(window, EnbOwnLog.Writing);
                    what += "goes on";
                    break;
            }
            Same(both, what);
        }
        // It writes between the letters again when it is opened anew, as in retail; the earlier client's stays as it was.
        if (both.Page<EnbCaptainsLogWindow>().TextBC!.Editor64->Insert1C == default)
        {
            both.On(window, EnbOwnLog.Writing);
            Key(both, 0x2D);
        }
        // Closed, and opened again: the page that was open last, as it was written.
        WithoutBlanks(both);
        int page = both.Page<EnbCaptainsLogWindow>().ShownC4;
        string text = TextOf(both);
        both.On(window, EnbOwnWindow.CloseButton);
        NextFixed.Is(!window.IsOpen && both.Panel.PageF8 is null);
        Open(both);
        Same(both, "again");
        Assert.Equal((page, text), (both.Page<EnbCaptainsLogWindow>().ShownC4, TextOf(both)));
    });

    /// <summary>Pages longer than the window, and lines longer than it is wide.</summary>
    [InstalledRetailTheory]
    [InlineData(1)]
    [InlineData(1.25)]
    public void LongPagesAreAsToday(double scale) => With(scale, both =>
    {
        Open(both);
        var window = both.Social.Log;
        void Turn(int id, string what)
        {
            both.On(window, EnbOwnLog.Press, id);
            Same(both, what);
        }

        void Click(double x, double y, string what)
        {
            var area = window.Hits.Single(h => h.Part == EnbOwnLog.Writing).Bounds;
            both.Point(new(1, 1));
            both.Click(both.Point(new(area.X + area.Width * x, area.Y + area.Height * y))!);
            Same(both, what);
        }

        void Keys(ushort key, int times, string what)
        {
            for (int i = 0; i < times; i++)
            {
                Key(both, key);
                Same(both, $"{what} {i}");
            }
        }

        Put(both, string.Join('\n', Enumerable.Range(0, 60).Select(static i => "a" + i)));
        Same(both, "sixty lines");
        Turn(EnbCaptainsLogWindow.NextId, "the next page");
        Put(both, string.Join('\n', Enumerable.Range(0, 50).Select(static i => "b" + i)));
        Turn(EnbCaptainsLogWindow.PreviousId, "back");
        Turn(EnbCaptainsLogWindow.NextId, "fifty lines behind sixty");
        Keys(0x21, 4, "a page up");
        Keys(0x26, 2, "a line up");
        Keys(0x22, 5, "a page down");
        Keys(0x28, 2, "a line down");
        Turn(EnbCaptainsLogWindow.NextId, "the third");
        string words = string.Concat(Enumerable.Repeat("wonderfully iiiii ore ", 12));
        Put(both, words.Trim() + "\n" + new string('W', 200) + "\n\nend");
        Same(both, "long lines");
        foreach (double y in new[] { .04, .1, .16, .22, .28, .5, .97 })
            foreach (double x in new[] { .003, .3, .955 }) Click(x, y, $"a click at {x} {y}");
        Click(.955, .04, "behind the first line");
        Keys(0x28, 9, "down");
        Keys(0x26, 9, "up");
        // The bar.
        Turn(EnbCaptainsLogWindow.PreviousId, "the second again");
        var thumb = window.Hits.Single(h => h.Part == EnbOwnWindow.ScrollThumb).Bounds;
        both.Point(thumb.Center);
        both.Stage.Put(1);
        both.Stage.Point(new(thumb.Center.X, thumb.Center.Y - 100));
        NextModernSocialTests.Pass(both.Stage);
        both.Stage.Put(1, 0x1000);
        both.Point(new(1, 1));
        Same(both, "the bar");
        Assert.InRange(window.Bars.Single().First, 1, 33);
        // The wheel, by three lines each time; what is typed brings the cursor into sight again.
        void Wheel(int by, string what)
        {
            var area = window.Hits.Single(h => h.Part == EnbOwnLog.Writing).Bounds;
            both.Point(new(1, 1));
            both.Point(new(area.X + 20, area.Y + 20));
            both.Stage.Put((ushort)(by > 0 ? 0x101 : 0x102));
            NextModernSocialTests.Pass(both.Stage);
            Same(both, what);
        }

        for (int i = 0; i < 9; i++) Wheel(i < 5 ? 1 : -1, "wheel " + i);

        both.On(window, EnbOwnLog.Writing);
        both.Stage.Put(0x101);
        Type(both, "x");
        Same(both, "typed behind the wheel");
        // Away from the cursor, which stands at the end.
        Put(both, string.Join('\n', Enumerable.Range(0, 50).Select(static i => "c" + i)));
        Same(both, "at the end");
        for (int i = 0; i < 4; i++) Wheel(1, "away " + i);
        // A press beside the text ends the writing.
        both.On(window, EnbOwnLog.Writing);
        Same(both, "writes");
        both.Point(new(window.Bounds.X + 4, window.Bounds.Y + 4));
        both.Click("mlog/frame");
        Same(both, "beside it");
        Assert.False(both.Page<EnbCaptainsLogWindow>().TextBC!.IsActive);
        both.On(window, EnbOwnLog.Writing);
        // As many letters as there is room for.
        Put(both, new string('x', 1024));
        Same(both, "full");
        Type(both, "y");
        Same(both, "no more");
    });

    /// <summary>A click in the text finds its line and its letter, also when Edit mode has moved the window and made it larger.</summary>
    [InstalledRetailFact]
    public void AClickFindsItsLetterWhereverTheWindowIsPut() => With(1, both =>
    {
        Open(both);
        Put(both, string.Join('\n', Enumerable.Range(10, 12).Select(static i => "the line with the number " + i)));
        var desk = both.Stage.Desk;
        var area = both.Social.Log.Hits.Single(static h => h.Part == EnbOwnLog.Writing).Bounds;
        int Clicked(EnbUiPoint at)
        {
            both.Stage.Point(at);
            NextModernSocialTests.Pass(both.Stage);
            both.Stage.Put(1);
            both.Stage.Put(1, 0x1000);
            NextModernSocialTests.Pass(both.Stage);
            var editor = both.Page<EnbCaptainsLogWindow>().TextBC!.Editor64;
            return (int)(editor->Cursor18 - editor->Text00);
        }

        EnbUiPoint[] places = [new(area.X + 60, area.Y + 15), new(area.X + 110, area.Y + 90), new(area.X + 40, area.Y + 150)];
        int[] letters = [.. places.Select(Clicked)];
        Assert.Equal(3, letters.Distinct().Count());
        EnbUiPlacement place = new(-.2, .05, 1.3);
        NextModernSame.Put(desk, Path.Combine(_folder, "layouts"), EnbUiGroup.ModernLog, place);
        NextModernSocialTests.Pass(both.Stage);
        Assert.Equal(letters, places.Select(p => Clicked(place.Apply(p, desk.Size))));
    });

    [InstalledRetailFact]
    public void AQuietLogMakesNothing() => With(1, both =>
    {
        both.Panel.Choose("Captain's Log"u8);
        NextModernSocialTests.Pass(both.Stage);
        foreach (string word in s_words) foreach (char c in word) both.Stage.Put(char.ToUpperInvariant(c));
        for (int i = 0; i < 40; i++) EnbOwnInterface.Draw(null!);
        EnbAllocations.None(300, () => { both.Social.Follow(); EnbOwnInterface.Draw(null!); });
        NextModernChatTests.NoFault();
        // Escape ends the writing first, and then it closes the window.
        both.Stage.Put(0x1B);
        Assert.True(both.Social.Log.IsOpen && !both.Page<EnbCaptainsLogWindow>().TextBC!.IsActive);
        both.Stage.Put(0x1B);
        NextModernSocialTests.Pass(both.Stage);
        Assert.True(!both.Social.Log.IsOpen && both.Panel.PageF8 is null);
    });

    [InstalledRetailFact]
    public void ANewPageEndsAPress() => With(1, static both => NextModernSocialTests.HeldThroughANewPage(both, "Captain's Log", both.Social.Log));

    /// <summary>The labels of a file of the client's: by StringID or by the bone, whatever their letters; the first one at a bone.</summary>
    [InstalledRetailFact]
    public void ALabelIsFoundWhateverItsLetters() => With(1, _ =>
    {
        File.WriteAllText(Path.Combine(Here, "fa_words.ini"), "[ONE]\nStringID=Its_Name\nAttach=Bone_A\nString0=first\n[TWO]\nAttach=BONE_A\nString0=second\n[THREE]\nAttach=Bone_B\n");
        Assert.Equal(("first", "first"), (EnbOwnWords.Label("fa_words.ini", "ITS_name", "none"), EnbOwnWords.Attached("fa_words.ini", "bone_a", "none")));
        Assert.Equal(("none", "none", "none"), (EnbOwnWords.Label("fa_words.ini", "Bone_A", "none"), EnbOwnWords.Attached("fa_words.ini", "Bone_B", "none"), EnbOwnWords.Attached("fa_words.ini", "Its_Name", "none")));
    });

    // ---- pages of the browser among the windows

    /// <summary>The credits stood in a pane that did not move and lay under the other windows. In the Modern UI they have a window like the others: it moves with its page, is covered where another lies over it, and comes to the front when the page is pressed. The same for the wiki.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void APageLiesAmongTheWindows(double scale) => With(scale, both =>
    {
        using var elsewhere = EnbTestOwnPlaces.At(Path.Combine(Path.GetTempPath(), "enbnext-wiki"));
        var before = IEnbBrowserLinks.Instance;
        var browser = new EnbBrowserLinksTests.Browser { Scale = scale };
        // As Next's host has them: it says where the pointer is, and the windows leave the mouse of the game alone.
        IEnbBrowserLinks.Instance = new EnbBrowserLinks(browser.Host, EnbNext.Assets.EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath) { Over = static () => false };
        var desk = both.Stage.Desk;
        void Pass(int times)
        {
            for (int i = 0; i < times; i++)
            {
                desk.Step();
                NextModernSocialTests.Pass(both.Stage);
            }
        }

        static bool Meet(EnbUiRect a, EnbUiRect b) => a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;
        EnbOwnWiki? wiki = null;
        try
        {
            both.Panel.Choose("Credits"u8);
            Pass(12);
            var web = both.Social.Web;
            Assert.True(web.IsOpen && EnbOwnInterface.Replaces(web.Page!.Key));
            // Retail's window behind it is not seen: nothing of it is drawn, and none of its gadgets has the mouse.
            var theirs = web.Page!;
            Assert.True(theirs.View48!.GetSortList()!.IsLeftOut(theirs.Model84!));
            Assert.True(theirs.ExitA0!.Group08 == theirs.Key && EnbOwnInterface.Replaces(theirs.ExitA0.Group08));
            var page = browser.Last;
            page.Loads();
            Assert.True(page.IsVisible && page.Bounds.X > web.Bounds.X && page.Bounds.Right < web.Bounds.Right && page.Bounds.Y > web.Bounds.Y && page.Bounds.Bottom < web.Bounds.Bottom && page.Bounds.Width > 200, $"{page.Bounds} in {web.Bounds}");

            // Moved by its title, the page goes along.
            var (window, its) = (web.Bounds, page.Bounds);
            both.Stage.Point(new(window.X + 5, window.Y + 5));
            Pass(1);
            both.Stage.Put(1);
            both.Stage.Point(new(window.X - 15, window.Y + 25));
            Pass(1);
            both.Stage.Put(1, 0x1000);
            Pass(2);
            Assert.NotEqual(window, web.Bounds);
            Assert.InRange(page.Bounds.X - its.X, web.Bounds.X - window.X - 1, web.Bounds.X - window.X + 1);
            Assert.InRange(page.Bounds.Y - its.Y, web.Bounds.Y - window.Y - 1, web.Bounds.Y - window.Y + 1);

            // Another window comes over it.
            EnbBrowserLinksTests.Page? other = null;
            wiki = new EnbOwnWiki(desk) { Browser = (address, profile, query) => other = new(address, profile, query) };
            both.Stage.Point(new(1, 1));
            Assert.True(wiki.OpenHome());
            Pass(2);
            Assert.True(Meet(wiki.Bounds, page.Bounds));
            var over = Assert.Single(page.Covered);
            foreach (var (a, b) in new[] { (over.X, wiki.Bounds.X), (over.Y, wiki.Bounds.Y), (over.Width, wiki.Bounds.Width), (over.Height, wiki.Bounds.Height) }) Assert.Equal(b, a, 6);
            Assert.Empty(other!.Covered);
            for (int i = 0; i < 40; i++) Pass(1);
            EnbAllocations.None(300, static () => EnbOwnInterface.Draw(null!));

            // Pressed, its window comes to the front, and the wiki's page is covered.
            page.Pressed = true;
            Pass(3);
            Assert.Empty(page.Covered);
            Assert.Equal(web.Bounds, Assert.Single(other.Covered));
            other.Pressed = true;
            Pass(3);
            Assert.Empty(other.Covered);
            Assert.Single(page.Covered);
            wiki.Close();
            Pass(2);
            Assert.Empty(page.Covered);

            // Closed with Escape in the page, and with its own cross.
            page.Escape();
            Pass(2);
            Assert.True(!web.IsOpen && both.Panel.PageF8 is null);
            both.Panel.Choose("Credits"u8);
            Pass(12);
            Assert.True(web.IsOpen);
            web.Close();
            Pass(2);
            Assert.True(!web.IsOpen && both.Panel.PageF8 is null && browser.Last.Gone);
        }
        finally
        {
            wiki?.Close();
            both.Panel.ClosePage();
            IEnbBrowserLinks.Instance = before;
        }
    });

    // ---- the wiki

    private sealed class Browser(Uri address, string profile) : IEnbInventoryBrowser
    {
        public readonly Uri Address = address;
        public readonly string Profile = profile;
        public readonly List<string> Scripts = [];
        public readonly List<Uri> Went = [];
        public Uri Shown => Went.Count > 0 ? Went[^1] : Address;
        public bool Gone, Counts;
        public int Backs;
        public void Go(Uri address) => Went.Add(address);
        public bool CountsSteps { set => Counts = value; }
        public int Step { get; set; }
        public void Back() => Backs++;
        public bool IsVisible { get; set; } = true;
        public EnbUiRect Bounds { get; set; }
        public event Action<string>? Failed;
        public event Action? PageLoaded, CloseRequested;
        public event Action<Uri>? Requested;
        public void Script(string code) => Scripts.Add(code);
        public string Begins { get; set; } = "";
        public void Dispose() => Gone = true;
        public void Load() => PageLoaded?.Invoke();
        public void Fail() => Failed?.Invoke("x");
        public void Ask(string address) => Requested?.Invoke(new(address));
        public void AskClose() => CloseRequested?.Invoke();
    }

    /// <summary>The address of an item has its whole name: + for a space, and what means something in an address as its number, so that nothing of the name is lost or read as something else.</summary>
    [Theory]
    [InlineData("Most Adorable Class 3 Shield", "Most+Adorable+Class+3+Shield")]
    [InlineData("Amah's Data Fifth Fragment", "Amah%27s+Data+Fifth+Fragment")]
    [InlineData("Ra'zor \"X\"", "Ra%27zor+%22X%22")]
    [InlineData("A&B #2/3 50% +1", "A%26B+%232%2F3+50%25+%2B1")]
    [InlineData(" Two  spaces ", "+Two++spaces+")]
    [InlineData("Caf\u00E9 (sic) [x]?=;:,", "Caf%C3%A9+%28sic%29+%5Bx%5D%3F%3D%3B%3A%2C")]
    public void TheAddressOfAnItemHasItsWholeName(string name, string written)
    {
        string address = EnbOwnDatabase.PageOf(name).AbsoluteUri;
        Assert.Equal("https://www.net-7.org/#item/" + written, address);
        Assert.Equal(name, Uri.UnescapeDataString(address[(address.IndexOf("#item/", StringComparison.Ordinal) + 6)..].Replace('+', ' ')));
    }

    /// <summary>The database stands in a window as the wiki does, with the store of all pages. Another item goes into the same page, and the arrow leads back to the one before, with its name.</summary>
    [InstalledRetailFact]
    public void TheDatabaseHasAWindow() => With(1, both =>
    {
        using var elsewhere = EnbTestOwnPlaces.At(Path.Combine(Path.GetTempPath(), "enbnext-wiki"));
        List<Browser> here = [];
        var site = new EnbOwnDatabase(both.Stage.Desk) { Browser = (address, profile, _) => { here.Add(new(address, profile)); return here[^1]; } };
        void Same(string what)
        {
            NextModernSocialTests.Pass(both.Stage);
            NextFixed.Window(what, site);
            NextFixed.Is(here[^1].Shown.AbsoluteUri, here[^1].IsVisible, here[^1].Bounds);
        }

        both.Stage.Point(new(1, 1));
        Assert.True(site.OpenHome());
        Assert.EndsWith(Path.Combine("Browser", "Pages"), here[0].Profile);
        Assert.True(here[0].Counts);
        Same("loading");
        here[0].Load();
        Same("the items");
        Assert.True(here[0].IsVisible);
        Assert.False(site.OpenItem("  "));
        Assert.True(site.OpenItem("Most Adorable Class 3 Shield"));
        var only = Assert.Single(here);
        only.Ask("https://enbnext.invalid/route?sector=5&name=Earth+Station"); // no page of it has such a button
        Same("an item");
        Assert.True(only.IsVisible); // the page stays, and only what is behind the # is another one

        // Nothing is before the first page: the arrow is dim and does nothing.
        void Press()
        {
            both.Stage.Point(site.Hits.Single(static h => h.Part == EnbOwnSite.Before).Bounds.Center);
            both.Stage.Put(1);
            both.Stage.Put(1, 0x1000);
            both.Stage.Point(new(1, 1));
            NextModernSocialTests.Pass(both.Stage);
        }

        Press();
        Assert.Equal(0, only.Backs);
        only.Step = 1;
        NextModernSocialTests.Pass(both.Stage);
        Assert.True(site.OpenItem("Red Dye #5"));
        only.Step = 2;
        Same("another item");
        only.Step = 3; // the player goes on in the page: what it is about is not known
        NextModernSocialTests.Pass(both.Stage);
        Same("another page by himself");
        only.Step = 2;
        NextModernSocialTests.Pass(both.Stage);
        Same("back at another item");
        Press();
        Assert.Equal(1, only.Backs);
        only.Step = 1;
        NextModernSocialTests.Pass(both.Stage);
        Same("back at the item before");
        only.Step = 0;
        NextModernSocialTests.Pass(both.Stage);
        Same("back at the items");
        Press();
        Assert.Equal(1, only.Backs);
        Assert.Empty(only.Scripts);
        only.Fail();
        Same("fails");
        // One that failed is left, and the next has a browser of its own.
        Assert.True(site.OpenItem("Red Dye #5"));
        Assert.True(only.Gone && here.Count == 2);
        here[1].AskClose();
        Assert.True(here[1].Gone && !site.IsOpen);
        site.Browser = null;
        Assert.True(site.OpenHome());
        NextModernSocialTests.Pass(both.Stage);
        NextFixed.Window("no browser", site);
        site.Close();
    });

    /// <summary>Made small, the window is a tab with the name of its page: the very same page comes back with a click, and stays when the sector ends. The tab is dragged to a place of its own, and has the background of the window.</summary>
    [InstalledRetailFact]
    public void TheWikiIsMadeSmall() => With(1, both =>
    {
        using var elsewhere = EnbTestOwnPlaces.At(Path.Combine(Path.GetTempPath(), "enbnext-wiki"));
        var desk = both.Stage.Desk;
        var places = new NextModernMapTests.Places();
        desk.Places = places;
        List<Browser> here = [];
        var wiki = new EnbOwnWiki(desk) { Browser = (address, profile, _) => { here.Add(new(address, profile)); return here[^1]; } };
        void Frame() => NextModernSocialTests.Pass(both.Stage);
        void Click(EnbUiPoint at, ushort button = 1)
        {
            both.Stage.Point(at);
            both.Stage.Put(button);
            both.Stage.Put(button, 0x1000);
            both.Stage.Point(new(1, desk.Size.Height - 2));
            Frame();
        }

        Assert.True(wiki.OpenPage("Ore"));
        here[0].Load();
        Frame();
        var whole = wiki.Bounds;
        var page = here[0].Bounds;
        Assert.True(here[0].IsVisible);
        Assert.Contains(wiki.Hits, static h => h.Part == EnbOwnWindow.Gear);
        Click(wiki.Hits.Single(static h => h.Part == EnbOwnSite.Smaller).Bounds.Center);
        Assert.True(wiki is { IsOpen: true, IsSmall: true } && here[0] is { IsVisible: false, Gone: false });
        var tab = wiki.Bounds;
        Assert.Equal(EnbModernMeasures.GutterDesign * desk.Size.Height / 480, tab.Y, 1.0);
        Assert.True(tab.Height < 40 && tab.Width < 120 && Math.Abs(tab.Center.X - desk.Size.Width / 2) < 2, tab.ToString());
        NextFixed.Window("small", wiki);

        // Dragged, which is no click; the window has its own place.
        both.Stage.Point(tab.Center);
        both.Stage.Put(1);
        both.Stage.Point(new(tab.Center.X - 200, tab.Center.Y + 60));
        Frame();
        both.Stage.Put(1, 0x1000);
        Frame();
        Assert.True(wiki.IsSmall);
        Assert.Equal((tab.X - 200, tab.Y + 60), (wiki.Bounds.X, wiki.Bounds.Y));
        Assert.Equal(["WikiTab"], places.At.Keys);

        // Another sector; the page is not seen over the loading map either.
        EnbOwnInterface.Draw(new EnbInitializationView());
        Frame();
        Assert.True(wiki is { IsOpen: true, IsSmall: true });
        Click(wiki.Bounds.Center);
        Assert.Equal((whole, page), (wiki.Bounds, here[0].Bounds));
        Assert.True(!wiki.IsSmall && here[0] is { IsVisible: true, Gone: false } && here[0].Went.Count == 0);
        EnbOwnInterface.Draw(new EnbInitializationView());
        Assert.True(wiki.IsOpen && !here[0].IsVisible);
        Frame();
        Assert.True(here[0].IsVisible);

        // One background for both, and the one for all windows reaches it. The page goes with it, and so does each that follows; at 100 per cent nothing is done to one.
        Assert.Equal(("", 0), (here[0].Begins, here[0].Scripts.Count));
        desk.Grounds.SetAll(.5);
        Frame();
        Frame();
        Assert.Equal([EnbPageGround.Of(.5)], here[0].Scripts);
        Assert.Equal(EnbPageGround.Of(.5), here[0].Begins);
        desk.Grounds.SetAll(1);
        Frame();
        Assert.Equal((EnbPageGround.Of(1), ""), (here[0].Scripts[^1], here[0].Begins));
        desk.Grounds.SetAll(.5);
        Frame();
        Assert.EndsWith("enbGround(0.5);", here[0].Scripts[^1]);
        wiki.Resize();
        Frame();
        Assert.Equal(.5f, wiki.Elements.OfType<EnbInterfaceTextElement>().First().Opacity);

        // Another page brings the window back, in the same browser.
        Assert.True(wiki.OpenPage("Gas"));
        Frame();
        Assert.True(!wiki.IsSmall && here.Count == 1 && here[0].Went.Count == 1);
        here[0].Load();
        wiki.Resize();
        Frame();
        for (int i = 0; i < 40; i++) EnbOwnInterface.Draw(null!);
        EnbAllocations.None(300, static () => EnbOwnInterface.Draw(null!));
        Click(wiki.Bounds.Center, 2);
        Assert.True(wiki.IsSmall && desk.Menu.IsOpen);
        wiki.Resize(); // its key
        Assert.False(wiki.IsSmall || desk.Menu.IsOpen);
        wiki.Resize();
        Frame();
        Click(wiki.Bounds.Center, 2);
        Assert.True(wiki.IsSmall && desk.Menu.IsOpen);
        Click(desk.Menu.Entries.Single(static e => e.Label == "Close").Bounds.Center);
        Assert.True(!wiki.IsOpen && here[0].Gone);
        Assert.True(wiki.OpenHome());
        Assert.Equal((EnbPageGround.Of(.5), 0), (here[1].Begins, here[1].Scripts.Count)); // before it is seen
        // Chosen while it loads, when it has begun with the value before.
        desk.Grounds.SetAll(.7);
        Frame();
        Frame();
        Assert.Empty(here[1].Scripts);
        here[1].Load();
        Assert.Equal(EnbPageGround.Of(.7), here[1].Scripts[0]);
        Assert.False(wiki.IsSmall);
        wiki.Close();
    });

    [InstalledRetailTheory]
    [InlineData(1)]
    [InlineData(1.25)]
    public void TheWikiIsAsToday(double scale) => With(scale, both =>
    {
        using var elsewhere = EnbTestOwnPlaces.At(Path.Combine(Path.GetTempPath(), "enbnext-wiki")); // the pages of the browser have a folder there
        List<Browser> here = [];
        var wiki = new EnbOwnWiki(both.Stage.Desk) { Places = static () => [("Earth Station", 5u)], Route = static (sector, _) => sector == 5 };
        wiki.Browser = (address, profile, _) => { here.Add(new(address, profile)); return here[^1]; };
        void Same(string what)
        {
            NextModernSocialTests.Pass(both.Stage);
            NextFixed.Is((what, wiki.Bounds));
            var own = wiki.Elements.OfType<EnbInterfaceTextElement>().ToList();
            NextFixed.Is((what, own.Count));
            for (int i = 0; i < own.Count; i++)
                NextFixed.Is(own[i].Bounds, own[i].Opacity, own[i].Texture.Pixels);
            NextFixed.Is(here[^1].Shown.AbsoluteUri, here[^1].IsVisible, here[^1].Gone, here[^1].Bounds, here[^1].Scripts);
            Assert.NotEmpty(here[^1].Profile);
        }

        both.Stage.Point(new(1, 1));
        NextFixed.Is(wiki.OpenHome());
        Assert.False(here[0].IsVisible); // before there is anything to be seen
        Same("home");
        here[0].Load();
        Same("loaded");
        Assert.True(here[0].IsVisible && here[0].Scripts.Count == 1);
        NextFixed.Is(wiki.OpenPage("  "));
        NextFixed.Is(wiki.OpenPage("Slowing the [Chavez]"));
        var only = Assert.Single(here);
        Assert.False(only.Gone);
        Same("the way to a page");
        Assert.False(only.IsVisible); // another page of it is not seen before it is there
        only.Load();
        only.Step = 1;
        NextModernSocialTests.Pass(both.Stage);
        Same("a page");
        foreach (string asks in new[] { "https://enbnext.invalid/route?sector=5&name=Earth+Station", "https://enbnext.invalid/route?sector=6&name=Nowhere", "https://enbnext.invalid/route?sector=x", "https://enbnext.invalid/other?sector=5" })
        {
            only.Ask(asks);
            Same(asks);
        }
        both.Stage.Point(wiki.Hits.Single(h => h.Part == EnbOwnWiki.Search).Bounds.Center);
        Same("over the button");
        both.Stage.Put(1);
        both.Stage.Put(1, 0x1000);
        both.Stage.Point(new(1, 1));
        Assert.Equal(2, only.Went.Count);
        Same("searches");
        only.Fail();
        Same("fails");
        // Its corner makes it larger, and it stands there the next time.
        var corner = wiki.Hits.Single(h => h.Part == EnbOwnWindow.Grip).Bounds.Center;
        both.Stage.Point(corner);
        both.Stage.Put(1);
        both.Stage.Point(new(corner.X + 100, corner.Y - 80));
        NextModernSocialTests.Pass(both.Stage);
        both.Stage.Put(1, 0x1000);
        both.Stage.Point(new(1, 1));
        NextModernSocialTests.Pass(both.Stage);
        double unit = both.Stage.Desk.Unit;
        Same("larger");
        for (int i = 0; i < 40; i++) EnbOwnInterface.Draw(null!);
        EnbAllocations.None(300, static () => EnbOwnInterface.Draw(null!));
        Assert.True(wiki.OpenHome());
        Assert.True(only.Gone && here.Count == 2);
        only.Load(); // one that is gone still speaks
        NextModernSocialTests.Pass(both.Stage);
        Assert.False(here[1].IsVisible);
        here[1].AskClose();
        Assert.True(here[1].Gone && !wiki.IsOpen);
        // No browser: the window says so.
        wiki.Browser = null;
        NextFixed.Is(wiki.OpenPage("Ore"));
        NextModernSocialTests.Pass(both.Stage);
        NextFixed.Is(wiki.Elements.OfType<EnbInterfaceTextElement>().Count());
        wiki.Close();
    });
}
