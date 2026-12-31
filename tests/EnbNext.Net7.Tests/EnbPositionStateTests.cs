using System.Numerics;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The position states of postate.cpp (00714870..00719640). The expected numbers are worked out from the raw's formulas.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbPositionStateTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly List<int> _lines = [];

    public EnbPositionStateTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
    }

    private static EnbAdvancedPositionalData Ship(uint time = 1000, float x = 0f, float speed = 0.05f, int offset = 0, uint sequence = 0)
        => new() { Time = time, Position = new(x, 0f, 0f), Orientation = Quaternion.Identity, Speed = speed, SpeedTarget = speed, TimeOffset = offset, Sequence = sequence };

    private static Vector3 Position(EnbPositionState* s, uint time)
    {
        Vector3 v;
        s->Vt->GetPosition(s, &v, time);
        return v;
    }

    private static Vector3 Peek(EnbPositionState* s, uint time)
    {
        Vector3 v;
        s->Vt->PeekPosition(s, &v, time);
        return v;
    }

    private static Vector3 Velocity(EnbPositionState* s, uint time)
    {
        Vector3 v;
        s->Vt->GetVelocity(s, &v, time);
        return v;
    }

    private static Vector3 TurnRate(EnbPositionState* s, uint time)
    {
        Vector3 v;
        s->Vt->GetTurnRate(s, &v, time);
        return v;
    }

    private static EnbMatrix3D Transform(EnbPositionState* s, uint time)
    {
        EnbMatrix3D m;
        s->Vt->GetTransform(s, &m, time);
        return m;
    }

    private static int Kind(EnbPositionState* s) => s->Vt->Kind(s);
    private static EnbSpatialState* Node(EnbPositionState* s) => ((EnbOwnedPositionState*)s)->State;
    private static int Offset(EnbPositionState* s, uint time) => ((EnbShipPositionStateVt*)s->Vt)->GetTimeOffset((EnbShipPositionState*)s, time);

    private static void Near(Vector3 expected, Vector3 actual, float within = 1e-4f)
        => Assert.True(Vector3.Distance(expected, actual) <= within, $"{expected} and {actual}");

    // What a node is, by its vtable.
    private static string Class(EnbSpatialState* node)
    {
        EnbSpatialState* K() { var d = Ship(); return EnbKeyframedSpatialState.New(&d); }
        EnbSpatialState* keyed = K(), straight = EnbSpatialTransition.New(K(), K(), 1000, 1001),
            held = EnbFixedSpatialTransition.New(K(), K(), 1000, 1001), curve = EnbCubicSpatialTransition.New(K(), K(), 1000, 1001);
        string name = node->Vt == keyed->Vt ? "keyed" : node->Vt == straight->Vt ? "straight" : node->Vt == held->Vt ? "held" : node->Vt == curve->Vt ? "curve" : "?";
        EnbSpatialState.Delete(keyed);
        EnbSpatialState.Delete(straight);
        EnbSpatialState.Delete(held);
        EnbSpatialState.Delete(curve);
        return name;
    }

    // Class and times of a transition; all three classes tell their times the same way here.
    private static (string, uint, uint) Transition(EnbPositionState* s)
    {
        var node = Node(s);
        string name = Class(node);
        if (name == "curve") return (name, ((EnbCubicSpatialTransition*)node)->StartTime, ((EnbCubicSpatialTransition*)node)->EndTime);
        return name == "keyed" ? (name, 0, 0) : (name, ((EnbSpatialTransition*)node)->StartTime, ((EnbSpatialTransition*)node)->EndTime);
    }

    [Fact]
    public void AFixedStateStandsWhereItsUpdateSays()
    {
        var data = new EnbConstantPositionalData { Position = new(1f, 2f, 3f), Orientation = new(0f, 0f, MathF.Sqrt(0.5f), MathF.Sqrt(0.5f)) };
        var s = EnbFixedPositionState.New(&data);
        Assert.Equal((1, new Vector3(1f, 2f, 3f), Vector3.Zero, Vector3.Zero), (Kind(s), Position(s, 9), Velocity(s, 9), TurnRate(s, 9)));
        var m = Transform(s, 9);
        Near(new(0f, 1f, 0f), new(m.M11, m.M21, m.M31));
        Assert.Equal((1f, 2f, 3f), (m.M14, m.M24, m.M34));
        Assert.Equal(new Vector3(1f, 2f, 3f), Peek(s, 9));
        Assert.False(s->Vt->KeepsPrevious(s));
        data = new EnbConstantPositionalData { Position = new(4f, 5f, 6f), Orientation = Quaternion.Identity };
        EnbFixedPositionState.Update(s, &data);
        Assert.Equal((new Vector3(4f, 5f, 6f), EnbSpatialKey.Place(Quaternion.Identity, new(4f, 5f, 6f))), (Position(s, 9), Transform(s, 9)));
        EnbPositionState.Delete(s);
    }

    [Fact]
    public void ASimpleUpdateGoesOverInTwoSeconds()
    {
        var data = new EnbSimplePositionalData { Time = 1000, Orientation = Quaternion.Identity };
        var s = EnbSimplePositionState.New(&data);
        Assert.Equal((3, Vector3.Zero), (Kind(s), Position(s, 1000)));
        data.Time = 2000;
        data.Position = new(8f, 0f, 0f);
        data.Velocity = new(0f, 0.01f, 0f);
        EnbSimplePositionState.Update(s, &data);
        Assert.Equal(("straight", 2000u, 4000u), Transition(s));
        // A quarter of the way: a quarter of 8, and a quarter of 0.01 * 500.
        Near(new(2f, 1.25f, 0f), Position(s, 2500));
        Near(new(0f, 0.0025f, 0f), Velocity(s, 2500), 1e-7f);
        Assert.Equal(2f, Transform(s, 2500).M14, 5);
        // Peeking at a time behind the end leaves the transition there; asking takes its end.
        var node = Node(s);
        Near(new(8f, 30f, 0f), Peek(s, 5000));
        EnbMatrix3D m;
        s->Vt->PeekTransform(s, &m, 5000);
        Assert.Equal(30f, m.M24, 4);
        Assert.True(Node(s) == node);
        Near(new(8f, 20f, 0f), Position(s, 4000));
        Assert.True(Node(s) != node);
        EnbPositionState.Delete(s);
        Assert.Empty(_lines);
    }

    [Fact]
    public void APlanetsUpdateIsAtOnceAndAComponentsInAQuarterSecond()
    {
        var client = new EnbClientBase();
        var planet = new EnbPlanetPositionalData { Time = 1000, Position = new(1f, 2f, 3f) };
        var s = EnbPlanetPositionState.New(&planet, client.Address);
        Assert.Equal((5, new Vector3(1f, 2f, 3f)), (Kind(s), Position(s, 1000)));
        planet.Position = new(7f, 8f, 9f);
        EnbPlanetPositionState.Update(s, &planet);
        Assert.Equal(new Vector3(7f, 8f, 9f), Position(s, 1000));
        EnbPositionState.Delete(s);

        var part = new EnbComponentPositionalData { Time = 1000, Orientation = Quaternion.Identity, PulledToObjectId = 5, Word50 = 6 };
        s = EnbComponentPositionState.New(&part, client.Address);
        Assert.Equal((0xB, 5u, 6u), (Kind(s), ((EnbComponentPositionState*)s)->PulledToObjectId, ((EnbComponentPositionState*)s)->Word50));
        part.Time = 2000;
        part.Position = new(4f, 0f, 0f);
        part.PulledToObjectId = 0;
        part.Word50 = 9;
        EnbComponentPositionState.Update(s, &part, client.Address);
        Assert.Equal((("straight", 2000u, 2250u), 0u, 9u), (Transition(s), ((EnbComponentPositionState*)s)->PulledToObjectId, ((EnbComponentPositionState*)s)->Word50));
        EnbPositionState.Delete(s);
        client.Destroy();
    }

    [Fact]
    public void AShipIsShownBehindTheTime()
    {
        var data = Ship(offset: 300);
        var s = EnbShipPositionState.New(1000, &data);
        Assert.Equal(8, Kind(s));
        // Two ms for each ms: 300 after 600.
        Assert.Equal((0, 0, 75, 299, 300, 300), (Offset(s, 5), Offset(s, 1000), Offset(s, 1150), Offset(s, 1599), Offset(s, 1600), Offset(s, 9000)));
        // 0.05 a ms: 150 gone less 75, and 1000 gone less 300.
        Near(new(3.75f, 0f, 0f), Position(s, 1150));
        Near(new(35f, 0f, 0f), Position(s, 2000));
        Near(new(35f, 0f, 0f), Peek(s, 2000));
        Assert.Equal(35f, Transform(s, 2000).M14, 4);
        EnbMatrix3D m;
        s->Vt->PeekTransform(s, &m, 2000);
        Assert.Equal(35f, m.M14, 4);
        Near(new(0.05f, 0f, 0f), Velocity(s, 2000), 1e-6f);
        EnbPositionState.Delete(s);

        // An offset below 0 ends before it starts: there at once.
        data = Ship(offset: -100);
        s = EnbShipPositionState.New(1000, &data);
        Assert.Equal((0, -100, 800u), (Offset(s, 1000), Offset(s, 1001), ((EnbShipPositionState*)s)->OffsetEnd));
        EnbPositionState.Delete(s);
        // The times are compared without a sign: an end behind the wrap is before everything.
        data = Ship(offset: 300);
        s = EnbShipPositionState.New(0xFFFFFF00, &data);
        Assert.Equal((0, 300, 0), (Offset(s, 0xFFFFFF00), Offset(s, 0xFFFFFF80), Offset(s, 10)));
        EnbPositionState.Delete(s);
        // The greatest offset: the span 0xFFFFFFFE is divided by as -2. 3 / -2 * 0x7FFFFFFF is -3221225472 at 24 bits, and its low 32 bits count.
        data = Ship(offset: int.MaxValue);
        s = EnbShipPositionState.New(0, &data);
        Assert.Equal((0, 0x40000000), (Offset(s, 0), Offset(s, 3)));
        EnbPositionState.Delete(s);
    }

    [Fact]
    public void AnotherOffsetIsReachedFromTheOneThereIs()
    {
        var data = Ship(offset: 300);
        var s = EnbShipPositionState.New(1000, &data);
        var ship = (EnbShipPositionState*)s;
        // The same offset: nothing moves.
        EnbShipPositionState.Update(s, 1300, &data);
        Assert.Equal((1000u, 0, 1600u, 300), (ship->OffsetStart, ship->OffsetFrom, ship->OffsetEnd, ship->OffsetTo));
        // Half way it is 150; to 100 it takes 2 * 50 ms.
        data.TimeOffset = 100;
        EnbShipPositionState.Update(s, 1300, &data);
        Assert.Equal((1300u, 150, 1400u, 100), (ship->OffsetStart, ship->OffsetFrom, ship->OffsetEnd, ship->OffsetTo));
        // 0.5 * -50, and 0.33 * -50 = -16.5 cut off to -16.
        Assert.Equal((125, 134), (Offset(s, 1350), Offset(s, 1333)));
        EnbPositionState.Delete(s);
    }

    [Fact]
    public void AShipOnAnotherObjectLosesItsOffset()
    {
        var client = new EnbClientBase { FrameTime = 5000 };
        var data = Ship(offset: 300);
        var s = EnbShipPositionState.New(1000, &data);
        var ship = (EnbShipPositionState*)s;
        var parent = new EnbParentRelativeData { ParentObjectId = 7 };
        EnbShipPositionState.HangOn(s, client, &parent);
        Assert.Equal(("straight", 5000u, 10000u), Transition(s));
        // As many ms as it is, not twice.
        Assert.Equal((5000u, 300, 5300u, 0), (ship->OffsetStart, ship->OffsetFrom, ship->OffsetEnd, ship->OffsetTo));
        Assert.Equal(150, Offset(s, 5150));
        EnbPositionState.Delete(s);

        s = EnbShipPositionState.New(client, &parent);
        Assert.Equal((8, 0, false), (Kind(s), Offset(s, 5000), ((EnbShipPositionState*)s)->IsLocalPlayer));
        Assert.Equal(Vector3.Zero, Position(s, 5000));
        EnbPositionState.Delete(s);
        s = EnbLocalPlayerPositionState.New(client, &parent);
        Assert.Equal((4, 0, true), (Kind(s), Offset(s, 5000), ((EnbShipPositionState*)s)->IsLocalPlayer));
        Assert.True(((EnbLocalPlayerPositionState*)s)->Newest == null);
        EnbPositionState.Delete(s);
        client.Destroy();
    }

    // Another's ship that is 400 behind the time, at x 0 with a speed, gets an update for 3000; what it has then.
    private static (string, uint, uint) After(EnbAdvancedPositionalData next, float speed = 0.05f, uint time = 3400, bool local = false)
    {
        var data = Ship(speed: speed, offset: 400);
        var s = EnbShipPositionState.New(1000, &data);
        ((EnbShipPositionState*)s)->IsLocalPlayer = local;
        next.TimeOffset = 400;
        EnbShipPositionState.Update(s, time, &next);
        var result = Transition(s);
        EnbPositionState.Delete(s);
        return result;
    }

    [Fact]
    public void AnUpdateOfAShipIsBlendedByItsKind()
    {
        // At 3400 the ship is shown as at 3000, at 100. As many ms as it is behind; a curve from 1000 apart on.
        Assert.Equal(("curve", 3000u, 3400u), After(Ship(3000, 1500f)));
        Assert.Equal(("straight", 3000u, 3400u), After(Ship(3000, 900f)));
        // The player's own needs 150 only.
        Assert.Equal(("curve", 3000u, 3400u), After(Ship(3000, 300f), local: true));
        Assert.Equal(("straight", 3000u, 3400u), After(Ship(3000, 200f), local: true));
        // With a drift no curve; one that stops or turns back is held at both ends.
        var drifting = Ship(3000, 1500f);
        drifting.Drift = new(0f, 0.01f, 0f);
        Assert.Equal("straight", After(drifting).Item1);
        Assert.Equal("held", After(Ship(3000, 1500f, speed: 0f)).Item1);
        Assert.Equal("held", After(Ship(3000, 1500f, speed: -0.05f)).Item1);
        Assert.Equal("held", After(Ship(3000, 1500f), speed: 0f).Item1);
        // Backwards against a start too slow to count as forwards: no curve, but a straight mix.
        Assert.Equal("straight", After(Ship(3000, 1500f, speed: -0.05f), speed: 5e-7f).Item1);
        // Neither moves: a curve all the same.
        Assert.Equal("curve", After(Ship(3000, 1500f, speed: 0f), speed: 0f).Item1);
        // Farther than 2500: at once.
        Assert.Equal("keyed", After(Ship(3000, 2700f)).Item1);
        Assert.Equal("curve", After(Ship(3000, 2500f)).Item1);
        // One for a time that is not shown yet: held at both ends, because the new state does not go back to before its update.
        Assert.Equal(("held", 2600u, 3000u), After(Ship(3000, 900f), time: 3000));
        // An update for later than now starts at its own time, less the offset.
        Assert.Equal(("curve", 3100u, 3500u), After(Ship(3500, 1500f)));
        Assert.Equal(("held", 3100u, 3500u), After(Ship(3500, 900f)));
        Assert.Equal(("straight", 4600u, 5000u), After(Ship(3000, 900f), time: 5000));
    }

    [Fact]
    public void AShipThatIsNotBehindTakesItsUpdateAtOnce()
    {
        var data = Ship();
        var s = EnbShipPositionState.New(1000, &data);
        data = Ship(3000, 500f, speed: 0f);
        EnbShipPositionState.Update(s, 3000, &data);
        Assert.Equal("keyed", Transition(s).Item1);
        Assert.Equal(new Vector3(500f, 0f, 0f), Position(s, 3000));
        EnbPositionState.Delete(s);
    }

    [Fact]
    public void ThePlayersShipKeepsToItsOwnControls()
    {
        // It lies at 0; an update of the same state 3 off, sequence 5 as it has.
        (bool Taken, uint Sequence, (string, uint, uint)) After(float x, uint sequence, bool own, float speed = 0f, float next = 0f, float target = 0f, uint time = 2100)
        {
            var data = Ship(speed: speed, sequence: 5);
            var s = EnbLocalPlayerPositionState.New(1000, &data);
            var self = (EnbLocalPlayerPositionState*)s;
            self->HasOwnControls = own;
            var before = Node(s);
            data = Ship(2000, x, next, offset: 700, sequence: sequence);
            if (target != 0f) data.SpeedTarget = target;
            EnbLocalPlayerPositionState.Update(s, &data, time);
            Assert.Equal(0, Offset(s, 2100));
            var result = (Node(s) != before, self->Sequence, Transition(s));
            if (result.Item1) Assert.False(self->HasOwnControls);
            // At once: the new node can have the old one's address.
            if (x > 2500f) result.Item1 = Position(s, 2100).X == x;
            EnbPositionState.Delete(s);
            return result;
        }

        Assert.Equal((false, 5u, ("keyed", 0u, 0u)), After(3f, 5, own: true));
        Assert.Equal((false, 5u, ("keyed", 0u, 0u)), After(100f, 4, own: true));
        Assert.Equal((true, 6u, ("straight", 2100u, 2600u)), After(3f, 6, own: true));
        Assert.Equal((true, 5u, ("straight", 2100u, 2600u)), After(3f, 5, own: false));
        Assert.Equal((true, 4u, ("straight", 2100u, 2600u)), After(3f, 4, own: false));
        // An update for later than now starts at its own time.
        Assert.Equal((true, 6u, ("straight", 2000u, 2500u)), After(3f, 6, own: true, time: 1900));
        // The root of 10 is 3.16.
        Assert.Equal((true, 5u, ("straight", 2100u, 2600u)), After(3.2f, 5, own: true));
        // One that moves gets 2 s, also when it only wants to; from rest it is held at both ends.
        Assert.Equal((true, 5u, ("held", 2100u, 4100u)), After(3f, 5, own: true, next: 0.05f));
        Assert.Equal((true, 5u, ("straight", 2100u, 4100u)), After(3f, 5, own: true, speed: 0.05f, next: 0.05f));
        Assert.Equal(4100u, After(3f, 5, own: true, target: 0.05f).Item3.Item3);
        // Far away: at once, whatever it knows.
        Assert.Equal((true, 1u, ("keyed", 0u, 0u)), After(2501f, 1, own: true));
    }

    [Fact]
    public void ANewStateOfThePlayersShipNamesItsNewestMovement()
    {
        var data = Ship(sequence: 5);
        var s = EnbLocalPlayerPositionState.New(1000, &data);
        var self = (EnbLocalPlayerPositionState*)s;
        Assert.Equal((4, 5u, true), (Kind(s), self->Sequence, self->Ship.IsLocalPlayer));
        Assert.True(self->Newest == Node(s));
        data = Ship(2000, 60f, sequence: 6);
        EnbLocalPlayerPositionState.Update(s, &data, 2000);
        Assert.True(self->Newest == ((EnbSpatialTransition*)Node(s))->End);
        // Over: the newest is the node itself.
        Position(s, 5000);
        Assert.True(self->Newest == Node(s));
        // At once, out of a transition (else the new node can have the address of the old one).
        data = Ship(5900, 300f, sequence: 7);
        EnbLocalPlayerPositionState.Update(s, &data, 5900);
        Assert.True(self->Newest != Node(s));
        data = Ship(6000, 9000f, sequence: 7);
        EnbLocalPlayerPositionState.Update(s, &data, 6000);
        Assert.True(self->Newest == Node(s));
        EnbPositionState.Delete(s);
    }

    private static EnbShipAuxData* AuxData(float turn = 2f, float tilt = 4f, float maximum = 50f, float minimum = -20f, float acceleration = 30f)
    {
        var tree = (EnbShipAuxData*)EnbAuxDataTrees.CreateByType(0, 1);
        void Set(EnbAuxDataValue<float>* v, float value)
        {
            v->Value = value;
            v->Property.State = float.IsNaN(value) ? 0u : 1u;
        }
        Set(&tree->MaxTurnRate, turn);
        Set(&tree->MaxTiltRate, tilt);
        Set(&tree->MaxSpeed, maximum);
        Set(&tree->MinSpeed, minimum);
        Set(&tree->Acceleration, acceleration);
        return tree;
    }

    private static EnbShipKey* Key(EnbSpatialState* keyed) => (EnbShipKey*)((EnbKeyframedSpatialState*)keyed)->Current;

    [Fact]
    public void ThePlayersControlsHoldFromHalfWayToTheServer()
    {
        var client = new EnbClientBase { RoundTripTime = 401 };
        var tree = AuxData();
        var data = Ship(sequence: 5);
        var s = EnbLocalPlayerPositionState.New(1000, &data);
        var self = (EnbLocalPlayerPositionState*)s;
        var first = self->Newest;
        float yaw = 0.5f, pitch = -0.25f;
        int direction = 1;
        EnbLocalPlayerPositionState.Steer(s, client, &tree->Object, 2000, &yaw, &pitch, &direction, false);
        Assert.Equal(("held", 2000u, 2401u), Transition(s));
        Assert.True(((EnbSpatialTransition*)Node(s))->Start == first && ((EnbSpatialTransition*)Node(s))->End == self->Newest && self->Newest != first);
        // The copy went on to 2000 + 401 / 2 = 2200, a step; the first one was not touched.
        var key = Key(self->Newest);
        Assert.Equal(2200u, key->Base.Time);
        // Rates per step of 100: -(2 * 0.5) * 0.001, -(4 * -0.25) * 0.001, 50 * 0.001 and 30 * 1e-6 per ms and step.
        Assert.Equal(-0.1f, key->YawRate, 6);
        Assert.Equal(0.1f, key->PitchRate, 6);
        Assert.Equal(0f, Key(first)->YawRate);
        Assert.Equal((8u, true), (self->Sequence, self->HasOwnControls));
        // 50 a second is what it flies already; -1 is its least speed.
        direction = -1;
        EnbLocalPlayerPositionState.Steer(s, client, &tree->Object, 2100, null, null, &direction, false);
        Assert.Equal(-2f, Key(self->Newest)->SpeedTarget, 5);
        Assert.Equal(-0.3f, Key(self->Newest)->Acceleration, 5);
        Assert.Equal(9u, self->Sequence);
        direction = 1;
        EnbLocalPlayerPositionState.Steer(s, client, &tree->Object, 2200, null, null, &direction, true);
        Assert.Equal(1000f, Key(self->Newest)->SpeedTarget, 2);
        direction = 0;
        EnbLocalPlayerPositionState.Steer(s, client, &tree->Object, 2300, null, null, &direction, false);
        Assert.Equal(0f, Key(self->Newest)->SpeedTarget);
        Assert.Empty(_lines);
        // Another number is reported and stops it.
        direction = 2;
        EnbLocalPlayerPositionState.Steer(s, client, &tree->Object, 2400, null, null, &direction, false);
        Assert.Equal([0x3D1], _lines);
        Assert.Equal(12u, self->Sequence);
        EnbPositionState.Delete(s);
        EnbAuxDataTrees.Delete(&tree->Object);
        client.Destroy();
    }

    [Fact]
    public void ControlsWithoutTheShipsNumbersDoNothing()
    {
        var client = new EnbClientBase { RoundTripTime = 400 };
        var tree = AuxData(turn: float.NaN, acceleration: float.NaN);
        var data = Ship(sequence: 5);
        var s = EnbLocalPlayerPositionState.New(1000, &data);
        var self = (EnbLocalPlayerPositionState*)s;
        var node = Node(s);
        float yaw = 1f;
        int direction = 1;
        // No valid turn rate, and a speed without an acceleration does not count.
        EnbLocalPlayerPositionState.Steer(s, client, &tree->Object, 2000, &yaw, null, &direction, false);
        EnbLocalPlayerPositionState.Steer(s, client, null, 2000, &yaw, &yaw, &direction, false);
        Assert.True(Node(s) == node);
        Assert.Equal((5u, false), (self->Sequence, self->HasOwnControls));

        // On another object there is no newest movement: the node itself gets them.
        var parent = new EnbParentRelativeData { ParentObjectId = 7 };
        client.FrameTime = 2000;
        EnbLocalPlayerPositionState.HangOn(s, &parent, client);
        Assert.True(self->Newest == null);
        var hanging = Node(s);
        EnbLocalPlayerPositionState.Steer(s, client, &tree->Object, 2050, null, &yaw, null, false);
        Assert.True(Node(s) == hanging && self->Newest == null);
        Assert.Equal(-0.4f, Key(node)->PitchRate, 6);
        Assert.Equal((6u, true), (self->Sequence, self->HasOwnControls));
        EnbLocalPlayerPositionState.LetGo(s, client, &tree->Object, 2060, true, false);
        Assert.Equal((7u, true), (self->Sequence, Node(s) == hanging));
        EnbPositionState.Delete(s);
        EnbAuxDataTrees.Delete(&tree->Object);
        client.Destroy();
        Assert.Empty(_lines);
    }

    [Fact]
    public void LettingGoEndsTheTurnAndLevelsTheShip()
    {
        var client = new EnbClientBase { RoundTripTime = 200 };
        var tree = AuxData();
        tree->AutoLevel.Value = 1;
        tree->AutoLevel.Property.State = 1;
        var data = Ship(sequence: 5);
        data.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.3f);
        data.YawRate = 0.001f;
        data.YawTarget = 100f;
        var s = EnbLocalPlayerPositionState.New(1000, &data);
        var self = (EnbLocalPlayerPositionState*)s;
        EnbLocalPlayerPositionState.LetGo(s, client, &tree->Object, 2000, true, false);
        Assert.Equal((0f, 0f, 6u), (Key(self->Newest)->YawRate, Key(self->Newest)->PitchRate, self->Sequence));
        EnbLocalPlayerPositionState.LetGo(s, client, &tree->Object, 2100, true, true);
        // 4 * 0.001 per ms, against the pitch of 0.3 there is.
        Assert.Equal(-0.4f, Key(self->Newest)->PitchRate, 6);
        Assert.Equal((0f, 8u, 2100u), (Key(self->Newest)->PitchTarget, self->Sequence, Transition(s).Item2));
        // Without AutoLevel: a rate of 0.
        tree->AutoLevel.Value = 0;
        EnbLocalPlayerPositionState.LetGo(s, client, &tree->Object, 2200, false, true);
        Assert.Equal((0f, 9u), (Key(self->Newest)->PitchRate, self->Sequence));
        EnbPositionState.Delete(s);
        EnbAuxDataTrees.Delete(&tree->Object);
        client.Destroy();
        Assert.Empty(_lines);
    }

    [Fact]
    public void ALineGoesOnBehindItsEnd()
    {
        var before = EnbNullPositionState.New();
        var s = EnbLinePositionState.New(new(1f, 0f, 0f), new(4f, 4f, 0f), 2f, 100, before);
        Assert.Equal((0xC, true), (Kind(s), s->Vt->KeepsPrevious(s)));
        Assert.True(s->Vt->GetPrevious(s) == before);
        Near(new(1.2f, 1.6f, 0f), Velocity(s, 0), 1e-5f);
        Near(new(13f, 16f, 0f), Position(s, 110));
        // It looks at the end: along the way before it, back behind it.
        var m = Transform(s, 101);
        Near(new(0.6f, 0.8f, 0f), new(m.M11, m.M21, m.M31), 1e-5f);
        m = Transform(s, 110);
        Near(new(-0.6f, -0.8f, 0f), new(m.M11, m.M21, m.M31), 1e-5f);
        Assert.Equal(13f, m.M14, 4);
        // The time has no sign: 1 ms before the start is 2^32 - 1 after it.
        Near(new(4294967296f * 1.2f, 4294967296f * 1.6f, 0f), Position(s, 99), 2000f);
        s->Vt->SetPrevious(s, null);
        Assert.True(s->Vt->GetPrevious(s) == null);
        EnbPositionState.Delete(s);
        // The state from before was not its own.
        Assert.Equal(0, Kind(before));
        EnbPositionState.Delete(before);
        // No way: it stands.
        s = EnbLinePositionState.New(new(1f, 0f, 0f), new(1f, 0f, 0f), 2f, 100, null);
        Assert.Equal(new Vector3(1f, 0f, 0f), Position(s, 500));
        EnbPositionState.Delete(s);
    }

    [Fact]
    public void ASplineCarriesAShip()
    {
        var self = EnbSplinePositionState.New(1000, 5000, Vector3.UnitZ, Vector3.UnitZ, null);
        var s = &self->Base;
        // A later key first: they are put in the order of their times.
        Assert.Equal(0, self->Spline->AddKey(new(10f, 0f, 0f), 1f));
        Assert.Equal(0, self->Spline->AddKey(new(0f, 0f, 0f), 0f));
        Assert.Equal((0xD, true, 1f / 4000f), (Kind(s), s->Vt->KeepsPrevious(s), self->PerMs));
        // Tangents of 0: 10 * (3 t^2 - 2 t^3) and 10 * (6 t - 6 t^2) at a quarter.
        Near(new(1.5625f, 0f, 0f), Position(s, 2000));
        Near(new(11.25f, 0f, 0f), Velocity(s, 2000));
        Assert.False(self->Spline->TangentsDirty);
        // Tangents that are the way: evenly.
        self->Spline->SetTangents(0, default, new(10f, 0f, 0f));
        self->Spline->SetTangents(1, new(10f, 0f, 0f), default);
        Near(new(2.5f, 0f, 0f), Position(s, 2000));
        Near(new(10f, 0f, 0f), Velocity(s, 2000));
        Assert.Equal(new Vector3(10f, 0f, 0f), Position(s, 9000));
        var m = Transform(s, 2000);
        Near(new(1f, 0f, 0f), new(m.M11, m.M21, m.M31));
        Near(new(0f, 1f, 0f), new(m.M12, m.M22, m.M32));
        Near(new(0f, 0f, 1f), new(m.M13, m.M23, m.M33));
        Assert.Equal(2.5f, m.M14, 5);
        Assert.Equal((Vector3.Zero, Position(s, 2000)), (TurnRate(s, 2000), Peek(s, 2000)));
        EnbPositionState.Delete(s);
        // Along y with the up along z: the side is up x way.
        self = EnbSplinePositionState.New(1000, 5000, Vector3.UnitZ, Vector3.UnitZ, null);
        self->Spline->AddKey(default, 0f);
        self->Spline->AddKey(new(0f, 10f, 0f), 1f);
        m = Transform(&self->Base, 2000);
        Near(new(0f, 1f, 0f), new(m.M11, m.M21, m.M31));
        Near(new(-1f, 0f, 0f), new(m.M12, m.M22, m.M32));
        Near(new(0f, 0f, 1f), new(m.M13, m.M23, m.M33));
        EnbPositionState.Delete(&self->Base);
        // The up goes from the first to the last, and stays there behind the end.
        self = EnbSplinePositionState.New(1000, 1000, Vector3.UnitZ, Vector3.UnitY, null);
        Assert.Equal(1f, self->PerMs);
        self->Spline->AddKey(default, 0f);
        self->Spline->AddKey(new(10f, 0f, 0f), 1f);
        self->Spline->SetTangents(0, default, new(10f, 0f, 0f));
        self->Spline->SetTangents(1, new(10f, 0f, 0f), default);
        m = Transform(&self->Base, 1500);
        Near(new(0f, 1f, 0f), new(m.M13, m.M23, m.M33));
        Near(new(0f, 0f, -1f), new(m.M12, m.M22, m.M32));
        EnbPositionState.Delete(&self->Base);
    }

    [Fact]
    public void AHistoryHasTheRatesOfItsLastTwoTransforms()
    {
        var m = EnbMatrix3D.Identity;
        m.M14 = 1f;
        var self = EnbHistoryPositionState.New(1000, m, null);
        var s = &self->Base;
        Assert.Equal((0xE, true, Vector3.Zero, Vector3.Zero), (Kind(s), s->Vt->KeepsPrevious(s), Velocity(s, 5), TurnRate(s, 5)));
        // A yaw of 0.5 and 8 to the side in 40 ms.
        var next = new EnbMatrix3D { M11 = MathF.Cos(0.5f), M12 = -MathF.Sin(0.5f), M21 = MathF.Sin(0.5f), M22 = MathF.Cos(0.5f), M33 = 1f, M14 = 1f, M24 = 8f, M34 = -4f };
        self->Update(1040, next);
        Assert.Equal((new Vector3(1f, 8f, -4f), next, 1000u), (Position(s, 5), Transform(s, 5), self->TimeBefore));
        Near(new(0f, 0.2f, -0.1f), Velocity(s, 5), 1e-6f);
        Near(new(0f, 0f, 0.0125f), TurnRate(s, 5), 1e-7f);
        // A roll (m32, m22) and a pitch (m13, m33) from there; no time between: the differences themselves.
        var last = next;
        last.M32 = MathF.Cos(0.5f);
        last.M13 = 1f;
        self->Update(1040, last);
        Near(new(MathF.PI / 4f, MathF.PI / 4f, 0f), TurnRate(s, 5), 1e-6f);
        Assert.Equal(Vector3.Zero, Velocity(s, 5));
        EnbPositionState.Delete(s);
    }

    // How many blocks of the retail heap a round leaves. Other tests use the heap at the same time, so the middle one of many rounds counts.
    private static long BlocksLeft(Action round)
    {
        round();
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        long[] left = new long[41];
        for (int i = 0; i < left.Length; i++)
        {
            long before = heap->GetUsedBlocks();
            round();
            left[i] = heap->GetUsedBlocks() - before;
        }
        Array.Sort(left);
        return left[left.Length / 2];
    }

    // Two of every kind made, updated, asked and deleted.
    private static void Everything(EnbClientBase client, EnbShipAuxData* tree)
    {
        float yaw = 0.5f;
        var still = new EnbConstantPositionalData { Orientation = Quaternion.Identity };
        var simple = new EnbSimplePositionalData { Time = 1000, Orientation = Quaternion.Identity };
        var planet = new EnbPlanetPositionalData { Time = 1000 };
        var part = new EnbComponentPositionalData { Time = 1000, Orientation = Quaternion.Identity };
        var parent = new EnbParentRelativeData { ParentObjectId = 7 };
        var ship = Ship(offset: 300);
        EnbPositionState** all = stackalloc EnbPositionState*[9];
        all[0] = EnbFixedPositionState.New(&still);
        all[1] = EnbSimplePositionState.New(&simple);
        all[2] = EnbPlanetPositionState.New(&planet, client.Address);
        all[3] = EnbComponentPositionState.New(&part, client.Address);
        all[4] = EnbShipPositionState.New(1000, &ship);
        all[5] = EnbLocalPlayerPositionState.New(1000, &ship);
        all[6] = EnbLinePositionState.New(default, Vector3.UnitX, 1f, 1000, null);
        var spline = EnbSplinePositionState.New(1000, 4000, Vector3.UnitZ, Vector3.UnitZ, null);
        spline->Spline->AddKey(default, 0f);
        spline->Spline->AddKey(Vector3.UnitX, 1f);
        all[7] = &spline->Base;
        all[8] = &EnbHistoryPositionState.New(1000, EnbMatrix3D.Identity, null)->Base;
        for (uint i = 1; i < 12; i++)
        {
            uint now = 1000 + i * 200;
            client.FrameTime = now;
            simple.Time = planet.Time = part.Time = ship.Time = now;
            ship.Position = new(i * 400f, 0f, 0f);
            ship.TimeOffset = 300 + (int)i;
            ship.Sequence = i * 3;
            EnbFixedPositionState.Update(all[0], &still);
            EnbSimplePositionState.Update(all[1], &simple);
            EnbPlanetPositionState.Update(all[2], &planet);
            EnbComponentPositionState.Update(all[3], &part, client.Address);
            if (i == 6)
            {
                EnbShipPositionState.HangOn(all[4], client, &parent);
                EnbLocalPlayerPositionState.HangOn(all[5], &parent, client);
            }
            else
            {
                EnbShipPositionState.Update(all[4], now, &ship);
                EnbLocalPlayerPositionState.Update(all[5], &ship, now);
                EnbLocalPlayerPositionState.Steer(all[5], client, &tree->Object, now, &yaw, null, null, false);
                EnbLocalPlayerPositionState.LetGo(all[5], client, &tree->Object, now, true, true);
            }
            ((EnbHistoryPositionState*)all[8])->Update(now, EnbMatrix3D.Identity);
            for (uint t = now; t < now + 200; t += 16)
                for (int k = 0; k < 9; k++)
                {
                    Transform(all[k], t);
                    Position(all[k], t);
                    Velocity(all[k], t);
                    TurnRate(all[k], t);
                    Peek(all[k], t);
                }
        }
        for (int k = 0; k < 9; k++) EnbPositionState.Delete(all[k]);
    }

    [Fact]
    public void NoStateLeavesABlock()
    {
        var client = new EnbClientBase { RoundTripTime = 100 };
        var tree = AuxData();
        Assert.Equal(0, BlocksLeft(() => Everything(client, tree)));
        EnbAuxDataTrees.Delete(&tree->Object);
        client.Destroy();
        Assert.Empty(_lines);
    }

    [Fact]
    public void UpdatesAndFramesMakeNoGarbage()
    {
        var client = new EnbClientBase { RoundTripTime = 100 };
        var tree = AuxData();
        Everything(client, tree);
        Everything(client, tree);
        EnbAllocations.None(20, () => Everything(client, tree));
        EnbAuxDataTrees.Delete(&tree->Object);
        client.Destroy();
    }

    [Fact]
    public void AFrameThatAsksAHundredObjectsMakesNoGarbage()
    {
        var objects = new EnbClientGameObject[100];
        for (int i = 0; i < objects.Length; i++)
        {
            var data = Ship(offset: i * 5);
            objects[i] = new EnbClientGameObject();
            EnbPositionState.Delete(objects[i].PositionState);
            objects[i].PositionState = i == 0 ? EnbLocalPlayerPositionState.New(1000, &data) : EnbShipPositionState.New(1000, &data);
        }
        long before = 0;
        for (uint frame = 0; frame < 300; frame++)
        {
            if (frame == 100) before = GC.GetAllocatedBytesForCurrentThread();
            foreach (var o in objects)
            {
                Transform(o.PositionState, 1000 + frame * 16);
                Velocity(o.PositionState, 1000 + frame * 16);
            }
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        foreach (var o in objects) o.Destroy();
    }

    [Fact]
    public void AClientGivesItsHandleBackAtItsEnd()
    {
        var client = new EnbClientBase();
        nint address = client.Address;
        Assert.Same(client, EnbClientBase.FromAddress(address));
        client.Destroy();
        Assert.Equal((0, true), ((int)client.Address, client.Splines == null));
#if DEBUG
        Assert.Throws<InvalidOperationException>(() => EnbClientBase.FromAddress(address));
#endif
    }
}
