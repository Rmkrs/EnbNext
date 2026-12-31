using System.Runtime.InteropServices;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The light of the connection and its numbers (005D7630..005D8A8D), with the installed TSI05C and fc_ping.ini.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbNetworkStatisticsWindowTests
{
    private static EnbNetworkStatistics s_now;
    private static bool s_has;
    private static int s_asked;

    private static bool Get(EnbConnection* self, float* sent, float* received, void* c, void* d, void* e, void* f, void* g)
    {
        s_asked++;
        if (!s_has) return false;
        (*sent, *received, *(float*)c, *(float*)d, *(float*)e, *(float*)f, *(int*)g) = (s_now.Sent, s_now.Received, s_now.RoundTrip, s_now.WindowSize, s_now.WindowUsed, s_now.Lost, s_now.NothingFor);
        return true;
    }

    private sealed class View : EnbClientView;

    private sealed class Stage : IDisposable
    {
        private readonly EnbPacketCacheConnectionVt* _vt = (EnbPacketCacheConnectionVt*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnectionVt));
        private readonly EnbPacketCacheConnection* _connection = (EnbPacketCacheConnection*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnection));
        public readonly Rig Rig;
        public readonly EnbSClient Client;
        public readonly View View;
        public readonly EnbNetworkStatisticsWindow Window;

        public Stage(Rig rig, bool open = true)
        {
            Rig = rig;
            (s_now, s_has, s_asked) = (new() { Sent = 100.6f, Received = 200.6f, RoundTrip = 120.9f, Lost = 3.7f }, true, 0);
            _vt->Base.GetStatistics = &Get;
            _connection->Base.Base.Vt = &_vt->Base;
            Client = new() { Connection1124 = _connection };
            View = new View { Client4C = Client };
            View.InitializeClientViewRenderResources();
            Window = new EnbNetworkStatisticsWindow(Client);
            Window.Load();
            Window.SetView(View, open);
        }

        public void Frame(uint time)
        {
            Rig.Pass(time);
            Window.Step();
        }

        public void Set(float roundTrip, float lost, float sent = 0f, float received = 0f)
        {
            (s_now.RoundTrip, s_now.Lost, s_now.Sent, s_now.Received) = (roundTrip, lost, sent, received);
            Frame(1001);
        }

        public string[] Lines => [.. Enumerable.Range(0, 3).Select(i => Rig.TextOf(Window.Line(i)) + (Window.Line(i).Field44C != 0 ? " !" : ""))];
        public string Efficiency => Rig.TextOf(Window.Efficiency88!) + (Window.Efficiency88!.Field44C != 0 ? " !" : "");
        public (float, float, float) Light
        {
            get
            {
                var info = Window.LightA8!.Object30!.GetMaterialInfo();
                var e = info.VertexMaterials[0]!.Material.Emissive;
                info.ReleaseRef();
                return (e.X, e.Y, e.Z);
            }
        }

        public void Dispose()
        {
            Window.SetView(null, false);
            Window.Release();
            View.ReleaseClientViewRenderResources();
            View.Destroy();
            Client.Connection1124 = null;
            NativeMemory.Free(_connection);
            NativeMemory.Free(_vt);
        }
    }

    private static void On(Action<Stage> body, bool open = true) => Rig.With(rig =>
    {
        using var stage = new Stage(rig, open);
        body(stage);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void Every_part_is_in_the_installed_files() => On(s =>
    {
        Assert.Equal("TSI05C", s.Window.Model84!.GetName(), ignoreCase: true);
        var part = s.Window.Model84.GetSubObjectByName("color")!;
        Assert.Same(part, s.Window.LightA8!.Object30);
        part.ReleaseRef();
        Assert.NotEqual(0, s.Window.Model84.GetBoneIndex("value"));
        Assert.Same(s.Window.Model84, s.Window.Efficiency88!.GetContainer());
        Assert.Equal((0x55u, 3u, 0x400u), (s.Window.LightA8.EventMask10, s.Window.LightA8.Looks60, s.Window.LightA8.Flags2C & 0x400));
        Assert.NotEqual("", EnbTooltipTexts(s.Window.LightA8));
        Assert.Equal(2, s.Window.Numbers.RowCount);
        Assert.Equal(3, s.Window.Numbers.GetSortLevel());
        Assert.Equal(s.Window.Model84.GetBoneIndex("value"), s.Window.Model84.GetSubObjectBoneIndex(s.Window.Efficiency88));
        var other = EnbW3DAssetManager.Instance!.CreateRenderObj("TSI05C")!;
        var same = other.GetSubObjectByName("color")!;
        Assert.NotSame(MaterialOf(same), MaterialOf(s.Window.LightA8.Object30!));
        same.ReleaseRef();
        other.ReleaseRef();
        // The light opens the numbers, the background beside it takes the mouse only.
        void Press(uint number)
        {
            var e = new EnbInputEvent { Key = (ushort)number };
            s.View.Dispatcher04.Dispatch(in e);
        }
        var sort = new EnbLocalInterfaceSort(s.Window);
        Press(s.Window.LightA8.GetNumber() + 1);
        Assert.False(s.Window.ShowsNumbersBC);
        Press(s.Window.LightA8.GetNumber());
        Assert.True(s.Window.ShowsNumbersBC);
        sort.Close();
        Assert.Empty(s.Rig.Said);
    });

    private static int UseOf(ReadOnlySpan<byte> layout) => EnbInterfaceLayoutMap.Instance!.Files.Find(EnbInterfaceLayoutMap.LowerKey(layout))?.UseCount ?? 0;

    private static object MaterialOf(EnbRenderObjClass robj)
    {
        var info = robj.GetMaterialInfo();
        var material = info.VertexMaterials[0]!;
        info.ReleaseRef();
        return material;
    }

    private static unsafe string EnbTooltipTexts(EnbGadget gadget) => System.Text.Encoding.Latin1.GetString(EnbGadget.TextOf(gadget.GetTooltip()));

    [InstalledRetailFact(windowsOnly: true)]
    public void The_light_and_the_number_once_a_second() => On(s =>
    {
        Assert.Equal((1, "97", 0f), (s_asked, s.Efficiency, s.Window.SecondsB8)); // 3.7 lost counts as 3
        Assert.Equal((0f, 1f, 0f), s.Light);
        s_now.Lost = 50f;
        s.Frame(1000); // not above a second
        Assert.Equal((1, "97"), (s_asked, s.Efficiency));
        s.Frame(1);
        Assert.Equal((2, "50 !", 0f), (s_asked, s.Efficiency, s.Window.SecondsB8));
        s.Set(199.9f, 25f);
        Assert.Equal(("75", (0f, 1f, 0f)), (s.Efficiency, s.Light));
        s.Set(200f, 26f);
        Assert.Equal(("74 !", (1f, 1f, 0f)), (s.Efficiency, s.Light));
        s.Set(500f, 100f);
        Assert.Equal(("0 !", (1f, 1f, 0f)), (s.Efficiency, s.Light));
        s.Set(500.1f, 130f);
        Assert.Equal(("0 !", (1f, 0f, 0f)), (s.Efficiency, s.Light));
        s_has = false;
        s.Set(1f, 0f); // no numbers: all stays
        Assert.Equal(("0 !", (1f, 0f, 0f)), (s.Efficiency, s.Light));
        Assert.Equal(0f, s.Window.SecondsB8);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_click_opens_the_numbers_and_another_closes_them() => On(s =>
    {
        Assert.Equal(["Latency : 000", "Data Vol : 000", "Efficiency : 000"], s.Lines);
        Assert.False(s.Window.OnAction(3));
        Assert.False(s.Window.ShowsNumbersBC);
        Assert.False(s.Window.OnAction(1));
        Assert.True(s.Window.ShowsNumbersBC);
        Assert.Same(s.View.GetScene(), s.Window.Numbers.GetScene());
        Assert.Equal(["Latency : 120", "Data Vol : 301", "Efficiency : 97"], s.Lines);
        s.Window.Numbers.GetBox30(out var box);
        Assert.Equal(-315f, MathF.Round(box.Center.X - box.Extent.X)); // 5 units inside the left edge
        Assert.Equal(180f, MathF.Round(box.Center.Y));
        // A longer line makes it wider, when it is opened the next time.
        s.Set(120f, 0f, 1e8f, 1e8f);
        s.Window.OnAction(1);
        s.Window.OnAction(1);
        s.Window.Numbers.GetBox30(out var wide);
        Assert.True(wide.Extent.X > box.Extent.X + 5f, $"{box.Extent.X} {wide.Extent.X}");
        s.Set(501f, 25f, 500f, 500.9f);
        Assert.Equal(["Latency : 501 !", "Data Vol : 1000", "Efficiency : 75"], s.Lines);
        s.Set(500f, 130f, 500f, 501f);
        Assert.Equal(["Latency : 500", "Data Vol : 1001 !", "Efficiency : -30 !"], s.Lines); // only the number on the light stops at 0
        Assert.False(s.Window.OnAction(1));
        Assert.False(s.Window.ShowsNumbersBC);
        Assert.Null(s.Window.Numbers.GetScene());
        s.Set(1f, 0f);
        Assert.Equal("Latency : 500", s.Lines[0]);
        s.Window.OnAction(1);
        s.Window.Close();
        Assert.Equal((false, false), (s.Window.Open7C, s.Window.ShowsNumbersBC));
        Assert.Null(s.Window.Numbers.GetScene());
        int asked = s_asked;
        s.Frame(2000);
        Assert.Equal(asked, s_asked);
        s.Window.Open();
        Assert.Equal(asked + 1, s_asked);
        s.Window.Open();
        Assert.Equal(asked + 1, s_asked);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_frame_makes_nothing_and_neither_do_new_numbers() => On(s =>
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        var second = new EnbNetworkStatisticsWindow(s.Client);
        second.Load();
        long made = GC.GetAllocatedBytesForCurrentThread() - before;
        second.Release();
        s.Window.OnAction(1);
        int round = 0;
        void Frame()
        {
            s_now = new() { Sent = 100 * (round & 3), Received = 200, RoundTrip = 100 + 300 * (round & 1), Lost = 20 * (round & 1) };
            round++;
            s.Frame(600);
        }
        for (int i = 0; i < 20; i++) Frame();
        EnbNext.RetailRender.Tests.EnbAllocations.None(300, Frame); // every other one asks for the numbers
        Assert.InRange(made, 1, 27000);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_leaves_nothing() => Rig.With(rig =>
    {
        void Once()
        {
            using var s = new Stage(rig);
            s.Window.OnAction(1);
            s.Set(600f, 40f);
        }
        using (var s = new Stage(rig))
        {
            // One that ends while it is open takes its numbers with it.
            int uses = UseOf("fc_ping.ini\0"u8);
            var second = new EnbNetworkStatisticsWindow(s.Client);
            second.Load();
            second.SetView(s.View, true);
            second.OnAction(1);
            Assert.Equal(uses + 1, UseOf("fc_ping.ini\0"u8));
            var numbers = second.Numbers;
            numbers.AddRef();
            second.SetView(null, false);
            Assert.Null(numbers.GetScene());
            second.Release();
            Assert.Equal(0, numbers.RowCount);
            numbers.ReleaseRef();
            Assert.Equal(uses, UseOf("fc_ping.ini\0"u8));
        }
        Once();
        Once();
        var before = (EnbRuntimeHeap.LiveOfThread, EnbManagedHandles.Live, EnbSignalMap.Interface.Count, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread);
        for (int i = 0; i < 30; i++) Once();
        Assert.Equal(before, (EnbRuntimeHeap.LiveOfThread, EnbManagedHandles.Live, EnbSignalMap.Interface.Count, EnbMaterialBlocks.LiveOfThread, EnbSurfaceClass.LiveOfThread));
    });
}
