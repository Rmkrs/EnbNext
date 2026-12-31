using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Xunit.Abstractions;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>What the first sight of a thing makes on the GC heap, with the installed files. A thing that is seen for the first time is read in that frame, as in retail; its data
/// lies outside the GC heap, so what is left are its objects. Each kind has an upper limit here: what goes over it has begun to read into arrays again.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbFirstSightBytesTests : IDisposable
{
    private readonly ITestOutputHelper output;

    public EnbFirstSightBytesTests(ITestOutputHelper output) => this.output = output;

    private readonly EnbReadFiles _read = new();
    private readonly EnbRetailReport.DiagnosticQueue? _reports = EnbRetailReport.DiagnosticManager;
    private readonly EnbIniClass _effects = EnbEffectFactory.EffectDefinitionIni;
    private readonly IEnbFileFactory? _effectFiles = EnbEffectFactory.FileFactory;

    public void Dispose()
    {
        _read.Dispose();
        EnbRetailReport.DiagnosticManager = _reports;
        EnbEffectFactory.EffectDefinitionIni = _effects;
        EnbEffectFactory.FileFactory = _effectFiles;
    }

    private static long Now => GC.GetAllocatedBytesForCurrentThread();

    // The names of all assets are kept in one table for the life of the process (EnbAssetNames). When it is full it takes twice the room, half a megabyte, and that is not of the thing whose name came last.
    private static void MakeRoomForNames()
    {
        var kept = (Dictionary<string, string>)typeof(EnbAssetNames).GetField("s_names", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetValue(null)!;
        kept.EnsureCapacity(kept.Count + 100_000);
    }

    // A client with a scene that draws, and the things of basset.ini by their category.
    private sealed class Sky : IDisposable
    {
        private readonly Rig _rig;
        private readonly EnbCameraClass _camera = new();
        private readonly EnbPacketTestClient _client;
        private readonly List<EnbRenderObjClass> _there = [];
        private readonly Dictionary<string, List<int>> _kinds = [];
        public readonly EnbGameScene Scene = new(true) { Ambient = System.Numerics.Vector3.One };
        public readonly List<string> Wrong = [];

        public Sky(Rig rig)
        {
            _rig = rig;
            EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
            EnbLegoDefinition.LoadIni(rig.Files, "cbasset.ini");
            var definitions = new EnbRenderStateListStore();
            definitions.LoadRenderSettingsIni(rig.Files, "rs.ini");
            var basset = EnbReadFiles.Basset = EnbRenderStateListStore.ReadIni(rig.Files, "basset.ini");
            EnbTestReports.Hear(EnbTestReports.BaseAsset, (_, text) => Wrong.Add(text));        // until Dispose
            EnbEffectFactory.EffectDefinitionIni = default;
            EnbEffectFactory.FileFactory = null;
            _client = new EnbPacketTestClient { FrameTime = 1000, PlayerObjectId = 1, Definitions = definitions };
            for (int id = 0; id < 5000; id++)
                if (basset!.NumberedSection("BASE-", id) is { } name && basset.TryGetSection(name, out var values) && values.TryGetValue("Category", out string? category))
                {
                    string kind = category!.Split('\\')[0];
                    if (!_kinds.TryGetValue(kind, out var list)) _kinds.Add(kind, list = []);
                    list.Add(id);
                }
        }

        /// <summary>So many of the kinds, spread over them.</summary>
        public int[] Pick(int count, params string[] kinds)
        {
            int[] all = [.. kinds.SelectMany(k => _kinds[k])];
            return [.. Enumerable.Range(0, Math.Min(count, all.Length)).Select(i => all[i * all.Length / Math.Min(count, all.Length)])];
        }

        public void Draw()
        {
            _rig.Pass(17);
            _client.FrameTime += 17;
            EnbPredictiveLodOptimizer.Clear();
            EnbWW3D.BeginRender(true, true, System.Numerics.Vector3.Zero, null);
            EnbWW3D.RenderScene(Scene, _camera, false, false, System.Numerics.Vector3.Zero);
            EnbWW3D.EndRender(false);
        }

        /// <summary>The thing made and drawn until its textures are there: the bytes of this thread.</summary>
        public long See(int id, bool stays)
        {
            float[] none = [0, 0, 0];
            long a = Now;
            var it = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(id, _client, 1f, none);
            if (it is null) return 0;
            var at = EnbMatrix3D.Identity;
            at.M34 = -Math.Max(60f, Math.Min(it.GetBoundingSphere().Radius, 2000f) * 2f);
            it.SetTransform(at);
            it.AddToScene(Scene);
            for (int i = 0; i < 4; i++)
            {
                Draw();
                EnbTextureLoader.FlushPendingLoadTasks();
            }
            long bytes = Now - a;
            if (stays) _there.Add(it);
            else Drop(it);
            return bytes;
        }

        public long Effect(int definition)
        {
            long a = Now;
            var e = EnbEffectFactory.CreateEffectFromDefinition(definition, 100, 0, _client.FrameTime, _client, 1f, [0f, 0f, 0f], 1f, -1, false);
            if (e is null) return 0;
            e.SetScene(Scene);
            e.Delete();
            return Now - a;
        }

        private static void Drop(EnbRenderObjClass it)
        {
            it.RemoveFromScene();
            it.ReleaseRef();
        }

        /// <summary>The sector is left.</summary>
        public void Leave()
        {
            _there.ForEach(Drop);
            _there.Clear();
        }

        public void Dispose() => Leave();
    }

    private static string[] Movements(int count)
    {
        string[] all = [.. EnbMixResourceCatalog.LoadRetailPackages(EnbInstalledAssetLocator.TryLocate()!.MixFilesDirectory)!.Resources.Select(r => r.Name)
            .Where(n => n.Length > 6 && n.EndsWith(".w3d", StringComparison.OrdinalIgnoreCase) && (n.StartsWith("ABANIM", StringComparison.OrdinalIgnoreCase) || n.StartsWith("AHANIM", StringComparison.OrdinalIgnoreCase)))];
        return [.. Enumerable.Range(0, count).Select(i => all[i * all.Length / count])];
    }

    private void Row(string kind, List<long> bytes, long mean, long most)
    {
        bytes.RemoveAll(b => b == 0);
        Assert.NotEmpty(bytes);
        output.WriteLine($"{kind,-10} {bytes.Count,4} seen   mean {bytes.Sum() / bytes.Count,9:N0} (limit {mean:N0})   the most {bytes.Max(),9:N0} (limit {most:N0})");
        _over.AddRange((bytes.Sum() / bytes.Count > mean ? [$"{kind}: mean {bytes.Sum() / bytes.Count:N0} over {mean:N0}"] : Array.Empty<string>())
            .Concat(bytes.Max() > most ? [$"{kind}: {bytes.Max():N0} over {most:N0}"] : []));
    }

    private readonly List<string> _over = [];

    [Fact]
    public void Each_kind_of_thing_stays_below_its_limit() => Rig.With(rig =>
    {
        using var sky = new Sky(rig);
        MakeRoomForNames();
        sky.See(sky.Pick(1, "Ship Hulls")[0], false); // what the client has once
        List<long> See(int count, params string[] kinds) => [.. sky.Pick(count, kinds).Select(id => sky.See(id, false))];
        Row("ship", See(60, "Ship Hulls", "Capital Ships", "Drones"), 160_000, 900_000);
        Row("station", See(20, "Starbases", "Stargate", "Stargates", "Landmarks"), 420_000, 1_400_000);
        Row("planet", See(25, "Planets"), 55_000, 120_000);
        Row("other", See(40, "Asteroids", "NavBuoy"), 100_000, 350_000);
        List<long> movements = [];
        foreach (string file in Movements(40))
        {
            long a = Now;
            Assert.True(rig.Assets.Load3DAssets(file), file);
            movements.Add(Now - a);
        }
        Row("movement", movements, 7_000, 30_000);
        sky.Effect(2);
        Row("effect", [.. Enumerable.Range(3, 120).Select(sky.Effect)], 34_000, 620_000);
        Assert.Empty(_over);
    });

    [Fact]
    public void A_view_with_people_stays_below_its_limit() => EnbCharacterViewTests.With(rig =>
    {
        for (int i = 0; i < 2; i++)
        {
            long a = Now;
            var view = new EnbCharacterView(null, 1);
            long made = Now - a;
            for (int f = 0; f < 60; f++)
            {
                rig.Pass(17);
                view.Render(true);
                EnbTextureLoader.FlushPendingLoadTasks();
            }
            long drawn = Now - a - made;
            view.Destroy();
            Row(i == 0 ? "people" : "again", [made + drawn], i == 0 ? 10_500_000 : 7_800_000, i == 0 ? 10_500_000 : 7_800_000);
            output.WriteLine($"           made {made:N0}, sixty frames {drawn:N0}");
        }
        Assert.Empty(_over);
    });

    [Fact]
    public void The_pixels_of_a_surface_and_the_phrases_of_a_lexicon_are_given_back()
    {
        int live = EnbNativeBlock.LiveOfThread;
        EnbDX8ImageSurface.TryMake(8, 8, 21)!.Release();
        long a = Now;
        var surface = EnbDX8ImageSurface.TryMake(256, 128, 21)!;
        long bytes = Now - a;
        Assert.InRange(bytes, 1, 200);
        Assert.Equal((256, 128, 131072u), (surface.GetDesc().Width, surface.GetDesc().Height, surface.GetDesc().Size));
        surface.AddRef();
        surface.Release();
        Assert.Equal(live + 1, EnbNativeBlock.LiveOfThread);
        surface.LockRect(new EnbD3DXRect(1, 127, 2, 128), 0, out int pitch).Span[0] = 7;
        Assert.Equal((1024, (byte)7), (pitch, surface.LockRect(null, 0, out _).Span[127 * 1024 + 4]));
        surface.Release();
        Assert.Equal(live, EnbNativeBlock.LiveOfThread);
        Assert.Null(EnbDX8ImageSurface.TryMake(0, 4, 21));
        Assert.Null(EnbDX8ImageSurface.TryMake(4, 4, 99));
        EnbCharacterViewTests.With(_ =>
        {
            int before = EnbNativeBlock.LiveOfThread;
            var nlp = new EnbPlayerNlp();
            nlp.Init(1, 1);
            Assert.Equal((before + 1, nlp.Lexicon!.Count * 0x120), (EnbNativeBlock.LiveOfThread, nlp.Lexicon.Entries!.Length));
            nlp.Release();
            Assert.Equal(before, EnbNativeBlock.LiveOfThread);
        });
    }

    /// <summary>A client that lives like a session: a sector with its station and some thirty ships, then a second one that has a third of its ships in common with it.</summary>
    [Fact]
    public void Two_sectors_one_after_the_other() => Rig.With(rig =>
    {
        using var sky = new Sky(rig);
        int[] ships = sky.Pick(50, "Ship Hulls", "Capital Ships", "Drones"), stations = sky.Pick(6, "Starbases"), planets = sky.Pick(8, "Planets"), rocks = sky.Pick(16, "Asteroids"), gates = sky.Pick(4, "Stargate", "Landmarks");
        for (int sector = 0; sector < 2; sector++)
        {
            int blocks = EnbNativeBlock.MadeByThread, collections = GC.CollectionCount(0);
            long[] seen = [.. ((int[])[stations[sector * 3], .. gates[(sector * 2)..(sector * 2 + 2)], .. planets[(sector * 4)..(sector * 4 + 4)], .. rocks[(sector * 8)..(sector * 8 + 8)]]).Select(id => sky.See(id, true))];
            long[] fleet = [.. ships[(sector * 20)..(sector * 20 + 30)].Select(id => sky.See(id, true))];
            long a = Now;
            for (int i = 0; i < 300; i++) sky.Draw();
            long frames = Now - a;
            output.WriteLine($"sector {sector + 1}: station {seen[0]:N0}, gates {seen[1] + seen[2]:N0}, planets {seen[3..7].Sum():N0}, rocks {seen[7..].Sum():N0}, 30 ships {fleet.Sum():N0} (the most {fleet.Max():N0}), " +
                $"together {seen.Sum() + fleet.Sum():N0}; then 300 frames {frames:N0}; {EnbNativeBlock.MadeByThread - blocks} blocks of pixels; {GC.CollectionCount(0) - collections} collections in the process");
            Assert.InRange(seen.Sum() + fleet.Sum(), 1, 9_300_000);
            Assert.Equal(0, frames);
            sky.Leave();
        }
    });
}
