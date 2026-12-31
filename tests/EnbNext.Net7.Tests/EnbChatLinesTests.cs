using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The lines of a chat (chat_window_history.cpp, chat_window.cpp) and what was said last.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbChatLinesTests
{
    private static EnbHeapString Text(string text)
    {
        EnbHeapString made = default;
        fixed (byte* bytes = Encoding.Latin1.GetBytes(text + "\0")) made.Construct(bytes);
        return made;
    }

    private static uint Hash(string text)
    {
        uint hash = 0x811C9DC5;
        foreach (char c in text) hash = (hash ^ c) * 0x01000193;
        return hash;
    }

    private static string Bits(float value) => BitConverter.SingleToUInt32Bits(value).ToString("x");

    private sealed class Scene : IEnbSceneClass
    {
        public int References = 1;
        public readonly HashSet<EnbRenderObjClass> In = [];
        public void AddRef() => References++;
        public void ReleaseRef() => References--;
        public void AddRenderObject(EnbRenderObjClass obj)
        {
            obj.SetSceneField(this);
            Assert.True(In.Add(obj));
        }
        public void RemoveRenderObject(EnbRenderObjClass obj)
        {
            obj.ClearSceneField(this);
            Assert.True(In.Remove(obj));
        }
        public void Register(object obj, int type) { }
        public void Unregister(object obj, int type) { }
        public float ComputePointVisibility(ref EnbRenderInfoClass rinfo, Vector3 point) => 1f;
    }

    /// <summary>The same scripts as retail's own code, with the state after every line: which lines are where, with what text, colour and place, and the numbers of the slider. The slider's and the font's part in the
    /// listing's run is the simulator's own, by the formulas that their own tests hold.</summary>
    [Fact]
    public void It_does_what_the_code_of_retail_does()
    {
        using var setup = new EnbInterfaceTextTestSetup();
        Array.Clear(setup.Font.PixelWidth);
        foreach (var (letter, width) in new[] { (' ', 5), ('a', 7), ('b', 8), ('c', 6), ('d', 9), ('e', 7), ('f', 4), ('g', 8), ('h', 7), ('i', 3), ('j', 200) }) setup.Font.PixelWidth[letter] = (byte)width;
        setup.Font.PixelHeight = 13;
        setup.Font.Spacing = setup.Font.BaseSpacing = 0;
        var save = EnbRetailReport.DiagnosticManager;
        int script = 0;
        var refused = new int[9];
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => refused[script] += line == 0xC2 ? 1 : 0;
        try
        {
            foreach (var one in EnbChatLinesReplay.Script.ReplaceLineEndings("\n").Split("\n#\n")) Replay(++script, one.Split('\n'));
            Assert.Equal(8, script);
            // A message of more lines than are kept: retail says "chat_line->Is_Null()" once, in the fourth.
            Assert.Equal([0, 0, 0, 0, 1, 0, 0, 0, 0], refused);
        }
        finally { EnbRetailReport.DiagnosticManager = save; }
    }

    /// <summary>As many spaces as are 8 wide on the screen of 640, three at most.</summary>
    [Theory]
    [InlineData(2, 3)]
    [InlineData(4, 2)]
    [InlineData(5, 2)]
    [InlineData(7, 1)]
    [InlineData(20, 1)]
    public void A_line_that_goes_on_is_indented(int space, int indent)
    {
        using var setup = new EnbInterfaceTextTestSetup();
        Array.Clear(setup.Font.PixelWidth);
        (setup.Font.PixelWidth[' '], setup.Font.PixelWidth['a']) = ((byte)space, 10);
        setup.Font.PixelHeight = 13;
        setup.Font.Spacing = setup.Font.BaseSpacing = 0;
        var slider = new EnbSliderGadget(false);
        var lines = new EnbChatLines(slider, 30, 0);
        lines.SetRectangle(new Vector4(0f, 100f, 75f, 0f));
        var text = Text("aaaa aaaa");
        lines.Add(Vector3.One, in text);
        text.Destruct();
        for (int i = 0; i < 4; i++) lines.Step();
        var seen = lines.Texts7C.ToArray().Where(x => x.Line4E8 != null).OrderBy(x => x.Line4E8->Number08).Select(x => Encoding.Latin1.GetString(x.Text.Text)).ToArray();
        Assert.Equal([" aaaa", " " + new string(' ', indent) + "aaaa"], seen.Select(x => x.TrimEnd()));
        lines.Destruct();
        EnbGadget.Destroy(slider);
    }

    private static void Replay(int script, string[] steps)
    {
        var slider = new EnbSliderGadget(false);
        var scenes = new[] { new Scene(), new Scene() };
        EnbChatLines lines = null!;
        for (int at = 0; at < steps.Length; at++)
        {
            var step = steps[at];
            var words = step[9..].Split(' ');
            float Float(int i) => float.Parse(words[i], CultureInfo.InvariantCulture);
            string Rest(int i) => string.Join(' ', words[i..]);
            int answer = 0;
            slider.FlashPart_E8 = 0;
            switch (words[0])
            {
                case "make": lines = new EnbChatLines(slider, uint.Parse(words[1]), 0); break;
                case "rect": lines.SetRectangle(new Vector4(Float(1), Float(2), Float(3), Float(4))); break;
                case "scene":
                    int to = int.Parse(words[1]);
                    lines.SetScene(to < 0 ? null : scenes[to]);
                    Assert.All(scenes, (scene, i) => Assert.Equal((i == to ? 2 : 1, 0), (scene.References, scene.In.Count)));
                    break;
                case "add":
                case "end":
                {
                    var text = Text(Rest(2));
                    var colour = new Vector3(Float(1), Float(1) / 2f, 0f);
                    if (words[0] == "add") answer = lines.Add(in colour, in text);
                    else lines.AddAtEnd(in colour, in text);
                    text.Destruct();
                    break;
                }
                case "scroll": answer = lines.Scroll(int.Parse(words[1])); break;
                case "say": answer = lines.Command(Encoding.Latin1.GetBytes(Rest(1) + "\0")) ? 1 : 0; break;
                case "step": for (int i = int.Parse(words[1]); i > 0; i--) lines.Step(); break;
                case "slide":
                    slider.SetValue(Float(1), true);
                    lines.SliderMoved();
                    break;
                case "font": lines.FontChanged(); break;
                case "hide": lines.SetHidden(words[1] == "1"); break;
                case "delete":
                    lines.Destruct();
                    Assert.All(scenes, scene => Assert.Equal((1, 0), (scene.References, scene.In.Count)));
                    continue;
                default: throw new InvalidDataException(step);
            }
            var state = State(lines, slider, answer);
            Assert.True(Hash(state) == Convert.ToUInt32(step[..8], 16), $"script {script}, line {at}: {step[9..]}\n{state}");
        }
    }

    private static string State(EnbChatLines lines, EnbSliderGadget slider, int answer)
    {
        var state = new StringBuilder();
        state.AppendJoin(' ', answer, lines.Count, lines.Page48, lines.Back4C, lines.Seen50, lines.Width54, lines.Highest90, lines.Notch94, Bits(slider.Value_D4), slider.FlashPart_E8 == 5 ? 1 : 0, Bits(lines.LineHeight78));
        foreach (var text in lines.Texts7C)
        {
            var line = text.Line4E8;
            state.Append(' ').Append('|').Append(line == null ? "-" : $"{line->Number08}:{line->Flags28}:{Bits(line->Colour1C.X)}");
            state.Append(' ').Append(text.PeekScene() is null ? "out" : Bits(text.Transform.M14) + "," + Bits(text.Transform.M24));
            state.Append(' ').Append(line != null && (line->Flags28 & EnbChatLine.Changed) == 0 ? Encoding.Latin1.GetString(text.Text.Text) : "");
            if (line != null && (line->Flags28 & EnbChatLine.Changed) == 0) Assert.Equal(new Vector4(line->Colour1C, 1f), text.Colour494);
        }
        return state.ToString();
    }

    /// <summary>The slider of the installed chat window (tsi05f, bones "slider_00_min" and "slider_00_max"), and lines with the installed style beside it.</summary>
    private sealed class World : IDisposable
    {
        public readonly EnbRenderObjClass Model;
        public readonly EnbSliderGadget Slider = new(false);
        public readonly Scene Scene = new();
        public readonly EnbChatLines Lines;

        public World(Rig rig, int style = 0)
        {
            Model = rig.Assets.CreateRenderObj("tsi05f")!;
            EnbInterfaceLayoutMap.Instance!.Load(rig.Files, "fc_chat.ini\0"u8);
            Slider.Attach(Model, false, 0);
            Lines = new EnbChatLines(Slider, 100, style);
            Lines.SetScene(Scene);
            Lines.SetRectangle(new Vector4(-300f, -100f, 60f, -220f));
        }

        public void Dispose()
        {
            Lines.Destruct();
            Assert.Equal((1, 0), (Scene.References, Scene.In.Count));
            EnbGadget.Destroy(Slider);
            Model.ReleaseRef();
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void Its_styles_are_installed() => Rig.With(rig =>
    {
        foreach (int style in new[] { 0, 1 })
        {
            using var world = new World(rig, style);
            Assert.NotNull(EnbTextStyleManager.Instance!.FindStyle(Encoding.Latin1.GetBytes($"Chat_Line_{style:00}\0")));
            Assert.True(world.Lines.Page48 > 5 && world.Lines.LineHeight78 > 5f, $"{world.Lines.Page48} lines of {world.Lines.LineHeight78}");
            Assert.True(world.Lines.Width54 > 300);
            Assert.Equal((new Vector3(-120f, -160f, 0f), new Vector3(180f, 60f, 0f)), (world.Slider.WheelBox10C.Center, world.Slider.WheelBox10C.Extent));
            // At rest, hidden and seen again.
            var text = Text("seen");
            world.Lines.Add(Vector3.One, in text);
            text.Destruct();
            for (int i = 0; i < 3; i++) world.Lines.Step();
            Assert.Single(world.Scene.In);
            world.Lines.SetHidden(true);
            world.Lines.Step();
            Assert.Empty(world.Scene.In);
            Assert.False(world.Slider.Works108); // nor its slider
            world.Lines.SetHidden(false);
            world.Lines.Step();
            Assert.Single(world.Scene.In);
            Assert.True(world.Slider.Works108);
            // It says whether it has another size.
            var (page, width) = (world.Lines.Page48, world.Lines.Width54);
            world.Lines.SetSize(page, width); // its elements, of which there were four over
            Assert.False(world.Lines.SetSize(page, width));
            Assert.True(world.Lines.SetSize(page - 1, width));
            Assert.True(world.Lines.SetSize(page - 1, width - 8));
            Assert.False(world.Lines.SetSize(page - 1, width - 8));
        }
        Assert.Empty(rig.Said);
    });

    /// <summary>The exact test of the chunk: 10,000 messages, a hundred in a second at 60 frames in one, of the lengths people write; every one is made, comes in, scrolls up and leaves. Not one byte on the managed heap, and not
    /// one block more of the retail heap than before.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void A_line_that_comes_scrolls_and_leaves_makes_no_managed_byte() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var log = new EnbChatLog(100, EnbStarMapPipTests.Options());
        log.SetWindows(1);
        var texts = new EnbHeapString[37];
        var random = new Random(13);
        for (int i = 0; i < texts.Length; i++)
        {
            var words = new StringBuilder($"[Someone {i}] ");
            for (int left = random.Next(1, i % 5 == 0 ? 40 : 12); left > 0; left--) words.Append((char)('a' + random.Next(26)), random.Next(1, 9)).Append(' ');
            texts[i] = Text(words.ToString());
        }
        int message = 0, frame = 0, bad = 0;
        void Frame()
        {
            rig.Pass(frame % 3 == 0 ? 16u : 17u);
            for (frame++; message < frame * 100 / 60; message++)
            {
                ref var text = ref texts[message % texts.Length];
                log.Add(9, in text);
                ref readonly var said = ref log.FromNewest(0, out _, out int window);
                if (window != 0 || world.Lines.Add(Vector3.One, in said) == 0) bad++;
            }
            world.Lines.Step();
        }
        while (message < 1000) Frame(); // every element, every length of a text and the growth of the lines' block have been there
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        int until = message + 10_000;
        while (message % texts.Length != 0) Frame();
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        while (message < until) Frame();
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        Assert.Equal((0, 0), (bytes, bad));
        Assert.True(world.Lines.Count <= 100);
        // As many lines as before leave as many blocks as before: the same messages once more.
        while (message % (texts.Length * 5) != 0) Frame();
        uint blocks = heap->GetUsedBlocks();
        int native = EnbNativeBlock.MadeByThread;
        for (int end = message + texts.Length * 5 * 20; message < end;) Frame();
        while (message % (texts.Length * 5) != 0) Frame();
        Assert.Equal((blocks, native), (heap->GetUsedBlocks(), EnbNativeBlock.MadeByThread));
        EnbAllocations.None(300, () => world.Lines.Step());
        // All the way up and down again, line by line; the first time an element can get a longer text than it had, which needs a larger picture.
        void UpAndDown()
        {
            for (int i = 0; i < 220; i++)
            {
                world.Lines.Scroll(i < 110 ? 1 : -1);
                world.Lines.Step();
            }
        }
        for (int i = 0; i < 3; i++) UpAndDown();
        EnbAllocations.None(20, UpAndDown);
        foreach (ref var text in texts.AsSpan()) text.Destruct();
        log.Destruct();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void An_element_of_a_line() => Rig.With(rig =>
    {
        EnbInterfaceLayoutMap.Instance!.Load(rig.Files, "fc_chat.ini\0"u8);
        var element = new EnbChatLineText("Chat_Line_00\0"u8);
        Assert.Equal((10, 0), (element.GetStaticSortLevel(), (int)element.Model!.Bits & 0x10));
        var text = Text(new string('i', 0x500));
        var line = EnbChatLine.Make(1, in text, new Vector3(0.5f, 0.25f, 0.125f), EnbChatLine.First);
        text.Destruct();
        element.SetLine(line);
        Assert.Equal(2, line->RefCount);
        Assert.True(element.Build("  "u8, null));
        Assert.Equal(" " + new string('i', 0x3FE), Rig.TextOf(element));
        Assert.Equal((new Vector4(0.5f, 0.25f, 0.125f, element.Colour494.W), element.Colour494), (element.Colour494, element.Colour4A4));
        Assert.False(element.Build("  "u8, null));
        element.ReleaseRef();
        Assert.Equal(1, line->RefCount);
        EnbChatLine.Release(line);
        EnbInterfaceLayoutMap.Instance.Release(rig.Files, "fc_chat.ini\0"u8);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_of_them_leave_nothing() => Rig.With(rig =>
    {
        void One()
        {
            using var world = new World(rig);
            for (int i = 0; i < 130; i++)
            {
                var text = Text("a message of some length, so that it is more than one line of the window if the window is as narrow as this one is " + i);
                world.Lines.Add(Vector3.One, in text);
                text.Destruct();
                world.Lines.Step();
            }
            world.Lines.FontChanged();
        }
        One();
        var probe = new EnbChatLineText("Chat_Line_00\0"u8);
        int fonts = probe.Font!.RefCount;
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        var before = (heap->GetUsedBlocks(), heap->GetUsedBytes());
        for (int i = 0; i < 100; i++) One();
        Assert.Equal(fonts, probe.Font.RefCount);
        Assert.Equal(before, (heap->GetUsedBlocks(), heap->GetUsedBytes()));
        probe.ReleaseRef();
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_senseless_number_of_extra_lines_is_refused() => Rig.With(rig =>
    {
        using var world = new World(rig);
        int had = world.Lines.Texts7C.Length;
        foreach (var number in new[] { "-1", "1001", "2147483647" })
        {
            Assert.True(world.Lines.Command(Encoding.ASCII.GetBytes("/chat extra " + number + "\0")));
            Assert.Equal(had, world.Lines.Texts7C.Length);
        }
        Assert.Equal(3, rig.Said.Count);
        Assert.True(world.Lines.Command("/chat extra 1000\0"u8));
        Assert.Equal(world.Lines.Page48 + 2004, (uint)world.Lines.Texts7C.Length);
        Assert.True(world.Lines.Command("/chat extra 7"u8));
        Assert.Equal(world.Lines.Page48 + 14, (uint)world.Lines.Texts7C.Length);
        Assert.True(world.Lines.Command("/chat extra"u8)); // no number is 0
        Assert.True(world.Lines.Texts7C.Length < 100);
        Assert.False(world.Lines.Command("/chat page\0"u8));
        Assert.False(world.Lines.Command("/cha\0"u8));
        Assert.Equal(3, rig.Said.Count);
    });

    private static readonly Dictionary<int, string> Options = new()
    {
        [0] = "Chat_Status_IC", [2] = "Channel_Broadcast", [3] = "Chat_Tell", [4] = "Channel_Group", [5] = "Chat_NPC", [6] = "Chat_Tips", [7] = "Channel_Local", [8] = "Channel_Guild", [0x11] = "Chat_Errors_IC",
        [0x15] = "Chat_Warnings", [0x16] = "Chat_Attention",
    };

    [Fact]
    public void What_was_said_last_is_kept_with_its_window()
    {
        var options = EnbStarMapPipTests.Options();
        foreach (var name in Options.Values) options.FindBoolean(Encoding.ASCII.GetBytes(name))->Value = 1;
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        var log = new EnbChatLog(3, options);
        try
        {
            Assert.Equal(-1, log.GetWindow(1));
            ref readonly var none = ref log.FromOldest(0, out int kind, out int window);
            Assert.Equal((0u, 0, -1), (none.Length, kind, window));
            none = ref log.FromNewest(0, out kind, out window);
            Assert.Equal((0u, 0, -1), (none.Length, kind, window));
            log.SetWindows(2);
            string Of(uint i, bool newest)
            {
                ref readonly var text = ref newest ? ref log.FromNewest(i, out int kind, out int window) : ref log.FromOldest(i, out kind, out window);
                return $"{text} {kind} {window}";
            }
            void Say(int kind, string words)
            {
                var text = Text(words);
                log.Add(kind, in text);
                text.Destruct();
            }
            Say(1, "one");
            Say(9, "two");
            Assert.Equal(["one 1 1", "two 9 0", " 0 -1", "two 9 0", "one 1 1", " 0 -1"], [Of(0, false), Of(1, false), Of(2, false), Of(0, true), Of(1, true), Of(2, true)]);
            Say(0x17, "three");
            Say(10, "four");
            Assert.Equal(["two 9 0", "three 23 1", "four 10 0", " 0 -1", "four 10 0", "three 23 1", "two 9 0", " 0 -1"],
                [Of(0, false), Of(1, false), Of(2, false), Of(3, false), Of(0, true), Of(1, true), Of(2, true), Of(3, true)]);

            // 0067D660 for one to four windows.
            foreach (var (windows, of) in new[] { (1, "000000000000000000000000"), (2, "110001100000000001111111"), (3, "110001100000000002221212"), (4, "110001100000000002221213") })
            {
                log.SetWindows(windows);
                Assert.Equal((windows, of), (log.Windows00, string.Concat(Enumerable.Range(0, 24).Select(kind => log.GetWindow(kind)))));
            }
            // 0067DB40: the options of the kinds.
            foreach (var (of, name) in Options)
            {
                var option = options.FindBoolean(Encoding.ASCII.GetBytes(name));
                Assert.True(option != null, name);
                option->Value = 0;
                Assert.Equal([of], Enumerable.Range(0, 24).Where(kind => log.GetWindow(kind) == -1));
                option->Value = 1;
            }
            Assert.Equal((int.MaxValue, int.MaxValue), (log.GetWindow(24), log.GetWindow(-1)));
        }
        finally
        {
            log.Destruct();
            log.Destruct();
        }
        Assert.Equal(blocks, heap->GetUsedBlocks());
    }
}
