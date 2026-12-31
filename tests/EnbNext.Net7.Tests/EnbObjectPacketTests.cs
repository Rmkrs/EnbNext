using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What the packets that move objects and describe them do.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbObjectPacketTests : IDisposable
{
    private const uint Hour = 3600000;

    private readonly IDisposable _jets;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbReadFiles _read = new();
    private readonly List<int> _lines = [];
    private readonly EnbPacketTestClient _client;

    public EnbObjectPacketTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        _jets = EnbTestJets.Make();
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        _client = new EnbPacketTestClient { FrameTime = 1000, PlayerObjectId = 1 };
    }

    public void Dispose()
    {
        _client.Dispose();
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
        _jets.Dispose();
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
    }

    private EnbClientGameObject Add(uint id, byte type = 0)
    {
        var obj = EnbClientGameObject.Create(_client, type, id);
        _client.AddGameObject(obj);
        _lines.Clear();
        return obj;
    }

    private void Run(short opcode, EnbPacketTestFrame body)
    {
        var packet = body.Make(opcode);
        Assert.True(packet->Vt->ProcessPacket(packet, _client));
        EnbPacket.Delete(packet);
    }

    private static int Kind(EnbClientGameObject obj) => obj.PositionState->Vt->Kind(obj.PositionState);

    private static Vector3 Place(EnbClientGameObject obj, uint time)
    {
        Vector3 place;
        obj.PositionState->Vt->GetPosition(obj.PositionState, &place, time);
        return place;
    }

    private static EnbPacketTestFrame Simple(int id, int time, float x = 1, float velocity = 0)
        => new EnbPacketTestFrame().Int(id, time).Float(x, 2, 3).Float(0, 0, 0, 1).Float(velocity, 0, 0);
    private static EnbPacketTestFrame Ship(int id, int time, float x = 1, int offset = 0)
        => new EnbPacketTestFrame().Short(0x100).Int(id, time).Float(x, 2, 3).Float(0, 0, 0, 1).Int(1).Int(offset);
    private static EnbPacketTestFrame Component(int id, int time, int tractor = 0, float x = 1)
        => Simple(id, time, x).Float(5, 0).Int(tractor, 0);
    private static EnbPacketTestFrame Planet(int id, int time, int orbit = 0, float x = 1)
        => new EnbPacketTestFrame().Int(id, time).Float(x, 2, 3).Int(orbit).Float(0, 0, 0, 0, 0, 0);

    [Fact]
    public void ThePacketsLieAsTheStatesReadThem()
    {
        var simple = new EnbPacketTestFrame().Int(9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20).Make<EnbSimplePositionPacket>(0x08);
        var a = (EnbSimplePositionalData*)&simple->TimeStamp;
        Assert.Equal((10u, simple->Position, simple->Orientation, simple->Velocity), (a->Time, a->Position, a->Orientation, a->Velocity));
        EnbPacket.Delete(&simple->Base);

        var component = Component(9, 10, 12, 11).Make<EnbComponentPositionPacket>(0x46);
        component->Simple.Slot18 = 3;
        component->Simple.Slot1C = 4;
        component->TractorEffectId = 5;
        component->TractorSpeed = 6;
        var b = (EnbComponentPositionalData*)&component->Simple.TimeStamp;
        Assert.Equal((10u, new Vector3(11, 2, 3), 3u, 4u, 5f), (b->Time, b->Position, b->Word3C, b->Word40, b->VelocityKept));
        Assert.Equal((6f, 12u, 5u), (b->PullSpeed, b->PulledToObjectId, b->Word50));
        EnbPacket.Delete(&component->Simple.Base);

        var ship = new EnbPacketTestFrame().Short(0x1FF).Int(9, 10).Float(11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30).Int(31, 32)
            .Make<EnbAdvancedPositionPacket>(0x3E);
        var c = (EnbAdvancedPositionalData*)&ship->TimeStamp;
        Assert.Equal((ship->TimeStamp, ship->Position, ship->Orientation, ship->CurrentSpeed, ship->SetSpeed, ship->Acceleration, ship->RotY),
            (c->Time, c->Position, c->Orientation, c->Speed, c->SpeedTarget, c->Acceleration, c->PitchRate));
        Assert.Equal((ship->DesiredY, ship->RotZ, ship->DesiredZ, ship->ImpartedVelocity, ship->ImpartedSpin, ship->ImpartedRoll, ship->ImpartedPitch),
            (c->PitchTarget, c->YawRate, c->YawTarget, c->Drift, c->YawSpin, c->RollSpin, c->PitchSpin));
        Assert.Equal((ship->MovementId, (int)ship->UpdatePeriod), (c->Sequence, c->TimeOffset));
        EnbPacket.Delete(&ship->Base);

        var planet = new EnbPacketTestFrame().Int(9, 10).Float(11, 12, 13).Int(14).Float(15, 16, 17, 18, 19, 20).Make<EnbPlanetPositionPacket>(0x3F);
        var d = (EnbPlanetPositionalData*)&planet->TimeStamp;
        Assert.Equal((10u, new Vector3(11, 12, 13), 14u, 15f, 16f, 17f), (d->Time, d->Position, d->OrbitedObjectId, d->OrbitRadius, d->OrbitAngle, d->OrbitRate));
        Assert.Equal((18f, 19f, 20f), (d->SpinAngle, d->SpinRate, d->Tilt));
        EnbPacket.Delete(&planet->Base);

        var still = new EnbPacketTestFrame().Int(9).Float(11, 12, 13, 14, 15, 16, 17).Make<EnbConstantPositionPacket>(0x40);
        var e = (EnbConstantPositionalData*)&still->Position;
        Assert.Equal((new Vector3(11, 12, 13), new Quaternion(14, 15, 16, 17)), (e->Position, e->Orientation));
        EnbPacket.Delete(&still->Base);

        var formation = new EnbPacketTestFrame().Int(9, 10).Float(11, 12, 13).Make<EnbFormationPositionPacket>(0x41);
        var f = (EnbParentRelativeData*)&formation->LeaderId;
        Assert.Equal(((uint)formation->LeaderId, formation->Offset), (f->ParentObjectId, f->Offset));
        EnbPacket.Delete(&formation->Base);
    }

    [Fact]
    public void EachPacketMakesItsStateAndChangesOneOfItsKind()
    {
        var obj = Add(5, 4);
        Add(6);
        Assert.Equal(0, Kind(obj));
        var bodies = new (short Opcode, int Kind, EnbPacketTestFrame First, EnbPacketTestFrame Second)[]
        {
            (0x08, 3, Simple(5, 1000, 10), Simple(5, 1000, 11)),
            (0x3F, 5, Planet(5, 1000, 0, 20), Planet(5, 1000, 0, 21)),
            (0x40, 1, new EnbPacketTestFrame().Int(5).Float(30, 0, 0, 0, 0, 0, 1), new EnbPacketTestFrame().Int(5).Float(31, 0, 0, 0, 0, 0, 1)),
            (0x3E, 8, Ship(5, 1000, 40), Ship(5, 1000, 41)),
            (0x46, 0xB, Component(5, 1000, 0, 50), Component(5, 1000, 0, 51)),
            (0x41, 8, new EnbPacketTestFrame().Int(5, 6).Float(60, 0, 0), new EnbPacketTestFrame().Int(5, 6).Float(61, 0, 0)),
        };
        int place = 0;
        foreach (var (opcode, kind, first, second) in bodies)
        {
            place += 10;
            Run(opcode, first);
            Assert.Equal((opcode, kind), (opcode, Kind(obj)));
            Assert.Equal(place, Place(obj, 1000).X, 0.01f);
            var state = obj.PositionState;
            var table = state->Vt;
            EnbShipPositionStateVt own = default;           // a ship's table is longer than the others
            if (kind == 8) own = *(EnbShipPositionStateVt*)table;
            else own.Base = *table;
            state->Vt = &own.Base;
            Run(opcode, second);
            Assert.True(state == obj.PositionState && state->Vt == &own.Base, $"0x{opcode:X2} made another state");
            state->Vt = table;
            Assert.Equal(place + 1, Place(obj, 1000 + 20000).X, 0.01f);     // whatever way it goes over, it is there by then
        }
        Assert.Empty(_lines);
    }

    [Theory]
    [InlineData(0x08)]
    [InlineData(0x3E)]
    [InlineData(0x3F)]
    [InlineData(0x40)]
    [InlineData(0x41)]
    [InlineData(0x46)]
    [InlineData(0xB4)]
    public void AnObjectThatIsNotThereIsLeftOut(short opcode)
    {
        Run(opcode, new EnbPacketTestFrame().Int(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0));
        Assert.Empty(_lines);
        Assert.Empty(EnbPacketTestClient.Sent);
    }

    [Theory]
    [InlineData(6000, 5000L, 1000u, false)]
    [InlineData(6000, -5000L, 11000u, false)]
    [InlineData(4000, 5000L, 0xFFFFFC18u, false)]           // before the client's clock began
    [InlineData(-1, 0L, 0x7FFFFFFFu, true)]                 // the server's time has no sign
    [InlineData(0, -0x80000000L, 0x7FFFFFFFu, true)]
    [InlineData(0, -0x7FFFFFFFL, 0x7FFFFFFFu, false)]
    [InlineData(0, 0x80000000L, 0x80000000u, false)]
    [InlineData(0, 0x100000000L, 0x80000000u, false)]
    public void TheServersTimeBecomesTheClients(int time, long offset, uint expected, bool reported)
    {
        _client.ServerTimeOffset = offset;
        Assert.Equal(expected, _client.ToClientTime((uint)time));
        Assert.Equal(reported ? new[] { 0xBE } : Array.Empty<int>(), _lines);
    }

    [Fact]
    public void AnUpdateIsShownAtTheClientsTime()
    {
        var obj = Add(5);
        _client.ServerTimeOffset = 5000;
        Run(0x08, Simple(5, 6000, 10, 0.5f));
        Assert.Equal(10 + 0.5f * 200, Place(obj, 1200).X, 0.01f);
        Run(0x3F, Planet(5, 6000));
        Assert.Equal(5, Kind(obj));
        Assert.Equal(1, _client.DriftCount);                // a planet's time counts for none
    }

    [Theory]
    [InlineData(0x08, 0x17B, 10)]
    [InlineData(0x3E, 0x199, 8)]
    public void NumbersThatAreNotFiniteAreReportedAndDropped(short opcode, int line, int count)
    {
        var obj = Add(5);
        var state = obj.PositionState;
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            for (int i = 0; i < count; i++)
            {
                var numbers = new float[count];
                numbers[i] = bad;
                var body = new EnbPacketTestFrame();
                if (opcode == 0x3E) body.Short(1);
                body.Int(5, 1000);
                if (opcode == 0x3E) body.Float(numbers[..7]).Int(1).Float(numbers[7]);     // the number of the movement comes before the speed
                else body.Float(numbers);
                var packet = body.Make(opcode);
                _lines.Clear();
                Assert.True(packet->Vt->ProcessPacket(packet, _client));
                Assert.Equal((i, line), (i, Assert.Single(_lines)));
                EnbPacket.Delete(packet);
            }
        }
        Assert.True(state == obj.PositionState);
        Assert.Equal((0, 0f), (_client.DriftCount, _client.DriftSum));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void APushThatIsNotFiniteIsDroppedToo(int which)
    {
        var obj = Add(5);
        var state = obj.PositionState;
        var push = new float[6];
        push[which] = float.NaN;
        Run(0x3E, new EnbPacketTestFrame().Short(0x80).Int(5, 1000).Float(1, 2, 3, 0, 0, 0, 1).Int(1).Float(push));
        Assert.Contains(0x199, _lines);
        Assert.True(state == obj.PositionState);
    }

    [Fact]
    public void TheDriftCorrectsTheServersTimeAfterMoreThan64Updates()
    {
        Add(5);
        _client.ServerTimeOffset = 100000;
        float sum = 0;
        for (int i = 1; i <= 64; i++)
        {
            Run(0x08, Simple(5, 100000 + 1000 - 60));           // 60 ms behind the clock
            sum = 60 + (sum - sum / 32);
            Assert.Equal((i, sum), (_client.DriftCount, _client.DriftSum));
        }
        Assert.Equal(100000, _client.ServerTimeOffset);         // more than 50 on average already, but not enough of them
        Assert.True(sum / 32 > 50);
        sum = 60 + (sum - sum / 32);
        Run(0x08, Simple(5, 100000 + 1000 - 60));
        Assert.Equal((100000 - (long)(sum / 32), 0, 0f), (_client.ServerTimeOffset, _client.DriftCount, _client.DriftSum));
        for (int i = 0; i < 200; i++) Run(0x08, Simple(5, (int)_client.ServerTimeOffset + 1000 + 50));
        Assert.Equal(200, _client.DriftCount);                  // 50 is not more than 50
        for (int i = 0; i < 200; i++) Run(0x3E, Ship(5, (int)_client.ServerTimeOffset + 1000 + 90));
        Assert.True(_client.ServerTimeOffset > 100000 - (long)(sum / 32));      // ahead of the clock: the other way
    }

    [Theory]
    [InlineData(0x08)]
    [InlineData(0x3E)]
    [InlineData(0x3F)]
    [InlineData(0x46)]
    public void AnUpdateFromFarAheadLeavesTheState(short opcode)
    {
        var obj = Add(5, 4);
        var state = obj.PositionState;
        int late = 1000 + (int)Hour + 1;
        Run(opcode, opcode switch { 0x08 => Simple(5, late), 0x3E => Ship(5, late), 0x3F => Planet(5, late), _ => Component(5, late) });
        Assert.True(state == obj.PositionState);
        Assert.Equal((0, 0f), (_client.DriftCount, _client.DriftSum));
        Assert.Equal([0], _lines);
        Run(opcode, opcode switch { 0x08 => Simple(5, late - 1), 0x3E => Ship(5, late - 1), 0x3F => Planet(5, late - 1), _ => Component(5, late - 1) });
        Assert.NotEqual(0, Kind(obj));
    }

    [Theory]
    [InlineData(0x08, 2)]
    [InlineData(0x3E, 2)]
    [InlineData(0x3E, 500)]
    [InlineData(0x3E, -500)]
    public void WithoutAnAnswerAboutTheTimeTheUpdatesPutAnOffsetOfHoursRight(short opcode, int hours)
    {
        // The server is two hours ahead, or three weeks, and its 0x34 never came; or the client's offset is that much too great.
        int ahead = Math.Max(hours, 0) * (int)Hour;
        long offset = _client.ServerTimeOffset = Math.Max(-hours, 0) * (long)Hour;
        var other = Add(5);
        var own = Add(1);
        var still = own.PositionState;
        Add(6);
        Run(0x08, Simple(6, unchecked(1000 + (int)offset + 25 * 24 * (int)Hour - (int)Hour)));      // a damaged one and a good one before: forgotten
        Run(0x08, Simple(6, 1000 + (int)offset));
        for (int i = 1; i <= 64; i++)
        {
            Assert.Equal((offset, 0), (_client.ServerTimeOffset, Kind(other)));
            int time = i is 10 or 33 ? int.MaxValue : 1000 + ahead;         // two damaged ones among them
            Run(opcode, opcode == 0x08 ? Simple(5, time) : Ship(5, time));
        }
        Assert.Equal(ahead, _client.ServerTimeOffset);
        Run(opcode, opcode == 0x08 ? Simple(5, 1000 + ahead) : Ship(5, 1000 + ahead));
        Assert.Equal(opcode == 0x08 ? 3 : 8, Kind(other));
        Assert.True(still == own.PositionState);
    }

    [Fact]
    public void TheOwnShipAsksForTheTimeThoughItsUpdatesAreRefused()
    {
        var own = Add(1);
        for (int i = 0; i < 33; i++)
        {
            Assert.Empty(EnbPacketTestClient.Sent);
            Run(0x3E, Ship(1, 1000 + 2 * (int)Hour));
        }
        Assert.Equal(0x44, Assert.Single(EnbPacketTestClient.Sent).Opcode);
        EnbPacketTestClient.Sent.Clear();
        for (int i = 0; i < 33; i++) Run(0x41, new EnbPacketTestFrame().Int(1, 1).Float(1, 2, 3));        // on itself
        Assert.Equal(0x44, Assert.Single(EnbPacketTestClient.Sent).Opcode);
        Assert.Equal(0, Kind(own));
    }

    [Theory]
    [InlineData(0x08, 3)]
    [InlineData(0x08, 80)]
    [InlineData(0x3E, 3)]
    [InlineData(0x3E, 80)]
    public void OneDamagedTimeDoesNotStopTheOthers(short opcode, int at)
    {
        var obj = Add(5);
        for (int i = 0; i < 200; i++)
        {
            int time = i == at ? int.MaxValue : 1000;       // 25 days ahead
            Run(opcode, opcode == 0x08 ? Simple(5, time, i) : Ship(5, time, i));
            if (i == at) continue;
            Assert.NotEqual(0, Kind(obj));
            if (opcode == 0x08) Assert.Equal(i, Place(obj, _client.FrameTime + 100000).X, 0.01f);
        }
        Assert.Equal([0], _lines);
        Assert.Equal((0L, 199, 0f), (_client.ServerTimeOffset, _client.DriftCount, _client.DriftSum));
        // Damaged ones that never come 64 in a row move nothing either.
        for (int i = 0; i < 1000; i++) Run(opcode, opcode == 0x08 ? Simple(5, i % 64 == 0 ? 1000 : int.MaxValue) : Ship(5, i % 64 == 0 ? 1000 : int.MaxValue));
        Assert.Equal(0L, _client.ServerTimeOffset);
    }

    [Fact]
    public void AShipsOffsetOfMoreThanAnHourIsRefused()
    {
        var obj = Add(5);
        int count = 0;
        foreach (int offset in new[] { (int)Hour + 1, -(int)Hour - 1, int.MinValue })
        {
            _lines.Clear();
            Run(0x3E, Ship(5, 1000, 1, offset));
            Assert.Equal((0, ++count), (Kind(obj), _client.DriftCount));
            Assert.Equal([0], _lines);
        }
        Run(0x3E, Ship(5, 1000, 1, 500));
        Assert.Equal(8, Kind(obj));
    }

    [Theory]
    [InlineData(0x3E)]
    [InlineData(0x46)]
    public void AnUpdateOfLongAgoIsTakenAsOneOfAnHourAgo(short opcode)
    {
        Add(5, 4);
        _client.FrameTime = 10 * Hour;
        var packet = (opcode == 0x3E ? Ship(5, 1000) : Component(5, 1000)).Make(opcode);
        packet->Vt->ProcessPacket(packet, _client);
        uint time = opcode == 0x3E ? ((EnbAdvancedPositionPacket*)packet)->TimeStamp : ((EnbComponentPositionPacket*)packet)->Simple.TimeStamp;
        Assert.Equal(9 * Hour, time);
        if (opcode == 0x3E) Assert.Equal(10 * Hour - 1000, _client.DriftSum);       // the drift is that of its own time
        EnbPacket.Delete(packet);
    }

    [Theory]
    [InlineData(0x3E)]
    [InlineData(0x41)]
    public void ThePlayersOwnShipHasItsOwnStateAndAsksForTheTimeWithEvery33rdUpdate(short opcode)
    {
        var own = Add(1);
        var other = Add(5);
        Add(6);
        EnbPacketTestFrame Body(int id) => opcode == 0x3E ? Ship(id, 1000) : new EnbPacketTestFrame().Int(id, 6).Float(1, 2, 3);
        Run(opcode, Body(1));
        Run(opcode, Body(5));
        Assert.Equal((4, 8), (Kind(own), Kind(other)));
        for (int i = 0; i < 31; i++) Run(opcode, Body(1));
        for (int i = 0; i < 40; i++) Run(opcode, Body(5));
        Run(opcode == 0x3E ? (short)0x41 : (short)0x3E, opcode == 0x3E ? new EnbPacketTestFrame().Int(1, 6).Float(1, 2, 3) : Ship(1, 1000));     // counted apart
        Assert.Empty(EnbPacketTestClient.Sent);
        Run(opcode, Body(1));
        Assert.Equal((0x44, 4), (EnbPacketTestClient.Sent.Single().Opcode, EnbPacketTestClient.Sent.Single().Body.Length));
        for (int i = 0; i < 32; i++) Run(opcode, Body(1));
        Assert.Single(EnbPacketTestClient.Sent);
        Run(opcode, Body(1));
        Assert.Equal(2, EnbPacketTestClient.Sent.Count);
    }

    [Theory]
    [InlineData(1, 0x3E, 4)]
    [InlineData(5, 0x3E, 8)]
    [InlineData(1, 0x41, 4)]
    [InlineData(5, 0x41, 8)]
    public void AShipOnALineKeepsItAndTheStateBeforeItChanges(uint id, short opcode, int kind)
    {
        var obj = Add(id);
        Add(6);
        EnbPacketTestFrame Body() => opcode == 0x3E ? Ship((int)id, 1000) : new EnbPacketTestFrame().Int((int)id, 6).Float(1, 2, 3);
        // The line takes the null state there was as the one before it.
        var line = EnbLinePositionState.New(new Vector3(0, 0, 0), new Vector3(100, 0, 0), 1f, 1000, obj.PositionState);
        int lineKind = line->Vt->Kind(line);
        obj.PositionState = line;
        Run(opcode, Body());
        Assert.True(line == obj.PositionState);
        Assert.Equal(lineKind, Kind(obj));
        var previous = line->Vt->GetPrevious(line);
        Assert.Equal(kind, previous->Vt->Kind(previous));
        var table = previous->Vt;
        var own = *(EnbShipPositionStateVt*)table;          // a new state could lie at the same place, but not with this table
        previous->Vt = &own.Base;
        Run(opcode, Body());
        Assert.True(previous == line->Vt->GetPrevious(line));
        Assert.True(previous->Vt == &own.Base);
        previous->Vt = table;
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        // Another kind before the line: it goes, and a new one takes its place.
        line->Vt->SetPrevious(line, EnbNullPositionState.New());
        EnbPositionState.Delete(previous);
        Run(opcode, Body());
        previous = line->Vt->GetPrevious(line);
        Assert.Equal(kind, previous->Vt->Kind(previous));
        Run(opcode, Body());
        Assert.Equal(blocks, heap->GetUsedBlocks());        // the other kind's state is gone
    }

    [Fact]
    public void ADriftOfExactly50OnAverageIsLeft()
    {
        Add(5);
        _client.DriftCount = 70;
        _client.DriftSum = 1600;
        Run(0x08, Simple(5, 950));                          // 1600 - 1600 / 32 + 50
        Assert.Equal((71, 1600f, 0L), (_client.DriftCount, _client.DriftSum, _client.ServerTimeOffset));
        Run(0x08, Simple(5, 949));
        Assert.Equal((0, 0f, -50L), (_client.DriftCount, _client.DriftSum, _client.ServerTimeOffset));
    }

    [Theory]
    [InlineData(0x08, 5)]
    [InlineData(0x3E, 5)]
    [InlineData(0x3E, 1)]
    public void ManyUpdatesInOneMomentDoNotPileUp(short opcode, int id)
    {
        // Each keeps the state before it for the time it goes over. Without an end to that one question for the place would ask them all.
        Add((uint)id);
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        for (int i = 0; i < 4000; i++) Run(opcode, opcode == 0x08 ? Simple(id, 1000, i % 7) : Ship(id, 1000, i % 7));
        Assert.InRange((int)(heap->GetUsedBlocks() - blocks), 1, 3500);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ARingOfObjectsIsRefused()
    {
        var first = Add(5, 4);
        var second = Add(6, 4);
        Run(0x41, new EnbPacketTestFrame().Int(5, 6).Float(1, 2, 3));
        foreach (var (opcode, body) in new (short, EnbPacketTestFrame)[]
        {
            (0x41, new EnbPacketTestFrame().Int(6, 5).Float(1, 2, 3)),
            (0x3F, Planet(6, 1000, 5)),
            (0x46, Component(6, 1000, 5)),
            (0x41, new EnbPacketTestFrame().Int(6, 6).Float(1, 2, 3)),
        })
        {
            _lines.Clear();
            Run(opcode, body);
            Assert.Equal(0, Kind(second));
            Assert.Equal([0], _lines);
        }
        Assert.Equal(8, Kind(first));
        Run(0x46, Component(6, 1000, 77));          // somebody else pulls it
        Assert.Equal(0xB, Kind(second));
    }

    [Theory]
    [InlineData((byte)0x04, true)]
    [InlineData((byte)0x23, true)]
    [InlineData((byte)0x3C, false)]
    [InlineData((byte)0x07, false)]
    [InlineData((byte)0x00, false)]
    [InlineData((byte)0x18, false)]
    public void OnlyAComponentTakesAComponentsUpdate(byte type, bool taken)
    {
        var obj = Add(5, type);
        Run(0x46, Component(5, 1000));
        Assert.Equal(taken ? 0xB : 0, Kind(obj));
        Assert.Equal(taken ? Array.Empty<int>() : new[] { 0x24B }, _lines);
    }

    [Fact]
    public void AnAvatarIsMadeOnce()
    {
        var body = new EnbPacketTestFrame().Int(5);
        for (int i = 0; i < 0x14; i++) body.Byte((byte)('a' + i));      // a name that fills its place
        body.Byte(new byte[0x100]);
        // The data's +8 is 0 for a player; that avatar is made with its body, which needs files. An NPC's (not 0) is only kept.
        var made = body.Make<EnbAvatarDescriptionPacket>(0x61);
        *(int*)(made->Avatar.Bytes + 8) = 3;
        Assert.True(made->Base.Vt->ProcessPacket(&made->Base, _client));
        var avatar = _client.Avatars.Find(5)!.Avatar!;
        Assert.Equal((byte)('a' + 0x13), avatar.AvatarData.Bytes[0xD4 + 0x13]);
        Assert.Equal(3, avatar.AvatarData.ReadInt32(8));
        long managed = GC.GetAllocatedBytesForCurrentThread();
        bool done = made->Base.Vt->ProcessPacket(&made->Base, _client);
        Assert.Equal(managed, GC.GetAllocatedBytesForCurrentThread());      // not even its data is made again
        Assert.True(done);
        Assert.Same(avatar, _client.Avatars.Find(5)!.Avatar);
        Assert.Equal((1, 1), (_client.Avatars.Count, avatar.RefCount));
        EnbPacket.Delete(&made->Base);
        _client.Avatars.ReleaseAll();
    }

    [Fact]
    public void RefusedUpdatesMakeNothingOnTheGcHeap()
    {
        Add(5);
        EnbRetailReport.DiagnosticManager = null;
        var packet = Simple(5, 0).Make<EnbSimplePositionPacket>(0x08);
        long managed = 0;
        for (int i = 0; i < 1000; i++)
        {
            if (i == 200) managed = GC.GetAllocatedBytesForCurrentThread();
            if (i % 64 == 0) _client.ServerTimeOffset = 0;
            packet->TimeStamp = 1000 + 3 * Hour + (uint)i;
            packet->Base.Vt->ProcessPacket(&packet->Base, _client);
        }
        Assert.Equal(managed, GC.GetAllocatedBytesForCurrentThread());
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AThousandUpdatesMakeNothingOnTheGcHeapAndLeaveNothing()
    {
        Add(1);
        Add(5, 4);
        Add(6);
        var bodies = new (short Opcode, EnbPacketTestFrame Body)[]
        {
            (0x08, Simple(5, 1000)), (0x3F, Planet(5, 1000)), (0x40, new EnbPacketTestFrame().Int(5).Float(1, 2, 3, 0, 0, 0, 1)), (0x3E, Ship(5, 1000)),
            (0x3E, Ship(5, 1000)), (0x46, Component(5, 1000)), (0x46, Component(5, 1000)), (0x41, new EnbPacketTestFrame().Int(5, 6).Float(1, 2, 3)),
            (0x3E, Ship(1, 1000)), (0x41, new EnbPacketTestFrame().Int(1, 6).Float(1, 2, 3)),
        };
        var frames = stackalloc byte*[bodies.Length];
        for (int i = 0; i < bodies.Length; i++) frames[i] = bodies[i].Body.Frame(bodies[i].Opcode);
        EnbPacketTestClient.CountOnly = true;
        _client.SendRequestTime();      // as every 33rd update of the own ship asks: the first question of a process makes 104 bytes, in the first call of EnbTimerOrigin (0x44 carries the time)
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = 0;
        long managed = 0;
        for (int round = 0; round < 1010; round++)
        {
            if (round == 10)
            {
                blocks = heap->GetUsedBlocks();
                managed = GC.GetAllocatedBytesForCurrentThread();
            }
            for (int i = 0; i < bodies.Length; i++)
            {
                var packet = EnbPacketFactory.FromFrame(frames[i]);
                packet->Vt->ProcessPacket(packet, _client);
                EnbPacket.Delete(packet);
            }
            _client.FindClientObjectByObjectId(1)!.GetPosition();
            _client.FrameTime += 6000;
            for (int i = 0; i < bodies.Length; i++) if (bodies[i].Opcode is 0x08 or 0x3F or 0x46) *(uint*)(frames[i] + 8) = _client.FrameTime; else if (bodies[i].Opcode == 0x3E) *(uint*)(frames[i] + 10) = _client.FrameTime;
        }
        Assert.Equal(managed, GC.GetAllocatedBytesForCurrentThread());
        Assert.InRange((int)(heap->GetUsedBlocks() - blocks), -10, 10);
        for (int i = 0; i < bodies.Length; i++) EnbRetailHeap.FreeMemory(frames[i]);
    }
}
