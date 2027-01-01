using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>"Strict targeting": the next and the one before of the kind, each kind by itself, over the sectors of the recorded sessions. Without it, and with what hangs on it set all the same, the wide groups of the original client.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[Trait("Category", "Heavy")]
public sealed unsafe class EnbStrictTargetingRecordedTests(ITestOutputHelper output) : EnbEffectPacketTestBase
{
    private sealed class Cockpit : IEnbSClientCockpit
    {
        public EnbClientGameObject? ShownTarget { get; set; }
        public void ResetForStart() { }
        public bool Byte7C => false;
        public void Vt58() { }
        public int Count3C { get; set; } = 1;
        public void Vt60() { }
        public void Vt64() { }
        public void Vt5C() { }
        public void Vt88(EnbRenderObjClass? obj) { }
    }

    private sealed class Deeds : IEnbOwnDeeds
    {
        public uint? Last;
        public void Targeted(uint target) => Last = target;
        public void FiredAll() { }
        public bool Holds(uint target, uint verb) => false;
        public void Launched() { }
    }

    private static readonly EnbQualityOfLifeOptions s_off = new(StrictHarvestTypes: true, StrictEnemyNames: true), s_strict = new(StrictTargeting: true), s_all = s_off with { StrictTargeting = true };
    /// <summary>A group of more than this is not gone round whole.</summary>
    private const int Steps = 15;
    private readonly HashSet<string> _looked = [];
    private readonly Cockpit _cockpit = new();
    private readonly Deeds _deeds = new();
    private EnbSClient _chooser = null!; // has the objects of the client that takes the packets while it is asked
    private readonly SortedDictionary<string, int> _seen = new(StringComparer.Ordinal);

    private static string Name(EnbClientGameObject obj)
    {
        var name = obj.FindAuxDataText("Name"u8);
        return name == null ? "" : Encoding.Latin1.GetString(System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(name->Value));
    }

    // The groups written down a second time.
    private static string Wide(EnbClientGameObject obj)
        => EnbNavigationData.FindOrCreate(obj.Address, false) != null ? "navigation" : EnbPlayerRelationship.IsNeutral(obj) ? "object" : (int)obj.Relationship.Reaction is 0 or 1 ? "enemy" : "friend";

    private static string Strict(EnbClientGameObject obj, bool parts) => Wide(obj) switch
    {
        "navigation" => obj.ObjectType switch { 3 => "planet", 0xB => "gate", 0xC => "station", 0x25 => "point", _ => "other navigation" },
        "object" => obj.ObjectType switch { 0x26 => "harvestable" + (parts ? " " + Name(obj) : ""), 4 or 0x19 => "loot", _ => "other object" },
        "enemy" => "enemy" + (parts ? " " + Name(obj) : ""),
        _ => "friend",
    };

    private uint Press(Action what)
    {
        _deeds.Last = null;
        what();
        if (_deeds.Last is { } id) _cockpit.ShownTarget = _chooser.FindClientObjectByObjectId(id);
        return _cockpit.ShownTarget?.ObjectId ?? 0;
    }

    private static void Move(EnbClientBase from, EnbClientBase to)
    {
        while (from.GameObjects.First is { } node)
        {
            uint id = node.NodeId;
            from.GameObjects.Remove(node); // an object is its own node
            to.GameObjects.Insert(node, id);
        }
    }

    // Each stands still while it is asked about: where a ship in flight is depends on how often that was asked, and two could change places between two presses.
    private readonly List<(EnbClientGameObject Object, nint State)> _moving = [];

    private void Hold()
    {
        for (var node = Client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            var obj = node.NodeObject!;
            if (obj.PositionState == null) continue;
            EnbConstantPositionalData data = new() { Position = obj.GetPosition(), Orientation = System.Numerics.Quaternion.Identity };
            _moving.Add((obj, (nint)obj.PositionState));
            obj.PositionState = EnbFixedPositionState.New(&data);
        }
    }

    private void LetGo()
    {
        foreach (var (obj, state) in _moving)
        {
            EnbPositionState.Delete(obj.PositionState);
            obj.PositionState = (EnbPositionState*)state;
        }

        _moving.Clear();
    }

