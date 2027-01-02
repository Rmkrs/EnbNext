using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

/// <summary>Not in the original client: the action bar with the engine in its middle.</summary>
public sealed unsafe partial class NextModernFramesTests
{
    /// <summary>1 to 6, the engine in the middle of the screen with a round button on each side, the other six, or 1 to 3, the engine, 4 to 6, with the buttons of the banks at the ends; and at each size of a screen and each scale no part lies over another that did not without the choice. Where the room is too small for it, all stands as without the choice.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(1, 1024, 768, true)]
    [InlineData(1.25, 1024, 768, false)]
    [InlineData(1.5, 1024, 768, false)]
    [InlineData(1.75, 1024, 768, false)]
    [InlineData(1, 800, 600, false)]
    [InlineData(1, 1280, 960, true)]
    [InlineData(1.25, 1280, 1024, true)]
    [InlineData(1.5, 1600, 1200, true)]
    [InlineData(2, 1600, 1200, false)]
    [InlineData(1, 1152, 720, true)]
    [InlineData(1, 1280, 720, true)]
    [InlineData(1.25, 1280, 720, true)]
    [InlineData(1.5, 1280, 720, false)]
    [InlineData(1, 1366, 768, true)]
    [InlineData(1.25, 1600, 900, true)]
    [InlineData(1, 1920, 1080, true)]
    [InlineData(1.25, 1920, 1080, true)]
    [InlineData(1.5, 1920, 1080, true)]
    [InlineData(2, 1920, 1080, true)]
    [InlineData(1, 3440, 1440, true)]
    [InlineData(1.5, 3840, 2160, true)]
    [InlineData(2, 3840, 2160, true)]
    public void TheEngineStandsBetweenTheHalves(double scale, int width, int height, bool fits) => With(b =>
    {
        Someone(b);
        using var h = new Helm(b);
        var pilot = new Flies { IsAllowed = true, CanStart = true };
        b.Client.OwnPilot = pilot;
        h.Engine.HasMeter = () => true;
        var bar = new EnbOwnActionBar(b.Desk, () => b.Client, () => h.Cockpit.ShortcutsDC);
        var arrows = new EnbOwnTargetButtons(b.Desk, () => b.Client, () => b.Scanner);
        var row = new EnbOwnExperience(b.Desk, () => b.Client);
        var small = new EnbOwnButtons(b.Desk, () => b.Client) { ShowsConnection = true, ShowsMultibox = true };
        foreach (var window in new EnbOwnWindow[] { bar, arrows, row, small }) Assert.True(window.Open());
        var target = Aim(b, 60, 0, "Hard", false, default);
        Vitals(target, 40f, 100f, .5f, 200f);
        b.Answer(60, EnbVerbs.Scan, EnbVerbs.Follow);
        EnbUiRect[] Slots() => [.. bar.Hits.Where(static s => s.Part == EnbOwnActionBar.Shortcut).OrderBy(static s => s.Index).Select(static s => s.Bounds)];
        EnbUiRect Of(int part) => h.Engine.Hits.Single(s => s.Part == part).Bounds;
        void Frames()
        {
            for (int i = 0; i < 2; i++)
            {
                h.Cockpit.Step();
                b.Step();
            }
        }

        HashSet<string> Over()
        {
            Frames();
            (string Name, EnbUiRect At)[] all = [.. Slots().Select(static s => ("slot", s)), .. bar.Hits.Where(static s => s.Part == EnbOwnActionBar.BankButton).Select(static s => ("bank", s.Bounds)), ("bar", bar.Bounds), .. h.Engine.Hits.Select(static s => ("engine", s.Bounds)), ("engine", h.Engine.Bounds), ("arrows", arrows.Bounds), ("experience", row.Bounds), ("small", small.Bounds), ("player", b.Self.Kept), .. b.Target.Hits.Select(static s => ("target", s.Bounds))];
            EnbUiRect screen = new(0, 0, b.Desk.Size.Width, b.Desk.Size.Height);
            HashSet<string> over = [.. all.Where(a => a.At.X < 0 || a.At.Y < 0 || a.At.Right > screen.Right || a.At.Bottom > screen.Bottom).Select(static a => a.Name + " beyond the screen")];
            for (int i = 0; i < all.Length; i++)
                for (int j = 0; j < i; j++)
                    if (all[i].Name != all[j].Name && !(all[i].Name == "bar" && all[j].Name is "slot" or "bank") && !(all[j].Name == "bar" && all[i].Name is "slot" or "bank" or "engine") && all[i].At.Intersect(all[j].At) is { Width: > .01, Height: > .01 }) over.Add(all[j].Name + " " + all[i].Name);
            return over;
        }

        string folder = Path.Combine(Path.GetTempPath(), "enbnext-halves-" + Guid.NewGuid().ToString("N"));
        bool rail = EnbModernMeasures.EdgeRailHidden;
        try
        {
            var layout = Layout(b, folder);
            foreach (var (hidden, option) in new[] { (false, EnbOwnHud.TwoHalves), (true, EnbOwnHud.TwoHalves), (false, EnbOwnHud.OneBank), (true, EnbOwnHud.OneBank) })
            {
                bool one = option == EnbOwnHud.OneBank;
                int half = one ? 3 : 6;
                EnbModernMeasures.EdgeRailHidden = hidden;
                var before = Over();
                var (slots, engine) = (Slots(), h.Engine.Bounds);
                void Choose(bool on)
                {
                    layout.Begin();
                    layout.SetOption(option, on);
                    Assert.True(layout.Save(), layout.Error);
                }

                Choose(true);
                var now = Over();
                Assert.True(now.IsSubsetOf(before), string.Join("; ", now.Except(before)));
                if (fits || one && width / scale >= 670)
                {
                    if (fits) Assert.Empty(now);
                    Assert.Equal((half * 2, one ? 2 : 0), (Slots().Length, bar.Hits.Count - Slots().Length));
                    var at = Slots();
                    double y = at[0].Y, middle = b.Desk.Size.Width / 2;
                    Assert.All(at, s => Assert.Equal((y, at[0].Width), (s.Y, s.Width)));
                    double[] line = [.. bar.Hits.Where(static s => s.Part == EnbOwnActionBar.BankButton && s.Index == 0).Select(static s => s.Bounds.Center.X), .. at[..half].Select(static s => s.Center.X), Of(EnbOwnEngine.Autopilot).Center.X, Of(EnbOwnEngine.Warp).Center.X, Of(EnbOwnEngine.Meter).Center.X, .. at[half..].Select(static s => s.Center.X), .. bar.Hits.Where(static s => s.Part == EnbOwnActionBar.BankButton && s.Index == 1).Select(static s => s.Bounds.Center.X), arrows.Bounds.Center.X];
                    Assert.Equal(line.Order(), line);
                    Assert.Equal(middle, Of(EnbOwnEngine.Warp).Center.X, 6);
                    Assert.Equal(middle - at[half - 1].Right, at[half].X - middle, 6);
                    Assert.Equal(at[0].Bottom, h.Engine.Bounds.Bottom, 6);

                    // One part now: the bar is made larger and moved, and the engine with it, with its buttons where they are seen.
                    EnbUiPlacement place = new(-.1, -.3, 1.2);
                    layout.Begin();
                    layout.Set(EnbUiGroup.ActionBar, place);
                    Assert.True(layout.Save(), layout.Error);
                    Frames();
                    b.Point(place.Apply(Of(EnbOwnEngine.Autopilot), b.Desk.Size).Center);
                    Assert.Equal(EnbOwnEngine.Autopilot, h.Engine.Hover.Part);
                    Assert.Equal(EnbUiGroup.ActionBar, h.Engine.Hits[0].Group);
                    layout.Begin();
                    layout.Set(EnbUiGroup.ActionBar, EnbUiPlacement.Identity);
                    Assert.True(layout.Save(), layout.Error);
                    b.Point(new(1, 1));
                }
                else Assert.Equal((slots[0], slots[11], engine), (Slots()[0], Slots()[11], h.Engine.Bounds));

                // In a station there is neither.
                b.Client.Shown = Station();
                Frames();
                Assert.Equal((0, 0), (bar.Hits.Count, h.Engine.Hits.Count));
                b.Client.Shown = null;

                Choose(false);
                Over();
                Assert.Equal((slots[0], slots[11], engine), (Slots()[0], Slots()[11], h.Engine.Bounds));
            }
        }
        finally
        {
            EnbModernMeasures.EdgeRailHidden = rail;
            b.Client.OwnPilot = null;
            Directory.Delete(folder, true);
        }

        foreach (var window in new EnbOwnWindow[] { bar, arrows, row, small }) window.Close();
    }, scale, width, height);
}
