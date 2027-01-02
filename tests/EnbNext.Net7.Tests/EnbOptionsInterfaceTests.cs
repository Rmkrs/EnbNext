using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbOptionPagesTests;
using static EnbNext.Net7.Tests.EnbOptionKeysTests;
using Stage = EnbNext.Net7.Tests.EnbChatPanelTests.Stage;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The page of the fonts, with the installed fonts and models.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbOptionsInterfaceTests : IDisposable
{
    private readonly EnbOptionPagesTests _globals = new();
    public void Dispose() => _globals.Dispose();

    private static readonly byte[] s_line0 = "FONT_CHAT_LINE_00\0"u8.ToArray(), s_line1 = "FONT_CHAT_LINE_01\0"u8.ToArray();
    private static EnbTextStyleManager Fonts => EnbTextStyleManager.Instance!;
    private static (int File, float Scale, int Spacing, int Leading) Of(byte[] font) => (Fonts.GetFontFile(font), Fonts.GetFontScale(font), Fonts.GetFontSpacing(font), Fonts.GetFontLeading(font));

    /// <summary>The chat with that kind of window: 1 has one rectangle of lines, 2 and 3 have two.</summary>
    private static void WithFonts(int kind, Action<Stage> body) => With(s =>
    {
        var before = EnbTextStyleManager.Options;
        var (first, second) = (Of(s_line0), Of(s_line1));
        Stage.Free(s.Panel);
        s.Client.Options!.FindInteger("DefaultChatWindow"u8)->Value = kind;
        s.Panel = s.Make();
        s.Panel.Real = true;
        s.Frame();
        Assert.Equal(kind, s.Panel.Kind134);
        s.Rig.Said.Clear();
        try
        {
            body(s);
            s.Panel.ClosePage();
        }
        finally
        {
            foreach (var (font, was) in new[] { (s_line0, first), (s_line1, second) }) Fonts.ChangeFont(font, (uint)was.File, was.Scale, was.Spacing, was.Leading, false);
            EnbTextStyleManager.Options = before;
        }
    });

    private static EnbOptionFontsWindow FontPage(Stage s)
    {
        s.Panel.SetNextOptionsPage(12);
        s.Frame();
        var page = Assert.IsType<EnbOptionFontsWindow>(s.Panel.PageF8);
        Assert.True(page.Open7C && s.Panel.Page104 is null);
        Assert.Empty(s.Rig.Said);
        return page;
    }

    private static void Slide(EnbOptionFontsWindow page, int which, float to)
    {
        page.Slider(which)!.SetValue(to, false);
        Assert.False(page.OnAction(EnbOptionFontsWindow.FirstSlider + which));
    }

    /// <summary>The page shows the font it is at.</summary>
    private static void ShowsFont(EnbOptionFontsWindow page, byte[] font, string name)
    {
        var (file, scale, spacing, leading) = Of(font);
        string of = Fonts.FontNames[file];
        if (of.StartsWith("font_", StringComparison.OrdinalIgnoreCase)) of = of[5..];
        Assert.Equal(name, Shown(page.Text(0)));
        Assert.Equal($"Select Font ({of.Split('.')[0]})", Shown(page.Text(1)));
        Assert.Equal(FormattableString.Invariant($"Scale Font ({scale:F1})"), Shown(page.Text(2)));
        Assert.Equal(($"Letter Spacing ({spacing})", $"Line Spacing ({leading})"), (Shown(page.Text(3)), Shown(page.Text(4))));
        Assert.Equal(((float)file, (scale - 0.5f) / 0.1f, spacing + 3f, leading + 12f), (page.Slider(1)!.Value_D4, page.Slider(2)!.Value_D4, page.Slider(3)!.Value_D4, page.Slider(4)!.Value_D4));
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void EachFontIsChangedAlone() => WithFonts(2, s =>
    {
        // Different to begin with, so it does not begin with all alike.
        Fonts.ChangeFont(s_line0, 0, 1f, 1, 0, false);
        Fonts.ChangeFont(s_line1, 1, 1.5f, 2, 1, false);
        var (first, second) = (Of(s_line0), Of(s_line1));
        var page = FontPage(s);
        Assert.Equal("Chat Font Settings", TextOf(page, "title_opt_font"));
        Assert.Equal(EnbAttachedTexts.Instance!.Get("title_opt_font\0"u8, page.Model84).RefCount + 1, page.Text(0)!.RefCount); // the page holds it
        Assert.Equal((1, -1), (ActionOf(page, 0x1B), ActionOf(page, 0xD)));
        Assert.Equal(4 + 1 + 5 + 1, page.Gadgets64.Count);
        Assert.All(Enumerable.Range(0, 5), i => Assert.True(page.Slider(i)!.Horizontal84));
        EnbMovableBackGadget? back = null; // the player can move the page
        for (var at = new EnbGadgetIterator(s.View.Gadgets2C); at.Current() is { } gadget; at.Next())
            if (gadget is EnbMovableBackGadget one && one.Object30 == page.Model84) back = one;
        Assert.NotNull(back);
        float[] Thumbs() => [.. Enumerable.Range(0, 5).Select(i =>
        {
            var thumb = page.Slider(i)!.Thumb6C!;
            thumb.ValidateTransform();
            return thumb.Transform.M14;
        })];
        foreach (float way in (float[])[30f, -30f])
        {
            float[] stood = Thumbs();
            var place = page.Model84!.Transform;
            place.M14 += way;
            page.Model84.SetTransform(in place);
            EnbBackMovedEvent moved = default;
            EnbSignalMap.Interface.Emit(back!.SignalKey, back, ref moved);
            Assert.All(Thumbs().Zip(stood), t => Assert.Equal(t.Second + way, t.First, 2)); // the sliders go with it
        }
        Assert.Equal(5, Enumerable.Range(0, 5).Select(i => page.Slider(i)!.MinBone78).Distinct().Count()); // each at its own place
        Assert.Equal("exit ok cancel resolution", string.Join(" ", Enumerable.Range(1, 4).Select(id => page.Button(id)!.Object30!.GetName()!.Split('.')[^1])).ToLowerInvariant());
        for (int id = 1; id <= 4; id++) Assert.NotEmpty(EnbGadget.TextOf(page.Button(id)!.GetTooltip()).ToArray());
        Assert.True(!page.AllA0!.On64 && page.AllA0.IsEnabled() && Seen(page.AllA0));
        Assert.False(page.Text(0)!.IsHidden() || page.Track(0)!.IsHidden());
        ShowsFont(page, s_line0, "Player Chat Font");
        Assert.Equal((2f, (float)Fonts.FontNames.Count, 16f, 8f, 18f), (page.Slider(0)!.Count_C0, page.Slider(1)!.Count_C0, page.Slider(2)!.Count_C0, page.Slider(3)!.Count_C0, page.Slider(4)!.Count_C0));
        int told = 0;
        EnbSignalHandler<EnbFontChangedEvent> tells = (object _, ref EnbFontChangedEvent _, nuint _, object? _) => told++;
        EnbSignalMap.Windows.Connect(page.Key, s, tells);
        Slide(page, 0, 1f);
        EnbSignalMap.Windows.Disconnect(page.Key, s, tells);
        Assert.Equal(0, told); // another font is chosen, none is changed
        ShowsFont(page, s_line1, "Game Message Font");
        Assert.Equal((first, second), (Of(s_line0), Of(s_line1)));

        // Each slider changes its own, and the lines of the chat follow at once.
        var lines = s.Panel.Window138!;
        void Changes(int which, float to, (int, float, int, int) then)
        {
            int heard = 0;
            EnbSignalHandler<EnbFontChangedEvent> hears = (object _, ref EnbFontChangedEvent _, nuint _, object? _) => heard++;
            EnbSignalMap.Windows.Connect(page.Key, s, hears);
            Slide(page, which, to);
            EnbSignalMap.Windows.Disconnect(page.Key, s, hears);
            Assert.Equal(1, heard);
            Assert.Equal(then, Of(s_line1));
            Assert.Equal(first, Of(s_line0));
            ShowsFont(page, s_line1, "Game Message Font");
        }
        Changes(1, 0f, (0, 1.5f, 2, second.Leading));
        Changes(2, 7f, (0, 7f * 0.1f + 0.5f, 2, second.Leading));
        Changes(3, 7f, (0, 7f * 0.1f + 0.5f, 4, second.Leading));
        Changes(4, 14f, (0, 7f * 0.1f + 0.5f, 4, 2));
        Assert.Same(lines, s.Panel.Window138);

        // As fontsys.ini has it.
        Assert.False(page.OnAction(EnbOptionFontsWindow.Reset));
        var plain = Of(s_line1);
        Fonts.ChangeFont(s_line1, 0, 2f, 0, 0, false);
        Fonts.RestoreFont(s_line1);
        Assert.Equal((Of(s_line1), first), (plain, Of(s_line0)));
        ShowsFont(page, s_line1, "Game Message Font");

        // All alike: the others as this one, and there is no choice of one any more.
        s.Rig.Said.Clear();
        Slide(page, 1, 1f);
        Slide(page, 2, 3f);
        Assert.NotEqual(Of(s_line1).Scale, Of(s_line0).Scale);
        page.AllA0.SetOn(true);
        Assert.False(page.OnAction(EnbOptionFontsWindow.All));
        Assert.Equal(Of(s_line1), Of(s_line0));
        Assert.True(page.Text(0)!.IsHidden() && page.Track(0)!.IsHidden() && !Seen(page.Slider(0)));
        // The lines of the chat are as high as the letters at once.
        float[] Heights() => [.. lines.PanesA8.ToArray().Select(p => (float)p.Lines18.LineHeight78)];
        float[] low = Heights();
        Slide(page, 2, 14f);
        Assert.All(Heights().Zip(low), h => Assert.True(h.First > h.Second, $"{h.First} {h.Second}"));
        foreach (var (which, to) in new[] { (1, 0f), (2, 5f), (3, 6f), (4, 13f) })
        {
            Slide(page, which, to);
            Assert.Equal(Of(s_line1), Of(s_line0));
        }
        Assert.Equal((0, 5f * 0.1f + 0.5f, 3, 1), Of(s_line0));
        page.OnAction(EnbOptionFontsWindow.Reset);
        Assert.Equal(Of(s_line1), Of(s_line0));
        page.AllA0.SetOn(false);
        Assert.False(page.OnAction(EnbOptionFontsWindow.All));
        Assert.False(page.Text(0)!.IsHidden() || page.Track(0)!.IsHidden());
        // Off, nothing is made alike.
        Slide(page, 2, 9f);
        var (one0, one1) = (Of(s_line0), Of(s_line1));
        Assert.NotEqual(one0, one1);
        page.OnAction(EnbOptionFontsWindow.All);
        Assert.Equal((one0, one1), (Of(s_line0), Of(s_line1)));
        told = 0;
        EnbSignalMap.Windows.Connect(page.Key, s, tells);
        Assert.False(page.OnAction(5) || page.OnAction(0xB) || page.OnAction(0));
        EnbSignalMap.Windows.Disconnect(page.Key, s, tells);
        Assert.Equal(0, told);
        Assert.True(page.Open7C);
        // The chat hears a page that is open, and no other.
        nuint key = page.Key;
        Assert.Equal(1, EnbSignalMap.Windows.SlotCount(key));
        s.Panel.ClosePage();
        Assert.Null(s.Panel.PageF8);
        Assert.Equal(0, EnbSignalMap.Windows.SlotCount(key));
        Assert.Empty(s.Rig.Said);
    });

    /// <summary>"OK" keeps the fonts in the options of the player, and they are read again at the next login; the other ways out bring back what was there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheFontsAreKeptOrBroughtBack() => WithFonts(3, s =>
    {
        var disk = new Disk();
        Fonts.ChangeFont(s_line0, 0, 1f, 1, 0, false);
        Fonts.ChangeFont(s_line1, 0, 1f, 1, 0, false);
        var before = Of(s_line0);
        foreach (int id in (int[])[1, EnbOptionFontsWindow.Cancel, 0, EnbOptionFontsWindow.Ok])
        {
            var page = FontPage(s);
            Assert.True(page.AllA0!.On64); // they are alike
            Slide(page, 1, 1f);
            Slide(page, 2, 10f);
            var chosen = Of(s_line0);
            Assert.NotEqual(before, chosen);
            Assert.Equal(chosen, Of(s_line1));
            s.Sounds.Clear();
            if (id != 0)
            {
                Assert.True(page.OnAction(id));
                Assert.Equal((false, 1), (page.Open7C, page.Value98));
                s.Frame();
            }
            else s.Panel.ClosePage(); // the chat lets it go, as when it changes its window

            Assert.Null(s.Panel.PageF8);
            Assert.Equal((0, 0), (page.Count3C, EnbSignalMap.Windows.SlotCount(page.Key)));
            Assert.DoesNotContain("Roll_Select02b.wav", s.Sounds);
            bool kept = id == EnbOptionFontsWindow.Ok;
            Assert.Equal((kept ? chosen : before, kept ? 1 : 0), (Of(s_line0), disk.Written));
            Assert.Equal(Of(s_line0), Of(s_line1));
            if (!kept) continue;
            Assert.Contains("FONT_CHAT_LINE_00", disk.Text);
            Assert.Same(s.Client.Options, EnbTextStyleManager.Options);
            Assert.Contains(":" + Fonts.FontNames[1], ":" + s.Client.Options!.FindString("FONT_CHAT_LINE_01"u8)->Value.ToString().Replace("640x480", ""));
            Fonts.ChangeFont(s_line0, 0, 2f, 2, 2, false);
            Fonts.ReadFontOptions();
            Assert.Equal(chosen, Of(s_line0));
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void OneFontHasNoChoiceOfIt() => WithFonts(1, s =>
    {
        Fonts.ChangeFont(s_line0, 0, 1f, 1, 0, false);
        Fonts.ChangeFont(s_line1, 1, 1f, 1, 0, false);
        var other = Of(s_line1);
        var page = FontPage(s);
        Assert.True(page.AllA0!.On64);
        Assert.False(page.AllA0.IsEnabled() || Seen(page.AllA0) || Seen(page.Slider(0)));
        Assert.True(EnbAttachedTexts.Instance!.Get("same_opt_font\0"u8, page.Model84).IsHidden() && page.Text(0)!.IsHidden());
        Slide(page, 1, 1f);
        Assert.Equal((1, other), (Of(s_line0).File, Of(s_line1)));
        page.OnAction(1);
        Assert.Equal(0, Of(s_line0).File);

        // Without a font nothing is there but the key.
        var none = new EnbOptionFontsWindow(s.Client, [], [], "none");
        s.Rig.Said.Clear();
        none.Load();
        Assert.Single(s.Rig.Said);
        Assert.Null(none.Slider(0));
        none.Release();
        s.Rig.Said.Clear();
    });

    /// <summary>The wheel belongs to the slider on whose line the mouse is.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void EachSliderOfTheFontsHasItsWheel() => WithFonts(2, s =>
    {
        var page = FontPage(s);
        NextOptionsTests.EachHasItsWheel([.. Enumerable.Range(0, EnbOptionFontsWindow.Sliders).Select(i => page.Slider(i)!)]);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void SixtyRoundsOfTheFontsLeaveNothing() => WithFonts(2, s =>
    {
        _ = new Disk();
        (int, int, int, int, uint, uint, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread, EnbSignalMap.Interface.Count, EnbSignalMap.Windows.Count, EnbAttachedTexts.Instance!.Count,
            EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        (int, int, int, int, uint, uint, int, uint) before = default;
        for (int round = 0; round < 60; round++)
        {
            var page = FontPage(s);
            s.Frame();
            if (round == 5) EnbAllocations.None(50, page.Step);
            Slide(page, 1, 1f);
            Slide(page, 1, 0f);
            Assert.True(page.OnAction(round % 2 == 0 ? EnbOptionFontsWindow.Ok : EnbOptionFontsWindow.Cancel));
            s.Frame();
            EnbWW3D.MeshRenderer!.DrainPendingDeletes();
            if (round == 9) before = Now();
            if (round > 9 && round % 10 == 9) Assert.Equal((round, before), (round, Now()));
        }
    });
}
