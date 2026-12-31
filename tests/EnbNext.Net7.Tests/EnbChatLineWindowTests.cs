using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The window of the chat (ui_chat_window.cpp, ui_chat_window_split.cpp and their base) with its three installed models.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbChatLineWindowTests
{
    internal sealed class Client : EnbSClient;

    internal sealed class View : EnbClientView;

    /// <summary>A client with the player's keys, a view, what was said and the typed line.</summary>
    internal sealed class World : IDisposable
    {
        public readonly Rig Rig;
        public readonly Client Client = new();
        public readonly View View = new();
        public readonly EnbOptionsManager Options = EnbStarMapPipTests.Options();
        public readonly EnbChatLog Log;
        public readonly EnbChatGadget Input;
        private readonly IEnbControlKeys? _savedKeys = EnbChatGadget.Keys;
        private readonly (EnbInputEvent, uint) _savedEvent = (EnbGadget.LastEvent, EnbGadget.EventFlags);

        public World(Rig rig)
        {
            Rig = rig;
            rig.Pass(10);
            Client.Options = Options;
            foreach (var name in new[] { "Chat_Status_IC", "Channel_Broadcast", "Chat_Tell", "Channel_Group", "Channel_Local", "Channel_Guild" }) Options.FindBoolean(Encoding.ASCII.GetBytes(name))->Value = 1;
            Assert.True(EnbControlKeysManager.Add(Client, rig.Files));
            EnbChatGadget.Keys = EnbControlKeysManager.Instance;
            View.InitializeClientViewRenderResources();
            Log = new EnbChatLog(500, Options);
            Input = new EnbChatGadget(Client);
            EnbGadget.EventFlags = 0;
            rig.Said.Clear();
        }

        public EnbSplitChatWindow Make(int kind, bool open = true)
        {
            var window = new EnbSplitChatWindow(Client, Log, Input, kind);
            window.Load();
            window.SetView(View, open);
            return window;
        }

        public static void Free(EnbSplitChatWindow window)
        {
            window.SetView(null, false);
            window.Release();
        }

        /// <summary>A line that is nowhere freed: one for the process.</summary>
        internal static readonly EnbHeapString Line = Make("another line");

        private static EnbHeapString Make(string words)
        {
            EnbHeapString text = default;
            fixed (byte* bytes = Encoding.Latin1.GetBytes(words + "\0")) text.Construct(bytes);
            return text;
        }

        public void Say(int kind, string words)
        {
            EnbHeapString text = default;
            fixed (byte* bytes = Encoding.Latin1.GetBytes(words + "\0")) text.Construct(bytes);
            Log.Add(kind, in text);
            text.Destruct();
        }

        public void Type(string words)
        {
            Input.SetActive(true);
            fixed (byte* bytes = Encoding.Latin1.GetBytes(words + "\0")) Input.SetText(bytes, false);
            Input.Changed38 = true;
        }

        public void Frame(EnbSplitChatWindow window)
        {
            Rig.Pass(16);
            var sort = new EnbLocalInterfaceSort(window);
            window.Step();
            sort.Close();
        }

        public void Dispose()
        {
            EnbGadget.Destroy(Input);
            Log.Destruct();
            View.ReleaseClientViewRenderResources();
            View.Destroy();
            (EnbGadget.LastEvent, EnbGadget.EventFlags) = _savedEvent;
            EnbControlKeysManager.Remove(Client);
            EnbControlKeysManager.Forget();
            EnbChatGadget.Keys = _savedKeys;
        }
    }

    /// <summary>The texts of a rectangle that are on the screen, from the top.</summary>
    private static string[] Seen(EnbChatWindow window, int pane)
    {
        var seen = new List<(float, string)>();
        foreach (var text in window.PanesA8[pane].Lines18.Texts7C)
        {
            if (text.PeekScene() is not null) seen.Add((text.Transform.M24, Rig.TextOf(text)));
        }
        return [.. seen.OrderByDescending(x => x.Item1).Select(x => x.Item2)];
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    public void Its_parts_are_in_the_installed_model(int kind, int panes) => Rig.With(rig =>
    {
        using var world = new World(rig);
        var window = world.Make(kind);
        Assert.Empty(rig.Said); // every bone, animation, slider, text and key is there
        Assert.Equal(panes, window.PanesA8.Length);
        Assert.NotNull(window.BoxD4);
        Assert.NotNull(window.DestinationDC);
        Assert.NotNull(window.HeightF4!.Object30);
        Assert.Equal(kind != 0, window.Parting108!.Object30 is not null);
        Assert.True(window.Keys4C.Count > 0, "keys " + window.Keys4C.Count);
        foreach (var pane in window.PanesA8)
        {
            Assert.NotNull(pane.Slider.Thumb6C);
            Assert.True(pane.TopLeft10 != 0 && pane.BottomRight14 != 0);
            Assert.True(pane.Rectangle00.Z - pane.Rectangle00.X > 50f && pane.Rectangle00.Y > pane.Rectangle00.W, pane.Rectangle00.ToString());
            Assert.Equal(pane.Rectangle00, pane.Lines18.Rectangle64);
        }
        window.ToggleHidden();
        var hidden = new List<string>();
        foreach (var name in new[] { "NEW_FRAME01", "center bar", "bar_cargo00", "bar_cargo01" })
        {
            if (window.Model84!.GetSubObjectByName(name) is not { } part) continue;
            if (part.IsHidden()) hidden.Add(name);
            part.ReleaseRef();
        }
        Assert.Equal(kind == 0 ? ["NEW_FRAME01", "bar_cargo00"] : ["NEW_FRAME01", "center bar", "bar_cargo00", "bar_cargo01"], hidden);
        Assert.Equal((true, false, false), (window.HiddenE4, window.HeightF4.IsEnabled(), kind != 0 && window.Parting108.IsEnabled()));
        window.OnAction(6);
        Assert.Equal((false, true, kind != 0), (window.HiddenE4, window.HeightF4.IsEnabled(), kind != 0 && window.Parting108.IsEnabled()));
        window.Close();
        Assert.Equal(0, window.Keys4C.Count);
        World.Free(window);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void What_was_said_stands_in_its_rectangle() => Rig.With(rig =>
    {
        using var world = new World(rig);
        world.Client.ChatColours13CC[1] = new Vector3(0.5f, 0.25f, 0.125f);
        world.Say(1, "of the game");
        world.Say(9, "of the player");
        world.Say(-5, "of nobody");
        world.Say(9, "of the player again");
        var window = world.Make(2);
        Assert.Equal(["220"], rig.Said); // the kind that is none
        rig.Said.Clear();
        for (int i = 0; i < 12; i++) world.Frame(window);
        Assert.Equal(["  of the player", "  of the player again"], Seen(window, 0).Select(x => " " + x));
        Assert.Equal([" of the game"], Seen(window, 1));
        Assert.Equal(new Vector4(0.5f, 0.25f, 0.125f, 1f), window.PanesA8[1].Lines18.Texts7C.ToArray().Single(x => x.PeekScene() is not null).Colour494);
        world.Say(1, "newest");
        window.ShowNewest();
        world.Frame(window);
        Assert.Equal([" of the game", " newest"], Seen(window, 1));
        world.Options.FindBoolean("Channel_Guild"u8)->Value = 0;
        world.Say(8, "not shown");
        window.ShowNewest();
        Assert.Equal((2, 2), (window.PanesA8[0].Lines18.Count, window.PanesA8[1].Lines18.Count));
        world.Say(24, "no kind");
        window.ShowNewest();
        Assert.Equal(["415"], rig.Said);
        rig.Said.Clear();

        // The keys scroll the first rectangle.
        for (int i = 0; i < 40; i++)
        {
            world.Say(9, "line " + i);
            window.ShowNewest();
        }
        var lines = window.PanesA8[0].Lines18;
        int page = (int)lines.Page48;
        Assert.Equal(0, lines.Back4C);
        foreach (var (id, back) in new[] { (4, 1), (4, 2), (5, 1), (2, 1 + page), (3, 1) })
        {
            Assert.True(window.OnAction(id));
            Assert.Equal(back, lines.Back4C);
        }
        window.PanesA8[0].Slider.SetValue(0f, true);
        Assert.True(window.OnAction(8));
        Assert.Equal(lines.Count - page, lines.Back4C);
        Assert.False(window.OnAction(11));
        Assert.True(window.OnAction(10));
        Assert.Equal(["317"], rig.Said);
        Assert.False(window.Command("/chat extra 2\0"u8));
        Assert.True(lines.Texts7C.Length >= page + 4);
        window.FontChanged();
        world.Frame(window);
        Assert.Equal(lines.Count - page, lines.Back4C);
        World.Free(window);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Its_size_goes_with_the_corners_and_into_the_options() => Rig.With(rig =>
    {
        using var world = new World(rig);
        foreach (var (kind, name) in new[] { (0, "ChatWinSplit_None"), (1, "ChatWinSplit_Vert"), (2, "ChatWinSplit_Horz") })
        {
            var size = world.Options.FindInteger(Encoding.ASCII.GetBytes(name + "Size"));
            var split = world.Options.FindInteger(Encoding.ASCII.GetBytes(name + "Split"));
            Assert.True(size != null && split != null, name);
            var window = world.Make(kind);
            Assert.Equal(((uint)size->Value, (uint)split->Value), (window.SizeF8, window.Split10C));
            var was = window.PanesA8[0].Rectangle00;
            uint before = window.SizeF8, at = window.Split10C;
            // The height.
            (window.HeightF4!.Held88, window.HeightF4.Height6C) = (true, before + 40.75f);
            world.Frame(window);
            window.HeightF4.Held88 = false;
            Assert.Equal((before + 40, at), (window.SizeF8, window.Split10C));
            var now = window.PanesA8[0].Rectangle00;
            Assert.True(now.Y - now.W != was.Y - was.W || kind == 2, $"{was} {now}");
            Assert.Equal(now, window.PanesA8[0].Lines18.Rectangle64);
            (window.HeightF4.Held88, window.HeightF4.Height6C) = (true, 5000f);
            world.Frame(window);
            window.HeightF4.Held88 = false;
            Assert.Equal(window.HeightF4.MostHeight7C + 1f, window.SizeF8);
            Assert.InRange(window.SizeF8, before + 41, 360u);
            // Where it is parted.
            var corner = window.Parting108!;
            uint most = window.SizeF8;
            if (kind != 0)
            {
                (corner.Held88, corner.Width68, corner.Height6C) = (true, 60.5f, 60.5f);
                world.Frame(window);
                corner.Held88 = false;
                Assert.Equal(60u, window.Split10C);
                Assert.Equal(kind == 1 ? most : Math.Min(most - at + 60, most), window.SizeF8);
                Assert.NotEqual(window.PanesA8[0].Rectangle00, window.PanesA8[1].Rectangle00);
                Assert.Equal(kind == 1, corner.LeastWidth70 > 0f && corner.MostWidth78 > corner.LeastWidth70);
                // Once more: the model moves with it, and of two above each other the lower one keeps its height.
                var (first, height) = (window.PanesA8[0].Rectangle00, window.SizeF8);
                (corner.Held88, corner.Width68, corner.Height6C) = (true, 90.5f, 25.5f);
                world.Frame(window);
                Assert.Equal(kind == 1 ? (height, 90u) : (height - 35, 25u), (window.SizeF8, window.Split10C));
                Assert.NotEqual(first, window.PanesA8[0].Rectangle00);
                (corner.Width68, corner.Height6C) = (60.5f, 5000f);
                world.Frame(window);
                corner.Held88 = false;
                Assert.Equal(kind == 1 ? 60u : window.SizeF8, window.Split10C);
                (corner.Held88, corner.Height6C) = (true, 60.5f);
                world.Frame(window);
                corner.Held88 = false;
            }
            // The right button: the default, and back; the left one does nothing.
            uint had = window.SizeF8, parted = window.Split10C;
            EnbGadget.EventFlags = 1;
            Assert.True(window.OnAction(0x65) && window.OnAction(0x66));
            Assert.Equal((had, parted), (window.SizeF8, window.Split10C));
            EnbGadget.EventFlags = 0x10;
            Assert.True(window.OnAction(0x65));
            Assert.Equal((uint)size->Default, window.SizeF8);
            Assert.True(window.OnAction(0x65));
            Assert.Equal(had, window.SizeF8);
            if (kind != 0)
            {
                Assert.True(window.OnAction(0x66));
                Assert.Equal(Math.Min((uint)split->Default, kind == 2 ? had : uint.MaxValue), window.Split10C);
                Assert.True(window.OnAction(0x66));
                Assert.Equal(parted, window.Split10C);
            }
            World.Free(window);
            Assert.Equal((had, parted), ((uint)size->Value, (uint)split->Value));
            window = world.Make(kind, false);
            Assert.Equal((had, parted), (window.SizeF8, window.Split10C));
            World.Free(window);
        }
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_typed_line_stands_in_its_box() => Rig.With(rig =>
    {
        using var world = new World(rig);
        world.Options.FindBoolean("Channel_Guild"u8)->Value = 0;
        world.Say(8, "what is switched off is left out, without a report");
        var window = world.Make(0);
        Assert.Equal((0, 10, 9), (window.PanesA8[0].Lines18.Count, window.TextB8!.GetStaticSortLevel(), window.CaretD8!.GetStaticSortLevel()));
        Assert.Same(window.DestinationTextE0, window.DestinationDC!.Text34);
        bool[] Shown() => [window.TextB8!.PeekScene() is not null, !window.BoxD4!.IsHidden(), window.DestinationDC!.IsEnabled(), window.CaretD8!.PeekScene() is not null];
        world.Frame(window);
        Assert.Equal([false, false, false, false], Shown());
        Assert.False(window.IsTyping);
        world.Type("hello");
        world.Frame(window);
        Assert.Equal([true, true, true, true], Shown());
        Assert.Equal((true, "hello", false), (window.IsTyping, Rig.TextOf(window.TextB8!), world.Input.Changed38));
        window.TextB8!.SetTextWidgetText("left alone\0"u8, 0);
        world.Frame(window);
        Assert.Equal("left alone", Rig.TextOf(window.TextB8)); // made only when something was typed
        window.SetDestination("Broadcast\0"u8);
        Assert.Equal("Broadcast", Rig.TextOf(window.DestinationTextE0!));
        // Longer than the box: the end is seen, for the cursor stands there.
        world.Type(string.Concat(Enumerable.Repeat("abcdefghij", 14)) + "THE END");
        world.Frame(window);
        var shown = Rig.TextOf(window.TextB8!);
        Assert.True(shown.EndsWith("THE END") && shown.Length < 147, shown);
        int pressed = 0;
        EnbSignalHandler<EnbChatWindowEvent> heard = (object _, ref EnbChatWindowEvent e, nuint _, object? sender) => pressed += e.What == 1 && ReferenceEquals(sender, window) ? 1 : 100;
        EnbSignalMap.Windows.Connect(window.Key, this, heard);
        window.OnAction(1);
        EnbSignalMap.Windows.Disconnect(window.Key, this, heard);
        Assert.Equal(1, pressed);
        window.Close();
        Assert.Equal((false, false), (window.TextB8!.PeekScene() is not null, window.CaretD8!.PeekScene() is not null));
        window.Open();
        Assert.True(window.TextB8.PeekScene() is not null);
        world.Input.SetActive(false);
        world.Frame(window);
        Assert.Equal([false, false, false, false], Shown());
        window.OpenInput(false);
        world.Frame(window);
        Assert.Equal([true, true, true, true], Shown());
        World.Free(window);
        Assert.Empty(rig.Said);
    });

    /// <summary>What was typed is written anew when the window gets another size and when it is opened again, though no key was pressed; and a new window has it at once.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void The_typed_line_goes_with_the_window() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var window = world.Make(1);
        world.Type("hello");
        world.Frame(window);
        var place = window.TextB8!.Transform;
        window.TextB8.SetTextWidgetText("old\0"u8, 0);
        (window.HeightF4!.Held88, window.HeightF4.Height6C) = (true, window.SizeF8 + 40.75f);
        world.Frame(window);
        window.HeightF4.Held88 = false;
        Assert.Equal("hello", Rig.TextOf(window.TextB8));
        Assert.False(world.Input.Changed38);
        window.Close();
        window.TextB8.SetTextWidgetText("old\0"u8, 0);
        window.Open();
        Assert.Equal("hello", Rig.TextOf(window.TextB8));
        World.Free(window);
        window = world.Make(1);
        Assert.Equal("hello", Rig.TextOf(window.TextB8!));
        World.Free(window);
        Assert.Empty(rig.Said);
    });

    private static bool Hidden(EnbSplitChatWindow window, string name)
    {
        var part = window.Model84!.GetSubObjectByName(name);
        Assert.NotNull(part);
        bool hidden = part.IsHidden();
        part.ReleaseRef();
        return hidden;
    }

    /// <summary>The typed line stands in the middle of the left edge of its box, whose corners are two bones; the button is seen as long as the player types; its text is there at once, without an effect; and the sliders are the
    /// gadgets from 8 on.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void Its_line_its_button_and_its_sliders() => Rig.With(rig =>
    {
        int files = EnbInterfaceLayoutMap.Instance!.Files.Find("fc_chat.ini")?.UseCount ?? 0;
        using var world = new World(rig);
        var window = world.Make(1);
        Assert.Equal(files + 1, EnbInterfaceLayoutMap.Instance.Files.Find("fc_chat.ini")?.UseCount);
        world.Frame(window);
        Assert.True(window.DestinationDC!.Object30!.IsHidden());
        world.Type("hello");
        world.Frame(window);
        Assert.False(window.DestinationDC.Object30.IsHidden());
        var from = window.Model84!.GetBoneTransform("chat_vp_tl");
        var to = window.Model84.GetBoneTransform("chat_vp_br");
        Assert.NotEqual((from.M14, from.M24), (to.M14, to.M24));
        Assert.Equal((from.M14, (from.M24 - to.M24) * 0.5f + to.M24), (window.TextB8!.Transform.M14, window.TextB8.Transform.M24));
        Assert.Equal(to.M24, window.LowerEdgeC8);
        window.DestinationTextE0!.Byte404 = 1; // its effect is through
        window.SetDestination("Group\0"u8);
        Assert.Equal(("Group", 1), (Rig.TextOf(window.DestinationTextE0), window.DestinationTextE0.Byte404));
        foreach (var pane in window.PanesA8)
        {
            for (int i = 0; i < 60; i++) pane.Lines18.Add(Vector3.One, in World.Line);
            Assert.Equal(0, pane.Lines18.Back4C);
            pane.Slider.SetValue(0f, true);
            var e = new EnbInputEvent { Key = (ushort)pane.Slider.GetNumber() };
            Assert.True(world.View.Dispatcher04.Dispatch(in e));
            Assert.True(pane.Lines18.Back4C > 0);
        }
        world.Input.SetActive(false);
        world.Frame(window);
        Assert.True(window.DestinationDC.Object30.IsHidden());
        World.Free(window);
        Assert.Equal(files, EnbInterfaceLayoutMap.Instance.Files.Find("fc_chat.ini")?.UseCount ?? 0);
        Assert.Empty(rig.Said);
    });

    /// <summary>The corners are where their sizes say, one unit of the screen for a frame of the animation; the parts of the model go along at once; the animation has no more in it than its one or two; and a corner's model is its own but for
    /// the points.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void The_corners_stand_where_the_sizes_say() => Rig.With(rig =>
    {
        using var world = new World(rig);
        for (int kind = 0; kind < 3; kind++)
        {
            var window = world.Make(kind);
            var animation = (EnbHAnimComboClass)typeof(EnbSplitChatWindow).GetField("_animationEC", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(window)!;
            foreach (var (size, split) in new[] { (100f, 40f), (150f, 60f), (150f, 90f) })
            {
                (window.HeightF4!.Held88, window.HeightF4.Height6C) = (true, size);
                world.Frame(window);
                window.HeightF4.Held88 = false;
                if (kind != 0)
                {
                    (window.Parting108!.Held88, window.Parting108.Width68, window.Parting108.Height6C) = (true, split, split);
                    world.Frame(window);
                    window.Parting108.Held88 = false;
                }
                var corner = window.HeightF4.Object30!;
                var seen = corner.Transform; // as it is, not brought up to date
                Assert.Equal(corner.GetBoneTransform(0), seen);
                Assert.Equal(window.HeightF4.StartY64 - window.SizeF8, seen.M24, 0.01f);
                Assert.Equal(kind == 0 ? 1 : 2, animation.Count);
                if (kind == 0) continue;
                seen = window.Parting108!.Object30!.Transform;
                if (kind == 1) Assert.Equal(window.Parting108.StartX60 + window.Split10C, seen.M14, 0.01f);
                else Assert.Equal(window.Parting108.StartY64 - window.Split10C, seen.M24, 0.01f);
            }
            var other = EnbW3DAssetManager.Instance!.CreateRenderObj(kind switch { 1 => "tsi05d", 2 => "tsi05e", _ => "tsi05f" })!;
            var part = other.GetSubObjectByName("GIZMO_HORIZ01")!;
            var (own, plain) = (((EnbMeshClass)window.HeightF4!.Object30!).Model!, ((EnbMeshClass)part).Model!);
            Assert.NotSame(own, plain);
            Assert.True(own.Positions == plain.Positions && own.Normals == plain.Normals);
            part.ReleaseRef();
            other.ReleaseRef();
            World.Free(window);
        }
        Assert.Empty(rig.Said);
    });

    /// <summary>Without the player's options it is as small as it gets, and says so when it keeps its sizes.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void Without_options_it_is_small() => Rig.With(rig =>
    {
        using var world = new World(rig);
        world.Client.Options = null;
        var window = world.Make(1);
        Assert.Equal((0u, 0u), (window.SizeF8, window.Split10C));
        rig.Said.Clear();
        World.Free(window);
        Assert.Equal(["88", "97"], rig.Said);
        rig.Said.Clear();
        world.Client.Options = world.Options;
    });

    private sealed class Without(Client client, EnbChatLog log, EnbChatGadget input) : EnbChatWindow(client, log, input, 0xF8)
    {
        public bool Loaded;
        public override void Load()
        {
            Loaded = LoadModel("nochat\0"u8, "fa_nochat.ini\0"u8);
            base.Load();
        }
    }

    /// <summary>The model is not there: told by the panel and by the window, and it has no parts.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void Without_a_model_it_has_nothing() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var window = new Without(world.Client, world.Log, world.Input) { Loaded = true };
        window.Load();
        Assert.Equal((false, true, true, true), (window.Loaded, window.Model84 is null, window.DestinationDC is null, window.TextB8 is null));
        Assert.Equal(["162", "119"], rig.Said);
        window.Release();
        Assert.Equal(0, window.Count3C);
        rig.Said.Clear();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void As_much_of_a_text_as_fits() => Rig.With(rig =>
    {
        using var world = new World(rig);
        var window = world.Make(0);
        var font = window.TextB8!.Font!;
        float Wide(string text) => font.ScreenTextWidth(Encoding.ASCII.GetBytes(text + "\0"), 640f);
        (string, int) Fit(string text, float width, int cursor)
        {
            byte* bytes = stackalloc byte[64];
            new Span<byte>(bytes, 64).Clear();
            Encoding.ASCII.GetBytes(text).CopyTo(new Span<byte>(bytes, 64));
            byte* shown = EnbChatWindow.Fit(bytes, width, font, ref cursor);
            return (System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)shown)!, cursor);
        }
        Assert.Equal(("abcdef", 2), Fit("abcdef", Wide("abcdef"), 2));
        Assert.Equal(("abc", 1), Fit("abcdef", Wide("abc") + 0.5f, 1));
        Assert.Equal(("de", 1), Fit("abcdef", Wide("de") + 0.5f, 4)); // the character the cursor stands on is seen
        Assert.Equal(("ef", 2), Fit("abcdef", Wide("ef") + 0.5f, 6));
        // It counts what a character is wide on a screen of 640, no wider: with a little less room than that the next one goes too.
        float Char(char c) => font.ScreenCharWidth(c, 640f);
        Assert.Equal(("abcd", 0), Fit("abcdef", Wide("abcdef") - Char('f') * (640.5f / 640f), 0));
        Assert.Equal(("cdef", 4), Fit("abcdef", Wide("abcdef") - Char('a') * (640.5f / 640f), 6));
        Assert.Empty(rig.Said);
        Assert.Equal("", Fit("abcdef", 0f, 3).Item1);
        Assert.Contains("541", rig.Said);
        rig.Said.Clear();
        World.Free(window);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_frame_makes_nothing_and_a_hundred_windows_leave_nothing() => Rig.With(rig =>
    {
        using var world = new World(rig);
        for (int i = 0; i < 60; i++) world.Say(i % 3 == 0 ? 1 : 9, "a line with a number, long enough to be two lines when the window has two rectangles beside each other: " + i);
        for (int kind = 0; kind < 3; kind++)
        {
            var window = world.Make(kind);
            world.Type("typed");
            for (int i = 0; i < 200; i++) world.Frame(window);
            EnbAllocations.None(300, () => world.Frame(window));
            world.Input.SetActive(false);
            World.Free(window);
        }
        (uint, int, int, int) before = default;
        for (int i = 0; i < 160; i++)
        {
            var window = world.Make(i % 3, i % 2 == 0);
            if (i % 2 == 1) window.Open();
            world.Frame(window);
            if (i % 5 == 0) window.Close();
            World.Free(window);
            var now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), (int)EnbSignalMap.Interface.Count, (int)world.View.Dispatcher04.Count, EnbHAnimComboEntryPool.TotalCount - EnbHAnimComboEntryPool.FreeCount);
            if (i == 59) before = now;
            else if (i > 59) Assert.True(before == now, $"{i}: {before} {now}");
        }
        Assert.Empty(rig.Said);
    });
}
