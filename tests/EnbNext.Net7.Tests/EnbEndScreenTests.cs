using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The last screen of the client (005DB670..005DBFA0), with the installed end_screen00.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbEndScreenTests
{
    private sealed class Task : IEnbEndScreenTask
    {
        public int Ends;
        public EnbEndScreen? Window;
        public IEnbInterfaceMouse? Mouse18 => null;
        public void Quit() => Assert.Fail("asks");
        public void End() => Ends++;
        public EnbInterfaceWindow? MakeScreen(EnbCharacterView view, IEnbSceneClass scene, int mode, int modeBefore)
        {
            if (mode != 0) return null;
            var layer = new EnbRenderLayer();
            layer.SetScene(scene);
            layer.SetCamera(view.GetUiCamera());
            Window = new EnbEndScreen(view, in layer);
            layer.Release();
            return Window;
        }
    }

    private sealed class Browser : IEnbBrowserLinks
    {
        public readonly List<string> Did = [];
        public void Open(int number, in EnbAABoxClass box, ReadOnlySpan<byte> page) => Did.Add("open");
        public void Close(int number) => Did.Add("close");
        public bool IsActive(int number) => false;
        public void Put(int number, int x, int y, int width, int height) => throw new InvalidOperationException();
        public bool Keep(int number, out bool failed) => !(failed = false);
        public void SetCharacter(long id) { }
        public bool Open34 => false;
        public void Show(ReadOnlySpan<byte> page, bool always) => Did.Add(Encoding.Latin1.GetString(page) + "|" + always);
    }

    private sealed class Stage : IDisposable
    {
        private readonly IEnbBrowserLinks? _browserBefore = IEnbBrowserLinks.Instance;
        public readonly Browser Browser = new();
        public readonly Rig Rig;
        public readonly Task Task = new();
        public readonly EnbCharacterView View;
        public EnbEndScreen Window => Task.Window!;
        public Stage(Rig rig)
        {
            Rig = rig;
            IEnbBrowserLinks.Instance = Browser;
            View = new EnbCharacterView(Task, 0);
            View.SetMode(0);
        }
        public void Frame(uint time)
        {
            Rig.Pass(time);
            Window.Step();
        }
        public string Text => Rig.TextOf(EnbAttachedTexts.Instance!.Get("EXIT_end_screen00\0"u8, Window.ModelB0));
        public bool Key(int key)
        {
            var e = new EnbInputEvent { Key = (ushort)key };
            return View.Dispatcher04.Dispatch(in e);
        }
        public void Dispose()
        {
            EnbCharacterViewTests.Drop(View);
            IEnbBrowserLinks.Instance = _browserBefore;
        }
    }

    private static void With(Action<Stage> body) => EnbCharacterViewTests.With(rig =>
    {
        EnbGadget.NextNumber = 0xFFFD; // the numbers begin anew behind 0xFFFF, here in the middle of the buttons
        using var stage = new Stage(rig);
        body(stage);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Every_button_and_the_text_are_in_the_installed_model() => With(s =>
    {
        string[] parts = ["logo00", "logo01", "logo02", "logo03", "logo04", "ebweb", "exit"];
        Assert.Equal("end_screen00", s.Window.ModelB0!.GetName(), ignoreCase: true);
        Assert.Same(s.View.GetScene(), s.Window.ModelB0.GetScene());
        for (int i = 0; i < 7; i++)
        {
            // The site of the game stands on the fifth place too; the four shops before it are not in the installed model any more.
            var part = s.Window.ModelB0.GetSubObjectByName(parts[i]);
            Assert.Equal(i < 4, part is null);
            Assert.Same(part, s.Window.ButtonsB8[i]!.Object30);
            Assert.False(part is null && s.Window.ButtonsB8[i]!.HitTest(0.5f, 0.5f));
            part?.ReleaseRef();
            Assert.Equal((5u, 3u), (s.Window.ButtonsB8[i]!.EventMask10, s.Window.ButtonsB8[i]!.Looks60));
        }
        Assert.NotSame(EnbAttachedTexts.Instance!.None18, EnbAttachedTexts.Instance.Get("EXIT_end_screen00\0"u8, s.Window.ModelB0));
        Assert.Empty(s.Rig.Said);
    });

    private static int UseOf(ReadOnlySpan<byte> layout) => EnbInterfaceLayoutMap.Instance!.Files.Find(EnbInterfaceLayoutMap.LowerKey(layout))?.UseCount ?? 0;

    private static EnbVertexMaterialClass MaterialOf(EnbRenderObjClass robj)
    {
        var info = robj.GetMaterialInfo();
        var material = info.VertexMaterials[0]!;
        info.ReleaseRef();
        return material;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void Its_buttons_are_its_own_and_each_has_its_number() => With(s =>
    {
        // A little darker than the model, and only here.
        var other = EnbW3DAssetManager.Instance!.CreateRenderObj("end_screen00")!;
        for (int i = 4; i < 7; i++)
        {
            var part = s.Window.ButtonsB8[i]!.Object30!;
            var same = other.GetSubObjectByName(part.GetName()!.Split('.')[^1])!;
            Assert.NotSame(MaterialOf(same), MaterialOf(part));
            Assert.Equal(new System.Numerics.Vector3(0.85f), MaterialOf(part).GetEmissive());
            same.ReleaseRef();
        }
        other.ReleaseRef();
        string Site(int i) => i switch { 0 => "ebgames", 1 => "gamestop", 2 => "amazon", _ => "enb-emulator" };
        bool Press(int i)
        {
            var e = new EnbInputEvent { Key = (ushort)s.Window.ButtonsB8[i]!.GetNumber() };
            return s.View.Dispatcher04.Dispatch(in e);
        }
        for (int i = 0; i < 6; i++)
        {
            Assert.True(Press(i));
            Assert.Equal((i + 1, i + 1), (s.Task.Ends, s.Browser.Did.Count));
            Assert.Contains(Site(i), s.Browser.Did[i]);
        }
        Assert.True(Press(6)); // the way out shows no site
        Assert.Equal((7, 6), (s.Task.Ends, s.Browser.Did.Count));

        // The models of the screen before go; the view, its scene and the layout are counted as before.
        var first = s.Task.Window!;
        var camera = s.View.GetUiCamera()!;
        int refs = camera.RefCount, uses = UseOf("end_screen00.ini\0"u8);
        Assert.True(uses > 0);
        s.View.Marked1CC[3] = true;
        s.Task.MakeScreen(s.View, s.View.GetScene()!, 0, 0)!.Release();
        s.Task.Window = first;
        Assert.False(s.View.Marked1CC[3]);
        Assert.Equal((refs, uses), (camera.RefCount, UseOf("end_screen00.ini\0"u8)));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_frame_makes_nothing() => With(s =>
    {
        var first = s.Task.Window!;
        long before = GC.GetAllocatedBytesForCurrentThread();
        var second = s.Task.MakeScreen(s.View, s.View.GetScene()!, 0, 0)!;
        long made = GC.GetAllocatedBytesForCurrentThread() - before;
        second.Release();
        s.Task.Window = first;
        for (int i = 0; i < 40; i++) s.Frame(50);
        EnbNext.RetailRender.Tests.EnbAllocations.None(300, () => s.Frame(50)); // fifteen times another number
        Assert.InRange(made, 1, 15000);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void The_thirtieth_second_is_the_last_one() => With(s =>
    {
        for (int i = 0; i <= 60; i++) s.Frame(500);
        Assert.Equal((30f, 0), (s.Window.TimeB4, s.Task.Ends)); // not above it
        s.Frame(1);
        Assert.Equal(1, s.Task.Ends);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_leaves_by_itself_after_thirty_seconds() => With(s =>
    {
        s.Frame(400);
        Assert.Equal((0f, "Exit in 30 sec"), (s.Window.TimeB4, s.Text)); // the first frame does not count
        s.Frame(400);
        Assert.Equal((0.4f, "Exit in 30 sec"), (s.Window.TimeB4, s.Text)); // 29.6 and a half
        s.Frame(200);
        Assert.Equal("Exit in 29 sec", s.Text);
        float before = s.Window.TimeB4;
        s.Frame(5000); // a long one counts as half a second
        Assert.Equal(before + 0.5f, s.Window.TimeB4);
        while (s.Window.TimeB4 + 0.5f <= 30f) s.Frame(500);
        Assert.Equal(0, s.Task.Ends);
        s.Frame(500);
        Assert.Equal(1, s.Task.Ends);
        Assert.Equal("Exit in 0 sec", s.Text);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_shop_is_shown_and_the_client_ends() => With(s =>
    {
        Assert.False(s.Window.OnAction(0));
        Assert.False(s.Window.OnAction(8));
        Assert.Equal((0, 0), (s.Task.Ends, s.Browser.Did.Count));
        for (int i = 1; i <= 6; i++) Assert.True(s.Window.OnAction(i));
        Assert.Equal(6, s.Task.Ends);
        string[] starts = ["http://www.ebgames.com/", "http://www.gamestop.com/", "http://www.amazon.com/", "http://www.enb-emulator.com\0", "http://www.enb-emulator.com\0", "http://www.enb-emulator.com\0"];
        Assert.All(starts.Zip(s.Browser.Did), x => Assert.StartsWith(x.First, x.Second));
        Assert.All(s.Browser.Did, x => Assert.EndsWith("\0|False", x));
        Assert.True(s.Key(0x1B));
        Assert.Equal((7, 6), (s.Task.Ends, s.Browser.Did.Count));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_goes_and_comes_with_its_view_and_leaves_nothing() => EnbCharacterViewTests.With(rig =>
    {
        void Once()
        {
            using var s = new Stage(rig);
            s.Frame(10);
            s.Window.SetView(null, false);
            Assert.Null(s.Window.ModelB0!.GetScene());
            s.Window.SetView(s.View, true);
            Assert.Same(s.View.GetScene(), s.Window.ModelB0.GetScene());
        }
        Once();
        Once();
        var before = (EnbRuntimeHeap.LiveOfThread, EnbManagedHandles.Live, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance!.Count);
        for (int i = 0; i < 20; i++) Once();
        Assert.Equal(before, (EnbRuntimeHeap.LiveOfThread, EnbManagedHandles.Live, EnbSignalMap.Interface.Count, EnbAttachedTexts.Instance.Count));
    });
}
