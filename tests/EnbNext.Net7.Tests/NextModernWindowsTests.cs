using System.Numerics;
using System.Reflection;
using EnbNext.Assets;
using EnbNext.Host.Sdl;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rect = EnbNext.Presentation.EnbUiRect;

namespace EnbNext.Net7.Tests;

/// <summary>What all windows of the Modern UI have in common on the ported client, beside the same parts of the earlier client's (EnbInventoryUi.Modern*): the same layouts give the same elements and places; then the mouse and the keys as
/// they come through the client (EnbOwnInterface).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernWindowsTests : IDisposable
{
    private readonly IEnbModernTextRenderer? _font = EnbModernText.Renderer;
    private static readonly SdlModernTextRenderer s_font = new();

    public NextModernWindowsTests() => EnbModernText.Renderer = s_font;

    public void Dispose()
    {
        EnbOwnInterface.CloseAll();
        EnbModernText.Renderer = _font;
    }

    private sealed class Mouse : EnbMouseHandler
    {
        public float X, Y;
        public override void Destroy() { }
        public override void GetPosition(out float x, out float y) => (x, y) = (X, Y);
        public override void SetPosition(float x, float y) { }
    }

    private sealed class Places : IEnbOwnPlaces
    {
        public readonly Dictionary<string, EnbUiPoint> At = [], Of = [];
        public readonly List<string> Said = [];
        public EnbUiPoint? PlaceOf(string window) => At.TryGetValue(window, out var at) ? at : null;
        public EnbUiPoint? SizeOf(string window) => Of.TryGetValue(window, out var size) ? size : null;
        public void Moved(string window, EnbUiPoint at) => Said.Add(FormattableString.Invariant($"{window} at {at.X:F4} {at.Y:F4}"));
        public void Resized(string window, EnbUiPoint size) => Said.Add(FormattableString.Invariant($"{window} is {size.X:F2} x {size.Y:F2}"));
    }

    /// <summary>A window that a test lays out.</summary>
    private sealed class Sample(EnbOwnDesk desk, string name = "Sample") : EnbOwnWindow(desk)
    {
        public Action<Sample>? Layout;
        public Func<bool>? Asks;
        public object? Page;
        protected override object? About => Page;
        public readonly List<string> Did = [];
        public int Built;
        public nuint Stands;
        public EnbUiPoint Least = new(120, 80);
        public bool Stays, TakesDrops, WantsKeys, HasGear;
        protected override bool HasSettings => HasGear;
        public int In_ = Windows;
        protected internal override int Layer => In_;
        public EnbUiGroup Part_;
        protected internal override EnbUiGroup AsAWhole => Part_;

        public override string Name => name;
        protected override void Build()
        {
            Built++;
            Layout?.Invoke(this);
        }

        protected override bool HasChanged() => Asks?.Invoke() == true;
        protected override void Click(int part, int index, bool right) => Did.Add($"click {part}/{index}{(right ? " right" : "")}{(PressFlags != 0 ? $" {PressFlags:X}" : "")}");
        protected override void Down(int part, int index, bool right) => Did.Add($"down {part}/{index}{(right ? " right" : "")}");
        protected override void Dragged(int part, int index, EnbUiPoint from, EnbUiPoint to) => Did.Add(FormattableString.Invariant($"drag {part}/{index} {to.X - from.X:F0} {to.Y - from.Y:F0}"));
        protected override bool Dropped(int part, int index, EnbUiPoint at)
        {
            Did.Add($"up {part}/{index}");
            return TakesDrops;
        }

        protected override void Wheel(int part, int index, int by) => Did.Add($"wheel {part}/{index} {by}");
        protected override void Scroll(int bar, int first)
        {
            Did.Add($"scroll {bar} {first}");
            First = first;
        }

        protected override void Closed() => Did.Add("closed");
        protected override EnbUiPoint LeastSize => Least;
        protected override bool ClosesWithEscape => !Stays;
        public override bool Replaces(nuint window) => window == Stands;
        protected internal override bool Key(in EnbInputEvent e)
        {
            if (!WantsKeys) return base.Key(in e);
            Did.Add($"key {e.Key:X}");
            return true;
        }

        public int First;

        // The parts of a layout, for the tests.
        public Rect At(double width, double height, double x, double y) => PlaceAt(width, height, x, y);
        public EnbUiPoint Size(EnbUiPoint size) => SizeOr(size);
        public void Texts(string text, Rect area, EnbRgb colour, double size, int align, bool letters) => Text(text, area, colour, size, align, letters);
        public void Frames(EnbOwnFrameKind kind, Rect bounds, int part, int index = 0) => Frame(kind, bounds, part, index);
        public void Buttons(int part, int index, string text, Rect bounds, double size, string? tip, bool enabled, float opacity) => Button(part, index, text, bounds, size, tip, enabled, opacity);
        public void Crosses(Rect bounds, float opacity) => Cross(bounds, opacity);
        public void Lights(int part, int index, Rect bounds) => Light(part, index, bounds);
        public void Bars_(int id, Rect area, int total, int visible, int first) => ScrollBar(id, area, total, visible, first);
        public void Corners() => Corner();
        public void Spot(int part, int index, Rect bounds, string? tip = null) => Place(part, index, bounds, tip);
        public EnbOwnTextBox NewLine(int most) => MakeLine(most);
        public void Search(EnbOwnTextBox line, Rect bounds, double size, string empty) => SearchBox(line, bounds, size, empty);
        public EnbUiGroup In { set => Group = value; }
        public double RoomOfBar => BarRoom;
    }

    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    private sealed class Stage : IDisposable
    {
        public readonly Mouse Mouse = new();
        public readonly EnbOwnDesk Desk;
        public readonly Places Places = new();
        public readonly List<string> Sounds = [];
        private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;

        private Exception? _fault;

        public Stage(EnbDX8Wrapper dx8, double scale = 1)
        {
            EnbOwnInterface.Failed = (_, fault) => _fault = fault;
            EnbInputHandlers.Mouse = Mouse;
            Desk = new(dx8) { Scale = scale, Places = Places, Sound = Sounds.Add };
        }

        public void Dispose()
        {
            Desk.Dispose();
            EnbOwnInterface.Failed = null;
            EnbInputHandlers.Mouse = _mouse;
        }

        public void Point(double x, double y) => (Mouse.X, Mouse.Y) = ((float)(x / Desk.Size.Width), (float)(y / Desk.Size.Height));
        public bool Put(ushort key, ushort flags = 0) => EnbOwnInterface.Take(new EnbInputEvent { Key = key, Flags = flags, X = Mouse.X, Y = Mouse.Y });
        public bool Press(double x, double y, ushort button = 1, ushort flags = 0)
        {
            Point(x, y);
            return Put(button, flags);
        }

        public bool Release(double x, double y, ushort button = 1)
        {
            Point(x, y);
            return Put(button, 0x1000);
        }

        public void Frame()
        {
            EnbOwnInterface.Draw(null!);
            Assert.True(_fault is null, _fault?.ToString()); // a window that throws is only closed
        }
    }

    // ---- the same

    [InstalledRetailFact]
    public void TheSameLayoutGivesTheElementsOfToday() => EnbInstalledInterfaceRig.With(rig =>
    {
        var random = new Random(1291);
        int compared = 0, frames = 0, texts = 0, hovered = 0;
        foreach (double scale in new[] { 1d, 1.25, 1.5 })
        {
            using var stage = new Stage(rig.Assets.Dx8!, scale);
            var window = new Sample(stage.Desk);
            Assert.True(window.Open());
            for (int round = 0; round < 60; round++)
            {
                // What the layout is made of, drawn by lot, then played on both.
                var steps = new List<Action<Sample>>();
                double u = stage.Desk.Unit;
                Rect Some(double most) => new(random.NextDouble() * 400, random.NextDouble() * 300, 25 + random.NextDouble() * most, 25 + random.NextDouble() * most);
                EnbRgb Colour() => new((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
                string[] words = ["Inventory", "Sell", "1 / 40 slots", "gjpq", "Ä x", "a longer line that goes on for a while"];
                var outer = Some(300);
                steps.Add(w => w.Frames(EnbOwnFrameKind.Window, outer, EnbOwnWindow.Body));
                int count = random.Next(3, 14);
                bool crossed = false;
                for (int i = 0; i < count; i++)
                {
                    int n = i;
                    var r = Some(120);
                    string word = words[random.Next(words.Length)];
                    double size = (10 + random.Next(12)) * u;
                    switch (random.Next(7))
                    {
                        case 0:
                            var kind = (EnbOwnFrameKind)random.Next(3);
                            string name = kind switch { EnbOwnFrameKind.Window => "DIALOG_BOX_WINDOW", EnbOwnFrameKind.Info => "DIALOG_BOX_INFO", _ => "DIALOG_BOX_OPTION" };
                            // Up to what the model can be, and beyond.
                            var big = r with { Width = r.Width * (random.Next(4) == 0 ? 6 : 1) };
                            steps.Add(w => w.Frames(kind, big, 0));
                            break;
                        case 1:
                            bool enabled = random.Next(3) > 0;
                            float opacity = random.Next(2) == 0 ? 1 : .4f;
                            steps.Add(w => w.Buttons(1, n, word, r, size, "t" + n, enabled, opacity));
                            break;
                        case 2:
                            float clear = random.Next(2) == 0 ? 1 : .4f;
                            if (!crossed) steps.Add(w => w.Crosses(r, clear));
                            crossed = true;
                            break;
                        case 3:
                            int visible = random.Next(1, 30), total = random.Next(4) == 0 ? visible : random.Next(1, 60), first = random.Next(-2, 60);
                            var area = r with { Height = r.Height + 40 };
                            steps.Add(w => w.Bars_(n, area, total, visible, first));
                            break;
                        default:
                            var colour = Colour();
                            int align = random.Next(3);
                            bool letters = random.Next(3) == 0;
                            steps.Add(w => w.Texts(word, r, colour, size, align, letters));
                            break;
                    }
                }
                for (int pass = 0; pass < 2; pass++)
                {
                    // First without the mouse on anything, then with it on one of the places.
                    string? over = null;
                    if (pass == 0) stage.Point(stage.Desk.Size.Width - 1, stage.Desk.Size.Height - 1);
                    else
                    {
                        var hit = window.Hits[random.Next(window.Hits.Count)];
                        stage.Point(hit.Bounds.Center.X, hit.Bounds.Center.Y);
                    }
                    window.Layout = w => steps.ForEach(s => s(w));
                    window.Dirty();
                    stage.Frame(); // it follows the mouse
                    if (pass == 1)
                    {
                        over = Id(window.Hover);
                        Assert.NotNull(over);
                        hovered++;
                    }
                    var here = window.Elements.ToList();
                    string what = $"scale {scale}, round {round}, mouse on {over}";
                    NextFixed.Window(what, window);
                    NextFixed.Is(here.Count);
                    for (int i = 0; i < here.Count; i++)
                    {
                        compared++;
                        NextFixed.Is(here[i] is EnbOwnFrame frame ? frame.Bounds : ((EnbInterfaceTextElement)here[i]).Bounds);
                        if (here[i] is EnbOwnFrame)
                        {
                            frames++;
                            continue;
                        }
                        texts++;
                    }
                    NextFixed.Is(window.Hits.Count);
                    foreach (var hit in window.Hits)
                    {
                        string id = Id((hit.Part, hit.Index))!;
                        NextFixed.Is(id);
                        Near(hit.Bounds, what + ", " + id);
                    }
                }
            }
            window.Close();
        }
        Assert.True(compared > 3000 && frames > 400 && texts > 1000 && hovered == 180, $"{compared} {frames} {texts} {hovered}");

        static string? Id((int Part, int Index) at) => at.Part switch
        {
            EnbOwnWindow.Nothing => null, EnbOwnWindow.Body => "minv/frame", EnbOwnWindow.CloseButton => "minv/close", 1 => "b/" + at.Index, EnbOwnWindow.ScrollTrack => $"s{at.Index}/scrollTrack", EnbOwnWindow.ScrollThumb => $"s{at.Index}/scrollThumb",
            _ => "?" + at.Part,
        };
    }, 1280, 960);

    private static void Near(Rect b, string what)
        => NextFixed.Is(b.X, b.Y, b.Width, b.Height);

    [InstalledRetailFact]
    public void AFrameHasTheCornersOfToday() => EnbInstalledInterfaceRig.With(rig =>
    {
        var kept = new EnbOwnFrames();
        var element = new EnbOwnFrame();
        foreach (var (kind, name) in new[] { (EnbOwnFrameKind.Window, "DIALOG_BOX_WINDOW"), (EnbOwnFrameKind.Info, "DIALOG_BOX_INFO"), (EnbOwnFrameKind.Option, "DIALOG_BOX_OPTION"), (EnbOwnFrameKind.Tooltip, "TOOLTIPS") })
        {
            var art = kept[kind]!;
            Assert.Same(art, kept[kind]);
            foreach (var (width, height) in new[] { (100d, 100d), (10d, 5d), (20d, 16d), (60.04, 40.96), (120.6, 80.7), (300d, 33.3), (300d, 90d), (200d, 90d), (499.96, 499d), (640d, 700d), (100d, 100d) })
                foreach (double unit in new[] { 0.75, 1, 1.4 })
                {
                    element.Show(kind, new(3, 4, width * unit, height * unit), unit);
                    art.Place(element);
                    NextFixed.Is(element.Places);
                }
            Assert.NotNull(art.Texture);
            NextFixed.Is(art.UVs.ToArray());
            NextFixed.Is(Path.GetFileNameWithoutExtension(art.Texture!.Name));
            for (int i = 0; i < EnbOwnFrameArt.Corners; i++) NextFixed.Is(art.UVs[i]);
        }
        kept.Release();
    });

    [InstalledRetailFact]
    public void AFrameIsDrawnWithItsTexture() => EnbInstalledInterfaceRig.With(rig =>
    {
        var before = EnbW3DAssetManager.Instance!.Dx8;
        var frames = new EnbOwnFrames();
        var art = frames[EnbOwnFrameKind.Window]!;
        var device = new RecordingDX8Device();
        var dx8 = new EnbDX8Wrapper(device) { Caps = TestCaps.Make(maxWidth: 4096, maxHeight: 4096), TextureClock = 1, TexturesEnabled = false };
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.ReleaseGlobalBuffers();
        EnbW3DAssetManager.Instance!.Dx8 = dx8;
        try
        {
            using var surface = new EnbOwnSurface(dx8);
            surface.Begin(new(800, 600), 1);
            var frame = new EnbOwnFrame().Show(EnbOwnFrameKind.Window, new(100, 50, 200, 100), 1);
            surface.Draw(frame, art, EnbUiPlacement.Identity);
            surface.Draw(frame, art, new(0.5, 0, 1)); // with the same texture, in one go
            surface.End();
            var draw = Assert.Single(device.Calls, c => c.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).Split(' ');
            Assert.Equal(("32", "36"), (draw[3], draw[5]));
            const int Stride = EnbDynamicVBAccess.StagingStride;
            var bytes = device.Buffers.Single(b => b.Bytes.Length == 5000 * Stride).Bytes;
            float F(int corner, int at) => BitConverter.ToSingle(bytes, corner * Stride + at);
            Vector2 At(int corner) => new((F(corner, 0) + 1) * 400 + .5f, (1 - F(corner, 4)) * 300 + .5f);
            for (int i = 0; i < 16; i++)
            {
                Assert.True(Vector2.Distance(At(i), new(100 + frame.Places[i].X * 200, 50 + frame.Places[i].Y * 100)) < 0.01f, $"{i}: {At(i)}");
                Assert.True(Vector2.Distance(At(16 + i), At(i) + new Vector2(400, 0)) < 0.01f);
                Assert.Equal(art.UVs[i], new Vector2(F(i, 0x1C), F(i, 0x20)));
                Assert.Equal(0xFFFFFFFF, BitConverter.ToUInt32(bytes, i * Stride + 0x18));
            }
            // Its corners reach its edges, and the second one has its own triangles.
            Assert.Equal((0f, 1f, 0f, 1f), (frame.Places.Min(p => p.X), frame.Places.Max(p => p.X), frame.Places.Min(p => p.Y), frame.Places.Max(p => p.Y)));
            var indices = MemoryMarshalWords(device.Buffers.Single(b => b.Bytes.Length == 10000).Bytes, 108);
            Assert.Equal(art.Triangles.ToArray().Select(t => (int)t).Concat(art.Triangles.ToArray().Select(t => t + 16)), indices);
        }
        finally
        {
            EnbW3DAssetManager.Instance!.Dx8 = before;
            frames.Release();
            EnbDynamicVBAccess.ReleaseGlobalBuffers();
            EnbDynamicIBAccess.ReleaseGlobalBuffers();
        }

        static IEnumerable<int> MemoryMarshalWords(byte[] bytes, int count) => Enumerable.Range(0, count).Select(i => (int)BitConverter.ToUInt16(bytes, i * 2)).ToArray();
    });

    // ---- where it stands

    [InstalledRetailFact]
    public void AWindowStandsWhereThePlayerLeftIt() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig.Assets.Dx8!);
        var window = new Sample(stage.Desk);
        window.Layout = w => w.Frames(EnbOwnFrameKind.Window, w.At(200, 100, 700, 600), EnbOwnWindow.Body);
        window.Open();
        stage.Frame();
        Assert.Equal(new Rect(700, 600, 200, 100), window.Bounds);
        // A press that hardly moves is no drag, and nothing is kept of it.
        Assert.True(stage.Press(710, 610));
        stage.Point(711, 612);
        stage.Frame();
        Assert.True(stage.Release(711, 612));
        Assert.Equal((new Rect(700, 600, 200, 100), 0), (window.Bounds, stage.Places.Said.Count));
        window.Did.Clear();
        stage.Press(710, 610);
        stage.Point(500, 400);
        stage.Frame();
        Assert.Equal(new Rect(490, 390, 200, 100), window.Bounds);
        // Back to nearly where it was taken: it is being moved, so that counts too.
        stage.Point(711, 611);
        stage.Frame();
        Assert.Equal(new Rect(701, 601, 200, 100), window.Bounds);
        // Not beyond the screen (1024 x 768).
        stage.Point(-50, 5000);
        stage.Frame();
        Assert.Equal(new Rect(0, 668, 200, 100), window.Bounds);
        stage.Point(2000, -100);
        stage.Frame();
        Assert.Equal(new Rect(824, 0, 200, 100), window.Bounds);
        stage.Point(510, 410);
        Assert.Empty(stage.Places.Said);
        stage.Release(520, 420); // where it is let go of counts, not where the last frame saw it
        stage.Frame();
        Assert.Equal(new Rect(510, 410, 200, 100), window.Bounds);
        Assert.Equal([FormattableString.Invariant($"Sample at {510d / 1024:F4} {410d / 768:F4}")], stage.Places.Said);
        Assert.DoesNotContain(window.Did, d => d.StartsWith("click", StringComparison.Ordinal));
        // What is kept is on the screen too, wherever the mouse let go of it.
        stage.Press(520, 420);
        stage.Release(-50, 5000);
        Assert.Equal(FormattableString.Invariant($"Sample at {0d:F4} {668d / 768:F4}"), stage.Places.Said[^1]);
        stage.Frame();
        stage.Press(10, 680);
        stage.Release(2000, -100);
        Assert.Equal(FormattableString.Invariant($"Sample at {824d / 1024:F4} {0d:F4}"), stage.Places.Said[^1]);
        stage.Frame();
        stage.Press(834, 10);
        stage.Release(520, 420);
        stage.Frame();
        // Another one finds it in the preferences; a place from a larger screen comes onto this one.
        stage.Places.At["Other"] = new(0.5, 0.25);
        stage.Places.At["Far"] = new(0.99, 0.99);
        foreach (var (name, at) in new[] { ("Other", new Rect(512, 192, 200, 100)), ("Far", new(824, 668, 200, 100)) })
        {
            var other = new Sample(stage.Desk, name) { Layout = window.Layout };
            other.Open();
            stage.Frame();
            Assert.Equal(at, other.Bounds);
        }
        stage.Places.At["Sample"] = new(0.25, 0.25);
        stage.Frame();
        Assert.Equal(510, window.Bounds.X);
        window.PlacesChanged();
        stage.Frame();
        Assert.Equal(new Rect(256, 192, 200, 100), window.Bounds);
    });

    [InstalledRetailFact]
    public void TheGripMakesItLargerAndItsCornerStays() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig.Assets.Dx8!);
        double u = stage.Desk.Unit;
        Assert.Equal(0.75, u);
        var window = new Sample(stage.Desk) { Least = new(100, 60) };
        window.Layout = w =>
        {
            var size = w.Size(new(400, 300));
            w.Frames(EnbOwnFrameKind.Window, w.At(size.X * u, size.Y * u, 300, 200), EnbOwnWindow.Body);
            w.Corners();
        };
        window.Open();
        stage.Frame();
        Assert.Equal(new Rect(300, 200, 300, 225), window.Bounds);
        var grip = window.Hits.Single(h => h.Part == EnbOwnWindow.Grip).Bounds;
        Assert.True(grip.Right < 600 && grip.Right > 595 && grip.Bottom < 425 && grip.Bottom > 420, grip.ToString());
        Assert.True(stage.Press(grip.X + 2, grip.Y + 2));
        stage.Point(grip.X + 32, grip.Y + 17);
        stage.Frame();
        Assert.Equal(new Rect(300, 200, 330, 240), window.Bounds);
        stage.Point(5000, 5000); // to the edge of the screen and no further
        stage.Frame();
        Assert.Equal((300d, 200d, 724d, 568d), (window.Bounds.X, window.Bounds.Y, window.Bounds.Width, window.Bounds.Height));
        stage.Point(0, 0);
        stage.Frame();
        Assert.Equal(new Rect(300, 200, 75, 45), window.Bounds);
        Assert.Empty(stage.Places.Said);
        stage.Release(grip.X + 32, grip.Y + 17);
        stage.Frame();
        Assert.Equal(new Rect(300, 200, 330, 240), window.Bounds);
        Assert.Equal(["Sample is 440.00 x 320.00", FormattableString.Invariant($"Sample at {300d / 1024:F4} {200d / 768:F4}")], stage.Places.Said);
        // Pressed and not moved: nothing is kept.
        stage.Places.Said.Clear();
        grip = window.Hits.Single(h => h.Part == EnbOwnWindow.Grip).Bounds;
        stage.Press(grip.X + 2, grip.Y + 2);
        stage.Release(grip.X + 2, grip.Y + 2);
        Assert.Empty(stage.Places.Said);
        // A size that is kept, within this screen.
        stage.Places.Of["Kept"] = new(5000, 10);
        var kept = new Sample(stage.Desk, "Kept") { Least = new(100, 60), Layout = window.Layout };
        kept.Open();
        stage.Frame();
        Assert.Equal((new EnbUiPoint(1024 / u - 8, 60)), new EnbUiPoint(kept.Bounds.Width / u, kept.Bounds.Height / u));
    });

    // ---- the mouse

    [InstalledRetailFact]
    public void AClickIsAPressAndALetGoAtTheSamePlace() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig.Assets.Dx8!);
        var window = new Sample(stage.Desk);
        window.Layout = w =>
        {
            w.Frames(EnbOwnFrameKind.Window, w.At(300, 200, 100, 100), EnbOwnWindow.Body);
            w.Buttons(1, 0, "One", new(110, 110, 80, 24), 14, "first", true, 1);
            w.Buttons(1, 1, "Two", new(200, 110, 80, 24), 14, "second", true, 1);
            w.Spot(2, 7, new(110, 150, 40, 40));
            w.Crosses(new(370, 105, 24, 24), 1);
        };
        window.Open();
        stage.Point(120, 120);
        stage.Frame();
        Assert.Equal(((1, 0), "first"), (window.Hover, window.Tip));
        Assert.True(EnbOwnInterface.HasMouse);
        int built = window.Built;
        stage.Frame();
        Assert.Equal(built, window.Built); // laid out once for it
        stage.Point(121, 120);
        stage.Frame();
        Assert.Equal(built, window.Built); // and not again on the same place
        Assert.True(stage.Press(120, 120));
        Assert.Equal((0, 0), window.Hover); // a press takes the light away
        stage.Frame();
        stage.Frame();
        Assert.Equal((0, 0), window.Hover);
        Assert.True(stage.Release(121, 121));
        Assert.Equal(["down 1/0", "drag 1/0 1 1", "up 1/0", "click 1/0"], window.Did);
        stage.Frame();
        Assert.Equal((0, 0), window.Hover); // and it comes back with the mouse
        stage.Point(122, 121);
        stage.Frame();
        Assert.Equal((1, 0), window.Hover);
        window.Did.Clear();
        // Let go of somewhere else: no click.
        stage.Press(120, 120);
        stage.Release(210, 120);
        Assert.Equal(["down 1/0", "drag 1/0 90 0", "up 1/0"], window.Did);
        window.Did.Clear();
        // The right button, with shift; and a second button while one is held does nothing.
        stage.Press(120, 160, 2, 0x100);
        stage.Press(120, 160, 1);
        Assert.True(stage.Release(120, 160, 1));
        Assert.Equal(["down 2/7 right"], window.Did);
        Assert.Same(window, stage.Desk.Holder);
        stage.Release(120, 160, 2);
        Assert.Equal(["down 2/7 right", "up 2/7", "click 2/7 right 100"], window.Did);
        Assert.Null(stage.Desk.Holder);
        window.Did.Clear();
        // A drag that ends in a drop is no click.
        window.TakesDrops = true;
        stage.Press(120, 160);
        stage.Release(120, 160);
        Assert.Equal(["down 2/7", "up 2/7"], window.Did);
        window.TakesDrops = false;
        window.Did.Clear();
        // Held, it has the mouse wherever that goes.
        stage.Press(120, 160);
        stage.Point(800, 700);
        Assert.True(EnbOwnInterface.HasMouse);
        stage.Release(800, 700);
        Assert.False(EnbOwnInterface.HasMouse);
        // Beside it: the client's.
        Assert.False(stage.Press(800, 700));
        Assert.False(stage.Release(800, 700));
        Assert.False(stage.Press(99, 99));
        // A button that was pressed on the client's side and let go of here is the client's.
        Assert.False(stage.Release(120, 120));
        window.Did.Clear();
        Assert.True(stage.Put(0x101) && stage.Put(0x102));
        Assert.Equal(["wheel 1/0 1", "wheel 1/0 -1"], window.Did);
        stage.Point(800, 700);
        Assert.False(stage.Put(0x101));
        stage.Press(380, 115);
        Assert.True(window.IsOpen);
        stage.Release(380, 115);
        Assert.False(window.IsOpen);
        Assert.Equal("closed", window.Did[^1]);
        Assert.False(stage.Press(120, 120));
    });

    /// <summary>What is pressed belongs to what the window showed then. With another page a release does nothing, whatever lies there now; a window that is moved goes on moving.</summary>
    [InstalledRetailFact]
    public void AnotherPageEndsAPress() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig.Assets.Dx8!);
        var window = new Sample(stage.Desk) { Page = "a" };
        EnbOwnTextBox? line = null;
        window.Layout = w =>
        {
            w.Frames(EnbOwnFrameKind.Window, w.At(300, 300, 100, 100), EnbOwnWindow.Body);
            w.Spot(1, 0, new(110, 110, 80, 24));
            w.Bars_(5, new(200, 150, 100, 200), 40, 10, w.First);
            w.Crosses(new(370, 105, 24, 24), 1);
            w.Search(line!, new(110, 200, 80, 24), 14, "");
        };
        line = window.NewLine(6);
        window.Open();
        stage.Frame();
        var track = window.Hits.Single(h => h.Part == EnbOwnWindow.ScrollTrack).Bounds;
        var thumb = window.Hits.Single(h => h.Part == EnbOwnWindow.ScrollThumb).Bounds;
        (string What, EnbUiPoint At)[] places = [("click 1/0", new(120, 120)), ("scroll 5 9", new(track.Center.X, track.Bottom - 5)), ("line", new(120, 210)), ("closed", new(380, 115))];
        foreach (bool drawn in (bool[])[false, true])
            foreach (bool other in (bool[])[true, false])
                foreach (var (what, at) in places)
                {
                    window.Did.Clear();
                    window.First = 0;
                    window.Dirty();
                    stage.Desk.Type(null);
                    stage.Frame();
                    Assert.True(stage.Press(at.X, at.Y));
                    if (other) window.Page = new object();
                    if (drawn) stage.Frame();
                    Assert.True(stage.Release(at.X, at.Y));
                    bool did = what == "line" ? line.IsTyping : window.Did.Contains(what);
                    Assert.True(did != other, $"{what}, another page {other}, drawn {drawn}: {string.Join(", ", window.Did)}");
                    Assert.Null(stage.Desk.Holder);
                    if (!window.IsOpen) window.Open();
                }
        // The thumb of a bar.
        foreach (bool other in (bool[])[true, false])
        {
            window.Did.Clear();
            window.First = 0;
            window.Dirty();
            stage.Frame();
            stage.Press(thumb.Center.X, thumb.Center.Y);
            if (other) window.Page = new object();
            stage.Point(thumb.Center.X, thumb.Center.Y + 50);
            stage.Frame();
            stage.Release(thumb.Center.X, thumb.Center.Y + 60);
            Assert.Equal(other, window.First == 0);
        }
        // The window itself.
        var before = window.Bounds;
        stage.Press(150, 380);
        stage.Point(170, 390);
        stage.Frame();
        window.Page = new object();
        stage.Release(190, 400);
        stage.Frame();
        Assert.Equal((before.X + 40, before.Y + 20), (window.Bounds.X, window.Bounds.Y));
        Assert.Single(stage.Places.Said);
    });

    [InstalledRetailFact]
    public void TheOneInFrontHasTheMouse() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig.Assets.Dx8!);
        Sample Make(string name, double x)
        {
            var made = new Sample(stage.Desk, name);
            made.Layout = w =>
            {
                w.Frames(EnbOwnFrameKind.Window, w.At(200, 100, x, 100), EnbOwnWindow.Body);
                w.Spot(1, 0, new(x + 10, 110, 180, 80), name);
            };
            made.Open();
            return made;
        }

        Sample a = Make("a", 100), b = Make("b", 200);
        stage.Point(250, 150); // on both
        stage.Frame();
        stage.Frame(); // the one behind sees it when the one in front stands
        Assert.Equal(((0, 0), (1, 0)), (a.Hover, b.Hover));
        stage.Press(250, 150);
        stage.Release(250, 150);
        Assert.Equal((0, 3), (a.Did.Count, b.Did.Count));
        // A press on the one behind brings it to the front.
        stage.Press(150, 150);
        stage.Release(150, 150);
        stage.Press(250, 150);
        stage.Release(250, 150);
        Assert.Equal((6, 3), (a.Did.Count, b.Did.Count));
        stage.Point(251, 150);
        stage.Frame();
        Assert.Equal(((1, 0), (0, 0)), (a.Hover, b.Hover));
        // Escape closes the one in front, then the next, then it is the client's.
        Assert.True(stage.Put(0x1B));
        Assert.True(stage.Put(0x1B, 0x1000));
        Assert.Equal((false, true), (a.IsOpen, b.IsOpen));
        Assert.True(stage.Put(0x1B));
        stage.Put(0x1B, 0x1000);
        Assert.Equal((false, false), (a.IsOpen, b.IsOpen));
        Assert.False(stage.Put(0x1B));
        Assert.False(stage.Put(0x1B, 0x1000));
        // One that Escape leaves open, and one that a key goes to.
        b.Stays = true;
        b.Open();
        Assert.False(stage.Put(0x1B));
        Assert.False(stage.Put('B'));
        b.WantsKeys = true;
        Assert.True(stage.Put('B'));
        Assert.True(stage.Put('B', 0x1000));
        Assert.Equal("key 42", b.Did[^1]);
        // Alt and Escape is Windows' own.
        a.Open();
        b.WantsKeys = false;
        Assert.False(stage.Put(0x1B, 0x400));
        Assert.True(a.IsOpen);
        // It stands for a window of the client as long as it is open.
        a.Stands = 77;
        Assert.True(EnbOwnInterface.Replaces(77));
        Assert.False(EnbOwnInterface.Replaces(78));
        a.Close();
        Assert.False(EnbOwnInterface.Replaces(77));
        // A fault has closed it, and nobody told the desk: what lies there is the client's.
        Assert.True(stage.Press(350, 150));
        stage.Release(350, 150);
        EnbOwnInterface.Close(b);
        Assert.False(stage.Press(350, 150));
        stage.Release(350, 150);
        b.Close();
    });

    [InstalledRetailFact]
    public void WhatStandsOnTheScreenStaysBehindTheWindows() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig.Assets.Dx8!);
        Sample Make(string name, int layer)
        {
            var made = new Sample(stage.Desk, name) { In_ = layer, WantsKeys = true };
            made.Layout = w => w.Spot(1, 0, new(100, 100, 100, 100));
            made.Open();
            return made;
        }

        string Front(List<Sample> all)
        {
            foreach (var each in all) each.Did.Clear();
            stage.Put('B');
            stage.Put('B', 0x1000);
            stage.Press(150, 150);
            stage.Release(150, 150);
            return string.Join(' ', all.Where(s => s.Did.Contains("key 42")).Select(s => s.Name)) + " " + string.Join(' ', all.Where(s => s.Did.Contains("click 1/0")).Select(s => s.Name));
        }

        stage.Frame();
        Sample bag = Make("bag", 1), chat = Make("chat", 0), second = Make("second", 0);
        List<Sample> all = [bag, chat, second];
        stage.Frame();
        Assert.Equal("bag bag", Front(all));
        chat.Open();
        Assert.Equal("bag bag", Front(all));
        var map = Make("map", 1);
        all.Add(map);
        stage.Frame();
        Assert.Equal("map map", Front(all));
        bag.Open();
        Assert.Equal("bag bag", Front(all));
        bag.Close();
        map.Close();
        Assert.Equal("chat chat", Front(all)); // it was opened again, after the second
        second.Open();
        Assert.Equal("second second", Front(all));
        // A press does not change the order of what stands on the screen.
        chat.Layout = w => w.Spot(1, 0, new(50, 100, 150, 100));
        chat.Dirty();
        stage.Frame();
        stage.Press(60, 150);
        stage.Release(60, 150);
        Assert.Equal("second second", Front(all));
    });

    [InstalledRetailFact]
    public void AScrollBarIsDraggedAndClicked() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig.Assets.Dx8!);
        var window = new Sample(stage.Desk);
        window.Layout = w =>
        {
            w.Frames(EnbOwnFrameKind.Window, w.At(300, 400, 100, 100), EnbOwnWindow.Body);
            w.Bars_(3, new(100, 100, 300, 400), 50, 10, w.First);
            w.Bars_(4, new(100, 100, 200, 400), 10, 10, 0); // all is seen: no bar
        };
        window.Open();
        stage.Frame();
        var bar = Assert.Single(window.Bars);
        Rect Thumb() => window.Hits.Single(h => h.Part == EnbOwnWindow.ScrollThumb).Bounds;
        double x = Thumb().Center.X;
        Assert.Equal(300 - (300 - stage.Desk.Unit * 0 - window.RoomOfBar), window.RoomOfBar);
        // A page down, a page up.
        stage.Press(x, bar.Track.Bottom - 2);
        stage.Release(x, bar.Track.Bottom - 2);
        stage.Frame();
        Assert.Equal((9, "slider_bar_1.wav"), (window.First, stage.Sounds.Single()));
        stage.Press(x, bar.Track.Y + 1);
        stage.Release(x, bar.Track.Y + 1);
        stage.Frame();
        Assert.Equal(0, window.First);
        window.Did.Clear();
        // The thumb goes along with the mouse, held where it was taken.
        double grab = Thumb().Y + 7, room = bar.Track.Height - Thumb().Height;
        stage.Press(x, grab);
        stage.Point(x - 300, grab + room / 2);
        stage.Frame();
        Assert.Equal(20, window.First);
        int built = window.Built;
        stage.Point(x - 300, grab + room / 2 + 0.01);
        stage.Frame();
        Assert.Equal((20, built), (window.First, window.Built)); // the same line: nothing is laid out anew
        stage.Point(x, 5000);
        stage.Frame();
        Assert.Equal(40, window.First);
        stage.Release(x, grab + room / 4);
        Assert.Equal(10, window.First);
        Assert.DoesNotContain(window.Did, d => d.StartsWith("click", StringComparison.Ordinal));
        Assert.Single(stage.Sounds.Skip(1)); // none for the thumb
    });

    // ---- the keys

    internal sealed class Host : IEnbInputHost
    {
        public bool IsForeground() => true;
        public int GetMessageTime() => 0;
        public uint GetMessagePos() => 0;
        public uint GetTickCount() => 0;
        public uint GetCaretBlinkTime() => 500;
        public void GetCursorPos(out int x, out int y) => x = y = 0;
        public void SetCursorPos(int x, int y) { }
        public void ScreenToClient(ref int x, ref int y) { }
        public void ClientToScreen(ref int x, ref int y) { }
        public void GetClientRect(out int left, out int top, out int right, out int bottom) => left = top = right = bottom = 0;
        public short GetKeyState(int key) => 0;
        public short GetAsyncKeyState(int key) => 0;
        public int GetSwapButton() => 0;
        public int ShowCursor(bool show) => 0;
        public void SetCapture() { }
        public void ReleaseCapture() { }
        public void PostQuitMessage() { }

        // Letters and digits as a keyboard gives them; with control and alt (AltGr) on E a sign that no letter key has.
        public int ToAscii(byte key, ReadOnlySpan<byte> keyState, out byte character)
        {
            bool shift = keyState[0x10] != 0, control = keyState[0x11] != 0, alt = keyState[0x12] != 0;
            character = control && alt && key == 'E' ? (byte)'@' : control ? (byte)0 : key is >= (byte)'A' and <= (byte)'Z' ? (byte)(shift ? key : key + 32) : key == 0x20 || !shift && key is >= (byte)'0' and <= (byte)'9' ? key : (byte)0;
            return character == 0 ? 0 : 1;
        }
    }

    /// <summary>While something is typed there is a small cross in the right end of the line, and no letter reaches it, however long the text is. A click empties the line, tells whoever searches, and the player types on.</summary>
    [InstalledRetailTheory]
    [InlineData(1)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public void TheCrossInALineEmptiesIt(double scale) => EnbInstalledInterfaceRig.With(rig =>
    {
        var host = EnbInputHandlers.Host;
        EnbInputHandlers.Host = new Host();
        try { Go(new Stage(rig.Assets.Dx8!, scale)); }
        finally { EnbInputHandlers.Host = host; }

        void Go(Stage made)
        {
            using var stage = made;
            var window = new Sample(stage.Desk);
            window.NewLine(3); // it is not the first one
            var line = window.NewLine(40);
            int changes = 0;
            line.Changed = () => changes++;
            var box = new Rect(110, 110, 150, 24);
            window.Layout = w =>
            {
                w.Frames(EnbOwnFrameKind.Window, w.At(300, 200, 100, 100), EnbOwnWindow.Body);
                w.Search(line, box, 14, "Search");
            };
            window.Open();
            void Frame() { window.Dirty(); stage.Frame(); }
            void Nothing() => Assert.DoesNotContain(window.Hits, static h => h.Part == EnbOwnWindow.ClearLine);
            Frame();
            Nothing();
            stage.Desk.Type(line);
            Frame();
            Nothing(); // only the caret
            foreach (string text in new[] { "a", "a text that is far too long for this line" })
                foreach (bool typing in new[] { true, false })
                    foreach (int caret in new[] { 0, text.Length / 2, text.Length })
                    {
                        line.Editor.Text = text[..Math.Min(40, text.Length)];
                        stage.Desk.Type(typing ? line : null);
                        for (int i = 0; typing && i < text.Length - caret; i++) stage.Put(0x25);
                        Frame();
                        var cross = window.Hits.Single(static h => h.Part == EnbOwnWindow.ClearLine);
                        Assert.Equal((1, box.Right, box.Y, box.Height), (cross.Index, cross.Bounds.Right, cross.Bounds.Y, cross.Bounds.Height));
                        var pictures = window.Elements.OfType<EnbInterfaceTextElement>().ToArray();
                        Assert.Equal(2, pictures.Length); // the cross, and what is typed
                        var (sign, words) = (pictures[0].Bounds, pictures[1].Bounds);
                        Assert.True(sign.X >= cross.Bounds.X && sign.Right <= box.Right && sign.Y > box.Y && sign.Bottom < box.Bottom && Math.Abs(sign.Width - sign.Height) < .01, $"{sign} in {box}");
                        Assert.True(words.X >= box.X && words.Right <= sign.X, $"{words} beside {sign}, {text}, {typing}, {caret}");
                        Assert.Same(EnbModernIcons.CloseButton((int)Math.Round(sign.Width * scale), false), pictures[0].Texture);
                    }

            // Pressed and left it does nothing; a click empties it, also when nobody types there.
            changes = 0;
            foreach (bool typing in new[] { true, false })
            {
                line.Editor.Text = "abc";
                stage.Desk.Type(typing ? line : null);
                Frame();
                var at = window.Hits.Single(static h => h.Part == EnbOwnWindow.ClearLine).Bounds.Center;
                stage.Press(at.X, at.Y);
                stage.Release(at.X, 290);
                Assert.Equal(("abc", 0), (line.Text, changes));
                stage.Desk.Type(typing ? line : null);
                Frame();
                stage.Press(at.X, at.Y);
                Assert.Equal("abc", line.Text);
                stage.Release(at.X, at.Y);
                Assert.Equal(("", 1, true), (line.Text, changes, line.IsTyping));
                Frame();
                Nothing();
                stage.Put(0x30);
                changes = 0;
            }

            Assert.DoesNotContain(window.Did, static d => d.StartsWith("click", StringComparison.Ordinal));
            Assert.True(window.IsOpen);
        }
    });

    [InstalledRetailFact]
    public void ALineThatIsTypedInHasTheKeys() => EnbInstalledInterfaceRig.With(rig =>
    {
        var before = EnbInputHandlers.Host;
        EnbInputHandlers.Host = new Host();
        try
        {
            using var stage = new Stage(rig.Assets.Dx8!);
            var window = new Sample(stage.Desk);
            var line = window.NewLine(6);
            window.NewLine(3);
            int changes = 0;
            var others = new List<int>();
            line.Changed = () => changes++;
            line.OtherKey = k => others.Add(k);
            window.Layout = w =>
            {
                w.Frames(EnbOwnFrameKind.Window, w.At(300, 200, 100, 100), EnbOwnWindow.Body);
                w.Search(line, new(110, 110, 150, 24), 14, "Search");
            };
            window.Open();
            stage.Frame();
            Assert.Equal("Search", new string(Empty(line)));
            Assert.False(stage.Put('B'));
            stage.Press(120, 120);
            Assert.False(line.IsTyping);
            stage.Release(120, 120);
            Assert.True(line.IsTyping && line.Editor.IsFocused);
            int built = window.Built;
            stage.Frame();
            Assert.Equal(built + 1, window.Built);
            foreach (ushort key in new ushort[] { 'A', 'B' })
            {
                Assert.True(stage.Put(key, (ushort)(key == 'B' ? 0x100 : 0)));
                Assert.True(stage.Put(key, 0x1000)); // and its release is nobody else's
            }
            Assert.Equal(("aB", "aB|", 2), (line.Text, new string(line.Shown), changes));
            Assert.True(stage.Put(0x25)); // left
            Assert.Equal("a|B", new string(line.Shown));
            Assert.True(stage.Put('E', 0x600)); // AltGr
            Assert.True(stage.Put('C', 0x200)); // a command, no letter
            Assert.Equal("a@|B", new string(line.Shown));
            foreach (ushort key in new ushort[] { 'X', 'Y', 'Z', 'W' }) stage.Put(key);
            Assert.Equal("a@xyz|B", new string(line.Shown)); // six and no more
            // What the line has no use for its owner hears; the window stays open.
            Assert.True(stage.Put(0x1B) && stage.Put(0x0D));
            Assert.Equal([0x43, 0x1B, 0x0D], others);
            Assert.True(window.IsOpen);
            // A press beside the line ends it, one on it does not.
            stage.Press(130, 120);
            Assert.True(line.IsTyping);
            stage.Release(130, 120);
            stage.Press(300, 250);
            Assert.False(line.IsTyping || line.Editor.IsFocused);
            stage.Release(300, 250);
            Assert.Equal("a@xyzB", new string(line.Shown));
            Assert.False(stage.Put('B'));
            // A press on the client's side ends it too, and so does the window's end.
            stage.Desk.Type(line);
            stage.Press(900, 700);
            Assert.False(line.IsTyping);
            stage.Desk.Type(line);
            window.Close();
            Assert.False(line.IsTyping);
            Assert.False(stage.Put('B'));
        }
        finally { EnbInputHandlers.Host = before; }

        static ReadOnlySpan<char> Empty(EnbOwnTextBox line) => line.Shown.IsEmpty ? "Search" : line.Shown;
    });

    // ---- when it is laid out, and what is left

    [InstalledRetailFact]
    public void ItIsLaidOutWhenSomethingChanged() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig.Assets.Dx8!);
        bool changed = false;
        var window = new Sample(stage.Desk) { Asks = () => changed };
        window.Layout = w => w.Frames(EnbOwnFrameKind.Window, w.At(300, 200, 900, 700), EnbOwnWindow.Body);
        window.Open();
        stage.Frame();
        stage.Frame();
        Assert.Equal(1, window.Built);
        changed = true;
        stage.Frame();
        changed = false;
        Assert.Equal(2, window.Built);
        window.Dirty();
        stage.Frame();
        stage.Frame();
        Assert.Equal((3, 724d), (window.Built, window.Bounds.X));
        // The player chooses larger letters: fewer units on the screen.
        stage.Desk.Scale = 1.25;
        Assert.Equal(new EnbUiSize(1024 / 1.25, 768 / 1.25), stage.Desk.Size);
        stage.Frame();
        Assert.Equal((4, 519.2), (window.Built, window.Bounds.X));
        stage.Desk.Scale = 1.25;
        rig.Assets.Dx8!.ResolutionWidth = 800;
        rig.Assets.Dx8.ResolutionHeight = 600;
        stage.Frame();
        Assert.Equal((5, 340d), (window.Built, window.Bounds.X));
        rig.Assets.Dx8.ResolutionWidth = 1024;
        rig.Assets.Dx8.ResolutionHeight = 768;
    });

    [InstalledRetailFact]
    public void QuietFramesMakeNothing() => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig.Assets.Dx8!);
        for (int n = 0; n < 3; n++)
        {
            var window = new Sample(stage.Desk, "w" + n) { HasGear = true };
            stage.Desk.Grounds.Set("w0", .5);
            var line = window.NewLine(20);
            double x = 100 + n * 150;
            window.Layout = w =>
            {
                w.Frames(EnbOwnFrameKind.Window, w.At(300, 400, x, 100), EnbOwnWindow.Body);
                w.Search(line, new(x + 10, 110, 150, 24), 14, "Search");
                for (int i = 0; i < 12; i++) w.Buttons(1, i, "Button", new(x + 10, 150 + i * 25, 100, 22), 13, "tip", true, 1);
                for (int i = 0; i < 12; i++) w.Texts("Some words", new(x + 120, 150 + i * 25, 100, 22), new(1, 1, 1), 13, 0, false);
                w.Bars_(0, new(x, 150, 300, 300), 50, 10, 3);
                w.Crosses(new(x + 270, 105, 24, 24), 1);
                w.Corners();
            };
            window.Open();
        }
        for (int i = 0; i < 40; i++)
        {
            rig.Assets.Dx8!.TextureClock += 50; // what stands still goes to a shared texture meanwhile
            stage.Frame();
        }
        EnbAllocations.None(300, () =>
        {
            rig.Assets.Dx8!.TextureClock += 16;
            _ = EnbOwnInterface.HasMouse;
            _ = EnbOwnInterface.Replaces(5);
            stage.Frame();
        });
    });

    /// <summary>The gear beside the cross folds out the background of its window: the ground, what is sunk in it and the line to search in go with the slider at once, a question stays as it is, and it is kept once when the mouse lets go. "Use for all windows" gives it to the others, also to one that opens later.</summary>
    [InstalledRetailTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void TheGearHasTheBackground(double scale) => EnbInstalledInterfaceRig.With(rig =>
    {
        using var stage = new Stage(rig.Assets.Dx8!, scale);
        uint now = 1000;
        stage.Desk.Clock = () => now;
        List<Dictionary<string, double>> kept = [];
        stage.Desk.Grounds.Changed = kept.Add;
        Sample Make(string name, double x, double y)
        {
            var window = new Sample(stage.Desk, name) { HasGear = true };
            var line = window.NewLine(20);
            window.Layout = w =>
            {
                w.Frames(EnbOwnFrameKind.Window, w.At(300, 200, x, y), EnbOwnWindow.Body);
                w.Frames(EnbOwnFrameKind.Info, new(x + 10, y + 70, 280, 60), 3);
                w.Search(line, new(x + 10, y + 40, 150, 24), 14, "Search");
                w.Frames(EnbOwnFrameKind.Window, new(x + 10, y + 140, 100, 40), 4);
                w.Crosses(new(x + 266, y + 10, 24, 24), 1);
            };
            window.Open();
            stage.Frame();
            return window;
        }

        void Click(Sample window, int part)
        {
            var at = window.Hits.Single(h => h.Part == part).Bounds.Center;
            stage.Point(at.X, at.Y);
            stage.Frame();
            stage.Put(1);
            stage.Frame();
            stage.Put(1, 0x1000);
            stage.Frame();
        }

        void Solid(Sample window, float ground, float sunk, float search) =>
            Assert.Equal([ground, sunk, search, 1f], window.Elements.OfType<EnbOwnFrame>().Select(static f => f.Opacity));
        int Dim(Sample window) => window.Elements.OfType<EnbInterfaceTextElement>().Count(static e => e.Opacity == .45f);
        int Edges(Sample window) => window.Elements.OfType<EnbInterfaceTextElement>().Count(static e => e.Opacity == .55f);

        var (one, two) = (Make("One", 20, 20), Make("Two", stage.Desk.Size.Width - 300, stage.Desk.Size.Height - 200));
        var menu = stage.Desk.Menu;
        var cross = one.Hits.Single(static h => h.Part == EnbOwnWindow.CloseButton).Bounds;
        Assert.Equal(cross with { X = cross.X - cross.Width }, one.Hits.Single(static h => h.Part == EnbOwnWindow.Gear).Bounds);
        Solid(one, 1, 1, 1);
        Assert.Equal((1, 0), (Dim(one), Edges(one)));
        Click(one, EnbOwnWindow.Gear);
        Assert.Equal(["Background", "Use for all windows"], menu.Entries.Select(static e => e.Label));
        Assert.Equal((0, "Window settings"), (Dim(one), one.Hits.Single(static h => h.Part == EnbOwnWindow.Gear).Tip));

        // What the entry under the resting mouse is for.
        var track = menu.TrackOf("Background")!.Value;
        stage.Point(track.Center.X, track.Center.Y);
        stage.Frame();
        stage.Frame();
        Assert.Null(stage.Desk.Tooltip.Shown);
        now += 5000;
        stage.Frame();
        Assert.NotNull(stage.Desk.Tooltip.Shown);
        Assert.Equal(EnbOwnWindow.BackgroundTip, menu.Told.Tip);

        stage.Put(1);
        stage.Frame();
        Assert.Null(stage.Desk.Tooltip.Shown);
        Solid(one, .5f, .5f, .5f);
        stage.Point(track.X - 90, track.Bottom + 60);
        stage.Frame();
        stage.Frame(); // the menu is drawn behind the windows
        Solid(one, 0, 0, .35f);
        Assert.Equal(4, Edges(one));
        Assert.Empty(kept);
        stage.Put(1, 0x1000);
        stage.Frame();
        Assert.Equal([new("One", 0)], Assert.Single(kept));
        Assert.True(menu.IsOpen);
        Solid(two, 1, 1, 1);

        // The wheel turns it by one per cent, and the gear shuts the menu again: then that is kept.
        stage.Point(track.Center.X, track.Center.Y);
        stage.Put(0x101);
        stage.Put(0x101);
        stage.Frame();
        Solid(one, .02f, .02f, .35f);
        Assert.Single(kept);
        Click(one, EnbOwnWindow.Gear);
        Assert.False(menu.IsOpen);
        Assert.Equal(.02, kept[^1]["One"]);
        stage.Point(1, 1);
        stage.Frame();
        Assert.Equal(1, Dim(one));

        // In the corner of the screen the menu is all on it. It closes with its window.
        Click(two, EnbOwnWindow.Gear);
        Assert.All(menu.Entries, e => Assert.True(e.Bounds.X > 0 && e.Bounds.Right < stage.Desk.Size.Width && e.Bounds.Y > 0 && e.Bounds.Bottom < stage.Desk.Size.Height, e.ToString()));
        two.Close();
        Assert.False(menu.IsOpen);
        two.Open();
        stage.Frame();

        Click(one, EnbOwnWindow.Gear);
        var all = menu.Entries.Single(static e => e.Label == "Use for all windows").Bounds.Center;
        stage.Press(all.X, all.Y);
        stage.Release(all.X, all.Y);
        stage.Frame();
        Assert.Equal((false, 3), (menu.IsOpen, kept.Count));
        Assert.Equal([new("*", .02)], kept[^1]);
        Solid(one, .02f, .02f, .35f);
        Solid(two, .02f, .02f, .35f);
        Solid(Make("Three", 30, 30), .02f, .02f, .35f);

        // One of its own again, and as it is read the next time.
        stage.Desk.Grounds.Set("Two", .6);
        stage.Desk.Grounds.Keep("Two");
        EnbOwnGrounds next = new();
        next.Restore(kept[^1]);
        Assert.Equal((.02, .6), (next.Of("One"), next.Of("Two")));
        next.Restore(new Dictionary<string, double> { ["One"] = 7, ["Two"] = double.NaN });
        Assert.Equal((1, 1), (next.Of("One"), next.Of("Two")));
    });

    [InstalledRetailFact]
    public void AHundredTimesLeaveNothing() => EnbInstalledInterfaceRig.With(rig =>
    {
        (long, long) Now() => (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbSurfaceClass.LiveOfThread);
        // What is taken from retail's pool; other tests may take from it at the same time, but not eight for each of a hundred.
        static int Taken() => EnbHAnimComboEntryPool.TotalCount - EnbHAnimComboEntryPool.FreeCount;
        (long, long) first = default;
        int taken = 0;
        for (int i = 0; i < 101; i++)
        {
            using (var stage = new Stage(rig.Assets.Dx8!))
            {
                var window = new Sample(stage.Desk);
                window.Layout = w =>
                {
                    w.Frames(EnbOwnFrameKind.Window, w.At(300, 200, 100, 100), EnbOwnWindow.Body);
                    w.Frames(EnbOwnFrameKind.Info, new(110, 110, 100, 50), 0);
                    w.Frames(EnbOwnFrameKind.Option, new(110, 160, 100, 20), 0);
                    w.Frames(EnbOwnFrameKind.Tooltip, new(110, 180, 100, 20), 0);
                    w.Texts("Words", new(110, 110, 80, 20), new(1, 1, 1), 14, 0, false);
                };
                window.Open();
                stage.Frame();
                Assert.Equal(5, window.Elements.Count());
                Assert.True(stage.Desk.Surface.Textures > 0);
                Assert.NotNull(stage.Desk.Frames[EnbOwnFrameKind.Option]);
            }
            rig.Assets.Dx8!.SetTexture(0, null);
            Assert.False(EnbOwnInterface.HasMouse);
            if (i == 0) (first, taken) = (Now(), Taken());
        }

        Assert.Equal(first, Now());
        Assert.True(Taken() < taken + 400, $"{taken} {Taken()}");
    });

    [InstalledRetailFact]
    public void ThePartOfTheInterfaceIsMovedByTheLayout() => EnbInstalledInterfaceRig.With(rig =>
    {
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-desk-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var stage = new Stage(rig.Assets.Dx8!);
            var layout = new EnbUiLayoutProfiles(Path.Combine(folder, "layouts.json"));
            layout.SetContext(false, stage.Desk.Size);
            layout.Begin();
            layout.Create("Mine", false);
            layout.Set(EnbUiGroup.PlayerFrame, new(0.5, 0.25, 2));
            Assert.True(layout.Save(), layout.Error);
            stage.Desk.Layout = layout;
            var window = new Sample(stage.Desk) { Stays = true };
            window.Layout = w =>
            {
                w.Spot(1, 0, new(10, 10, 20, 20));
                w.In = EnbUiGroup.PlayerFrame;
                w.Spot(2, 0, new(10, 10, 20, 20));
            };
            window.Open();
            stage.Frame();
            foreach (var (x, y, hover) in new[] { (15d, 15d, (1, 0)), (512 + 15d, 192 + 15, (0, 0)), (512 + 25d, 192 + 25, (2, 0)), (512 + 55d, 192 + 55, (2, 0)), (512 + 65d, 192 + 25, (0, 0)) })
            {
                stage.Point(x, y);
                stage.Frame();
                Assert.Equal(hover, window.Hover);
                Assert.Equal(hover != (0, 0), EnbOwnInterface.HasMouse);
            }
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    });

    /// <summary>A window that the layout scales as a whole: its grip, its scroll bar and its title go with the hand, as fast as it.</summary>
    [InstalledRetailTheory]
    [InlineData(2, .05, .1)]
    [InlineData(.5, .3, .2)]
    public void AWindowThatIsScaledAsAWholeGoesWithTheHand(double larger, double x, double y) => EnbInstalledInterfaceRig.With(rig =>
    {
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-desk-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var stage = new Stage(rig.Assets.Dx8!);
            var layout = new EnbUiLayoutProfiles(Path.Combine(folder, "layouts.json"));
            layout.SetContext(false, stage.Desk.Size);
            layout.Begin();
            layout.Create("Mine", false);
            var placement = new EnbUiPlacement(x, y, larger);
            layout.Set(EnbUiGroup.ModernSkills, placement);
            Assert.True(layout.Save(), layout.Error);
            stage.Desk.Layout = layout;
            double u = stage.Desk.Unit;
            var window = new Sample(stage.Desk) { Part_ = EnbUiGroup.ModernSkills };
            window.Layout = w =>
            {
                var size = w.Size(new(300, 200));
                var at = w.At(size.X * u, size.Y * u, 60, 40);
                w.Frames(EnbOwnFrameKind.Window, at, EnbOwnWindow.Body);
                w.Bars_(1, new(at.X + 10, at.Y + 20, 60, 100), 60, 10, w.First);
                w.Corners();
            };
            window.Open();
            stage.Frame();
            EnbUiPoint On(int part, double down = .5)
            {
                var place = window.Hits.Last(h => h.Part == part).Bounds;
                return placement.Apply(new EnbUiPoint(place.Center.X, place.Y + place.Height * down), stage.Desk.Size);
            }

            void Pull(EnbUiPoint from, double across, double down)
            {
                stage.Point(from.X, from.Y);
                stage.Frame();
                Assert.True(stage.Press(from.X, from.Y));
                stage.Point(from.X + across, from.Y + down);
                stage.Frame();
                Assert.True(stage.Release(from.X + across, from.Y + down));
                stage.Frame();
            }

            // The thumb: the way of the hand on the screen is the way of the thumb there.
            var bar = Assert.Single(window.Bars);
            double thumb = window.Hits.Single(h => h.Part == EnbOwnWindow.ScrollThumb).Bounds.Height, room = bar.Track.Height - thumb;
            Pull(On(EnbOwnWindow.ScrollThumb, .8), 0, room * larger * .4);
            Assert.Equal((int)Math.Round(.4 * 50), window.First);
            // Beside it, a page.
            int before = window.First;
            Pull(On(EnbOwnWindow.ScrollTrack, .95), 0, 0);
            Assert.Equal(before + 9, window.First);
            Pull(On(EnbOwnWindow.ScrollTrack, .02), 0, 0);
            Assert.Equal(before, window.First);

            var was = window.Bounds;
            Pull(On(EnbOwnWindow.Grip), 40, 24);
            Assert.True(Math.Abs(window.Bounds.Width - was.Width - 40 / larger) < 1 && Math.Abs(window.Bounds.Height - was.Height - 24 / larger) < 1, $"{was} {window.Bounds}");
            Assert.Equal((was.X, was.Y), (window.Bounds.X, window.Bounds.Y));
            was = window.Bounds;
            Pull(placement.Apply(new EnbUiPoint(was.X + was.Width / 2, was.Y + 6), stage.Desk.Size), 30, 20);
            Assert.True(Math.Abs(window.Bounds.X - was.X - 30 / larger) <= 1 && Math.Abs(window.Bounds.Y - was.Y - 20 / larger) <= 1, $"{was} {window.Bounds}");
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    });
}
