using System.Reflection;
using System.Text;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>Whatever the client asks, in one window of the Modern UI over the real question of the client (<see cref="EnbQuestionWindow"/>) with the installed dialogbox.ini; the one about something that is thrown away beside the earlier client's
/// (EnbInventoryUi.ModernQuestions).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed class NextModernQuestionTests : IDisposable
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly NextModernInventoryTests _globals = new(); // the font, the host of the keys, the faults, the sounds

    public void Dispose()
    {
        _globals.Dispose();
    }

    private sealed class Both : IDisposable
    {
        public readonly NextModernInventoryTests.Pair Pair;
        public readonly EnbQuestionWindow Theirs;
        public readonly EnbOwnQuestion Question;
        public readonly EnbIniClass Ini = new();
        private readonly IEnbBrowserLinks? _browser = IEnbBrowserLinks.Instance;
        public bool Leads;

        public Both(NextModernInventoryTests.Pair pair)
        {
            Pair = pair;
            IEnbBrowserLinks.Instance = null;
            Theirs = Assert.IsType<EnbQuestionWindow>(pair.View.Object34);
            pair.World.Question34 = Theirs;
            typeof(EnbInventoryTransaction).GetField("_question0C", Own)!.SetValue(pair.Windows.Cargo9C!.TransactionC4, Theirs);
            Question = new(pair.Desk, () => Theirs, () => Leads);
            pair.Desk.Followers.Add(Question);
            Assert.True(Ini.LoadFile(EnbGameFiles.Factory!, "dialogbox.ini"));
        }

        public void Dispose()
        {
            Theirs.Close();
            Question.Leave();
            Pair.Desk.Followers.Remove(Question);
            Ini.Dispose();
            IEnbBrowserLinks.Instance = _browser;
        }

        public string? Entry(string section, string entry) => Ini.FindEntry(Encoding.Latin1.GetBytes(section), Encoding.Latin1.GetBytes(entry)) is { } found ? Encoding.Latin1.GetString(found.Value) : null;

        public void Frames(int count = 3)
        {
            for (int i = 0; i < count; i++)
            {
                Pair.Frame();
                Theirs.Update();
            }
        }

        public void Ask(string name, string? text = null, int width = 0x140, bool closes = false)
        {
            Theirs.Ask(Encoding.Latin1.GetBytes(name), false, text is null ? default : Encoding.Latin1.GetBytes(text), text is null ? 0 : width, closes, false);
            Frames();
        }

        public int Take() => Theirs.TakeAnswer(default);
        public int Texts => Question.Elements.OfType<EnbInterfaceTextElement>().Count();
        public EnbUiRect Of(int answer) => Question.Hits.Single(h => (h.Part, h.Index) == (EnbOwnQuestion.Answer, answer)).Bounds;

        public void Click(int answer)
        {
            Pair.Point(Of(answer).Center);
            Assert.Equal((EnbOwnQuestion.Answer, answer), Question.Hover);
            Assert.True(Pair.Put(1) && Pair.Put(1, 0x1000));
        }
    }

    private static void With(Action<Both> body, double scale = 1) => EnbSlotWindowTests.With((rig, world, view) =>
    {
        using var pair = new NextModernInventoryTests.Pair(rig, world, view, scale);
        rig.Said.Clear();
        using (var both = new Both(pair)) body(both);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1)]
    [InlineData(1.25)]
    public void WhetherToThrowItAwayIsAskedAsToday(double scale) => With(both =>
    {
        var pair = both.Pair;
        pair.Open();
        pair.Put(0, 70, 1);
        pair.Put(1, 73, 1);
        both.Frames();
        int compared = 0;
        foreach (var (slot, yes) in new[] { (0, false), (1, true) })
        {
            // Out of the hold, to where no window is, in both.
            pair.PointAt(pair.Here, EnbOwnItemWindow.ItemSlot, slot);
            pair.Press(1);
            pair.Point(new(6, 6));
            pair.Release();
            both.Frames();
            Assert.True(both.Theirs.Open7C && both.Question.IsOpen && EnbOwnInterface.Replaces(both.Theirs.Key));
            foreach (var at in new EnbUiPoint[] { new(1, 1), both.Of(0).Center, both.Of(1).Center })
            {
                pair.Point(at);
                compared += NextModernSame.Compare(pair.Desk, [both.Question], $"slot {slot}, mouse at {at}");
            }
            pair.World.SentMoves.Clear();
            both.Click(yes ? 1 : 0);
            both.Frames();
            Assert.False(both.Theirs.Open7C || both.Question.IsOpen);
            Assert.Equal(yes ? [(1, slot, 0xB)] : [], pair.World.SentMoves.Select(static m => (m.From, m.FromSlot, m.To)));
        }

        Assert.True(compared > 30, compared.ToString());
    }, scale);

    /// <summary>Each section of the installed file: what it says, its answers by the mouse and by their keys.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EveryQuestionOfTheClientStandsThere() => With(both =>
    {
        int asked = 0, keys = 0, elsewhere = 0;
        List<string> names = [];
        for (var node = both.Ini.FirstSection; node is { } section; node = section.Next) names.Add(Encoding.Latin1.GetString(section.Name));
        foreach (string name in names.Where(static n => !n.Equals("HTML", StringComparison.OrdinalIgnoreCase)))
        {
            int options = Enumerable.Range(0, 5).TakeWhile(i => both.Entry(name, "Option" + i) is not null).Count();
            both.Ask(name);
            if (name == "BUY_CONFIRMATION" || name.StartsWith("GUILD_", StringComparison.Ordinal))
            {
                // The vendor's window has that one, and EnbOwnGuildQuestion those.
                elsewhere++;
                Assert.True(both.Theirs.Open7C && !both.Question.IsOpen);
                both.Theirs.Close();
                continue;
            }

            Assert.True(both.Theirs.Open7C && both.Question.IsOpen && EnbOwnInterface.Replaces(both.Theirs.Key), name);
            string[] headers = [.. Enumerable.Range(0, 16).Select(i => both.Entry(name, "Header" + i)?.Trim()).Where(static h => h is { Length: > 0 })!];
            Assert.Equal(string.Join(' ', headers), both.Question.Asks.Replace('\n', ' '));
            Assert.Equal(options, both.Question.Hits.Count(static h => h.Part == EnbOwnQuestion.Answer));
            Assert.True(both.Question.Bounds is { X: >= 0, Y: >= 0 } b && b.Right <= both.Pair.Desk.Size.Width && b.Bottom <= both.Pair.Desk.Size.Height, name);
            for (int i = 0; i < options; i++)
            {
                both.Click(i);
                Assert.True(i + 1 == both.Take(), $"{name}, answer {i}");
                var key = EnbControlKeysManager.ReadKey(both.Ini, Encoding.Latin1.GetBytes(name), Encoding.Latin1.GetBytes("Key" + i));
                if (key.Key == 0) continue;
                Assert.True(both.Pair.Put(key.Key, key.Key is 0x1B or 0xD ? key.Flags : (ushort)0x400), $"{name}, key {key.Key:X}");
                Assert.True(i + 1 == both.Take(), $"{name}, key {key.Key:X}");
                keys++;
            }

            // Another key is not an answer.
            both.Pair.Put('Q');
            Assert.Equal(0, both.Take());
            asked++;
            both.Theirs.Close();
            both.Frames();
            Assert.False(both.Question.IsOpen);
        }

        Assert.True(asked > 20 && keys > 20 && elsewhere > 2, $"{asked} {keys} {elsewhere}");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheServerSaysOnAPageIsReadWithoutTheBrowser() => With(both =>
    {
        Assert.Equal("Hello,\nyou & me.\nBye", EnbOwnQuestion.WordsOfPage("<b>Hello</b>,<BR>\r\nyou &amp; me.<p align=\"left\">Bye</p>"));
        both.Ask("HTML", "The <b>servers</b> go down<br>at 10:00.");
        both.Frames(10); // the client's own window would have closed without a browser
        Assert.True(both.Theirs.Open7C && both.Question.IsOpen);
        Assert.Equal(0, both.Take()); // and would have answered
        Assert.Equal("The servers go down\nat 10:00.", both.Question.Asks);
        int few = both.Texts;
        double narrow = both.Question.Bounds.Width;
        both.Click(0);
        Assert.Equal(1, both.Take());
        both.Theirs.Close();
        // Much of it: wider, and never beyond the screen.
        both.Ask("HTML", string.Join(' ', Enumerable.Repeat("words", 500)));
        Assert.True(both.Texts > few + 10 && both.Question.Bounds.Width > narrow && both.Question.Bounds.Y >= 0 && both.Question.Bounds.Bottom <= both.Pair.Desk.Size.Height, $"{both.Texts} {both.Question.Bounds}");
        both.Theirs.Close();
        both.Ask("YES_NO", "Do it?");
        Assert.Equal("Do it?", both.Question.Asks); // and not the page before it
        both.Theirs.Close();
    });

    private sealed class Browser : IEnbBrowserLinks
    {
        public readonly List<string> Did = [];
        public bool Active, Fails, Left;
        public (int X, int Y, int Width, int Height) At;
        public string Shown = "";
        public bool Open34 => Active;
        public void Open(int number, in EnbAABoxClass box, ReadOnlySpan<byte> page)
        {
            Did.Add("open " + number);
            (Active, Shown) = (true, Encoding.Latin1.GetString(page));
        }

        public void Close(int number)
        {
            if (Active) Did.Add("close " + number);
            Active = false;
        }

        public bool IsActive(int number) => Active;
        public bool Keep(int number, out bool failed) => !(failed = Fails) && !Left;
        public void Put(int number, int x, int y, int width, int height) => At = (x, y, width, height);
        public void Show(ReadOnlySpan<byte> page, bool always) { }
        public void SetCharacter(long id) { }
    }

    /// <summary>With a browser the page itself stands in the window, above its answer; one that cannot be opened is there in words, and Escape in it is the answer, as in the client's own window.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatTheServerSaysOnAPageIsThePage() => With(both =>
    {
        var browser = new Browser();
        IEnbBrowserLinks.Instance = browser;
        both.Ask("HTML", "The <b>servers</b> go down<br>at 10:00.");
        both.Frames(10);
        Assert.Equal(["open 7"], browser.Did);
        Assert.Contains("The <b>servers</b> go down", browser.Shown);
        double scale = both.Pair.Desk.Scale;
        var window = both.Question.Bounds;
        Assert.True(browser.At.Width > window.Width * scale * .8 && browser.At.X > window.X * scale && browser.At.Y > window.Y * scale && browser.At.Y + browser.At.Height < both.Of(0).Y * scale, $"{browser.At} {window} {both.Of(0)}");
        int answer = both.Texts;
        both.Click(0);
        Assert.Equal(1, both.Take());
        both.Theirs.Close();
        both.Frames();
        Assert.Equal((false, "open 7,close 7"), (both.Question.IsOpen, string.Join(',', browser.Did)));

        browser.Fails = true;
        both.Ask("HTML", "The <b>servers</b> go down<br>at 10:00.");
        both.Frames(10);
        Assert.True(both.Theirs.Open7C && both.Question.IsOpen && !browser.Active);
        Assert.Equal(0, both.Take());
        Assert.Equal(answer + 1, both.Texts); // its two lines in place of what lies behind the page
        both.Theirs.Close();

        browser.Fails = false;
        both.Ask("HTML", "once more");
        both.Frames(10);
        Assert.True(browser.Active);
        browser.Left = true;
        both.Frames(1);
        Assert.Equal(1, both.Take());
        both.Theirs.Close();
    });

    /// <summary>The mouse goes down on an answer and up when another question stands there; and what is pressed beside the window reaches nothing behind it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnAnswerIsForItsOwnQuestionAlone() => With(both =>
    {
        var pair = both.Pair;
        pair.Open();
        pair.Put(0, 70, 1);
        both.Ask("GROUP_INVITE", "Dax");
        pair.Point(both.Of(0).Center);
        Assert.True(pair.Put(1));
        both.Theirs.Close();
        both.Theirs.Ask("GROUP_INVITE\0"u8, false, "Bob\0"u8, 0x140, false, false);
        Assert.True(pair.Put(1, 0x1000));
        both.Frames();
        Assert.Equal((0, true), (both.Take(), both.Theirs.Open7C));
        Assert.Equal("Bob", both.Question.Asks);
        // One that waited comes when the first one is answered.
        both.Theirs.Ask("YES_NO\0"u8, false, "And this?\0"u8, 0x140, true, false);
        both.Click(1);
        Assert.Equal(2, both.Take());
        both.Theirs.Close();
        both.Frames();
        Assert.Equal("And this?", both.Question.Asks);
        // Beside it, on the hold.
        var slot = pair.Here.Hits.First(static h => h.Part == EnbOwnItemWindow.ItemSlot).Bounds.Center;
        pair.Point(slot);
        Assert.Equal(EnbOwnWindow.Nothing, pair.Here.Hover.Part);
        Assert.True(pair.Put(1) && pair.Put(1, 0x1000) && both.Theirs.Open7C && pair.Here.IsOpen);
        both.Click(0);
        both.Frames();
        Assert.False(both.Theirs.Open7C || both.Question.IsOpen); // that one closes with its answer
        // Its name: who leads a group ends it.
        foreach (bool leads in new[] { false, true })
        {
            both.Leads = leads;
            both.Ask("GROUP_LEAVE");
            Assert.True(both.Question.IsOpen);
            both.Theirs.Close();
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public unsafe void AQuietFrameMakesNothingAndNothingIsLeft() => With(both =>
    {
        both.Ask("YES_NO", "Do it?");
        void Quiet()
        {
            both.Pair.Desk.Step();
            EnbOwnInterface.Draw(both.Pair.View);
        }

        for (int i = 0; i < 300; i++) Quiet();
        int layouts = both.Question.Layouts;
        EnbAllocations.None(300, Quiet);
        Assert.Equal(layouts, both.Question.Layouts);
        both.Theirs.Close();
        uint heap = 0;
        for (int i = 0; i < 60; i++)
        {
            both.Ask(i % 2 == 0 ? "YES_NO" : "GROUP_INVITE", "Do it?");
            Assert.True(both.Question.IsOpen);
            both.Theirs.Close();
            both.Frames();
            if (i == 5) heap = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        }

        Assert.Equal(heap, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
        // The Modern UI goes while something is asked: the client's own window is seen, and has its keys.
        both.Ask("YES_NO", "Do it?");
        both.Question.Leave();
        both.Pair.Desk.Followers.Remove(both.Question);
        Assert.True(both.Theirs.Open7C && !EnbOwnInterface.Replaces(both.Theirs.Key));
    });
}
