using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The choice of a target (target_find.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbTargetingTests : IDisposable
{
    private static readonly List<(int Opcode, uint Player, uint Target)> s_sent = [];
    private static int s_count;
    private static bool s_countOnly;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbReadFiles _read = new();
    private readonly List<(uint Text, int Line)> _reports = [];
    private readonly EnbPacketCacheConnectionVt* _vt = (EnbPacketCacheConnectionVt*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnectionVt));
    private readonly EnbPacketCacheConnection* _connection = (EnbPacketCacheConnection*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnection));
    private readonly EnbSClient _client;
    private readonly Cockpit _cockpit = new();
    private readonly EnbTargeting _targeting;

    public EnbTargetingTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, format, argument) => _reports.Add((argument.Text == null ? argument.Address : format, line));
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        EnbPlayerRelationship.Forget();
        string[] kinds = ["Neutral", "Attacking", "Group", "PVPAttackable", "Player", "KOS", "Shun", "Friendly", "Adore"], pairs = ["Target", "Mouse", "NotTarget", "JumpStart"];
        string colours = string.Concat(kinds.Select(kind => $"[{kind}]\r\n" + string.Concat(pairs.Select(pair => $"{pair}1=1,1,1\r\n{pair}2=1,1,1\r\n"))));
        EnbPlayerRelationship.LoadGutterColours(new EnbIniTestDocs.TextFiles(colours), "gutter_color.ini");
        s_sent.Clear();
        s_countOnly = false;
        _vt->Base.SendPacket = &Send;
        _connection->Base.Base.Vt = &_vt->Base;
        _client = new() { FrameTime = 1000, PlayerObjectId = 9, Connection1124 = _connection, MainView1354 = new EnbMainView { Interface1D0 = _cockpit } };
        _client.LocalPlayer.Initialize(9);
        Group->Object.Property.State = 1;
        for (int i = 0; i < 5; i++) Member(i)->GameID.Value = 0;
        _targeting = _client.Targeting12A4 = new EnbTargeting(_client);
        _reports.Clear();
    }

    public void Dispose()
    {
        _client.MainView1354 = null;
        _client.Destroy();
        _client.LocalPlayer.Destroy();
        NativeMemory.Free(_connection);
        NativeMemory.Free(_vt);
        EnbPlayerRelationship.Forget();
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
    }

    private static bool Send(EnbConnection* self, EnbPacket* packet)
    {
        var envelope = packet->Vt->MakeEnvelope(packet);
        s_count++;
        if (!s_countOnly)
        {
            var body = new ReadOnlySpan<byte>(envelope->Buffer.Data, envelope->Buffer.Length);
            Assert.Equal((8, 12), (body.Length, (int)envelope->Size));
            s_sent.Add((envelope->Opcode, BinaryPrimitives.ReadUInt32LittleEndian(body), BinaryPrimitives.ReadUInt32LittleEndian(body[4..])));
        }
        EnbPacketEnvelope.Delete(envelope);
        return true;
    }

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

    private sealed class Placed(EnbClientBase client, byte type, uint id, float at) : EnbClientGameObject(client, type, id)
    {
        public Vector3 At = new(at, 0f, 0f);
        public override Vector3 GetPosition() => At;
        public override float GetDistanceRadius() => 0f;
    }

    private EnbGroupInfoAuxData* Group => &((EnbLocalPlayerAuxData*)_client.LocalPlayer.Player)->GroupInfo;
    private EnbGroupMemberAuxData* Member(int i) => (EnbGroupMemberAuxData*)Group->Members.Begin[i];

    private Placed Add(uint id, byte type, float at, EnbReaction reaction = EnbReaction.Shun, byte attacks = 0)
    {
        var obj = new Placed(_client, type, id, at);
        _client.AddGameObject(obj);
        obj.SetRelationship(new() { Reaction = reaction, IsAttacking = attacks });
        _reports.Clear();
        return obj;
    }

    /// <summary>What the server was asked for by it, the target shown from then on; -1: nothing.</summary>
    private int Asked(Action what)
    {
        s_sent.Clear();
        _targeting.IsPending10 = false;
        what();
        Assert.Equal(s_sent.Count == 1, _targeting.IsPending10);
        if (s_sent.Count == 0) return -1;
        Assert.Equal((0x17, 9u), (s_sent[0].Opcode, s_sent[0].Player));
        _cockpit.ShownTarget = s_sent[0].Target == 0 ? null : _client.FindClientObjectByObjectId(s_sent[0].Target);
        return (int)s_sent[0].Target;
    }

    [Fact]
    public void ItGoesFromOneToTheNextByTheirDistance()
    {
        Assert.Equal(-1, Asked(_targeting.SelectNext)); // no player
        Assert.Equal([(0x00B9F808u, 0xD8)], _reports);
        Add(9, 1, 0f);
        Add(4, 0, 30f);
        Add(3, 0x19, 10f);
        Add(5, 0x19, -20f);
        Add(6, 0x1C, 5f); // no target
        Assert.Equal([9, 3, 5, 4, 9], Enumerable.Range(0, 5).Select(_ => Asked(_targeting.SelectNext)));
        Assert.Equal([4, 5, 3, 9, 4], Enumerable.Range(0, 5).Select(_ => Asked(_targeting.SelectPrevious)));
        Assert.Equal(0, Asked(_targeting.Clear));
        Assert.Equal(-1, Asked(_targeting.Clear));
        Assert.Equal(4, Asked(_targeting.SelectPrevious)); // none: the last
        _cockpit.ShownTarget = _client.FindClientObjectByObjectId(6); // not among them
        Assert.Equal(9, Asked(_targeting.SelectNext));
        _cockpit.ShownTarget = _client.FindClientObjectByObjectId(6);
        Assert.Equal(4, Asked(_targeting.SelectPrevious));
        Assert.Empty(_reports);
        s_countOnly = true;
        int before = s_count;
        EnbAllocations.None(100, () =>
        {
            _cockpit.ShownTarget = null;
            _targeting.SelectNext();
            _targeting.SelectPrevious();
        });
        Assert.True(s_count >= before + 200);
    }

    [Fact]
    public void TheClientClearsItsTargetThroughIt()
    {
        Add(9, 1, 0f);
        _cockpit.ShownTarget = Add(3, 0x19, 10f);
        bool answer = false;
        Assert.Equal(0, Asked(() => answer = _client.ClearTarget12A4()));
        Assert.True(answer);
        Assert.Equal(-1, Asked(() => answer = _client.ClearTarget12A4())); // none already
        Assert.True(answer);
        _client.Targeting12A4 = null;
        _cockpit.ShownTarget = _client.FindClientObjectByObjectId(3);
        Assert.Equal(-1, Asked(() => answer = _client.ClearTarget12A4()));
        Assert.False(answer);
        Assert.Empty(_reports);
    }

    [Fact]
    public void TheButtonsOfTheScannerGoThroughIt()
    {
        Add(9, 1, 0f);
        Add(3, 0x19, 10f);
        Add(4, 0, 20f);
        Add(5, 0x19, 30f);
        Add(6, 0x19, 40f);
        bool answer = false;
        int Press(bool next, bool ofKind) => Asked(() => answer = _client.SelectTarget12A4(next, ofKind));
        _cockpit.ShownTarget = _client.FindClientObjectByObjectId(3);
        _targeting.Select(_cockpit.ShownTarget); // an object
        Assert.Equal((5, 6, 5, true), (Press(true, true), Press(true, true), Press(false, true), answer));
        Assert.Equal((4, 5), (Press(false, false), Press(true, false)));
        Assert.Equal(EnbTargetKinds.None, _targeting.Filter08);
        Assert.Equal(6, Press(true, false));
        _client.Targeting12A4 = null;
        Assert.Equal((-1, false), (Press(true, false), answer));
        Assert.Empty(_reports);
    }

    [Fact]
    public void AKindIsKeptForTheNextOne()
    {
        Add(9, 1, 0f);
        Add(10, 1, 50f);
        Add(11, 1, 40f);
        Add(20, 0, 10f, EnbReaction.KillOnSight);
        Add(21, 0, 20f, EnbReaction.Shun, 1);
        Add(22, 0, 15f, EnbReaction.Friendly);
        Add(23, 0, 12f, EnbReaction.Adore);
        Add(30, 0x19, 3f);
        var gate = Add(31, 0x19, 4f);
        EnbNavigationData.FindOrCreate(gate.Address, true);

        Assert.Equal(11, Asked(_targeting.SelectNearestPlayer));
        Assert.Equal(EnbTargetKinds.Player, _targeting.Filter08);
        Assert.Equal([10, 9, 11], Enumerable.Range(0, 3).Select(_ => Asked(_targeting.SelectNextOfKind)));
        Assert.Equal([9, 10], Enumerable.Range(0, 2).Select(_ => Asked(_targeting.SelectPreviousOfKind)));
        Assert.Equal(21, Asked(() => _targeting.SelectNearest(EnbTargetKinds.Attacking)));
        Assert.Equal(-1, Asked(_targeting.SelectNextOfKind)); // the only one
        Assert.Equal(20, Asked(() => _targeting.SelectNearest(EnbTargetKinds.Enemy)));
        Assert.Equal(21, Asked(_targeting.SelectNextOfKind));
        Assert.Equal(23, Asked(() => _targeting.SelectNearest(EnbTargetKinds.FriendlyMob)));
        Assert.Equal(22, Asked(_targeting.SelectNextOfKind));
        Assert.Equal(31, Asked(() => _targeting.SelectNearest(EnbTargetKinds.Navigation)));
        Assert.Equal(30, Asked(() => _targeting.SelectNearest(EnbTargetKinds.Object)));
        Assert.Equal(31, Asked(_targeting.SelectNext)); // all again
        Assert.Equal(EnbTargetKinds.None, _targeting.Filter08);
        Assert.Equal(23, Asked(() => _targeting.Select(_client.FindClientObjectByObjectId(23))));
        Assert.Equal(EnbTargetKinds.Mob | EnbTargetKinds.FriendlyMob, _targeting.Filter08);
        Assert.Equal(0, Asked(() => _targeting.Select(null)));
        Assert.Equal(EnbTargetKinds.Mob | EnbTargetKinds.FriendlyMob, _targeting.Filter08);
        // Nobody of a kind: the one there is stays, and so does none.
        _cockpit.ShownTarget = gate;
        Assert.Equal(0, Asked(() => _targeting.SelectNearest(EnbTargetKinds.Self | EnbTargetKinds.Mob)));
        _cockpit.ShownTarget = gate;
        Assert.Equal((-1, -1), (Asked(_targeting.SelectNextOfKind), Asked(_targeting.SelectPreviousOfKind)));
        Assert.Empty(_reports);
    }

    private int[] Round(int times, bool back = false) => [.. Enumerable.Range(0, times).Select(_ => Asked(back ? _targeting.SelectPreviousOfKind : _targeting.SelectNextOfKind))];

    private Placed Named(uint id, byte type, float at, string name, EnbReaction reaction = EnbReaction.Shun, byte attacks = 0)
    {
        var obj = Add(id, type, at, reaction, attacks);
        var its = type == 0x26 ? &((EnbHarvestableAuxData*)obj.AuxDataTree)->Name : &((EnbShipAuxData*)obj.AuxDataTree)->Name;
        EnbRuntimeHeap.Free(its->Value);
        fixed (byte* text = System.Text.Encoding.ASCII.GetBytes(name + "\0")) its->Value = EnbRuntimeHeap.StrDup(text);
        its->Property.State = 1;
        return obj;
    }

    /// <summary>Not in the original client: "Strict targeting" and what hangs on it. The kind is that of the thing chosen last, whichever way it was chosen.</summary>
    [Fact]
    public void StrictlyEachKindIsByItself()
    {
        Add(9, 1, 0f);
        Add(10, 1, 90f);
        byte[] types = [3, 0xC, 0xB, 0x25, 0x18];
        for (uint i = 0; i < 10; i++) // 30 to 39: two of each, of what the map knows
        {
            var place = Add(30 + i, types[i % 5], 10f + i);
            if (place.ObjectType == 0x25) ((EnbDecorationAuxData*)place.AuxDataTree)->AppearsInRadar.Value = 1;
            EnbNavigationData.FindOrCreate(place.Address, true);
        }

        foreach (var (id, name) in new (uint, string)[] { (40, "Asteroid"), (41, "Hydrocarbon Deposit"), (42, "Asteroid") }) Named(id, 0x26, id, name);
        Add(45, 4, 45f);
        Add(46, 0x19, 46f);
        Add(47, 0x23, 47f);
        Add(48, 3, 48f); // a moon that the map does not show
        foreach (var (id, name, attacks) in new (uint, string, byte)[] { (20, "Claimjumper", 0), (21, "Bio-Ripper", 1), (22, "Claimjumper", 1) }) Named(id, 0, 60f + id, name, EnbReaction.KillOnSight, attacks);
        Named(25, 0, 55f, "Claimjumper", EnbReaction.Friendly);
        Named(26, 0, 56f, "Bio-Ripper", EnbReaction.Adore);
        int Click(uint id) => Asked(() => _targeting.Select(_client.FindClientObjectByObjectId(id)));

        // Off, whatever hangs on it: the wide groups, and behind one that attacks only those that do.
        _targeting.Take(new(StrictHarvestTypes: true, StrictEnemyNames: true));
        Click(30);
        Assert.Equal([31, 32, 33, 34, 35, 36, 37, 38, 39, 30], Round(10));
        Click(40);
        Assert.Equal([41, 42, 45, 46, 47, 48, 40], Round(7));
        Click(21);
        Assert.Equal([22, 21], Round(2));
        _cockpit.ShownTarget = null;
        Assert.Equal(9, Asked(_targeting.SelectNext)); // all from here on
        Assert.Equal([30, 31], Round(2));

        _targeting.Take(new(StrictTargeting: true));
        for (uint i = 30; i < 35; i++)
        {
            Click(i);
            Assert.Equal([(int)i + 5, (int)i], Round(2));
            Assert.Equal([(int)i + 5, (int)i], Round(2, true));
        }

        Click(40);
        Assert.Equal([41, 42, 40], Round(3));
        Click(45);
        Assert.Equal([46, 45], Round(2));
        Click(47);
        Assert.Equal([48, 47], Round(2));
        Click(20);
        Assert.Equal([21, 22, 20], Round(3)); // those that attack are enemies like the others
        Click(21);
        Assert.Equal([22, 20, 21], Round(3));
        Click(25);
        Assert.Equal([26, 25], Round(2));

        // By a key for the nearest, and by the next of all.
        Assert.Equal(21, Asked(() => _targeting.SelectNearest(EnbTargetKinds.Attacking)));
        Assert.Equal([22, 20], Round(2));
        Assert.Equal(30, Asked(() => _targeting.SelectNearest(EnbTargetKinds.Navigation)));
        Assert.Equal([35, 30], Round(2));
        Assert.Equal(31, Asked(_targeting.SelectNext));
        Assert.Equal([36, 31], Round(2));
        Assert.Equal(30, Asked(_targeting.SelectPrevious));
        Assert.Equal(9, Asked(_targeting.SelectPrevious));
        Assert.Equal([10, 9], Round(2)); // the own ship is one of the players
        Assert.Equal(10, Asked(_targeting.SelectNearestPlayer));
        Assert.Equal([9, 10], Round(2));

        // The kind stays when the thing is gone, and when another one came as the target that nobody chose.
        Click(40);
        _client.ClientRemoveGameObject(40);
        _cockpit.ShownTarget = null;
        Assert.Equal([41, 42, 41], Round(3));
        _cockpit.ShownTarget = _client.FindClientObjectByObjectId(46);
        Assert.Equal(41, Round(1)[0]);

        _targeting.Take(new(StrictTargeting: true, StrictHarvestTypes: true, StrictEnemyNames: true));
        Named(43, 0x26, 43f, "Asteroid");
        Click(43);
        Assert.Equal([42, 43], Round(2));
        Click(41);
        Assert.Equal(-1, Round(1)[0]);
        Click(20);
        Assert.Equal([22, 20], Round(2));
        Click(21);
        Assert.Equal(-1, Round(1)[0]);
        Click(25);
        Assert.Equal([26, 25], Round(2)); // friends all together

        s_countOnly = true;
        var (one, other) = (_client.FindClientObjectByObjectId(20), _client.FindClientObjectByObjectId(43));
        EnbAllocations.None(100, () =>
        {
            _targeting.Select(one);
            _targeting.SelectNextOfKind();
            _targeting.Select(other);
            _targeting.SelectPreviousOfKind();
        });
        Assert.Empty(_reports);
    }

    /// <summary>One of which the server has told that nothing is left is passed over until it goes, but not by the next of all.</summary>
    [Fact]
    public void StrictlyAnEmptiedAsteroidIsPassedOver()
    {
        Add(9, 1, 0f);
        for (uint i = 40; i < 43; i++) Named(i, 0x26, i, "Asteroid");
        var full = &((EnbHarvestableAuxData*)_client.FindClientObjectByObjectId(41)!.AuxDataTree)->PercentFull;
        (full->Value, full->Property.State) = (0.5f, 2);
        _targeting.Take(new(StrictTargeting: true));
        Assert.Equal(40, Asked(() => _targeting.Select(_client.FindClientObjectByObjectId(40))));
        Assert.Equal([41, 42, 40], Round(3));
        full->Value = 0f;
        Assert.Equal([42, 40, 42], Round(3));
        Assert.Equal([40, 42], Round(2, true));
        Assert.Equal(41, Asked(() => _targeting.Select(_client.FindClientObjectByObjectId(41)))); // it can be clicked
        Assert.Equal(40, Round(1)[0]);
        Assert.Equal(41, Asked(_targeting.SelectNext));
        _targeting.Take(new());
        Assert.Equal(40, Asked(() => _targeting.Select(_client.FindClientObjectByObjectId(40))));
        Assert.Equal([41, 42, 40], Round(3));
    }

    /// <summary>From one asteroid to the next while the beam still pulls the last piece out of the first: never back to that one, neither while the beam runs nor when it is empty and waits for its end, also when it is the nearest or the only other
    /// one. What tells that it is empty is the message of a real session. Nothing but the question for the target goes out (<see cref="Asked"/>).</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StrictlyTheNextIsNeverTheAsteroidThatIsJustMinedOut(bool separate)
    {
        var own = Add(9, 1, 0f);
        Named(40, 0x26, 10f, "Asteroid");
        Named(41, 0x26, 100f, "Asteroid");
        Add(45, 4, 5f); // the piece that is on its way
        _targeting.Take(new(StrictTargeting: true, StrictHarvestTypes: separate));
        void Takes(float left) => EnbStationTestWorld.Packet(_client, 0x1B, new EnbPacketTestFrame().Int(40).Byte(0x16, 0, 1, 0x62, 0x12, 0, 0, 0, 0, 0, 0x32, 0, 0xFE, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0).Float(left));
        float Full() => ((EnbHarvestableAuxData*)_client.FindClientObjectByObjectId(40)!.AuxDataTree)->PercentFull.Value;

        Assert.Equal(40, Asked(() => _targeting.Select(_client.FindClientObjectByObjectId(40))));
        Assert.Equal(41, Round(1)[0]); // the beam runs
        own.At = new(60f, 0f, 0f);     // on the way
        Takes(0f);
        Assert.Equal(0f, Full());
        foreach (float x in new[] { 60f, 20f, 95f }) // the first is the second nearest, the nearest, and again
        {
            own.At = new(x, 0f, 0f);
            Assert.Equal([-1, -1], Round(2)); // the only one left is the target already
            Assert.Equal(-1, Round(1, true)[0]);
        }

        Named(42, 0x26, 300f, "Asteroid");
        foreach (float x in new[] { 60f, 20f, 95f })
        {
            own.At = new(x, 0f, 0f);
            Assert.Equal([42, 41, 42, 41], Round(4));
        }

        _client.ClientRemoveGameObject(40);
        Assert.Equal([42, 41], Round(2));
        Assert.Empty(_reports);
    }

    /// <summary>A key for one kind that finds nothing has said what is wanted all the same, as in the original client: what comes later is gone to. The first that is found makes the kind as narrow as ever.</summary>
    [Fact]
    public void StrictlyAKeyThatFindsNothingSetsTheKind()
    {
        Add(9, 1, 0f);
        Named(40, 0x26, 40f, "Asteroid");
        Named(41, 0x26, 41f, "Asteroid");
        _targeting.Take(new(StrictTargeting: true, StrictHarvestTypes: true, StrictEnemyNames: true));
        void Nearest(EnbTargetKinds kind)
        {
            Assert.Equal(40, Asked(() => _targeting.Select(_client.FindClientObjectByObjectId(40))));
            Assert.Equal(0, Asked(() => _targeting.SelectNearest(kind)));
            Assert.Equal(-1, Round(1)[0]); // still none
        }

        foreach (var kind in new[] { EnbTargetKinds.Enemy, EnbTargetKinds.Attacking })
        {
            Nearest(kind);
            Named(20, 0, 20f, "Claimjumper", EnbReaction.KillOnSight);
            Named(21, 0, 21f, "Bio-Ripper", EnbReaction.KillOnSight);
            Named(22, 0, 22f, "Claimjumper", EnbReaction.KillOnSight);
            Named(25, 0, 10f, "Claimjumper", EnbReaction.Friendly);
            Assert.Equal([20, 22, 20], Round(3));
            for (uint i = 20; i < 26; i++) _client.ClientRemoveGameObject(i);
            _cockpit.ShownTarget = null;
        }

        Nearest(EnbTargetKinds.Navigation);
        foreach (var (id, type) in new (uint, byte)[] { (30, 0xB), (31, 3), (32, 0xB) }) EnbNavigationData.FindOrCreate(Add(id, type, id).Address, true);
        Assert.Equal([30, 32, 30], Round(3));

        // One of the group who is not there.
        Assert.Equal(40, Asked(() => _targeting.Select(_client.FindClientObjectByObjectId(40))));
        Member(1)->GameID.Value = 77;
        Assert.Equal(0, Asked(() => _targeting.SelectGroupMember(1)));
        Assert.Equal(-1, Round(1)[0]);
        Assert.Empty(_reports);
    }

    /// <summary>A gas cloud is empty and gone in the same moment, other than an asteroid, and the target goes with it. The next one is then a cloud again; in the original's wide group it is whatever is nearest.</summary>
    [Fact]
    public void StrictlyItGoesFromCloudToCloud()
    {
        Add(9, 1, 0f);
        ((EnbDecorationAuxData*)Add(50, 0x25, 5f).AuxDataTree)->AppearsInRadar.Value = 1;
        Add(51, 3, 6f); // a moon that the map does not show
        Named(43, 0x26, 20f, "Asteroid");
        void Mine(uint id)
        {
            Named(id, 0x26, 10f, "Gas Cloud");
            Asked(() => _targeting.Select(_client.FindClientObjectByObjectId(id)));
            EnbStationTestWorld.Packet(_client, 0x1B, new EnbPacketTestFrame().Int((int)id).Byte(0x16, 0, 1, 0x62, 0x12, 0, 0, 0, 0, 0, 0x32, 0, 0xFE, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0).Float(0f));
            Assert.Equal(0f, ((EnbHarvestableAuxData*)_client.FindClientObjectByObjectId(id)!.AuxDataTree)->PercentFull.Value);
            EnbStationTestWorld.Packet(_client, 0x07, new EnbPacketTestFrame().Int((int)id));
            Assert.Null(_client.FindClientObjectByObjectId(id));
            _cockpit.ShownTarget = null;
        }

        Named(44, 0x26, 30f, "Gas Cloud");
        Named(45, 0x26, 40f, "Gas Cloud");
        _targeting.Take(new());
        Mine(40);
        Assert.Equal([50, 51, 43, 44, 45, 50], Round(6));
        _targeting.Take(new(StrictTargeting: true));
        Mine(41);
        Assert.Equal([43, 44, 45, 43], Round(4));
        _targeting.Take(new(StrictTargeting: true, StrictHarvestTypes: true));
        Mine(42);
        Assert.Equal([44, 45, 44], Round(3));
    }

    [Fact]
    public void WhatAnObjectIs()
    {
        var player = Add(9, 1, 0f);
        var other = Add(10, 1, 1f, attacks: 1);
        Assert.Equal(EnbTargetKinds.Player | EnbTargetKinds.Self, _targeting.GetKinds(player));
        Assert.Equal(EnbTargetKinds.Player | EnbTargetKinds.Attacking, _targeting.GetKinds(other));
        Assert.NotNull(EnbRadarData.FindOrCreate(other, false));
        Member(3)->GameID.Value = 10;
        var e = new EnbClientGroupEvent();
        EnbSignalMap.Game.Emit(other.Address, other, ref e);
        Assert.Equal(EnbTargetKinds.Player | EnbTargetKinds.Attacking | EnbTargetKinds.Group, _targeting.GetKinds(other));
        Member(3)->GameID.Value = 0;
        EnbSignalMap.Game.Emit(other.Address, other, ref e);
        foreach (var ship in new[] { player, other })
        {
            var pvp = &((EnbShipAuxData*)ship.AuxDataTree)->IsInPVP;
            (pvp->Value, pvp->Property.State) = (1, 1);
        }
        Assert.Equal(EnbTargetKinds.Player | EnbTargetKinds.Attacking | EnbTargetKinds.Enemy, _targeting.GetKinds(other));
        Assert.Equal(EnbTargetKinds.Player | EnbTargetKinds.Self, _targeting.GetKinds(player));

        // Friend or foe by the reaction, but not what can be neither; what is on the map is that first.
        var mob = Add(20, 0, 1f, (EnbReaction)4);
        Assert.Equal(EnbTargetKinds.Mob | EnbTargetKinds.FriendlyMob, _targeting.GetKinds(mob));
        mob.SetRelationship(new() { Reaction = (EnbReaction)uint.MaxValue });
        Assert.Equal(EnbTargetKinds.Mob | EnbTargetKinds.FriendlyMob, _targeting.GetKinds(mob));
        mob.SetRelationship(new() { Reaction = EnbReaction.KillOnSight });
        Assert.Equal(EnbTargetKinds.Mob | EnbTargetKinds.Enemy, _targeting.GetKinds(mob));
        EnbNavigationData.FindOrCreate(mob.Address, true);
        Assert.Equal(EnbTargetKinds.Navigation, _targeting.GetKinds(mob));
        Assert.Equal(EnbTargetKinds.Object, _targeting.GetKinds(Add(21, 0x26, 1f)));
        Assert.Equal(EnbTargetKinds.Mob | EnbTargetKinds.Enemy, _targeting.GetKinds(Add(22, 0xB, 1f)));
        Assert.Empty(_reports);
        Assert.Equal(EnbTargetKinds.None, _targeting.GetKinds(null));
        Assert.Equal([(0x00B7EAFCu, 0xF9)], _reports);
    }

    [Fact]
    public void OneOfTheGroup()
    {
        Add(9, 1, 0f);
        Add(10, 1, 1f);
        Member(4)->GameID.Value = 10;
        Member(1)->GameID.Value = 77;
        Assert.Equal(10, Asked(() => _targeting.SelectGroupMember(4)));
        Assert.Equal(EnbTargetKinds.Group, _targeting.Filter08);
        Assert.Equal(-1, Asked(() => _targeting.SelectGroupMember(0)));
        Assert.Equal(0, Asked(() => _targeting.SelectGroupMember(1))); // not in this sector
        Assert.Empty(_reports);
        Assert.Equal(-1, Asked(() => _targeting.SelectGroupMember(5)));
        Assert.Equal(-1, Asked(() => _targeting.SelectGroupMember(uint.MaxValue)));
        Assert.Equal([(0x00B9F7ACu, 0xB5), (0x00B9F7ACu, 0xB5)], _reports);
        Group->Object.Property.State = 0;
        Assert.Equal(-1, Asked(() => _targeting.SelectGroupMember(4)));
        Group->Object.Property.State = 1;

        Assert.Equal(9, Asked(_targeting.SelectSelf));
        Assert.Equal(EnbTargetKinds.Player, _targeting.Filter08);
        EnbRuntimeHeap.Free(Member(4)->Name.Value);
        fixed (byte* some = "A\0"u8) Member(4)->Name.Value = EnbRuntimeHeap.StrDup(some);
        Assert.Equal(-1, Asked(_targeting.SelectSelf));
        Assert.Equal(EnbTargetKinds.Group, _targeting.Filter08);
        Assert.Equal(EnbTargetKinds.Player | EnbTargetKinds.Self | EnbTargetKinds.Group, _targeting.GetKinds(_client.GetPlayerObject()));
    }

    /// <summary>The library's std::sort of 1998 written down a second time, over a list.</summary>
    private static void SortAgain(List<(uint, float)> list, int first, int last, bool whole = true)
    {
        int start = first, end = last;
        while (last - first > 16)
        {
            float a = list[first].Item2, b = list[first + (last - first) / 2].Item2, c = list[last - 1].Item2;
            float middle = new[] { a, b, c }.Order().ElementAt(1);
            int low = first, high = last;
            for (; ; low++)
            {
                while (list[low].Item2 < middle) low++;
                do high--; while (middle < list[high].Item2);
                if (high <= low) break;
                (list[low], list[high]) = (list[high], list[low]);
            }
            if (last - low <= low - first)
            {
                SortAgain(list, low, last, false);
                last = low;
            }
            else
            {
                SortAgain(list, first, low, false);
                first = low;
            }
        }
        if (!whole) return;
        for (int i = start + 1; i < end; i++)
        {
            var one = list[i];
            int to = i;
            while (to > start && one.Item2 < list[to - 1].Item2) list[to] = list[--to];
            list[to] = one;
        }
    }

    [Fact]
    public void TheListIsInTheOrderOfTheLibrary()
    {
        var random = new Random(264);
        var list = stackalloc EnbTargeting.Candidate[401];
        for (int round = 0; round < 400; round++)
        {
            int count = round < 40 ? round : random.Next(2, 400);
            var expected = new List<(uint, float)>();
            // Many as far as others; every third round is in order already, or the other way round.
            for (uint i = 0; i < count; i++) expected.Add((i, (round % 3) switch { 0 => random.Next(count / 3 + 1), 1 => i / 2, _ => (count - i) / 2 }));
            for (int i = 0; i < count; i++) list[i] = new() { Object = expected[i].Item1, Distance = expected[i].Item2 };
            list[count] = new() { Object = 12345, Distance = -1f }; // not of the list
            SortAgain(expected, 0, count);
            EnbTargeting.Sort(list, list + count);
            Assert.Equal(expected, Enumerable.Range(0, count).Select(i => At(list, i)));
            Assert.Equal((12345u, -1f), At(list, count));
        }
        static (uint, float) At(EnbTargeting.Candidate* list, int i) => (list[i].Object, list[i].Distance);
    }
}
