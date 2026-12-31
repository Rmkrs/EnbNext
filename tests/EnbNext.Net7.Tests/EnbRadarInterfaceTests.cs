using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using GutterWorld = EnbNext.Net7.Tests.EnbGutterDataTests.World;

namespace EnbNext.Net7.Tests;

/// <summary>The line of a way on the star map (nav_list_line_draw.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbRadarInterfaceTests
{
    private sealed class Map : IDisposable
    {
        public readonly GutterWorld World;
        public readonly EnbStarMapRouteLine Line;
        public readonly List<string> Sounds = [];
        public EnbObjectIdList Way;
        private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _savedSound = EnbRslSoundSystem.LoadAudioResource;

        public Map(Rig rig)
        {
            World = new GutterWorld(rig);
            Line = new EnbStarMapRouteLine(World.Client, 2f, 7, new Vector3(0.1f, 0.2f, 0.3f), 0.5f);
            Way.Construct();
            EnbRslSoundSystem.LoadAudioResource = (name, mode) => { Sounds.Add(Encoding.Latin1.GetString(name) + " " + mode); return null; };
            Put(World.Player, 0f, 0f, 3f);
        }

        public EnbClientGameObject Add(uint id, float x, float y, float z = 0f)
        {
            var obj = World.Add(id, 0x19);
            Put(obj, x, y, z);
            return obj;
        }

        public void Put(EnbClientGameObject obj, float x, float y, float z)
        {
            EnbStarMapObjectPresentation.FindOrCreate(obj, true)!.IconRenderObject!.SetPosition(new Vector3(x, y, z));
            World.Rig.Said.Clear();
        }

        public void Go(params uint[] ids)
        {
            Way.Clear();
            foreach (uint id in ids) Way.Ids.Append(id);
        }

        /// <summary>The parts that are there: from where, how long, which way.</summary>
        public string Shown() => string.Join(" ", Enumerable.Range(0, Line.Lines0C.Count).Select(i => Line.Lines0C[i]).Select(part =>
        {
            if (part.PeekScene() is null) return "-";
            var at = EnbGalaxyLineRenderObj.PlaceOf(part);
            var end = Vector3.Transform(new Vector3(part.Length, 0f, 0f), (Matrix4x4)Of(part.Transform));
            return FormattableString.Invariant($"({at.X:0.##},{at.Y:0.##},{at.Z:0.##})-({end.X:0.##},{end.Y:0.##},{end.Z:0.##})");
        }));

        private static Matrix4x4 Of(EnbMatrix3D m) => new(m.M11, m.M21, m.M31, 0f, m.M12, m.M22, m.M32, 0f, m.M13, m.M23, m.M33, 0f, m.M14, m.M24, m.M34, 1f);

        public void Dispose()
        {
            EnbRslSoundSystem.LoadAudioResource = _savedSound;
            Way.Destruct();
            Line.Destroy();
            World.Dispose();
        }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void It_grows_from_one_to_the_next() => Rig.With(rig =>
    {
        using var map = new Map(rig);
        map.Add(3, 100f, 0f, 1f);
        map.Add(4, 100f, 50f);
        map.Go(3, 4);
        map.Way.SetCurrent(1);
        map.Line.Set(map.World.Player, ref map.Way, map.World.Scene, false);
        Assert.Equal("- -", map.Shown());
        rig.Pass(100);
        map.Line.Update(0);
        Assert.Equal("(0,0,0.05)-(20,0,2.6) -", map.Shown());
        rig.Pass(250);
        map.Line.Update(0);
        Assert.Equal("(0,0,0.05)-(70,0,1.6) -", map.Shown());
        Assert.Empty(map.Sounds);
        rig.Pass(150);
        map.Line.Update(0);
        // The next one begins in the frame in which this one is there.
        Assert.Equal("(0,0,0.05)-(100,0,1) (100,0,0.05)-(100,15,0.7)", map.Shown());
        Assert.Equal(["starmap_build_1.wav 2"], map.Sounds);
        rig.Pass(200);
        map.Line.Update(0);
        Assert.Equal("(0,0,0.05)-(100,0,1) (100,0,0.05)-(100,35,0.3)", map.Shown());
        rig.Pass(1000);
        map.Line.Update(0);
        Assert.Equal("(0,0,0.05)-(100,0,1) (100,0,0.05)-(100,50,0)", map.Shown());
        Assert.Equal(["starmap_build_1.wav 2", "starmap_build_destination_1.wav 2"], map.Sounds);
        // It goes with them.
        map.Put(map.World.Player, 10f, 0f, 0f);
        rig.Pass(1000);
        map.Line.Update(0);
        Assert.Equal("(10,0,0.05)-(100,0,1) (100,0,0.05)-(100,50,0)", map.Shown());
        // Past the first point: from the player to the second.
        map.Line.Update(1);
        Assert.Equal("- (10,0,0.05)-(100,50,0)", map.Shown());
        Assert.Equal(2, map.Sounds.Count);
        EnbAllocations.None(100, () => { map.Line.Update(0); map.Line.Update(1); });
        // Behind the last there is none.
        map.Line.Update(2);
        Assert.Equal((0, null), (map.Line.Lines0C.Count, map.Line.From04));
        map.Line.Update(0);
        Assert.Empty(rig.Said);
        var part = new EnbLine3DClass(default, new Vector3(0f, 0f, 1f), 1f, 0f, 0f, 0f, 1f);
        part.ReleaseRef();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_whole_one_is_there_at_once_in_its_colour() => Rig.With(rig =>
    {
        using var map = new Map(rig);
        map.Add(3, 100f, 0f);
        map.Add(4, 100f, 50f);
        map.Go(3, 4);
        map.Line.Set(map.World.Player, ref map.Way, map.World.Scene, true);
        map.Go(4); // it has a copy
        rig.Pass(10);
        map.Line.Update(0);
        Assert.Equal("(0,0,0.05)-(100,0,0) (100,0,0.05)-(100,50,0)", map.Shown());
        Assert.Empty(map.Sounds);
        var part = map.Line.Lines0C[1];
        Assert.Equal((new Vector4(0.1f, 0.2f, 0.3f, 0.5f), 7), (part.Color, part.GetStaticSortLevel()));
        Assert.Equal(2f, part.Width / part.Length * 50f, 3);
        // Another way takes its place, and begins to grow anew.
        part.AddRef();
        map.Line.Set(map.World.Player, ref map.Way, map.World.Scene, false);
        Assert.Equal((null, 1, 1), (part.PeekScene(), part.RefCount, map.Line.Lines0C.Count));
        part.ReleaseRef();
        rig.Pass(250);
        map.Line.Update(0);
        Assert.Equal("(0,0,0.05)-(50,25,1.5)", map.Shown());
        map.Line.Set(map.World.Player, ref map.Way, map.World.Scene, false);
        rig.Pass(100);
        map.Line.Update(0);
        Assert.Equal("(0,0,0.05)-(20,10,2.4)", map.Shown());
        map.Line.Clear();
        Assert.Equal("", map.Shown());
        map.Line.Set(null, ref map.Way, map.World.Scene, true);
        Assert.Equal((0, null), (map.Line.Lines0C.Count, map.Line.From04));
        map.Way.Clear();
        map.Line.Set(map.World.Player, ref map.Way, map.World.Scene, true);
        map.Line.Update(0);
        Assert.Null(map.Line.From04);
        Assert.Empty(rig.Said);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void It_ends_when_one_of_them_is_not_there() => Rig.With(rig =>
    {
        using var map = new Map(rig);
        var first = map.Add(3, 100f, 0f);
        var second = map.Add(4, 100f, 50f);
        void Set()
        {
            map.Line.Set(map.World.Player, ref map.Way, map.World.Scene, true);
            rig.Pass(10);
            rig.Said.Clear();
        }
        void Gone(params string[] said)
        {
            map.Line.Update(0);
            Assert.Equal((0, null), (map.Line.Lines0C.Count, map.Line.From04));
            Assert.Equal(said, rig.Said);
            Assert.Equal(1, map.World.Scene.RefCount);
        }
        map.Go(3, 77);
        Set();
        Gone();
        map.Go(3, 4);
        Set();
        EnbStarMapObjectPresentation.Delete(second.Address);
        Gone($"{0xBB}");
        EnbStarMapObjectPresentation.Delete(first.Address);
        map.Go(3);
        Set();
        Gone(); // the only one: nothing is said
        map.Put(first, 1f, 1f, 1f);
        EnbStarMapObjectPresentation.Delete(map.World.Player.Address);
        Set();
        Gone($"{0x95}");
        map.Put(map.World.Player, 0f, 0f, 0f);
        Set();
        map.Line.Update(0);
        map.Line.Lines0C.PushBack(new EnbLine3DClass(default, Vector3.UnitX, 1f, 0f, 0f, 0f, 1f)); // more parts than objects do nothing
        map.Line.Update(0);
        Assert.Equal(2, map.Line.Lines0C.Count);
        map.Go(3, 3);
        Set();
        map.Line.Lines0C[1].ReleaseRef();
        map.Line.Lines0C.Erase(1, 2);
        Gone($"{0xAC}");
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void A_hundred_leave_nothing() => Rig.With(rig =>
    {
        using var map = new Map(rig);
        map.Add(3, 100f, 0f);
        map.Add(4, 100f, 50f);
        map.Go(3, 4);
        (uint, int, int) before = default;
        for (int round = 0; round < 102; round++)
        {
            var line = new EnbStarMapRouteLine(map.World.Client, 2f, 7, Vector3.One, 1f);
            line.Set(map.World.Player, ref map.Way, map.World.Scene, (round & 1) == 0);
            rig.Pass(600);
            line.Update(0);
            line.Update(0);
            line.Clear();
            line.Set(map.World.Player, ref map.Way, map.World.Scene, true);
            line.Clear();
            line.Destroy();
            (uint, int, int) now = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), EnbManagedHandles.Live, map.World.Scene.RefCount);
            if (round == 1) before = now;
            else if (round > 1) Assert.Equal(before, now);
        }
        Assert.Equal(1, map.World.Scene.RefCount);
    });
}
