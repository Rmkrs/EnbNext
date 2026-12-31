using System.Runtime.CompilerServices;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What stands around the action bar, beside the earlier client's: the buttons for the target and the experience.</summary>
public sealed unsafe partial class NextModernFramesTests
{
    private static EnbUiLayoutProfiles Layout(Both b, string folder)
    {
        var layout = new EnbUiLayoutProfiles(Path.Combine(folder, "layouts.json"));
        layout.SetContext(false, b.Desk.Size);
        layout.Begin();
        layout.Create("Mine", false);
        Assert.True(layout.Save(), layout.Error);
        return b.Desk.Layout = layout;
    }

    /// <summary>One row, two rows, and as it is made; and without the rail at the edge of the screen.</summary>
    private static void EachArrangement(Both b, Action<string> look)
    {
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-bars-" + Guid.NewGuid().ToString("N"));
        var layout = Layout(b, folder);
        bool rail = EnbModernMeasures.EdgeRailHidden;
        try
        {
            look("as it is made");
            foreach (string option in new[] { EnbOwnHud.OneRow, EnbOwnHud.TwoRows })
            {
                layout.Begin();
                layout.SetOption(option, true);
                Assert.True(layout.Save(), layout.Error);
                look(option);
                layout.Begin();
                layout.SetOption(option, false);
                Assert.True(layout.Save(), layout.Error);
            }
            EnbModernMeasures.EdgeRailHidden = !rail;
            look("the other rail");
        }
        finally
        {
            EnbModernMeasures.EdgeRailHidden = rail;
            Directory.Delete(folder, true);
        }
    }

