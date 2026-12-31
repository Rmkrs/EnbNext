using System.Text;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Station = EnbNext.Net7.Tests.EnbAnalyzeWindowTests.Station;

namespace EnbNext.Net7.Tests;

/// <summary>The talk with somebody (ui_talkt.cpp, ui_talkt_space.cpp), with the installed models TLI00A and TLI02A, their texts and styles. The client's own talk is in <see cref="EnbSClientSequenceTests"/>.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbTalkWindowTests : IDisposable
{
    private static readonly List<string> s_sounds = [];
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _soundsBefore = EnbRslSoundSystem.LoadAudioResource;

    private readonly EnbInputState? _state = EnbInputHandlers.State;

    public EnbTalkWindowTests()
    {
        EnbInputHandlers.State = new EnbInputState();
        s_sounds.Clear();
        EnbRslSoundSystem.LoadAudioResource = static (name, kind) =>
        {
            s_sounds.Add(EnbRslSoundSystem.Text(name));
            return null;
        };
    }

    public void Dispose()
    {
        EnbRslSoundSystem.LoadAudioResource = _soundsBefore;
        EnbInputHandlers.State = _state;
    }

    private static void With(Action<Rig, EnbItemsTestWorld, Station> body) => EnbAnalyzeWindowTests.With((rig, world, station, windows) =>
    {
        s_sounds.Clear();
        body(rig, world, station);
    });

    private static EnbTalkWindow Make(EnbItemsTestWorld world, Station station, bool inStation)
    {
        EnbTalkWindow window = inStation ? new EnbTalkWindow(world, true) : new EnbSpaceTalkWindow(world);
        window.Load();
        window.SetView(station, false);
        return window;
    }

    private static void Free(EnbTalkWindow window)
    {
        window.SetView(null, false);
        window.Release();
    }

    private static void Say(EnbTalkWindow window, string text, params (int Action, string Text)[] answers)
    {
        // What was pressed before is not for the new answers (0064DFE7).
        var pressed = new EnbInputEvent();
        EnbInputHandlers.PutEvent(ref pressed);
        Assert.NotEqual(EnbInputHandlers.State!.Read, EnbInputHandlers.State.Write);
        var body = new EnbPacketTestFrame().Text(text).Text("").Byte((byte)answers.Length);
        foreach (var (action, answer) in answers) body.Int(action).Text(answer);
        var packet = body.Make(0x54);
        window.Show((EnbTalkTreePacket*)packet);
        EnbPacket.Delete(packet);
        Assert.Equal(EnbInputHandlers.State.Read, EnbInputHandlers.State.Write);
    }

    private static void Frame(Rig rig, EnbUiView view, uint milliseconds = 20)
    {
        rig.Pass(milliseconds);
        view.UpdateView();
    }

    private static EnbInterfaceTextElementRenderObj Element(EnbTalkWindow window, string name, bool inStation) => EnbAttachedTexts.Instance!.Get(Encoding.ASCII.GetBytes(name + (inStation ? "_TLI02A\0" : "_TLI00A\0")), window.Mesh84.Model1C!);
    private static string Text(EnbTalkWindow window, string name, bool inStation = false) => Rig.TextOf(Element(window, name, inStation)).TrimEnd();
    private static string Said(EnbTalkWindow window, bool inStation = false) => string.Join("|", Enumerable.Range(0, 6).Select(i => Text(window, $"Talk{i:00}", inStation)));
    // The answers that are shown; the button of each goes with it.
    private static string Answers(EnbTalkWindow window, bool inStation = false) => string.Join("|", Enumerable.Range(0, 5).Where(i =>
    {
        bool shown = !Element(window, $"Answer{i:00}", inStation).IsHidden();
        Assert.Equal(shown, window.GetAnswer(i)!.IsEnabled());
        return shown;
    }).Select(i => Text(window, $"Answer{i:00}", inStation)));
    private static string Buttons(EnbTalkWindow window) => string.Concat(new[] { window.ExitD8, window.MoreDC, window.SkillE0, window.TradeE4 }.Select(b => b!.IsEnabled() ? 'x' : '-'));
    private static string Tooltip(EnbGadget gadget) => Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.GetTooltip()));

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void ItsPartsAreInTheInstalledModel(bool inStation) => With((rig, world, station) =>
    {
        var window = Make(world, station, inStation);
        Assert.Empty(rig.Said);
        string suffix = inStation ? "TLI02A" : "TLI00A";
        var model = window.Mesh84.Model1C!;
        var gadgets = new List<(string, EnbUiButtonGadget?, uint)> { ("EXIT", window.ExitD8, 3), ("MORE", window.MoreDC, 4), ("SKILL", window.SkillE0, 4), ("TRADE", window.TradeE4, 4) };
        for (int i = 0; i < 5; i++) gadgets.Add(($"ANSWER{i:00}", window.GetAnswer(i), 4));
        foreach (var (name, gadget, looks) in gadgets)
        {
            var part = model.GetSubObjectByName(name);
            Assert.True(part is not null && gadget is not null, name);
            Assert.Same(part, gadget.Object30);
            Assert.Equal((name, 0x55u, looks), (name, gadget.EventMask10, gadget.Looks60));
            part.ReleaseRef();
        }
        Assert.Equal((1, " ", "x---"), (window.Keys4C.Count, Rig.TextOf(Element(window, "NAME", inStation)), Buttons(window)[..1] + "---"));
        Assert.False(window.SkillE0!.IsEnabled() || window.TradeE4!.IsEnabled());
        Assert.NotNull(EnbInterfaceLayoutMap.Instance!.Files.Find($"fa_{suffix}.ini".ToLowerInvariant()));
        Assert.Equal(inStation, (window as EnbSpaceTalkWindow)?.Picture180 is null);

        // Something is said: it opens.
        world.TalkActions.Clear();
        Say(window, "Hello, pilot.", (4, "Who are you?"), (7, "Bye"));
        Assert.True(window.Open7C);
        Assert.Equal(("message_1.wav", "Hello, pilot.|||||", "Who are you?|Bye", "x---"), (s_sounds[0], Said(window, inStation), Answers(window, inStation), Buttons(window)));
        Assert.False(Element(window, "Reply", inStation).IsHidden());
        window.Close();
        Assert.False(window.Open7C);
        Assert.Equal([-26], world.TalkActions);
        Assert.Equal("", Answers(window, inStation));
        Assert.All(new[] { window.ExitD8!, window.MoreDC!, window.SkillE0, window.TradeE4 }, b => Assert.NotEqual("", Tooltip(b)));
        Assert.Equal((3, 4 + 5 + 1), (window.Full168!.GetSortLevel(), window.Gadgets64.Count)); // the last is its back, which takes the mouse from what lies behind it
        int Width(string name)
        {
            var part = model.GetSubObjectByName(name)!;
            float half = part.GetBoundingBox().Extent.X;
            part.ReleaseRef();
            return (int)((half + half) * 0.95f);
        }
        Assert.Equal((Width("TALK00"), Width("ANSWER00")), window.Widths);
        Assert.True(window.Widths.Line is > 0 and not 400 && window.Widths.Answer != window.Widths.Line, window.Widths.ToString());
        // What it holds goes with it, and the server hears that the player has gone.
        world.TalkActions.Clear();
        EnbRenderObjClass[] held = [.. Enumerable.Range(0, 6).Select(i => (EnbRenderObjClass)Element(window, $"Talk{i:00}", inStation)), Element(window, "Reply", inStation), Element(window, "NAME", inStation)];
        var full = window.Full168;
        Free(window);
        Assert.All(held, text => Assert.Equal(0, text.RefCount));
        Assert.Equal(0, full.RefCount);
        Assert.Equal([-26], world.TalkActions);
        Assert.Null(EnbInterfaceLayoutMap.Instance!.Files.Find($"fa_{suffix}.ini".ToLowerInvariant()));
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ALongTalkComesInPages() => With((rig, world, station) =>
    {
        var window = Make(world, station, true);
        string words = string.Join(' ', Enumerable.Range(0, 120).Select(i => $"word{i:000}"));
        Say(window, "/wave " + words + "?. Good.", (4, "Yes"));
        string first = Said(window, true);
        Assert.StartsWith("word000 word001", first);
        Assert.DoesNotContain("wave", first);
        // A line is as long as 0.95 of its part lets it be; what is for the person counts, though it is not shown.
        var part = window.Mesh84.Model1C!.GetSubObjectByName("TALK00")!;
        var wrap = new EnbTextWrap { Font28 = Element(window, "Talk00", true).Font };
        fixed (byte* text = Encoding.ASCII.GetBytes("/wave " + words + "\0")) wrap.Wrap(text, (int)(part.GetBoundingBox().Extent.X * 2f * 0.95f), 0);
        Assert.Equal(Encoding.ASCII.GetString(EnbGadget.TextOf(wrap.Line(1))).TrimEnd(), Text(window, "Talk01", true));
        wrap.Destruct();
        part.ReleaseRef();
        Assert.Equal(("", "xx--", "More"), (Answers(window, true), Buttons(window), Text(window, "More", true)));
        Assert.True(Element(window, "Reply", true).IsHidden());
        var all = new List<string> { first };
        s_sounds.Clear();
        while (window.MoreDC!.IsEnabled())
        {
            Assert.True(window.OnAction(7));
            all.Add(Said(window, true));
        }
        Assert.All(s_sounds, s => Assert.Equal("fontclick.wav", s));
        Assert.Equal((words + "? Good.").Split(' '), string.Join('|', all).Split([' ', '|'], StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal("Yes", Answers(window, true));
        int pages = s_sounds.Count;
        Assert.True(pages > 1);
        Assert.True(window.OnAction(7)); // it is off
        Assert.Equal(pages, s_sounds.Count);

        // Without an answer the player goes on; behind the last line the server is told.
        world.TalkActions.Clear();
        Say(window, "Good luck.");
        Assert.Equal(("Good luck.|||||", "xx--"), (Said(window, true), Buttons(window)));
        Frame(rig, station);
        Assert.Empty(world.TalkActions);
        window.OnAction(7);
        Assert.Equal("|||||", Said(window, true));
        Frame(rig, station);
        Frame(rig, station);
        Assert.Equal([0], world.TalkActions);
        window.Do(6);
        Assert.Equal("Done", Text(window, "More", true));
        window.Close();
        Say(window, "Again.");
        Assert.Equal("More", Text(window, "More", true));
        Free(window);
        Assert.Empty(rig.Said);
    });

    /// <summary>Not in the original client: another size of the window cuts what he says as if it were said at that size; a later page still begins with its first word, in its line. The server hears nothing of it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherSizeCutsTheTalkAnew() => With((rig, world, station) =>
    {
        var window = Make(world, station, true);
        string words = string.Join(' ', Enumerable.Range(0, 120).Select(i => $"word{i:000}")), answer = string.Join(' ', Enumerable.Range(0, 30).Select(i => $"answer{i}"));
        int others = 0;
        foreach (var (width, height) in new[] { (2560, 1440), (640, 480), (1280, 720), (1024, 768) })
        {
            Say(window, words, (4, answer));
            string before = Said(window, true);
            world.TalkActions.Clear();
            EnbRetailHost.Resize(width, height);
            string now = Said(window, true);
            if (now != before) others++;
            Say(window, words, (4, answer));
            Assert.Equal(Said(window, true), now);
            while (window.MoreDC!.IsEnabled()) window.OnAction(7);
            string last = Answers(window, true);
            EnbRetailHost.Resize(width == 2560 ? 640 : 2560, width == 2560 ? 480 : 1440);
            while (window.MoreDC!.IsEnabled()) window.OnAction(7);
            string other = Answers(window, true);
            EnbRetailHost.Resize(width, height);
            while (window.MoreDC!.IsEnabled()) window.OnAction(7);
            Assert.Equal(last, Answers(window, true));
            if (other != last) others++;

            Say(window, words, (4, answer));
            window.OnAction(7);
            string first = Text(window, "Talk00", true).Split(' ')[0];
            EnbRetailHost.Resize(width == 2560 ? 640 : 2560, width == 2560 ? 480 : 1440);
            Assert.Contains(first, Text(window, "Talk00", true));
            var rest = new List<string> { Said(window, true) };
            while (window.MoreDC!.IsEnabled())
            {
                window.OnAction(7);
                rest.Add(Said(window, true));
            }

            string[] left = string.Join('|', rest).Split([' ', '|'], StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(words.Split(' ')[^left.Length..], left);
            Assert.Empty(world.TalkActions);
        }

        Assert.True(others > 0);
        window.Close();
        EnbRetailHost.Resize(800, 600);
        Free(window);
        Assert.Empty(rig.Said);
    });

    /// <summary>A key and a click from before the answers stand there: they are not looked at any more, in the client's own window and in Next's, which get them from the same queue.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatWasPressedBeforeIsNoAnswer() => With((rig, world, station) =>
    {
        var before = EnbInputHandlers.State;
        EnbInputHandlers.State = new EnbInputState();
        try
        {
            var window = Make(world, station, true);
            void Press(ushort key)
            {
                var e = new EnbInputEvent { Key = key, X = .5f, Y = .5f };
                EnbInputHandlers.PutEvent(ref e);
            }

            foreach (bool some in new[] { true, false })
            {
                Press('1');
                Press(1);
                Assert.True(EnbInputHandlers.PeekEvent(out _));
                if (some) Say(window, "Well?", (4, "Yes"), (-3, "No"));
                else Say(window, "Well.");
                Assert.False(EnbInputHandlers.PeekEvent(out _));
            }

            // What comes after them is theirs.
            Say(window, "Well?", (4, "Yes"));
            Press('1');
            Frame(rig, station);
            Assert.True(EnbInputHandlers.PeekEvent(out var next) && next.Key == '1');
            Free(window);
        }
        finally { EnbInputHandlers.State = before; }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AnAnswerIsGiven() => With((rig, world, station) =>
    {
        var window = Make(world, station, true);
        string answer = string.Join(' ', Enumerable.Repeat("a long answer", 12));
        Say(window, "Well?", (4, "Yes"), (0x105, answer), (-3, "No"));
        string cut = Answers(window, true).Split('|')[1];
        Assert.True(cut.EndsWith("...", StringComparison.Ordinal) && answer.StartsWith(cut[..^3], StringComparison.Ordinal), cut);
        s_sounds.Clear();
        Assert.True(window.OnAction(2));
        Assert.Equal(("", "fontclick.wav"), (Answers(window, true), string.Join("|", s_sounds)));
        Assert.Empty(world.TalkActions);
        Frame(rig, station);
        Frame(rig, station);
        Assert.Equal([5], world.TalkActions); // a byte
        Say(window, "Well?", (4, "Yes"), (-3, "No"));
        window.OnAction(2);
        Frame(rig, station);
        Assert.Equal([5, -3], world.TalkActions);
        // Cut to one line, and marked when there is more, be it one line.
        var button = window.Mesh84.Model1C!.GetSubObjectByName("ANSWER00")!;
        var seen = new HashSet<int>();
        for (int n = 1; n < 40; n++)
        {
            string said = string.Join(' ', Enumerable.Repeat("so", n));
            var wrap = new EnbTextWrap { Font28 = Element(window, "Answer00", true).Font };
            fixed (byte* text = Encoding.ASCII.GetBytes(said + "\0")) wrap.Wrap(text, (int)(button.GetBoundingBox().Extent.X * 2f * 0.95f), 0);
            Say(window, "Well?", (1, said));
            Assert.Equal(Encoding.ASCII.GetString(EnbGadget.TextOf(wrap.Line(0))).TrimEnd() + (wrap.LineCount > 1 ? "..." : ""), Answers(window, true).Replace(" ...", "..."));
            seen.Add(wrap.LineCount);
            wrap.Destruct();
        }
        Assert.Contains(2, seen);
        button.ReleaseRef();
        s_sounds.Clear();
        window.Open(); // it is
        Assert.Empty(s_sounds);
        // More than five: the others are not shown. One that is not there, and the skills: reported.
        Say(window, "Well?", (1, "a"), (2, "b"), (3, "c"), (4, "d"), (5, "e"), (6, "f"));
        Assert.Equal("a|b|c|d|e", Answers(window, true));
        Say(window, "Well?", (1, "a"));
        s_sounds.Clear();
        Assert.True(window.OnAction(12)); // the back of the window
        Assert.Empty(rig.Said);
        Assert.True(window.OnAction(2) && window.OnAction(8) && window.OnAction(0));
        Assert.Empty(s_sounds);
        Assert.Equal([$"{0x260}", $"{0x260}", $"{0x25C}"], rig.Said);
        rig.Said.Clear();
        // The player goes: the server closes it.
        s_sounds.Clear();
        Assert.True(window.OnAction(11));
        Frame(rig, station);
        Assert.Equal((true, -26, "Roll_Select02b.wav"), (window.Open7C, world.TalkActions[^1], s_sounds[0]));
        world.TalkActions.Clear();
        window.Do(-7);
        Assert.Equal(-7, window.Ends158);
        Frame(rig, station);
        Assert.False(window.Open7C);
        Assert.Equal([-26], world.TalkActions);
        Say(window, "You again.");
        Assert.Equal((true, 0), (window.Open7C, window.Ends158));
        window.Do(1);
        window.Do(3);
        Assert.Equal("xxxx", Buttons(window));
        window.Do(2);
        window.Do(4);
        Assert.Equal("xx--", Buttons(window));
        window.Do(0);
        window.Do(8);
        Assert.Equal((-30, $"{0x1D6}|500"), (window.Ends158, string.Join("|", rig.Said)));
        rig.Said.Clear();
        window.Show(null);
        Assert.Equal([$"{0x18B}"], rig.Said);
        rig.Said.Clear();
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatHeSellsTakesItsPlace() => With((rig, world, station) =>
    {
        world.AddPlayer();
        var windows = new EnbAnalyzeWindowTests.Windows();
        world.PlayerWindows1284 = windows;
        windows.AnyOpen = true;       // the hold, which the vendor opens
        var window = Make(world, station, true);
        Say(window, "What do you want?", (4, "Nothing"));
        window.Do(3);
        world.TalkActions.Clear();
        // By the button: the talk is closed, not over, and goes on when the player closes the vendor.
        s_sounds.Clear();
        Assert.True(window.OnAction(9));
        var vendor = window.Vendor15C!;
        Assert.Equal((false, true, true, 3, "Roll_Select02b.wav"), (window.Open7C, vendor.Open7C, window.IsVendorOpen, vendor.Count3C, s_sounds[0]));
        Assert.Same(station, vendor.View48);
        Assert.Empty(world.TalkActions);
        rig.Said.Clear(); // a vendor who has nothing
        for (int i = 0; i < 3; i++) Frame(rig, station);
        Assert.False(window.Open7C);
        // The server says more: it stays closed, and what he says is there afterwards.
        Say(window, "Cheap!", (5, "No"));
        Assert.False(window.Open7C);
        vendor.Close();
        Frame(rig, station);
        Assert.Equal((true, false, "Cheap!|||||", "No", 2), (window.Open7C, window.IsVendorOpen, Said(window, true), Answers(window, true), vendor.Count3C));
        Assert.Empty(world.TalkActions);
        // By the server, while they talk: the same.
        window.Do(5);
        vendor.Close();
        Frame(rig, station);
        Assert.Equal((true, "No"), (window.Open7C, Answers(window, true))); // the answers are there again
        window.Do(5);
        Assert.Same(vendor, window.Vendor15C);
        Assert.True(window.IsVendorOpen && vendor.Open7C);
        // The server ends the talk: the vendor goes too.
        window.Do(-7);
        Frame(rig, station);
        Frame(rig, station);
        Assert.False(window.Open7C || vendor.Open7C || window.IsVendorOpen);
        Assert.Equal([-26], world.TalkActions);
        world.TalkActions.Clear();
        // By the server, without a talk: it is over with the vendor.
        window.Do(5);
        Assert.True(window.IsVendorOpen);
        Frame(rig, station);
        vendor.Close();
        Frame(rig, station);
        Frame(rig, station);
        Assert.Equal((false, false, -26), (window.Open7C, window.IsVendorOpen, window.Ends158));
        Assert.Equal([-26], world.TalkActions);
        // Closed with the vendor in its place.
        window.Do(5);
        Assert.True(vendor.Open7C);
        window.Close();
        Assert.False(window.Open7C || vendor.Open7C || window.IsVendorOpen);
        // All of it at once.
        window.Do(5);
        window.CloseAll();
        Assert.False(window.Open7C || vendor.Open7C || window.IsVendorOpen);
        Say(window, "Hello.");
        window.CloseAll();
        Assert.False(window.Open7C);
        window.Do(5);
        window.SetView(null, false);
        Assert.Null(vendor.View48);
        Assert.False(vendor.Open7C);
        window.Release();
        Assert.Equal(0, vendor.Count3C);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhoSpeaksIsSeen() => With((rig, world, station) =>
    {
        world.AddPlayer();
        EnbItemsTestWorld.Set(&((EnbLocalPlayerAuxData*)world.Tree)->PIPAvatarID, 7);
        var (personalities, tutorial, definitions) = (EnbPersonalityManager.Current, EnbTutorialManager.Current, new EnbReadFiles());
        EnbReadFiles.Looks = null;
        EnbTutorialManager.SetCurrent(new EnbTutorialManager(rig.Files));
        EnbPersonalityManager.SetCurrent(new EnbPersonalityManager(rig.Files));
        try
        {
            var window = (EnbSpaceTalkWindow)Make(world, station, false);
            Say(window, "Hello.", (1, "Hello"));
            var place = window.Mesh84.Model1C!.GetSubObjectByName("PICTURE");
            Assert.NotNull(place);
            Assert.Same(place, window.Picture180!.Place10);
            place.ReleaseRef();
            Frame(rig, station);
            Assert.Equal([7u], world.AskedPeople);
            Assert.Equal(" ", Rig.TextOf(Element(window, "NAME", false)));
            var person = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 1, 1, null);
            world.People[7] = person;
            Frame(rig, station);
            Assert.Same(person, window.Picture180.Person2C);
            byte* name = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
            int length = EnbClientAvatarData.FullName(person.AvatarData, name);
            Assert.Equal(Encoding.Latin1.GetString(name, length).TrimEnd(), Text(window, "NAME"));
            person.FE4++; // as if a frame had been drawn
            Frame(rig, station);
            window.Close();
            Assert.Null(window.Picture180.Person2C);
            Assert.Equal(" ", Rig.TextOf(Element(window, "NAME", false)));
            // The server ends it: nobody is seen any more in the same frame.
            Say(window, "Hello.", (1, "Hello"));
            person.FE4++;
            Frame(rig, station);
            Assert.Same(person, window.Picture180.Person2C);
            window.Do(-7);
            person.FE4++;
            Frame(rig, station);
            Assert.Equal((false, true), (window.Open7C, window.Picture180.Person2C is null));
            window.Load(); // a second time
            Assert.Equal($"{0x66}", rig.Said[^1]);
            Free(window);
            world.People.Clear();
            person.ReleaseRef();
            rig.Said.Clear();
        }
        finally
        {
            EnbPersonalityManager.SetCurrent(personalities);
            EnbTutorialManager.SetCurrent(tutorial);
            definitions.Dispose();
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AWholeAnswerIsShownBesideTheMouse() => With((rig, world, station) =>
    {
        var window = Make(world, station, true);
        string answer = string.Join(' ', Enumerable.Repeat("a long answer", 12));
        Say(window, "Well?", (4, "Yes"), (5, answer), (6, answer));
        Frame(rig, station);
        rig.Said.Clear();
        var full = window.Full168!;
        Assert.Equal((-1, 0, false), (window.Shown174, full.RowCount, full.GetScene() is not null));
        // On a short one: nothing. On a long one: all its lines, in the scene.
        window.GetAnswer(0)!.Flags2C |= 0xC;
        window.Step();
        Assert.Equal((0, 0), (window.Shown174, full.RowCount));
        window.GetAnswer(0)!.Flags2C &= ~8u;
        window.GetAnswer(1)!.Flags2C |= 0xC;
        window.Step();
        int rows = full.RowCount;
        Assert.Equal((1, true), (window.Shown174, rows > 1 && full.GetScene() is not null));
        // Its middle on that of the button, inside the screen.
        var (at, middle, size) = (window.GetAnswer(1)!.Object30!.GetBoundingBox().Center, full.GetMiddle(), full.GetGivenSize());
        Assert.Equal((MathF.Max(at.X, -315f + size.X / 2f), MathF.Max(at.Y, -235f + size.Y / 2f)), (middle.X, middle.Y), (a, b) => MathF.Abs(a.Item1 - b.Item1) < 0.01f && MathF.Abs(a.Item2 - b.Item2) < 0.01f);
        window.Step();
        Assert.Equal(rows, full.RowCount);
        // Given: it goes with the answers.
        window.OnAction(2);
        Assert.Equal((-1, 0, false), (window.Shown174, full.RowCount, full.GetScene() is not null));
        window.GetAnswer(1)!.Flags2C &= ~8u;
        Free(window);
        rig.Said.Clear(); // the style without a name of its own
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatHeSaysIsTakenOnce() => With((rig, world, station) =>
    {
        var window = Make(world, station, true);
        static string? Words(EnbTalkWindow window) => window.TakeHisWords() is { } words ? Encoding.ASCII.GetString(words) : null;
        Assert.Null(Words(window));
        Say(window, "One. /wave Two.");
        Assert.Equal("One. /wave Two. \0", Words(window)); // with what is for the person
        Assert.Null(Words(window));
        // Nobody asked for the first page: it is gone with the second.
        string words = string.Join(' ', Enumerable.Range(0, 120).Select(i => $"word{i:000}"));
        Say(window, words, (5, "Yes"));
        window.OnAction(7);
        string second = Words(window)!;
        Assert.DoesNotContain("word000", second);
        Assert.StartsWith(Text(window, "Talk00", true), second);
        // Nothing said and nothing to answer: he goes on by himself, whatever the player told him last.
        while (window.MoreDC!.IsEnabled()) window.OnAction(7);
        Assert.True(window.OnAction(1));
        Frame(rig, station);
        Say(window, "");
        Frame(rig, station);
        Assert.Equal([5, 0], world.TalkActions);
        Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItLeavesNothingBehindAndAFrameMakesNoGarbage() => With((rig, world, station) =>
    {
        world.AddPlayer();
        string answer = string.Join(' ', Enumerable.Repeat("a long answer", 12));
        void Round(int i)
        {
            var window = Make(world, station, i % 2 == 0);
            Say(window, answer + answer + answer, (4, "Yes"), (5, answer));
            window.OnAction(7);
            Frame(rig, station);
            Say(window, "Well?", (4, "Yes"), (5, answer));
            window.GetAnswer(1)!.Flags2C |= 0xC;
            window.Step();
            window.GetAnswer(1)!.Flags2C &= ~8u;
            window.OnAction(1);
            Frame(rig, station);
            window.Do(5);
            Frame(rig, station);
            Free(window);
            world.TalkActions.Clear();
            world.AskedPeople.Clear();
            s_sounds.Clear();
            rig.Said.Clear();
        }
        uint Used() => EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        for (int i = 0; i < 30; i++) Round(i);
        var before = (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C!.GroupCount);
        for (int i = 0; i < 60; i++) Round(i);
        Assert.Equal(before, (Used(), EnbManagedHandles.Live, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread, station.Gadgets2C.GroupCount));

        var open = Make(world, station, true);
        Say(open, "Well?", (4, "Yes"), (5, answer));
        for (int i = 0; i < 6; i++) Frame(rig, station);
        EnbAllocations.None(300, () => Frame(rig, station));
        Free(open);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsLetGoIsGone() => With((rig, world, station) =>
    {
        world.AddPlayer();
        var windows = new EnbAnalyzeWindowTests.Windows();
        world.PlayerWindows1284 = windows;
        windows.AnyOpen = true;
        var window = Make(world, station, true);
        Say(window, "Well?", (4, "Yes"));
        // Closed, the buttons at the side are off.
        window.Do(1);
        window.Do(3);
        window.Close();
        Assert.False(window.SkillE0!.IsEnabled() || window.TradeE4!.IsEnabled());
        // The button of the next page says beside the mouse what it is.
        Say(window, "Well?");
        string more = Tooltip(window.MoreDC!);
        window.Do(6);
        string done = Tooltip(window.MoreDC!);
        Assert.NotEqual(more, done);
        Assert.DoesNotContain("not found", more + done);
        window.Close();
        Say(window, "Well?");
        Assert.Equal(more, Tooltip(window.MoreDC!));

        // A speech that is stopped is let go of.
        var device = EnbMiles.Device;
        EnbMiles.Device = new RecordingMilesDevice();
        try
        {
            var sound = EnbAudibleSound.Construct(EnbRetailHeap.AllocateMemory<EnbAudibleSound>());
            EnbHeapRefCountClass.AddRef(&sound->Base.Counted);
            typeof(EnbTalkWindow).GetField("_sound12C", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.SetValue(window, System.Reflection.Pointer.Box(sound, typeof(EnbAudibleSound*)));
            Assert.True(window.Speech12C == sound);
            Assert.Equal(2, sound->Base.Counted.RefCount);
            Say(window, "And?");
            Assert.True(window.Speech12C == null);
            Assert.Equal(1, sound->Base.Counted.RefCount);
            EnbHeapRefCountClass.ReleaseRef(&sound->Base.Counted);
        }
        finally { EnbMiles.Device = device; }

        // The vendor asked for twice: reported, and counted once.
        window.Do(5);
        var vendor = window.Vendor15C!;
        int held = vendor.Count3C;
        rig.Said.Clear();
        window.Do(5);
        Assert.Contains($"{0x32C}", rig.Said);
        Assert.Equal(held, vendor.Count3C);
        // All closed at once: the server hears that the player goes.
        world.TalkActions.Clear();
        window.CloseAll();
        Assert.Equal([-26], world.TalkActions);
        Assert.False(window.IsVendorOpen);
        Free(window);
        Assert.Equal(0, vendor.Count3C);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void FromOneWholeAnswerToTheNext() => With((rig, world, station) =>
    {
        var window = Make(world, station, true);
        string answer = string.Join(' ', Enumerable.Repeat("a long answer", 12));
        Say(window, "Well?", (4, "Yes"), (5, answer), (6, answer));
        Frame(rig, station);
        var full = window.Full168!;
        window.GetAnswer(1)!.Flags2C |= 0xC;
        window.Step();
        int rows = full.RowCount;
        Assert.True(rows > 1);
        // As wide as its lines.
        Assert.True(full.GetSize().X > window.Widths.Answer * 0.5f, $"{full.GetSize()} {window.Widths}");
        // The mouse stays: nothing is made anew.
        EnbAllocations.None(100, window.Step);
        window.GetAnswer(1)!.Flags2C &= ~8u;
        window.GetAnswer(2)!.Flags2C |= 0xC;
        window.Step();
        Assert.Equal((2, rows), (window.Shown174, full.RowCount));
        var picture = full.GetScene();
        Assert.NotNull(picture);
        window.GetAnswer(2)!.Flags2C &= ~8u;
        window.Step();
        Assert.Equal((-1, 0, true), (window.Shown174, full.RowCount, full.GetScene() is null));
        window.Close();
        Free(window);
        rig.Said.Clear(); // the style without a name of its own
    });
}