    private void Look()
    {
        if (Client.GetPlayerObject() is null) return;
        _chooser.PlayerObjectId = Client.PlayerObjectId;
        var targeting = new EnbTargeting(_chooser);
        var all = new List<EnbClientGameObject>();
        for (var node = Client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
            if (node.NodeObject is { ObjectType: not 1 } obj && obj.CanBeTargeted()) all.Add(obj);
        // Many recordings begin in the same place: once is enough for what has as many of each kind.
        if (!_looked.Add(string.Join(',', all.GroupBy(static o => Strict(o, true) + o.Relationship.IsAttacking).Select(static g => g.Key + g.Count()).Order(StringComparer.Ordinal)))) return;
        Hold();
        Move(Client, _chooser);
        foreach (var (options, kind) in new (EnbQualityOfLifeOptions, Func<EnbClientGameObject, string>)[]
        {
            (s_off, static o => (o.Relationship.IsAttacking != 0 ? "attacking " : "") + Wide(o)), (s_strict, static o => Strict(o, false)), (s_all, static o => Strict(o, true)),
        })
        {
            targeting.Take(options);
            foreach (var group in all.GroupBy(kind))
            {
                var first = group.First();
                // Without it the attacking ones are of those that do not attack too, not the other way round.
                int many = ReferenceEquals(options, s_off) && first.Relationship.IsAttacking == 0 ? all.Count(o => Wide(o) == Wide(first)) : group.Count();
                _cockpit.ShownTarget = null;
                Press(() => targeting.Select(first));
                int steps = Math.Min(many, Steps);
                var there = Enumerable.Range(0, steps).Select(_ => Press(targeting.SelectNextOfKind)).ToArray();
                Assert.Equal(steps, there.Distinct().Count());
                if (steps == many) Assert.Equal(first.ObjectId, there[^1]);
                else Assert.DoesNotContain(first.ObjectId, there);
                Assert.All(there, id => Assert.Contains(kind(first).Replace("attacking ", ""), kind(_chooser.FindClientObjectByObjectId(id)!)));
                Assert.Equal(there.Reverse().Skip(1).Append(first.ObjectId), Enumerable.Range(0, steps).Select(_ => Press(targeting.SelectPreviousOfKind)));
                if (ReferenceEquals(options, s_all)) _seen[kind(first)] = Math.Max(_seen.GetValueOrDefault(kind(first)), many);
            }
        }
    }

    [Fact]
    public void EachKindGoesRoundByItself()
    {
        var assets = new StringBuilder();
        for (int i = 0; i < 6000; i++) assets.Append("[BASE-").Append(i).Append("]\nNULLOBJECT=1\n");
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse(assets.ToString());
        Client.LocalPlayer.Initialize(1);
        using var files = new EnbInterfaceTextTestSetup();
        var galaxy = Client.Galaxy12A0 = EnbRetailHeap.AllocateMemory<EnbGalaxyMapClient>();
        EnbGalaxyMapClient.Construct(galaxy, false);
        using var login = new EnbLoginPacketTests.LoginTask();
        _chooser = new() { MainView1354 = new EnbMainView { Interface1D0 = _cockpit }, OwnDeeds = _deeds };
        bool timed = false;
        int frames = 0;
        void Now()
        {
            Look();
            _cockpit.ShownTarget = null;
            Move(_chooser, Client);
            LetGo();
        }

        string how = EnbRecordedSessions.Play(() =>
        {
            Now();
            Client.DeleteGameObjects();
            Client.LocalPlayer.Destroy();
            Client.LocalPlayer.Initialize(1);
            timed = false;
        }, (opcode, body, now) =>
        {
            Client.FrameTime = 10000 + now;
            if (opcode == 0x34 && body.Length >= 12) (Client.ServerTimeOffset, timed) = ((long)BitConverter.ToUInt32(body[8..]) - Client.FrameTime, true);
            if (!timed && opcode is 0x08 or 0x3E or 0x3F or 0x46) return;
            if (opcode == 0x3A || ++frames % 2000 == 0) Now();
            byte* frame = (byte*)EnbRetailHeap.AllocateMemory((uint)body.Length + 4);
            *(short*)frame = (short)(body.Length + 4);
            *(short*)(frame + 2) = (short)opcode;
            body.CopyTo(new Span<byte>(frame + 4, body.Length));
            var packet = EnbPacketFactory.FromFrame(frame);
            EnbRetailHeap.FreeMemory(frame);
            if (packet == null) return;
            try { packet->Vt->ProcessPacket(packet, opcode is 0x01 or 0x6F or 0x70 or 0x75 or 0x76 or 0x78 ? login : Client); }
            catch (Exception) { } // what this client has not: EnbRecordedSessionHandlerTests has the list
            EnbPacket.Delete(packet);
            if (opcode == 0x3A) Client.DeleteGameObjects();
        });
        Now();
        _chooser.MainView1354 = null;
        _chooser.Destroy();
        Client.DeleteGameObjects();
        Client.LocalPlayer.Destroy();
        EnbGalaxyMapClient.Destruct(galaxy);
        EnbRetailHeap.FreeMemory(galaxy);
        Client.Galaxy12A0 = null;
        output.WriteLine($"{how}\n{_looked.Count} different places\n{string.Join("\n", _seen.Select(static s => $"{s.Key}: {s.Value}"))}");
        if (how == EnbRecordedSessions.NotSet) return;
        foreach (string kind in new[] { "planet", "gate", "station", "point", "harvestable Asteroid", "harvestable Hydrocarbon Deposit", "loot", "other object", "friend", "enemy Claimjumper" }) Assert.Contains(kind, _seen.Keys);
    }
}