    // What the player sees in a station; only its kind is asked for.
    private static EnbView Station() => (EnbStationView)RuntimeHelpers.GetUninitializedObject(typeof(EnbStationView));

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1024, 768)]
    [InlineData(1.25, 1600, 900)]
    public void TheButtonsForTheTargetStandBesideTheBar(double scale, int width, int height) => With(b =>
    {
        var buttons = new EnbOwnTargetButtons(b.Desk, () => b.Client, () => b.Scanner);
        Assert.True(buttons.Open());
        b.Windows = [buttons];
        var heard = new List<string>();
        b.Desk.Sound = heard.Add;
        void Hovers(int part)
        {
            b.PointAt(buttons, part);
            b.Compare("on " + part, 0);
            Assert.Equal(part, buttons.Hover.Part);
        }
        void Clicks(int part, ushort button)
        {
            b.PointAt(buttons, part);
            b.Press(button);
            b.Press(button, true);
            // (The light comes back when the mouse moves.)
            b.Point(new(1, 1));
            b.Compare("clicked " + part + " " + button, 0);
        }
        // No target: Follow is there and does nothing.
        b.Compare("no target");
        string follow = EnbGadget.LocalizedText("UI_VERB\0"u8, "STRING\0"u8, "follow\0"u8.ToArray());
        Hovers(EnbOwnTargetButtons.Follow);
        Assert.Equal(follow, buttons.Tip, ignoreCase: true);
        foreach (int count in new[] { 0, 7, 12 })
        {
            b.Client.Radar = count;
            Hovers(EnbOwnTargetButtons.Previous);
            string said = buttons.Tip!;
            Assert.Equal(EnbGadget.LocalizedText("UI_SCAN\0"u8, "PREV_TARGET\0"u8, count), said);
            Assert.Contains(count.ToString(), said, StringComparison.Ordinal);
            Assert.Same(said, buttons.Tip);
            Hovers(EnbOwnTargetButtons.Following);
            Assert.Equal(EnbGadget.LocalizedText("UI_SCAN\0"u8, "NEXT_TARGET\0"u8, count), buttons.Tip);
            b.Client.Radar = count + 1;
            Assert.Equal(EnbGadget.LocalizedText("UI_SCAN\0"u8, "NEXT_TARGET\0"u8, count + 1), buttons.Tip);
        }
        Clicks(EnbOwnTargetButtons.Follow, 1);
        Clicks(EnbOwnTargetButtons.Previous, 2);
        Assert.Empty(b.Client.Sent);
        Assert.Empty(heard);
        Clicks(EnbOwnTargetButtons.Previous, 1);
        Clicks(EnbOwnTargetButtons.Following, 1);
        Assert.Equal(["last of the kind", "next of the kind"], b.Client.Sent);
        Assert.Equal(["ButtonClick02.wav", "ButtonClick02.wav"], heard);
        b.Client.Sent.Clear();
        uint id = 60;
        foreach (uint[] verbs in new uint[][] { [EnbVerbs.Scan, EnbVerbs.Follow], [EnbVerbs.Follow | 2, EnbVerbs.Trade], [EnbVerbs.Scan] })
        {
            var obj = Aim(b, ++id, 0, "", false, default);
            Vitals(obj, 40f, 100f, .5f, 200f);
            b.Answer(id, verbs);
            var all = b.Scanner.Verbs19C!.Buttons.ToArray();
            b.Point(new(1, 1));
            b.Compare("target " + id);
            Hovers(EnbOwnTargetButtons.Follow);
            var button = all.FirstOrDefault(v => (v.Verb64 & EnbVerbs.KindMask) == EnbVerbs.Follow);
            Assert.Equal(button is null ? follow : Encoding.Latin1.GetString(EnbGadget.TextOf(button.GetTooltip())), buttons.Tip, ignoreCase: true);
            b.Press(1);
            if (id == 61) b.Compare("held", 0);
            b.Point(new(1, 1));
            b.Compare("held beside it", 0);
            b.Press(1, true);
            Assert.Empty(b.Client.Sent);
            Clicks(EnbOwnTargetButtons.Follow, 2);
            Assert.Empty(b.Client.Sent);
            Clicks(EnbOwnTargetButtons.Follow, 1);
            Assert.Equal(id == 61 ? ["moves 12"] : [], b.Client.Sent);
            b.Client.Sent.Clear();
        }
        b.Scanner.SetTarget(null);
        b.Point(new(1, 1));
        EachArrangement(b, what => b.Compare(what));
        // In a station they are not there.
        b.Client.Shown = Station();
        b.Compare("in a station");
        Assert.Empty(buttons.Elements);
        b.Client.Shown = null;
        b.Compare("outside");
        b.PointAt(buttons, EnbOwnTargetButtons.Previous);
        Quiet(b);
        LeavesNothing(b, buttons);
    }, scale, width, height);

    /// <summary>300 frames that make nothing.</summary>
    private static void Quiet(Both b)
    {
        void Frame()
        {
            b.Desk.Step();
            EnbOwnInterface.Draw(null!);
        }
        b.Time += 5000;
        for (int i = 0; i < 300; i++) Frame();
        EnbAllocations.None(300, Frame);
        NextModernChatTests.NoFault();
    }

    private static void LeavesNothing(Both b, EnbOwnWindow window)
    {
        uint heap = 0;
        for (int i = 0; i < 100; i++)
        {
            window.Close();
            Assert.True(window.Open());
            b.Step(0);
            Assert.NotEmpty(window.Elements);
            if (i == 5) heap = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        }
        Assert.Equal(heap, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    }

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1024, 768)]
    [InlineData(1.25, 1600, 900)]
    public void TheExperienceStandsUnderTheBar(double scale, int width, int height) => With(b =>
    {
        var row = new EnbOwnExperience(b.Desk, () => b.Client);
        Assert.True(row.Open());
        b.Windows = [row];
        var player = (EnbLocalPlayerAuxData*)b.Client.LocalPlayer.Player;
        b.Compare("nothing is known");
        int told = 0;
        foreach (var (levels, values, debt) in new (int[], float[], int)[]
        {
            ([0, 1, 50], [0f, .5f, 1f], 0), ([49, 12, 150], [.999f, .12345f, .3f], 1_234_567), ([7, 7, 7], [-1f, 2f, float.NaN], -5), ([-1, 51, 30], [.25f, .75f, .01f], 1),
        })
        {
            Set(&player->RPGInfo.CombatLevel, levels[0]);
            Set(&player->RPGInfo.ExploreLevel, levels[1]);
            Set(&player->RPGInfo.TradeLevel, levels[2]);
            Set(&player->RPGInfo.CombatExp, values[0]);
            Set(&player->RPGInfo.ExploreExp, values[1]);
            Set(&player->RPGInfo.TradeExp, values[2]);
            Set(&player->XPDebt, debt);
            // As the earlier client reads them (EnbPlayerExperience).
            float[] parts = [.. values.Select(v => float.IsFinite(v) ? Math.Clamp(v, 0, 1) : 0)];
            foreach (var (percent, amounts) in new[] { (false, false), (false, true), (true, true), (true, false) })
            {
                (row.ShowsPercent, row.ShowsValues) = (percent, amounts);
                if (!amounts)
                {
                    b.Compare($"{levels[0]} {percent} {amounts}");
                    continue;
                }

                // The earlier client's makes the numbers smaller where the bar is short; here no letter gets smaller, and none leaves its bar.
                b.Step();
                var texts = row.Elements.OfType<EnbInterfaceTextElement>().ToArray();
                Assert.Equal(6, texts.Length);
                Assert.All(texts, t => Assert.Equal(t.Texture.Height, t.Bounds.Height * scale, .01));
                Assert.All(texts, t => Assert.Equal(t.Texture.Width, t.Bounds.Width * scale, .01));
            }
            for (int i = 0; i < 3; i++)
            {
                b.PointAt(row, EnbOwnExperience.Kind, i);
                b.Compare("on " + i, 0);
                Assert.Same(row.Tip, row.Tip);
                told++;
                if (i == 0)
                {
                    // Another level while the mouse rests on it.
                    string? before = row.Tip;
                    Set(&player->RPGInfo.CombatLevel, levels[0] + 3);
                    b.Compare("another level", 0);
                    Assert.NotEqual(before, row.Tip);
                }
                b.Press(1);
                b.Press(1, true);
            }
            b.Point(new(1, 1));
        }
        Assert.Equal(12, told);
        Assert.Empty(b.Client.Sent);
        // Each is a bar whose texture the client moves.
        var gauges = row.Elements.OfType<EnbOwnModel>().ToArray();
        Assert.Equal(3, gauges.Length);
        foreach (var gauge in gauges)
        {
            var info = gauge.Art.Model.GetMaterialInfo();
            Assert.IsType<EnbNext.RetailRender.EnbLinearOffsetMapperClass>(info.VertexMaterials[0]!.Mappers[0]);
            info.ReleaseRef();
        }
        EachArrangement(b, what => b.Compare(what));
        // It is there in a station too.
        b.Client.Shown = Station();
        b.Compare("in a station");
        Assert.NotEmpty(row.Elements);
        b.Client.Shown = null;
        b.PointAt(row, EnbOwnExperience.Kind, 1);
        Quiet(b);
        LeavesNothing(b, row);
    }, scale, width, height);
}
