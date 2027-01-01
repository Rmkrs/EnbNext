using System.Numerics;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>"Hide warp tunnel": the tunnel of effect.ini (23) as the server begins it, at the own ship, at one of the group's and at a stranger's.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbWarpTunnelTests : IDisposable
{
    private const int Own = 9, Member = 77, Stranger = 78;
    private readonly EnbSClientSequenceTests _around = new();

    public void Dispose() => _around.Dispose();

    private sealed class Keeper : IEnbNextChoicesKeeper
    {
        public EnbNextChoices Kept { get; private set; } = new(new(), new(), new(), false, false);
        public void Keep(EnbNextChoices now) => Kept = now;
    }

    private sealed class Warp(EnbSClient client, EnbInstalledInterfaceRig rig)
    {
        public readonly EnbSClient Client = client;
        public readonly EnbInstalledInterfaceRig Rig = rig;
        public readonly Dictionary<int, EnbWarpEffect> Tunnels = [];

        public void Switch(bool on) => Client.OwnOptions!.Keep(Client.OwnOptions.Kept with { Quality = new EnbQualityOfLifeOptions(HideWarpTunnel: on) });

        public void Join(int id)
        {
            var group = &((EnbLocalPlayerAuxData*)Client.LocalPlayer.Player)->GroupInfo;
            group->Object.Property.State = 1;
            ((EnbGroupMemberAuxData*)group->Members.Begin[2])->GameID.Value = id;
        }

        public void Begin()
        {
            foreach (int id in new[] { Own, Member, Stranger })
            {
                EnbStationTestWorld.Packet(Client, 0x09, new EnbPacketTestFrame().Byte(3).Int(id).Short(23).Int(900 + id).Int((int)(Client.FrameTime + Client.ServerTimeOffset)));
                Tunnels[id] = Assert.IsType<EnbWarpEffect>(Client.FindLiveEffectById((uint)(900 + id)));
            }
        }

        public void Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                Client.FrameTime += 16;
                Client.ProcessEffects();
            }
        }

        /// <summary>Frames that are drawn: the three ships side by side, seen from behind.</summary>
        public void Pictures(int count)
        {
            var view = Client.MainView1354!;
            for (int i = 0; i < count; i++)
            {
                Rig.Pass(16);
                Client.FrameTime += 16;
                Client.ProcessEffects();
                view.Camera!.SetTransform(new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f, M34 = 400f });
                view.Camera.SetClipPlanes(5f, 6000f);
                EnbWW3D.BeginRender(true, true, Vector3.Zero, null);
                EnbPredictiveLodOptimizer.Clear();
                view.GameScene!.CheckVisibility(view.Camera);
                EnbPredictiveLodOptimizer.Optimize(40000f);
                view.RenderGameScenePass(5f, 6000f);
                EnbWW3D.EndRender(true);
            }
        }

        // Everything a tunnel draws: its meshes, and the particles of its emitters, which are parts of the scene by themselves.
        public static List<EnbRenderObjClass> Parts(EnbWarpEffect of)
        {
            List<EnbRenderObjClass> parts = [];
            var model = of.RenderObject!;
            for (int i = 0; i < model.GetNumSubObjects(); i++)
            {
                var part = model.GetSubObject(i)!;
                parts.Add(part is EnbParticleEmitterClass emitter ? emitter.Buffer! : part);
                part.ReleaseRef();
            }

            Assert.Contains(parts, static p => p is EnbParticleBufferClass);
            Assert.Contains(parts, static p => p is EnbMeshClass);
            return parts;
        }

        /// <summary>Whether it is hidden: all of it or nothing.</summary>
        public static bool IsHidden(EnbWarpEffect of) => Assert.Single(Parts(of).Select(static p => p.IsHidden()).Distinct());

        public string Hidden() => string.Join(' ', Tunnels.Select(t => IsHidden(t.Value) ? "hidden" : "drawn"));

        // What of the tunnel goes on by itself: its time, its fade, its flags, and its emitters.
        public string Runs() => string.Join(' ', Tunnels.Values.Select(static t =>
        {
            var model = t.RenderObject!;
            string emitters = "";
            for (int i = 0; i < model.GetNumSubObjects(); i++)
            {
                var part = model.GetSubObject(i)!;
                if (part is EnbParticleEmitterClass emitter) emitters += emitter.Active + "," + emitter.IsHidden() + ";";
                part.ReleaseRef();
            }

            return $"{t.Fade} {t.Flags:X} {t.StartTime} {t.Duration} {emitters}";
        }));
    }

    private static void With(Action<Warp> body) => EnbSClientSequenceTests.With(rig =>
    {
        var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
        var (effects, files) = (EnbEffectFactory.EffectDefinitionIni, EnbEffectFactory.FileFactory);
        (EnbEffectFactory.EffectDefinitionIni, EnbEffectFactory.FileFactory) = (default, null); // the installed effect.ini
        try
        {
            client.IsLoading = false;
            client.SetMode(0);
            client.FrameTime = 10000;
            client.LocalPlayer.Initialize(Own);
            client.OwnOptions = new(new Keeper());
            foreach (int id in new[] { Own, Member, Stranger })
            {
                if (client.FindClientObjectByObjectId((uint)id) is null) client.AddGameObject(EnbClientGameObject.Create(client, 1, (uint)id));
                client.FindClientObjectByObjectId((uint)id)!.StateF8 = 2;
            }

            body(new(client, rig));
            client.OwnOptions = null;
        }
        finally
        {
            (EnbEffectFactory.EffectDefinitionIni, EnbEffectFactory.FileFactory) = (effects, files);
        }

        EnbSClientSequenceTests.End(client);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheOwnAndTheGroupsAreHiddenAndAStrangersIsDrawn() => With(warp =>
    {
        warp.Join(Member);
        warp.Switch(true);
        warp.Begin();
        warp.Frames(1);
        Assert.Equal("hidden hidden drawn", warp.Hidden());
        warp.Frames(40);
        Assert.Equal("hidden hidden drawn", warp.Hidden());
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheGroupAndTheSwitchCountInTheSameFrame() => With(warp =>
    {
        warp.Begin();
        warp.Frames(30);
        Assert.Equal("drawn drawn drawn", warp.Hidden());
        warp.Switch(true);
        warp.Frames(1);
        Assert.Equal("hidden drawn drawn", warp.Hidden());
        warp.Join(Stranger);
        warp.Frames(1);
        Assert.Equal("hidden drawn hidden", warp.Hidden());
        warp.Join(0);
        warp.Frames(1);
        Assert.Equal("hidden drawn drawn", warp.Hidden());
        warp.Switch(false);
        warp.Frames(1);
        Assert.Equal("drawn drawn drawn", warp.Hidden());
        // As the page of the options shows it before it is kept.
        warp.Client.OwnOptions!.Show(new EnbQualityOfLifeOptions(HideWarpTunnel: true));
        warp.Frames(1);
        Assert.Equal("hidden drawn drawn", warp.Hidden());
    });

    /// <summary>Hidden or not, each frame of it is the same: the fade, the emitters, the end.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AHiddenTunnelRunsAndEndsAsOneThatIsDrawn()
    {
        List<string> Seen(bool hides)
        {
            List<string> seen = [];
            With(warp =>
            {
                warp.Join(Member);
                warp.Switch(hides);
                warp.Begin();
                for (int i = 0; i < 60; i++)
                {
                    if (i == 35) foreach (int id in warp.Tunnels.Keys) warp.Client.FindClientObjectByObjectId((uint)id)!.StateF8 = 0;
                    warp.Frames(1);
                    foreach (int id in warp.Tunnels.Keys.ToArray())
                        if (warp.Client.FindLiveEffectById((uint)(900 + id)) is null) warp.Tunnels.Remove(id);
                    seen.Add(warp.Runs());
                }

                Assert.Empty(warp.Tunnels);
            });
            return seen;
        }

        var drawn = Seen(false);
        Assert.Equal(drawn, Seen(true));
        Assert.True(drawn.Distinct().Count() > 30);
    }

    /// <summary>A member whose ship leaves the sector: its tunnel is gone before the next picture.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheTunnelGoesWithItsShip() => With(warp =>
    {
        warp.Join(Member);
        warp.Switch(true);
        warp.Begin();
        warp.Frames(30);
        warp.Client.RemoveGameObject(Member)!.Destroy();
        warp.Client.ProcessEffects();
        Assert.Null(warp.Client.FindLiveEffectById(900 + Member));
    });

    /// <summary>A tunnel that began hidden is drawn for the first time in the middle of the warp, or as it fades, by the switch or as its ship leaves the group.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(5, false)]
    [InlineData(200, false)]
    [InlineData(200, true)]
    [InlineData(900, false)]
    public void OneThatBeganHiddenIsDrawnLater(int after, bool fades) => With(warp =>
    {
        warp.Join(Member);
        warp.Switch(true);
        warp.Begin();
        warp.Pictures(after);
        if (fades)
        {
            foreach (int id in warp.Tunnels.Keys) warp.Client.FindClientObjectByObjectId((uint)id)!.StateF8 = 0;
            warp.Pictures(3);
        }

        warp.Join(0);
        warp.Pictures(2);
        if (after != 0) Assert.Equal("hidden drawn drawn", warp.Hidden());
        warp.Switch(false);
        warp.Pictures(2);
        Assert.Equal("drawn drawn drawn", warp.Hidden());
        warp.Switch(true);
        warp.Pictures(2);
        warp.Switch(false);
        warp.Pictures(200);
    });

    /// <summary>A tunnel that is hidden to its end leaves nothing, as one that is drawn; also when the client ends before it.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(false)]
    [InlineData(true)]
    public void AHiddenOneLeavesNothing(bool hides)
    {
        List<EnbRenderObjClass> parts = [];
        With(warp =>
        {
            warp.Switch(hides);
            warp.Begin();
            parts = Warp.Parts(warp.Tunnels[Own]);
            warp.Pictures(100);
            foreach (int id in warp.Tunnels.Keys) warp.Client.FindClientObjectByObjectId((uint)id)!.StateF8 = 0;
            warp.Pictures(200);
            Assert.All(parts, static p => Assert.Equal(0, p.RefCount));
            warp.Client.FindClientObjectByObjectId(Own)!.StateF8 = 2;
            warp.Begin();
            parts = Warp.Parts(warp.Tunnels[Own]);
            warp.Pictures(100);
        });
        Assert.All(parts, static p => Assert.Equal(0, p.RefCount));
    }

    /// <summary>A part that the model itself hides is not shown by the option, and a frame in which nothing changes makes nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OnlyWhatItHidItShowsAgain() => With(warp =>
    {
        warp.Begin();
        var part = Warp.Parts(warp.Tunnels[Own])[0];
        part.SetHidden(true);
        warp.Switch(true);
        warp.Frames(30);
        Assert.True(Warp.IsHidden(warp.Tunnels[Own]));
        long before = GC.GetAllocatedBytesForCurrentThread();
        warp.Frames(20);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        warp.Switch(false);
        warp.Frames(1);
        Assert.Equal([part], Warp.Parts(warp.Tunnels[Own]).Where(static p => p.IsHidden()));
    });
}
