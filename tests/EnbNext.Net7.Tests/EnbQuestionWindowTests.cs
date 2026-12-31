using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The question in front of a view (005875C0..00589D30), with the installed dialogbox.ini and dynawin.ini.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbQuestionWindowTests
{
    private sealed class View : EnbClientView;

    private sealed class Browser : IEnbBrowserLinks
    {
        public readonly List<string> Did = [];
        public bool Active;
        public string Page = "";
        public EnbAABoxClass Box;
        public void Open(int number, in EnbAABoxClass box, ReadOnlySpan<byte> page)
        {
            Did.Add("open " + number);
            (Box, Page, Active) = (box, Encoding.Latin1.GetString(page), true);
        }
        public void Close(int number) => Did.Add("close " + number);
        public bool IsActive(int number) => Active;
        public void Put(int number, int x, int y, int width, int height) => throw new InvalidOperationException();
        public bool Keep(int number, out bool failed) => !(failed = false);
        public void SetCharacter(long id) { }
        public bool Open34 => Active;
        public void Show(ReadOnlySpan<byte> page, bool always) => Did.Add("show");
    }

    private sealed class Stage : IDisposable
    {
        private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundBefore = EnbRslSoundSystem.LoadAudioResource;
        private readonly IEnbBrowserLinks? _browserBefore = IEnbBrowserLinks.Instance;
        private readonly uint _flagsBefore = EnbGadget.EventFlags;
        public readonly Rig Rig;
        public readonly List<string> Sounds = [];
        public readonly View View;
        public readonly EnbQuestionWindow Question;
        public readonly EnbIniClass Ini = new();

        public Stage(Rig rig)
        {
            Rig = rig;
            EnbRslSoundSystem.LoadAudioResource = (name, _) =>
            {
                Sounds.Add(Encoding.Latin1.GetString(name[..name.IndexOf((byte)0)]));
                return null;
            };
            IEnbBrowserLinks.Instance = null;
            Assert.True(Ini.LoadFile(rig.Files, "dialogbox.ini"));
            View = new View();
            View.InitializeClientViewRenderResources();
            Question = Assert.IsType<EnbQuestionWindow>(View.Object34);
            bool stepped = false;
            for (var node = View.Windows08.Head; node is not null; node = node.Next0) stepped |= EnbSList<IEnbMainViewInterface>.DataOf(node) == Question;
            Assert.True(stepped);
        }

        public List<string> Names
        {
            get
            {
                var names = new List<string>();
                for (var node = Ini.FirstSection; node is { } section; node = section.Next) names.Add(Encoding.Latin1.GetString(section.Name));
                return names;
            }
        }

        public string? Entry(string section, string entry)
            => Ini.FindEntry(Encoding.Latin1.GetBytes(section), Encoding.Latin1.GetBytes(entry)) is { } found ? Encoding.Latin1.GetString(found.Value) : null;

        public void Ask(string name, string? text = null, int width = 0x140, bool atMouse = false, bool closes = false, bool first = false)
            => Question.Ask(Encoding.Latin1.GetBytes(name), atMouse, text is null ? default : Encoding.Latin1.GetBytes(text), text is null ? 0 : width, closes, first);
        public int Take(string name) => Question.TakeAnswer(Encoding.Latin1.GetBytes(name));
        public string Name => Encoding.Latin1.GetString(Question.Name18C);

        /// <summary>The lines that are shown, from the top.</summary>
        public string[] Lines => [.. Enumerable.Range(0, 16).Select(Question.Line).Where(l => l is not null).Select(l => TextOf(l!))];
        public static string TextOf(EnbDynamicObject element) => Rig.TextOf((EnbInterfaceTextElementRenderObj)element.RenderObject08!);
        public bool Press(int key, int flags = 0)
        {
            var e = new EnbInputEvent { Key = (ushort)key, Flags = (ushort)flags };
            return View.Dispatcher04.Dispatch(in e);
        }

        public void Dispose()
        {
            View.ReleaseClientViewRenderResources();
            View.Destroy();
            EnbRslSoundSystem.LoadAudioResource = _soundBefore;
            IEnbBrowserLinks.Instance = _browserBefore;
            EnbGadget.EventFlags = _flagsBefore;
        }
    }

    private static void On(Action<Stage> body) => Rig.With(rig =>
    {
        using var stage = new Stage(rig);
        Assert.Empty(rig.Said);
        body(stage);
    });

    /// <summary>Not in the original client: another size of the window while it is open cuts the text as a question asked at that size.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherSizeCutsTheTextAnew() => On(s =>
    {
        const string Text = "The quick brown pilot jumps over the lazy asteroid, again and again, until nobody in the whole sector has a single word left to say about it, and then he jumps over it once more.";
        int others = 0;
        s.Ask("YES_NO", Text);
        int keys = s.Question.Keys4C.Count;
        Assert.True(keys > 0);
        foreach (var (width, height) in new[] { (2560, 1440), (640, 480), (1280, 720), (1024, 768) })
        {
            string[] before = s.Lines;
            EnbRetailHost.Resize(width, height);
            string[] now = s.Lines;
            Assert.True(s.Question.Open7C);
            Assert.Equal(keys, s.Question.Keys4C.Count);
            var (size, middle) = (s.Question.Window.GetGivenSize(), s.Question.Window.GetMiddle());
            s.Question.Close();
            s.Ask("YES_NO", Text);
            Assert.Equal(s.Lines, now);
            Assert.Equal((s.Question.Window.GetGivenSize(), s.Question.Window.GetMiddle()), (size, middle));
            if (!before.SequenceEqual(now)) others++;
        }

        Assert.True(others > 0);
        // One with the lines of the file.
        s.Question.Close();
        s.Ask("UI_TRANSACTION_DUMP_ITEM");
        EnbRetailHost.Resize(2560, 1440);
        var its = s.Question.Window.GetGivenSize();
        s.Question.Close();
        s.Ask("UI_TRANSACTION_DUMP_ITEM");
        Assert.Equal(s.Question.Window.GetGivenSize(), its);
        s.Question.Close();
        EnbRetailHost.Resize(800, 600); // nothing is open
    });

    /// <summary>0x62 of every kind and the invitation 0x1E, from the frame to the window.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void The_packets_of_the_server_ask_with_it() => On(s =>
    {
        var client = (EnbSClient)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(EnbSClient));
        client.MainView1354 = (EnbMainView)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(EnbMainView));
        client.MainView1354.Object34 = s.Question;
        foreach (var (opcode, kind, name, closes) in new (short, int, string, bool)[] { (0x62, 0, "OK", true), (0x62, 1, "YES_NO", false), (0x62, 2, "OK_CANCEL", false), (0x62, 3, "server_message", true), (0x1E, 1, "GROUP_INVITE", false) })
        {
            const string Text = "Are you sure?";
            var body = new EnbPacketTestFrame().Short((short)Text.Length);          // the text without a 0, as the server may send it
            if (opcode == 0x62) body.Int(kind);
            else body.Byte((byte)kind);
            var packet = body.Byte(Encoding.ASCII.GetBytes(Text)).Make(opcode);
            Assert.True(packet->Vt->ProcessPacket(packet, client));
            EnbNext.Net7.Retail.EnbPacket.Delete(packet);
            Assert.Equal((true, name), (s.Question.Open7C, s.Name));
            Assert.Equal([Text], s.Lines.Select(static line => line.Trim()));
            string?[] options = [.. Enumerable.Range(0, 5).Select(i => s.Entry(name, "Option" + i)).TakeWhile(static o => o is not null)];
            Assert.NotEmpty(options);
            Assert.Equal(options, Enumerable.Range(0, s.Question.AnswerCountAC).Select(i => Stage.TextOf(s.Question.AnswerText(i)!)));
            Assert.True(s.Press((ushort)s.Question.AnswerGadget(0)!.GetNumber()));
            Assert.Equal((!closes, closes ? 0 : 1), (s.Question.Open7C, s.Take(name)));
            s.Question.Close();
        }
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Every_question_of_the_installed_file() => On(s =>
    {
        Assert.True(s.Names.Count > 30, s.Names.Count.ToString());
        foreach (string name in s.Names.Where(n => !n.Equals("HTML", StringComparison.OrdinalIgnoreCase)))
        {
            var headers = Enumerable.Range(0, 16).Select(i => s.Entry(name, "Header" + i)).Where(h => h is not null).Select(h => h!.Length == 0 ? " " : h).ToArray();
            var options = Enumerable.Range(0, 5).Select(i => s.Entry(name, "Option" + i)).TakeWhile(o => o is not null).ToArray();
            Assert.False(s.Question.Open7C);
            s.Ask(name);
            Assert.Equal((true, name, options.Length), (s.Question.Open7C, s.Name, s.Question.AnswerCountAC));
            Assert.Equal(headers, s.Lines.Select(l => l.Length == 0 ? " " : l));
            Assert.Equal(options, Enumerable.Range(0, options.Length).Select(i => Stage.TextOf(s.Question.AnswerText(i)!)));
            Assert.Same(s.View.GetScene(), s.Question.Window.GetScene());
            var keys = new List<(ushort Key, ushort Flags)>();
            for (int i = 0; i < options.Length; i++)
            {
                Assert.Equal((-1002, 0x1000u), (s.Question.AnswerGadget(i)!.Sort0C, s.Question.AnswerGadget(i)!.Flags2C & 0x1000));
                var key = EnbControlKeysManager.ReadKey(s.Ini, Encoding.Latin1.GetBytes(name), Encoding.Latin1.GetBytes("Key" + i));
                Assert.Equal(0, s.Take(name));
                if (key.Key != 0)
                {
                    Assert.True(s.Press(key.Key, key.Key is 0x1B or 0xD ? key.Flags : 0x400), name + i);
                    Assert.Equal((0, i + 1, 0), (s.Take("another"), s.Take(name), s.Take(name)));
                    keys.Add((key.Key, key.Key is 0x1B or 0xD ? key.Flags : (ushort)0x400));
                }
                // Its button, by its own event.
                Assert.True(s.Press((ushort)s.Question.AnswerGadget(i)!.GetNumber()));
                Assert.Equal(i + 1, s.Question.TakeAnswer(default));
            }
            s.Question.Close();
            Assert.Equal("", s.Name);
            Assert.Null(s.Question.Window.GetScene());
            // Its keys are nobody's any more.
            foreach (var (key, flags) in keys) Assert.False(s.Press(key, flags), name + key);
        }
        Assert.Empty(s.Rig.Said);
        s.Ask("no such question");
        Assert.False(s.Question.Open7C);
        Assert.Equal(0, s.Question.AnswerCountAC);
        Assert.False(s.Question.OnAction(0));
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_text_of_its_own() => On(s =>
    {
        s.Ask("YES_NO", "Do it?");
        Assert.Equal("Do it?", Assert.Single(s.Lines));
        Assert.Equal(["Roll_Select02b.wav"], s.Sounds);
        s.Question.Close();
        string words = string.Join(" ", Enumerable.Range(100, 40));
        s.Ask("YES_NO", words, 0xC0);
        Assert.InRange(s.Lines.Length, 2, 10);
        Assert.Equal(words, string.Join(" ", s.Lines));
        int many = s.Lines.Length;
        float height = s.Question.Window.GetGivenSize().Y;
        s.Question.Close();
        // As many lines as there can be, and no more: 10, and 16 of the small ones.
        s.Ask("YES_NO", string.Join(" ", Enumerable.Range(100, 400)), 0xC0);
        Assert.Equal(10, s.Lines.Length);
        Assert.True(s.Question.Window.GetGivenSize().Y > height);
        s.Question.Close();
        s.Ask("YES_NO_SMALL", string.Join(" ", Enumerable.Range(100, 400)), 0xC0);
        Assert.Equal(16, s.Lines.Length);
        Assert.Equal("DIALOG_INFO_SMALL", Encoding.Latin1.GetString(((EnbInterfaceTextElementRenderObj)s.Question.Line(15)!.RenderObject08!).Style.Name.Text));
        s.Question.Close();
        // As many lines as before again, for the small ones are over.
        s.Ask("YES_NO", string.Join(" ", Enumerable.Range(100, 400)), 0xC0);
        Assert.Equal(10, s.Lines.Length);
        s.Question.Close();
        // It is as wide as what it says.
        s.Ask("YES_NO", "a", 0x240);
        float narrow = s.Question.Window.GetGivenSize().X, low = s.Question.Window.GetGivenSize().Y;
        s.Question.Close();
        s.Ask("YES_NO", string.Concat(Enumerable.Repeat("wide", 14)), 0x240);
        Assert.Single(s.Lines);
        Assert.True(s.Question.Window.GetGivenSize().X > narrow + 50f, $"{narrow} {s.Question.Window.GetGivenSize()}");
        s.Question.Close();
        s.Ask("YES_NO", words, 0xC0);
        Assert.True(s.Question.Window.GetGivenSize().Y > low);
        Assert.Equal(many, s.Lines.Length);
        Assert.Equal("DIALOG_INFO", Encoding.Latin1.GetString(((EnbInterfaceTextElementRenderObj)s.Question.Line(1)!.RenderObject08!).Style.Name.Text));
        s.Question.Close();
        // Without a width the text is not used.
        s.Ask("YES_NO", "Do it?", 0);
        Assert.Equal(s.Entry("YES_NO", "Header0")!.Trim(), s.Lines[0].Trim());
        s.Question.Close();
        // Fewer lines than the file's: those too many go.
        string more = s.Names.First(n => n != "HTML" && s.Entry(n, "Header0") is not null && s.Entry(n, "Header1") is not null && s.Entry(n, "Option0") is not null);
        s.Ask(more, "One");
        Assert.Equal("One", s.Lines[0]);
        Assert.Single(s.Lines);
        Assert.Equal(low, s.Question.Window.GetGivenSize().Y);
        s.Question.Close();
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void One_waits_for_the_other() => On(s =>
    {
        s.Ask("YES_NO", "first");
        s.Ask("OK", "second", closes: true);
        s.Ask("YES_NO", "third", 0x100);
        s.Ask("OK");
        Assert.Equal(("YES_NO", 3), (s.Name, s.Question.WaitingCount));
        Assert.Equal(["first"], s.Lines);
        Assert.True(s.Question.OnAction(2));
        Assert.Equal((0, 2), (s.Take("OK"), s.Take("YES_NO")));
        s.Question.Close();
        Assert.Equal(("OK", 2), (s.Name, s.Question.WaitingCount));
        Assert.Equal(["second"], s.Lines);
        // This one closes with its answer, which nobody hears.
        Assert.True(s.Question.OnAction(1));
        Assert.Equal(("YES_NO", 1, 0), (s.Name, s.Question.WaitingCount, s.Question.TakeAnswer(default)));
        Assert.Equal(["third"], s.Lines);
        s.Question.OnAction(1);
        Assert.True(s.Question.Open7C);
        Assert.Equal(1, s.Take("YES_NO"));
        // The keys of a question are those of that one only.
        s.Question.Close();
        Assert.Equal("OK", s.Name);
        Assert.False(s.Press('Y', 0x400));
        Assert.Equal(0, s.Take("OK"));
        s.Question.Close();
        s.Ask("YES_NO");
        s.Ask("OK");
        // By its name only.
        s.Question.Close("OK"u8);
        Assert.Equal("YES_NO", s.Name);
        s.Question.Close("YES_NO"u8);
        Assert.Equal(("OK", 0), (s.Name, s.Question.WaitingCount));
        // One that comes first: all others go.
        s.Ask("YES_NO", "waits");
        s.Ask("YES_NO", "now", first: true);
        Assert.Equal(("YES_NO", 0), (s.Name, s.Question.WaitingCount));
        Assert.Equal(["now"], s.Lines);
        s.Question.Close();
        Assert.False(s.Question.Open7C);
        // What closes by itself is not told to one that waits without a text, as in retail.
        s.Ask("YES_NO");
        s.Ask("OK", closes: true);
        s.Question.Close();
        s.Question.OnAction(1);
        Assert.Equal((true, 1), (s.Question.Open7C, s.Take("OK")));
        s.Question.Close();
        s.Ask("OK", closes: true);
        s.Question.OnAction(1);
        Assert.Equal((false, 0), (s.Question.Open7C, s.Question.TakeAnswer(default)));
        // It closed, and with it what closes by itself.
        s.Question.OnAction(2);
        Assert.Equal(2, s.Question.TakeAnswer(default));
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Where_it_stands() => On(s =>
    {
        s.Ask("YES_NO", "Here?");
        Vector2 size = s.Question.Window.GetGivenSize();
        Assert.True(size.X > 50f && size.Y > 20f, size.ToString());
        Assert.True(Vector2.Distance(Vector2.Zero, s.Question.Window.GetMiddle()) < 0.01f);
        // The point is on an answer, or not.
        s.Question.AnswerGadget(1)!.Dynamic64!.GetBox30(out var box);
        (float X, float Y) At(Vector3 p) => ((p.X + 320f) / 640f, (240f - p.Y) / 480f);
        var on = At(box.Center);
        // The answers are below what it says, and all of it is above the other windows; what is behind it comes last under the mouse.
        s.Question.Info.GetBox30(out var info);
        Assert.True(info.Center.Y - info.Extent.Y >= box.Center.Y + box.Extent.Y - 0.5f, $"{info.Center} {info.Extent} {box.Center} {box.Extent}");
        Assert.Equal((1, 0x1000u), (s.Question.Line(0)!.RenderObject08!.GetStaticSortLevel(), s.Question.Back.Flags2C & 0x1000));
        Assert.True(s.Question.IsAnswerAt(on.X, on.Y));
        Assert.False(s.Question.IsAnswerAt(0.01f, 0.01f));
        s.Question.Close();
        Assert.False(s.Question.IsAnswerAt(on.X, on.Y));
        EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(0.25f, 0.75f);
        s.Ask("YES_NO", "Here?", atMouse: true);
        Assert.True(Vector2.Distance(new Vector2(-160f, -120f), s.Question.Window.GetMiddle()) < 0.01f, s.Question.Window.GetMiddle().ToString());
        s.Question.Close();
        // One that had to wait comes there too, and is as wide as was asked.
        s.Ask("YES_NO");
        s.Ask("OK", string.Join(" ", Enumerable.Range(100, 20)), 0x60, atMouse: true);
        s.Question.Close();
        Assert.True(Vector2.Distance(new Vector2(-160f, -120f), s.Question.Window.GetMiddle()) < 0.01f, s.Question.Window.GetMiddle().ToString());
        int narrow = s.Lines.Length;
        s.Question.Close();
        s.Ask("OK", string.Join(" ", Enumerable.Range(100, 20)));
        Assert.True(narrow > s.Lines.Length, $"{narrow} {s.Lines.Length}");
        s.Question.Close();
        // As the moving of items and the views ask.
        ((IEnbQuestion)s.Question).Ask("UI_TRANSACTION_DUMP_ITEM"u8);
        Assert.Equal(("UI_TRANSACTION_DUMP_ITEM", true), (s.Name, ((IEnbQuestion)s.Question).Open7C));
        Assert.True(s.Question.Window.GetMiddle().X < -100f);
        s.Question.Close();
        ((IEnbViewQuestion)s.Question).Ask("YES_NO\0"u8, "Sure?\0"u8, 0x140);
        Assert.Equal(("YES_NO", true), (s.Name, ((IEnbViewQuestion)s.Question).Open7C));
        Assert.Equal(["Sure?"], s.Lines);
        Assert.True(Vector2.Distance(Vector2.Zero, s.Question.Window.GetMiddle()) < 0.01f);
        s.Question.Close();
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_page_of_the_browser() => On(s =>
    {
        var browser = new Browser();
        IEnbBrowserLinks.Instance = browser;
        // The word is known in any case, but the file has its answers under "HTML" only.
        s.Ask("html", "<b>news</b>");
        Assert.False(s.Question.Open7C);
        s.Ask("HTML", "<b>news</b>");
        Assert.True(s.Question.Open7C);
        for (int i = 0; i < 16; i++) Assert.True(s.Question.Line(i) is not { } line || line.RenderObject08!.IsHidden());
        s.View.UpdateView();
        s.View.UpdateView();
        Assert.Empty(browser.Did);
        s.View.UpdateView();
        Assert.Equal(["open 7"], browser.Did);
        Assert.StartsWith("about:<html><body onload=\"window.external.EnableNavigation=false;\"", browser.Page);
        Assert.EndsWith("font-size:12pt\"><b>news</b></td></table></body><html>", browser.Page);
        s.Question.Info.GetBox30(out var info);
        Assert.True(info.Extent.X > 10f && info.Extent.Y > 10f && info.Center.Y != 0f, info.Center.ToString());
        Assert.Equal((info.Center * new Vector3(0.93f, 0.9f, 1f), info.Extent * new Vector3(0.93f, 0.9f, 1f)), (browser.Box.Center, browser.Box.Extent));
        s.View.UpdateView();
        Assert.Equal(0, s.Question.TakeAnswer(default));
        // The page is gone: that is the first answer.
        browser.Active = false;
        s.View.UpdateView();
        Assert.Equal(1, s.Take("HTML"));
        s.Question.Close();
        Assert.Equal(["open 7", "close 7"], browser.Did);
        // One that had to wait has lost its text; retail ends there.
        s.Ask("YES_NO", "first");
        s.Ask("HTML", "lost");
        s.Question.Close();
        for (int i = 0; i < 3; i++) s.View.UpdateView();
        Assert.EndsWith("font-size:12pt\"></td></table></body><html>", browser.Page);
        s.Question.Close();
        // Any other is no page.
        s.Ask("YES_NO", "first");
        for (int i = 0; i < 5; i++) s.View.UpdateView();
        Assert.Equal(0, s.Take("YES_NO"));
        // The second page takes +0x1DC while the question before it is still open, so that one closes a page too (00588A70, 00588640).
        Assert.Equal(["open 7", "close 7", "close 7", "open 7", "close 7"], browser.Did);
        s.Question.Close();
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_questions_leave_nothing_behind() => On(s =>
    {
        (uint, int, int, int, int, int, int, int) before = default;
        for (int i = 0; i < 104; i++)
        {
            s.Ask("YES_NO", string.Join(" ", Enumerable.Range(1000, 5 + i % 30)), 0xC0);
            s.Ask(i % 2 == 0 ? "OK" : "YES_NO", i % 3 == 0 ? null : "waits");
            s.Ask("OK", "too", first: i % 5 == 0);
            s.View.UpdateView();
            s.Question.OnAction(1);
            s.Question.TakeAnswer(default);
            while (s.Question.Open7C) s.Question.Close();
            var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, (int)EnbSignalMap.Interface.Count, (int)s.View.Dispatcher04.Count, s.View.Gadgets2C!.GroupCount, (int)EnbManagedHandles.Live, EnbRuntimeHeap.LiveOfThread);
            // (Its last question stays in it until the next one, as in retail.)
            if (i == 7) before = now;
            else if (i > 7) Assert.Equal(before, now);
        }
        s.Ask("YES_NO", "a frame of it");
        EnbAllocations.None(300, () => s.View.UpdateView());
        s.Question.Close();
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_views_with_one() => On(s =>
    {
        (uint, int, int, int, int, int) before = default;
        for (int i = 0; i < 104; i++)
        {
            var view = new View();
            view.InitializeClientViewRenderResources();
            var question = (EnbQuestionWindow)view.Object34!;
            question.Ask("YES_NO"u8, false, "one"u8, 0x140, false, false);
            if (i % 2 == 0)
            {
                for (int k = 0; k < 4; k++) question.Ask("OK"u8, false, "two"u8, 0x140, false, false);
            }
            else if (i % 3 == 0) question.Ask("HTML"u8, false, "a page"u8, 0x140, false, true);
            view.UpdateView();
            view.ReleaseClientViewRenderResources();
            Assert.Null(view.Object34);
            view.Destroy();
            Assert.Equal(1, EnbInterfaceLayoutMap.Instance!.Files.Find("fc_dialogbox.ini")!.UseCount); // the stage's own
            var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, (int)EnbSignalMap.Interface.Count, (int)EnbManagedHandles.Live, EnbRuntimeHeap.LiveOfThread);
            if (i == 7) before = now;
            else if (i > 7) Assert.Equal(before, now);
        }
        Assert.Empty(s.Rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void An_empty_text_with_a_width_takes_the_place_of_the_lines_of_the_file() => On(s =>
    {
        string name = s.Names.First(n => s.Entry(n, "Header0") is { Length: > 1 } && s.Entry(n, "Option0") is not null);
        s.Ask(name);
        Assert.Contains(s.Lines, l => l.Length > 1);
        s.Question.Close();
        s.Ask(name, "");
        Assert.DoesNotContain(s.Lines, l => l.Length > 1);
        s.Question.Close();
        s.Ask(name, "", 0); // without a width it is none
        Assert.Contains(s.Lines, l => l.Length > 1);
    });

    /// <summary>The installed files, but for the questions.</summary>
    private sealed class Own(IEnbFileFactory files, string questions) : IEnbFileFactory
    {
        private readonly EnbIniTestDocs.TextFiles _own = new(questions);
        public IEnbFileClass? GetFile(string name) => name == "dialogbox.ini" ? _own.GetFile(name) : files.GetFile(name);
        public void ReturnFile(IEnbFileClass file) => files.ReturnFile(file);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_file_of_its_own() => On(s =>
    {
        const string longest = "A_question_with_a_name_of_31_xx";
        s.Rig.Assets.FileFactory = new Own(s.Rig.Files, $"[GAP]\r\nHeader0=one\r\nHeader2=three\r\nOption0=go\r\nKey0=Esc\r\nOption1=on\r\nKey1=G\r\nOption3=never\r\n[{longest}]\r\nHeader0=long\r\nOption0=go\r\n");
        try
        {
            Assert.Equal(31, longest.Length);
            // A line may be left out, an answer not.
            s.Ask("GAP");
            Assert.Equal(["one", "three"], s.Lines);
            Assert.Equal(2, s.Question.AnswerCountAC);
            // Escape is pressed as it is, a letter with Alt.
            Assert.False(s.Press('G'));
            Assert.True(s.Press('G', 0x400));
            Assert.Equal(2, s.Take("GAP"));
            Assert.False(s.Press(0x1B, 0x400));
            Assert.True(s.Press(0x1B));
            Assert.Equal(1, s.Take("GAP"));
            s.Question.Close();
            s.Ask(longest);
            Assert.Equal((longest, true), (s.Name, s.Question.Open7C));
            s.Question.Close();
            // One letter more is cut.
            s.Ask(longest + "y");
            Assert.Equal((longest, true), (s.Name, s.Question.Open7C));
            s.Question.Close();
        }
        finally { s.Rig.Assets.FileFactory = s.Rig.Files; }
        Assert.Empty(s.Rig.Said);
    });

    private sealed class Client : EnbSClient
    {
        public void Lose() => AskAboutLostConnection();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_client_asks_about_the_lost_connection_in_the_view_that_is_shown() => On(s =>
    {
        var client = new Client();
        client.Lose(); // no view, no question
        Assert.Null(client.ShownQuestion);
        client.MainView1354 = new EnbMainView { Object34 = s.Question };
        IEnbInterfaceClient seen = client;
        Assert.Same(s.Question, client.ShownQuestion);
        Assert.Same(s.Question, seen.Question34);
        Assert.False(seen.IsQuestionUnderMouse(0.5f, 0.5f));
        s.Sounds.Clear();
        client.Lose();
        Assert.Contains(s.Sounds, n => n.StartsWith("Lost_Connection", StringComparison.Ordinal));
        Assert.Equal((true, "OK"), (s.Question.Open7C, s.Name));
        Assert.Equal(["Lost connection to server."], s.Lines);
        client.MainView1354 = null;
        Assert.Null(client.ShownQuestion);
        Assert.False(seen.IsQuestionUnderMouse(0.5f, 0.5f));
    });

    private sealed class Station : EnbClientView, IEnbCockpitView
    {
        IEnbCockpitObject174? IEnbCockpitView.Object174 => null;
        void IEnbPresentedView.SetPresented(bool presented) { }
        IEnbClientViewBase? IEnbPresentedView.GetClientViewBase() => null;
        object? IEnbPresentedView.GetBoundSceneObject() => null;
        void IEnbPresentedView.UpdateView() { }
        int IEnbClientView.Render(bool flag) => 0;
    }

    private sealed class Film : IEnbPresentedView
    {
        public void SetPresented(bool presented) { }
        public IEnbClientViewBase? GetClientViewBase() => null;
        public object? GetBoundSceneObject() => null;
        public void UpdateView() { }
        public int Render(bool flag) => 0;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_view_that_comes_closes_the_questions_of_both() => On(s =>
    {
        var station = new Station();
        station.InitializeClientViewRenderResources();
        var other = Assert.IsType<EnbQuestionWindow>(station.Object34);
        var client = new Client { MainView1354 = new EnbMainView { Object34 = s.Question }, CockpitView135C = station };
        s.Ask("OK");
        other.Ask("OK"u8, false, default, 0, false, false);
        client.ShowView(new Film());
        Assert.Equal((true, true), (s.Question.Open7C, other.Open7C)); // a film leaves them
        Assert.Same(s.Question, client.ShownQuestion);
        client.ShowView(station);
        Assert.Equal((false, false), (s.Question.Open7C, other.Open7C));
        Assert.Same(other, client.ShownQuestion);
        client.MainView1354 = null;
        client.CockpitView135C = null;
        station.ReleaseClientViewRenderResources();
        station.Destroy();
    });
}
