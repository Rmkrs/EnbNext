using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The emotes of the ships, from the packet 0xA2 to the picture and the camera.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbEmoteDataTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedReports = EnbRetailReport.DiagnosticManager;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _savedLoad = EnbRslSoundSystem.LoadAudioResource;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbMilesSoftwareDevice _miles = new();
    private readonly EnbWWAudioRig _rig;
    private readonly List<string> _said = [];

    public EnbEmoteDataTests()
    {
        _rig = new EnbWWAudioRig(_miles);
        _rig.Registry.Values["sound volume"] = 100;
        string[] names = ["wave.wav", "loop.wav", "roll.wav", "spin.wav"];
        foreach (string name in names) _rig.Files[name] = EnbWWAudioPlaylistTests.Tone(1, 4410);
        _rig.Files["sounds.ini"] = Encoding.ASCII.GetBytes(string.Concat(names.Select(n => $"[{n}]\r\nSoundFilename={n}\r\n")));
        _rig.Start();
        EnbSoundLibrary.LoadLibraries();
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        EnbRslSoundSystem.LoadAudioResource = (name, mode) =>
        {
            _said.Add($"say {Encoding.ASCII.GetString(name)} {mode}");
            return null;
        };
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedReports;
        EnbClientGameObject.Files = _savedFiles;
        EnbRslSoundSystem.LoadAudioResource = _savedLoad;
        _rig.Dispose();
        EnbSoundLibrary.Shutdown();
    }

    /// <summary>A state of any kind that stands where the test says.</summary>
    private struct Placed
    {
        public EnbPositionState Base;
        public EnbPositionState* Previous;
        public int Kind;
        public static EnbMatrix3D Place;
        public static uint Now;
        private static readonly EnbPositionStateVt* s_table = MakeTable();

        private static EnbPositionStateVt* MakeTable()
        {
            var t = EnbPositionState.MakeTable(typeof(Placed));
            t->Kind = &KindOf;
            t->GetTransform = &Transform;
            return t;
        }

        public static EnbPositionState* New(int kind)
        {
            var self = EnbRetailHeap.AllocateMemory<Placed>();
            self->Base.Vt = s_table;
            self->Previous = null;
            self->Kind = kind;
            return &self->Base;
        }

        private static int KindOf(EnbPositionState* s) => ((Placed*)s)->Kind;
        private static void Transform(EnbPositionState* s, EnbMatrix3D* result, uint time)
        {
            Assert.Equal(Now, time);
            *result = Place;
        }
    }

    private sealed class World(List<string> log) : EnbClientBase, IEnbGameObjectFrameClient
    {
        public EnbProjectedDecalManager? DecalManager => null;
        public int Mode => 0;
        public bool CameraRunsEngine => false;
        public bool CameraFollows => false;
        public uint TakeOwnEffectId() => 1;
        public void AddChatMessage(int kind, ReadOnlySpan<byte> text, bool plain) { }
        public void QueueCameraEvent(int cameraEvent) => log.Add("ev " + cameraEvent);
        public void AddEffect(EnbEffectBase effect) { }
    }

    private static uint Mix(uint sum, uint value)
    {
        for (int i = 0; i < 32; i += 8) sum = unchecked((sum ^ (value >> i & 0xFF)) * 0x01000193);
        return sum;
    }

    private static int KindOf(EnbClientGameObject obj) => obj.PositionState == null ? -1 : obj.PositionState->Vt->Kind(obj.PositionState);

    [Fact]
    public void AnEmoteMovesAnObjectAsRetailsOwnCodeDoes()
    {
        foreach (string row in EnbEmoteTraceTests.Rows) Replay(row);

        // Those of the players, whose sound is nobody's, again: nothing is left on the heap.
        ulong used = EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        int players = 0;
        foreach (string row in EnbEmoteTraceTests.Rows)
        {
            if (row[0] != '1') continue;
            Replay(row);
            players++;
        }

        Assert.NotEqual(0, players);
        Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal);
    }

    private void Replay(string row)
    {
        string[] parts = row.Split('|'), given = parts[0].Split(' ');
        int[] Numbers(string s) => [.. s.Split(',').Select(n => int.Parse(n, CultureInfo.InvariantCulture))];
        float[] places = [.. given[7].Split(',').Select(n => BitConverter.UInt32BitsToSingle(uint.Parse(n, NumberStyles.HexNumber, CultureInfo.InvariantCulture)))];
        _said.Clear();
        List<string> log = [];
        EnbRetailReport.DiagnosticManager = (_, _, file, line, _, _) =>
        {
            if (file == 0x00BA14AC) _said.Add($"{(line < 0x100 ? "fail" : "assert")} {line:x}");
        };
        var client = new World(_said) { FrameTime = 5000, PlayerObjectId = given[1] == "1" ? 9u : 8u };
        var obj = EnbClientGameObject.Create(client, byte.Parse(given[0], CultureInfo.InvariantCulture), 9);
        obj.Radius = float.Parse(given[2], CultureInfo.InvariantCulture);
        client.AddGameObject(obj);
        int kind = int.Parse(given[3], CultureInfo.InvariantCulture), stop = int.Parse(given[6], CultureInfo.InvariantCulture);
        obj.DropPositionStates();
        if (kind == 0xE) obj.PositionState = &EnbHistoryPositionState.New(0, EnbMatrix3D.Identity, Placed.New(1))->Base;
        else if (kind >= 0) obj.PositionState = Placed.New(kind);

        Assert.True(EnbEmoteData.FindOrCreate(obj, false) == null);
        var data = EnbEmoteData.FindOrCreate(obj, true);
        Assert.True(EnbEmoteData.FindOrCreate(obj, true) == data);
        foreach (int emote in Numbers(given[4])) data->Queue(emote);
        uint sum = 0x811C9DC5;
        int frame = 0;
        EnbAudibleSound* sound = null;
        int counted = 0;
        foreach (int step in Numbers(given[5]))
        {
            frame++;
            client.FrameTime += (uint)step;
            Placed.Now = client.FrameTime;
            fixed (EnbMatrix3D* place = &Placed.Place)
                for (int i = 0; i < 12; i++) ((float*)place)[i] = places[i] + places[12 + i] * frame;
            _said.Clear();
            if (frame == stop) data->Stop(obj);
            data->Update(obj);
            if (data->Sound44 != sound && data->Sound44 != null)
            {
                LetGo();       // the one before is let go when the next begins
                sound = data->Sound44;
                EnbHeapRefCountClass.AddRef(&sound->Base.Counted);
                counted = sound->Base.Counted.RefCount;
                _said.Add($"make {Encoding.ASCII.GetString(EnbLibrarySound.Of(sound)!.Name)} 1 1");
            }

            log.AddRange(_said.Select(s => $"{frame} {s}"));
            sum = Mix(Mix(Mix(sum, (uint)data->Shown3C), (uint)data->WaitingCount), (uint)KindOf(obj));
            if (KindOf(obj) != 0xE) continue;
            ref var m = ref ((EnbHistoryPositionState*)obj.PositionState)->Transform;
            fixed (EnbMatrix3D* p = &m)
                for (int i = 0; i < 12; i++) sum = Mix(sum, ((uint*)p)[i]);
            Assert.Equal(client.FrameTime, ((EnbHistoryPositionState*)obj.PositionState)->Time);
            if (sound == null) continue;
            var placed = (EnbSoundSceneObj*)sound->Base.Vt->AsSound3D(&sound->Base);
            Vector3 at;
            placed->Vt->GetPosition(placed, &at);
            Assert.Equal(new Vector3(m.M14, m.M24, m.M34), at);
        }

        string found = $"{sum:x} {data->Shown3C} {data->WaitingCount} {KindOf(obj)} {(data->Sound44 == null ? 0 : 1)}|{string.Join('|', log.Order())}";
        Assert.Equal(parts[1] + "|" + string.Join('|', parts[2..].Where(s => s.Length > 0 && !s.EndsWith("gone", StringComparison.Ordinal)).Order()), found);
        uint address = obj.Address;
        client.RemoveGameObject(9)!.Destroy();
        Assert.False(EnbSharedDataRegistry.TryGet(EnbEmoteData.TypeName, address, out _));
        LetGo();
        client.Destroy();

        void LetGo()
        {
            if (sound == null) return;
            Assert.Equal(counted - 1, sound->Base.Counted.RefCount);
            EnbHeapRefCountClass.ReleaseRef(&sound->Base.Counted);
        }
    }

    private static void Send(EnbCameraTestWorld world, int id, int emote)
    {
        var packet = new EnbPacketTestFrame().Net(id).Int(emote).Make(0xA2);
        Assert.True(packet->Vt->ProcessPacket(packet, world.Client));
        EnbPacket.Delete(packet);
    }

    private static void Frames(EnbCameraTestWorld world, EnbClientGameObject ship, int count, int step = 16)
    {
        for (int i = 0; i < count; i++)
        {
            ship.Process();
            world.Play("run 1 " + step);
        }
    }

    private static readonly string[] Ship = ["obj 9 1 30 0 0 0", "fixed 9 1000 -2000 300 0 0 0 1 0 0 0", "pic 9 ship 0 0 0 0 0 0 1", "ev 22", "run 3 16"];

    [Fact]
    public void TheShipOfThePlayerRollsAndTheCameraLooksAtIt()
    {
        using var world = new EnbCameraTestWorld();
        world.Play(Ship);
        var ship = world.Client.GetPlayerObject()!;
        Assert.Equal(EnbCameraManager.State.Follow, world.Camera.Current);
        EnbRslSoundSystem.LoadAudioResource = (name, mode) => { _said.Add($"say {Encoding.ASCII.GetString(name)} {mode}"); return null; };
        Send(world, 9, 3);
        Send(world, 9, 5);
        var emotes = EnbEmoteData.FindOrCreate(ship, false);
        Assert.Equal((EnbEmoteData.None, 2), (emotes->Shown3C, emotes->WaitingCount));
        int own = KindOf(ship);

        Frames(world, ship, 1);
        Assert.Equal((3, 1, EnbCameraManager.State.Emote), (emotes->Shown3C, emotes->WaitingCount, world.Camera.Current));
        Assert.Equal((false, false), (emotes->IsNext(), emotes->RunsEngine()));
        Frames(world, ship, 32);       // 512 of 2000 ms: a quarter of the way round
        Assert.Equal(0xE, KindOf(ship));
        Assert.InRange(ship.RenderObject!.Transform.M23, -1f, -0.99f);
        Assert.Equal((1000f, -2000f, 300f), (ship.RenderObject.Transform.M14, ship.RenderObject.Transform.M24, ship.RenderObject.Transform.M34));
        Assert.Equal(["say roll.wav 2"], _said);

        // The roll is over: its own place again, the camera goes behind it, and there the next one begins.
        while (emotes->Shown3C == 3) Frames(world, ship, 1);
        Assert.Equal((own, EnbCameraManager.State.Follow, false), (KindOf(ship), world.Camera.Current, emotes->Runs40));        // 007E7700 with the change of the camera
        Frames(world, ship, 1);
        Assert.Equal((5, 0, EnbCameraManager.State.Emote), (emotes->Shown3C, emotes->WaitingCount, world.Camera.Current));
        Assert.Equal(["say roll.wav 2", "say spin.wav 2"], _said);
        while (emotes->Shown3C == 5) Frames(world, ship, 1);
        Frames(world, ship, 2);
        Assert.Equal((own, EnbCameraManager.State.Follow, 0), (KindOf(ship), world.Camera.Current, emotes->WaitingCount));

        // A number that no emote has: over at once, and nothing is heard.
        Send(world, 9, 9);
        Frames(world, ship, 2);
        Assert.Equal((EnbEmoteData.None, 0, own, 2), (emotes->Shown3C, emotes->WaitingCount, KindOf(ship), _said.Count));
    }

    [Fact]
    public void AShipThatGoesInTheMiddleOfItsEmoteLeavesNothing()
    {
        ulong Round()
        {
            var client = new World(_said) { FrameTime = 5000, PlayerObjectId = 8 };
            var obj = EnbClientGameObject.Create(client, 1, 9);
            client.AddGameObject(obj);
            obj.DropPositionStates();
            obj.PositionState = Placed.New(1);
            (Placed.Now, Placed.Place) = (5000, EnbMatrix3D.Identity);
            Placed.Place.M14 = 40f;
            var data = EnbEmoteData.FindOrCreate(obj, true);
            data->Queue(1);
            data->Queue(3);
            data->Allow();
            data->Update(obj);
            Assert.Equal((1, 0xE), (data->Shown3C, KindOf(obj)));
            Assert.Equal(40f, ((EnbHistoryPositionState*)obj.PositionState)->TransformBefore.M14);      // it comes from where the object was
            client.RemoveGameObject(9)!.Destroy();
            client.Destroy();
            return EnbRetailHeap.GetGlobalMemoryAllocator()->UsedTotal;
        }

        ulong first = Round();
        Assert.Equal(first, Round());
    }

    [Fact]
    public void WhenTheCameraGoesTheEmoteEndsAndTheNextWaitsForIt()
    {
        using var world = new EnbCameraTestWorld();
        world.Play(Ship);
        var ship = world.Client.GetPlayerObject()!;
        int own = KindOf(ship);
        Send(world, 9, 0);
        Send(world, 9, 6);
        Frames(world, ship, 3);
        var emotes = EnbEmoteData.FindOrCreate(ship, false);
        Assert.Equal((0, EnbCameraManager.State.Emote), (emotes->Shown3C, world.Camera.Current));
        world.Play("ev 20", "run 1 16");         // nothing comes of it, so the emote goes on
        Assert.Equal((0, 0xE), (emotes->Shown3C, KindOf(ship)));
        world.Play("set opt 0", "ev 2", "run 1 16");        // a camera that the player has turned off
        Assert.Equal((0, 0xE), (emotes->Shown3C, KindOf(ship)));
        world.Play("ev 1", "run 1 16");
        Assert.Equal((EnbEmoteData.None, 1, false, own, EnbCameraManager.State.Wait), (emotes->Shown3C, emotes->WaitingCount, emotes->Runs40, KindOf(ship), world.Camera.Current));
        Assert.True(emotes->IsNext());
        ship.Process();
        Assert.Equal((EnbEmoteData.None, false), (emotes->Shown3C, emotes->Runs40));       // the camera is not behind the ship
        world.Play("ev 22", "run 1 16");
        Frames(world, ship, 1);
        Assert.Equal((6, 0, true, EnbCameraManager.State.Emote), (emotes->Shown3C, emotes->WaitingCount, emotes->Runs40, world.Camera.Current));
    }

    [Fact]
    public void AnotherShipLoopsWithoutTheCamera()
    {
        using var world = new EnbCameraTestWorld();
        world.Play(Ship);
        world.Play("obj 40 0 30 0 0 0", "fixed 40 0 0 0 0 0 0 1 0 0 0", "pic 40 other 0 0 0 0 0 0 1");
        var other = world.Client.FindClientObjectByObjectId(40)!;
        ((EnbShipAuxData*)other.AuxDataTree)->EngineThrustState.Property.State = 1;       // known, and off
        other.AuxDataTree->Property.State = 1;
        Frames(world, other, 1);
        Assert.False(other.Byte0FC);
        Send(world, 40, 2);
        Frames(world, other, 1);
        Assert.True(other.Byte0FC);
        var emotes = EnbEmoteData.FindOrCreate(other, false);
        Assert.True(emotes->Sound44 != null && emotes->RunsEngine());
        Assert.Equal(EnbCameraManager.State.Follow, world.Camera.Current);
        Frames(world, other, 94);          // half of 3000 ms: at the other side of the circle
        Assert.InRange(other.RenderObject!.Transform.M34, -121f, -119f);
        Send(world, 40, 3);
        while (emotes->Shown3C == 2) Frames(world, other, 1);
        Assert.False(emotes->RunsEngine());
        Assert.False(other.Byte0FC);
        Assert.Equal((EnbCameraManager.State.Follow, 1), (world.Camera.Current, emotes->WaitingCount));
    }

    [Fact]
    public void AnEmoteCostsTheHeapOfTheProgramNothing()
    {
        using var world = new EnbCameraTestWorld();
        world.Play(Ship);
        world.Play("obj 40 0 30 0 0 0", "fixed 40 0 0 0 0 0 0 1 0 0 0", "pic 40 other 0 0 0 0 0 0 1");
        var other = world.Client.FindClientObjectByObjectId(40)!;
        long cost = 0;
        Send(world, 40, 2);         // a sound that begins makes its file object (managed-exceptions.md), so one emote only
        for (int i = 0; i < 180; i++)
        {
            world.Client.FrameTime += 16;
            long before = GC.GetAllocatedBytesForCurrentThread();
            other.Process();
            if (i > 20) cost += GC.GetAllocatedBytesForCurrentThread() - before;
        }

        Assert.Equal(2, EnbEmoteData.FindOrCreate(other, false)->Shown3C);
        Assert.Equal(0, cost);
    }
}
