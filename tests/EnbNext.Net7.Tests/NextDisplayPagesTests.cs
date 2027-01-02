using System.Numerics;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbChatPanelTests;
using static EnbNext.Net7.Tests.EnbOptionPagesTests;
using Rect = EnbNext.Presentation.EnbUiRect;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The page of the graphics with a window to change, and Advanced Graphics, each beside the earlier client's (EnbGraphicsPanel).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextDisplayPagesTests : IDisposable
{
    private readonly EnbOptionPagesTests _around = new();
    public void Dispose() => _around.Dispose();

    private sealed class Display : IEnbNextDisplay
    {
        public readonly List<string> Did = [];
        public void Begin() => Did.Add("begin");
        public void Commit() => Did.Add("commit");
        public void Cancel() => Did.Add("cancel");
        public bool CanChoose { get; set; } = true;
        public bool IsOwn { get; set; }
        public string Character { get; set; } = "Somebody";
        public EnbDisplayChoice Size { get; set; } = new(1280, 720, EnbDisplayMode.Windowed);
        public IReadOnlyList<EnbDisplayChoice> Sizes { get; set; } = [new(2560, 1440, EnbDisplayMode.BorderlessFullscreen), new(1280, 720, EnbDisplayMode.Windowed), new(1024, 768, EnbDisplayMode.Windowed)];
        public double? UiScale { get; set; }
        public IReadOnlyList<double?> UiScales => [null, 1, 1.25, 2];
        public string? Textures { get; set; } = "";
        public IReadOnlyList<string?> TexturePacks { get; set; } = ["", null, "Better"];
        public string? Card { get; set; }
        public IReadOnlyList<(string? Key, string Name)> Cards { get; set; } = [(null, "Automatic"), ("a", "One card"), ("b", "Another card")];
        public bool IsCardAtRestart { get; set; }
        public string? Fault { get; set; }
        public EnbEnhancedGraphicsOptions Enhanced { get; set; } = new(true, false, true);
        public (bool On, int PerSecond) Foreground { get; set; } = (true, 360);
        public (bool On, int PerSecond) Background { get; set; } = (true, 60);
    }

    private static Rect RectOf(in EnbAABoxClass box) => new(320 + box.Center.X - box.Extent.X, 240 - box.Center.Y - box.Extent.Y, 2 * box.Extent.X, 2 * box.Extent.Y);
    private static Rect RectOf(EnbGadget gadget) => RectOf(((EnbRenderObjectGadget)gadget).Object30!.GetBoundingBox());
    private static Rect RectOf(EnbChatPanelBase window, string part) => RectOf(EnbOwnParts.BoxOf(window.Model84!, part));
    private static void Same(Rect here, string what, double by = .6)
        => NextFixed.Is(here.X, here.Y, here.Right, here.Bottom);

    // What is drawn of a word, which its own box does not say: its middle is in the middle of that, and it does not stand out of it; and its colour. After some frames: a text of retail's goes back to its style by itself.
    private static void Within(Stage s, EnbInterfaceTextElementRenderObj word, Rect? place, string what, Vector3 colour)
    {
        Assert.True(word.FieldE0 >= 4 && !word.IsHidden(), what);
        Span<Vector3> all = word.Model!.Positions;
        var (low, high) = (new Vector3(float.MaxValue), new Vector3(float.MinValue));
        foreach (var p in all[..word.FieldE0]) (low, high) = (Vector3.Min(low, p), Vector3.Max(high, p));
        var (x, y) = (320 + word.Transform.M14 + (low.X + high.X) / 2, 240 - word.Transform.M24 - (low.Y + high.Y) / 2);
        if (place is { } its) Assert.True(Math.Abs(x - its.Center.X) < 1.1 && Math.Abs(y - its.Center.Y) < 1.1 && high.X - low.X < its.Width + 1, $"{what}: {x} {y}, {high.X - low.X} wide, in {place}");
        else NextFixed.Is(what, x, y, high.X - low.X);
        var drawn = word.Colours[0];
        Assert.True((new Vector3(drawn.X, drawn.Y, drawn.Z) - colour).Length() < .01f, $"{what}: {drawn}");
    }

    // The lowest of what it is made of; what has 0 is drawn over everything.
    private static int LevelOf(EnbRenderObjClass part)
    {
        if (part.GetNumSubObjects() == 0) return part.GetStaticSortLevel();
        int least = int.MaxValue;
        for (int i = 0; i < part.GetNumSubObjects(); i++)
        {
            var its = part.GetSubObject(i)!;
            least = Math.Min(least, LevelOf(its));
            its.ReleaseRef();
        }

        return least;
    }

    // How bright the face of a button is.
    private static Vector3 FaceOf(EnbGadget button)
    {
        return Of(((EnbRenderObjectGadget)button).Object30!)!.Value;

        static Vector3? Of(EnbRenderObjClass part)
        {
            for (int i = 0; i < part.GetNumSubObjects(); i++)
            {
                var its = part.GetSubObject(i)!;
                var found = Of(its);
                its.ReleaseRef();
                if (found is not null) return found;
            }

            var info = part.GetMaterialInfo();
            var face = info.VertexMaterials.Count > 0 ? info.VertexMaterials[0]?.GetEmissive() : null;
            info.ReleaseRef();
            return face;
        }
    }

    private static void Draw(Stage s)
    {
        for (int i = 0; i < 40; i++) s.Frame(50);
        s.View.UpdateView();
        s.View.Render(true);
    }

    private static readonly Vector3 s_yellow = new(1f, 1f, 0f), s_grey = new(.7f);

    private static void SameList(Stage s, EnbOwnDropdown list, string[]? says, int current)
    {
        Draw(s);
        if (says is not null) Assert.Equal(says.Length, list.Count);
        for (int i = 0; i < list.Count; i++)
        {
            string word = Rig.TextOf(list.Word(i));
            NextFixed.Is(word, RectOf(list.Line(i)));
            if (says is not null) Assert.Equal(says[i], word);
            Assert.True(list.Line(i).IsEnabled(), word);
            Within(s, list.Word(i), RectOf(list.Line(i)), word, i == current ? s_yellow : Vector3.One);
            Assert.Equal((i, new Vector3(i == current ? .35f : 1f)), (i, FaceOf(list.Line(i)))); // the one in use is dark
        }
    }

    /// <summary>Without a window to change both pages are retail's; with one the menu has the button of the earlier client's, right of the graphics.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OnlyWithAWindowToChange() => With(s =>
    {
        var page = Page<EnbOptionSliderWindow>(s, 5);
        Assert.Null(page.SizeList);
        Assert.False(page.OnAction(EnbOptionSliderWindow.ForAll));
        Assert.True(page.OnAction(EnbOptionSliderWindow.Resolution));
        Done(s, page, 10);
        s.Client.OwnOptions = new(new Keeper());
        Assert.Null(Page<EnbOptionsMenuWindow>(s, 1).Own(EnbOptionsMenuWindow.Advanced));
        s.Client.OwnDisplay = new Display();
        var menu = Page<EnbOptionsMenuWindow>(s, 1);
        var button = menu.Own(EnbOptionsMenuWindow.Advanced)!;
        Same(RectOf(button), "Advanced Graphics");
        NextFixed.Is(Rig.TextOf(button.Text34!));
        s.Sounds.Clear();
        Assert.True(menu.OnAction(EnbOptionsMenuWindow.FirstOwn + EnbOptionsMenuWindow.Advanced));
        Done(s, menu, EnbChatPanel.OwnPages + EnbOptionsMenuWindow.Advanced);
        Page<EnbOptionDisplayWindow>(s, EnbChatPanel.OwnPages + EnbOptionsMenuWindow.Advanced);
        (s.Client.OwnOptions, s.Client.OwnDisplay) = (null, null);
    });

    private sealed class Keeper : IEnbNextChoicesKeeper
    {
        public EnbNextChoices Kept { get; private set; } = new(new(), new(), new(), false, false);
        public void Keep(EnbNextChoices now) => Kept = now;
    }

    /// <summary>The size and whose it is, on retail's page: the same places, words and colours; what is chosen holds at once, "Ok" keeps it and every other way out gives it back.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheSizeAndWhoseItIs() => With(s =>
    {
        var display = new Display { Sizes = [new(2560, 1440, EnbDisplayMode.BorderlessFullscreen), .. Enumerable.Range(1, 16).Select(static i => new EnbDisplayChoice(1000 + i, 700, EnbDisplayMode.Windowed)), new(1280, 720, EnbDisplayMode.Windowed)] };
        s.Client.OwnDisplay = display;
        var page = Page<EnbOptionSliderWindow>(s, 5);
        Assert.Equal(["begin"], display.Did);
        {
            Assert.Equal("1280 x 720  v", Rig.TextOf(page.Button(EnbOptionSliderWindow.Resolution)!.Text34!));
            foreach (bool own in (bool[])[false, true])
            {
                Assert.True(page.OnAction(own ? EnbOptionSliderWindow.ForCharacter : EnbOptionSliderWindow.ForAll));
                Assert.Equal(own, display.IsOwn);
                Assert.Equal(("System", "Somebody"), (Rig.TextOf(page.Whose(0)!), Rig.TextOf(page.Whose(1)!)));
                Draw(s);
                Within(s, page.Whose(0)!, null, "System", own ? s_grey : s_yellow);
                Within(s, page.Whose(1)!, null, "Character", own ? s_yellow : s_grey);
            }

            display.CanChoose = false;
            page.OnAction(EnbOptionSliderWindow.ForAll);
            Assert.True(display.IsOwn);

            page.OnAction(EnbOptionSliderWindow.Resolution);
            Assert.Equal("1280 x 720  ^", Rig.TextOf(page.Button(EnbOptionSliderWindow.Resolution)!.Text34!));
            SameList(s, page.SizeList!, [.. display.Sizes.Select(static c => c.Mode == EnbDisplayMode.BorderlessFullscreen ? "Borderless" : c.Width + " x " + c.Height)], 17);
            page.OnAction(EnbOptionSliderWindow.Resolution);
            Assert.False(page.SizeList!.IsOpen);
            page.OnAction(EnbOptionSliderWindow.Resolution);
            Assert.True(page.OnAction(EnbOptionSliderWindow.FirstSize));
            Assert.Equal((EnbDisplayMode.BorderlessFullscreen, false), (display.Size.Mode, page.SizeList.IsOpen));
            Assert.Equal("Borderless  v", Rig.TextOf(page.Button(EnbOptionSliderWindow.Resolution)!.Text34!));
            Assert.False(page.OnAction(EnbOptionSliderWindow.FirstSize));
            display.Size = display.Sizes[3]; // another way: the window is dragged
            page.Step();
            Assert.Equal("1003 x 700  v", Rig.TextOf(page.Button(EnbOptionSliderWindow.Resolution)!.Text34!));
            EnbAllocations.None(50, page.Step);
            display.Character = "Somebody with a very long name";
            page.Step();
            Assert.Equal(display.Character, Rig.TextOf(page.Whose(1)!));
            Draw(s);
            Within(s, page.Whose(1)!, null, "a long name", s_yellow);
        }

        s.Sounds.Clear();
        page.OnAction(EnbOptionSliderWindow.Ok);
        Done(s, page, 0);
        Assert.Equal(["begin", "commit"], display.Did);
        foreach (int way in (int[])[EnbOptionPage.ExitId, EnbOptionSliderWindow.Cancel, 0])
        {
            display.Did.Clear();
            page = Page<EnbOptionSliderWindow>(s, 5);
            if (way == 0) s.Panel.CloseOptionsPage();
            else page.OnAction(way);
            Assert.Equal(["begin", "cancel"], display.Did);
        }

        s.Client.OwnDisplay = null;
    });

    /// <summary>Advanced Graphics: each line, the limit with its slider and the three lists lie where the earlier client's do and say the same; each does what it says.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(true), InlineData(false)]
    public void AdvancedIsTodays(bool cards) => With(s =>
    {
        var display = new Display();
        if (!cards) display.Cards = [(null, "Automatic"), ("a", "One card")];
        (s.Client.OwnOptions, s.Client.OwnDisplay) = (new(new Keeper()), display);
        var page = Page<EnbOptionDisplayWindow>(s, EnbChatPanel.OwnPages + EnbOptionsMenuWindow.Advanced);
        {
            string[] rows = ["ENHANCED", "BLOOM", "HDR", "SUPERSAMPLING", "ANISOTROPIC", "BGCAP"];
            // The page is longer than the earlier client's by the line of the limit in front.
            foreach (string part in (string[])["FRAME", "OK", "CANCEL", "TRACK04"])
            {
                Same(RectOf(page, part.ToLowerInvariant()), part);
            }
            NextFixed.Is(page.Slide!.WayStart_B4);
            NextFixed.Is(page.Slide.WayEnd_B8);
            NextFixed.Is(page.Slide.Across_A0);
            Assert.Equal("Advanced Graphics", EnbOptionPagesTests.TextOf(page, "title_opt04a"));
            void Compare(string when)
            {
                for (int i = 0; i < rows.Length; i++)
                {
                    var its = page.Switch(i)!;
                    Same(RectOf(its), when + rows[i]);
                    NextFixed.Is((when, i, its.IsEnabled(), page.Word(i)!.Field2FC));
                    NextFixed.Is((when, i, its.On64));
                }

                NextFixed.Is((when, Rig.TextOf(page.Word(5)!), page.Slide.IsEnabled()));
            }

            Assert.False(page.Button(EnbOptionDisplayWindow.Resolution)!.IsEnabled()); // that of retail lies under the lists
            Compare("as it opens ");
            for (int round = 0; round < 2; round++)
                for (int i = 0; i < rows.Length; i++)
                {
                    var its = page.Switch(i)!;
                    if (!its.IsEnabled()) continue;
                    Assert.True(page.OnAction(EnbOptionDisplayWindow.FirstRow + i));
                    its.SetOn(!its.On64);
                    Compare($"{round} {i} ");
                }

            display.Background = (true, 60);
            page.OnAction(EnbOptionDisplayWindow.FirstRow + 5);
            page.OnAction(EnbOptionDisplayWindow.FirstRow + 5);
            for (int i = 0; i < (int)page.Slide.Count_C0; i++)
            {
                page.Slide.SetValue(i, false);
                page.Step();
                NextFixed.Is((display.Background, Rig.TextOf(page.Word(5)!)));
            }

            Same(RectOf(page.ListButton(EnbOptionDisplayWindow.Scale)!), "scale");
            Same(RectOf(page.ListButton(EnbOptionDisplayWindow.Textures)!), "textures");
            if (cards) Same(RectOf(page.ListButton(EnbOptionDisplayWindow.Card)!), "card");
            else Assert.Null(page.List(EnbOptionDisplayWindow.Card));
            string Says(int which) => Rig.TextOf(page.ListWord(which)!);
            Assert.Equal(("UI Scale: System", "Textures: Original  v"), (Says(0), Says(1)));
            void OnButtons()
            {
                Draw(s);
                for (int i = 0; i < 4; i++) if (page.ListWord(i) is { } word)
                    {
                        Within(s, word, RectOf(page.ListButton(i)!), Rig.TextOf(word), Vector3.One);
                        Assert.Equal(Vector3.One, FaceOf(page.ListButton(i)!));
                    }
            }

            OnButtons();
            int lines = page.List(0)!.Word(0).GetStaticSortLevel(), face = ((EnbRenderObjectGadget)page.List(0)!.Line(0)).Object30!.GetStaticSortLevel();
            foreach (var part in (EnbRenderObjClass?[])[page.Slide!.MinArrow64, page.Slide.MaxArrow68, page.Slide.Thumb6C]) Assert.True(LevelOf(part!) > face && face > lines && lines > 0, $"{LevelOf(part!)} {face} {lines}"); // the list is drawn over them

            page.OnAction(EnbOptionDisplayWindow.FirstList);
            SameList(s, page.List(0)!, null, 0);
            page.OnAction(EnbOptionDisplayWindow.FirstList + 1); // one at a time
            Assert.False(page.List(0)!.IsOpen);
            SameList(s, page.List(1)!, null, 0);
            Assert.True(page.OnAction(EnbOptionDisplayWindow.FirstLine + EnbOptionDisplayWindow.Most + 2));
            Assert.Equal(("Better", "Textures: Better  v", false), (display.Textures, Says(1), page.List(1)!.IsOpen));
            page.OnAction(EnbOptionDisplayWindow.FirstList);
            page.OnAction(EnbOptionDisplayWindow.FirstLine + 2);
            Assert.Equal((1.25, "UI Scale: 125%"), (display.UiScale, Says(0)));
            // The limit in front: off, which says what it is then, and a number.
            var (button, above) = (RectOf(page.ListButton(EnbOptionDisplayWindow.Rate)!), RectOf(page.ListButton(EnbOptionDisplayWindow.Scale)!));
            Assert.True(button.Y >= above.Bottom && button.Bottom <= RectOf(page, "ok").Y + .6, $"{above} {button} {RectOf(page, "ok")}");
            Assert.Equal("Frame rate cap: 360  v", Says(3));
            page.OnAction(EnbOptionDisplayWindow.FirstList + 3);
            Assert.Equal((EnbOptionDisplayWindow.Rates.Length + 1, true), (page.List(3)!.Count, page.List(3)!.IsOpen));
            page.OnAction(EnbOptionDisplayWindow.FirstLine + 3 * EnbOptionDisplayWindow.Most);
            Assert.Equal(((false, 360), $"Frame rate cap: off (at most {EnbNext.Client.EnbFrameRatePolicy.Highest})  v"), (display.Foreground, Says(3)));
            page.OnAction(EnbOptionDisplayWindow.FirstList + 3);
            page.OnAction(EnbOptionDisplayWindow.FirstLine + 3 * EnbOptionDisplayWindow.Most + 1 + EnbOptionDisplayWindow.RateOf(144));
            Assert.Equal(((true, 144), "Frame rate cap: 144  v"), (display.Foreground, Says(3)));
            if (cards)
            {
                page.OnAction(EnbOptionDisplayWindow.FirstList + 2);
                SameList(s, page.List(2)!, ["Automatic", "One card", "Another card"], 0);
                (display.Fault, display.IsCardAtRestart) = ("That graphics card is not available.", true);
                page.OnAction(EnbOptionDisplayWindow.FirstLine + 2 * EnbOptionDisplayWindow.Most + 2);
                Assert.Equal(("b", "Card: Another card (after restart)  v"), (display.Card, Says(2)));
                OnButtons();
                (display.Card, display.Fault) = (null, "Not that one."); // the host tells it a turn later
                page.Step();
                Assert.Equal(("Card: Automatic (after restart)  v", "Not that one."), (Says(2), Rig.TextOf(page.Reason!)));
                Draw(s);
                Within(s, page.Reason!, new(20, 480 * .47 - 8, 600, 16), "the fault", new(1f, .3f, .3f));
            }

            EnbAllocations.None(50, page.Step);
        }

        s.Sounds.Clear();
        page.OnAction(EnbOptionDisplayWindow.Ok);
        Done(s, page, 1);
        Assert.Equal(["begin", "commit"], display.Did);
        display.Did.Clear();
        page = Page<EnbOptionDisplayWindow>(s, EnbChatPanel.OwnPages + EnbOptionsMenuWindow.Advanced);
        page.OnAction(EnbOptionPage.ExitId);
        Assert.Equal(["begin", "cancel"], display.Did);
        (s.Client.OwnOptions, s.Client.OwnDisplay) = (null, null);
    });

    /// <summary>The strength of the bloom has its slider on the line of the bloom, in steps of 5%; it is dim without the bloom and without the better graphics.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheStrengthOfTheBloom() => With(s =>
    {
        var display = new Display();
        display.Enhanced = new(true, true);
        (s.Client.OwnOptions, s.Client.OwnDisplay) = (new(new Keeper()), display);
        var page = Page<EnbOptionDisplayWindow>(s, EnbChatPanel.OwnPages + EnbOptionsMenuWindow.Advanced);
        var slide = page.StrengthSlide!;
        string Says() => Rig.TextOf(page.Word(EnbOptionDisplayWindow.Glow)!);
        Assert.Equal((true, 20f, "Bloom (100%)"), (slide.IsEnabled(), slide.Value_D4, Says()));
        var (line, track, last) = (RectOf(page.Switch(EnbOptionDisplayWindow.Glow)!), RectOf(page, "track00"), RectOf(page, "track04"));
        Assert.True(Math.Abs(line.Center.Y - track.Center.Y) < 4 && Math.Abs(track.X - last.X) < .6 && Math.Abs(track.Width - last.Width) < .6, $"{line} {track} {last}");
        Draw(s);
        foreach (int place in new[] { 19, 10, 0, 20 })
        {
            slide.SetValue(place, false);
            page.Step();
            Assert.Equal((place * 5, $"Bloom ({place * 5}%)"), (display.Enhanced.BloomStrength, Says()));
        }

        slide.SetValue(8f, false);
        page.Step();
        EnbAllocations.None(50, page.Step);
        page.OnAction(EnbOptionDisplayWindow.FirstRow + EnbOptionDisplayWindow.Glow);
        Assert.Equal((false, false, 40), (display.Enhanced.Bloom, slide.IsEnabled(), display.Enhanced.BloomStrength));
        page.OnAction(EnbOptionDisplayWindow.FirstRow + EnbOptionDisplayWindow.Glow);
        Assert.True(slide.IsEnabled());
        page.OnAction(EnbOptionDisplayWindow.FirstRow);
        Assert.False(slide.IsEnabled());
        s.Sounds.Clear();
        page.OnAction(EnbOptionDisplayWindow.Ok);
        Done(s, page, 1);
        (s.Client.OwnOptions, s.Client.OwnDisplay) = (null, null);
    });

    /// <summary>Opened again and again nothing of the two stays.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NothingIsLeft() => With(s =>
    {
        (s.Client.OwnOptions, s.Client.OwnDisplay) = (new(new Keeper()), new Display());
        (uint, int) before = default;
        for (int round = 0; round < 6; round++)
        {
            Page<EnbOptionSliderWindow>(s, 5).OnAction(EnbOptionSliderWindow.Resolution);
            s.Panel.CloseOptionsPage();
            Page<EnbOptionDisplayWindow>(s, EnbChatPanel.OwnPages + EnbOptionsMenuWindow.Advanced).OnAction(EnbOptionDisplayWindow.FirstList);
            s.Panel.CloseOptionsPage();
            s.Frame();
            (uint, int) now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live);
            if (round == 2) before = now;
            else if (round > 2) Assert.Equal(before, now);
        }

        (s.Client.OwnOptions, s.Client.OwnDisplay) = (null, null);
    });
}
