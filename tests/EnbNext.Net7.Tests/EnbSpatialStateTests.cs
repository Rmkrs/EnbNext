using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The state nodes and keyframes of extrap.cpp (0070F040..00714870).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSpatialStateTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly List<int> _lines = [];

    public EnbSpatialStateTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
    }

    // A state that counts its deletes and calls and answers with its number.
    private struct Spy
    {
        public EnbSpatialState Base;
        public int Number;
        public Vector3 Position, Velocity, TurnRate;
        public Quaternion Orientation;
        public float Speed;

        public static int Deleted;
        public static readonly List<string> Calls = [];
        private static readonly EnbSpatialStateVt* s_table = MakeTable();

        private static EnbSpatialStateVt* MakeTable()
        {
            var t = EnbSpatialState.MakeTable(typeof(Spy));
            t->Delete = &DeleteThis;
            t->Sample = &Sample;
            t->SetControls = &SetControls;
            t->LevelOut = &LevelOut;
            return t;
        }

        public static Spy* New(int number, Vector3 position = default, Vector3 velocity = default, float speed = 1f)
        {
            var self = EnbRetailHeap.AllocateMemory<Spy>();
            *self = default;
            self->Base.Vt = s_table;
            self->Number = number;
            self->Position = position;
            self->Velocity = velocity;
            self->Speed = speed;
            self->Orientation = Quaternion.Identity;
            return self;
        }

        private static void* DeleteThis(EnbSpatialState* s, byte flags)
        {
            Deleted += ((Spy*)s)->Number;
            return EnbSpatialState.DeletePlain(s, flags);
        }

        private static void Sample(EnbSpatialState* s, uint time, Vector3* position, Quaternion* orientation, Vector3* velocity, float* speed, Vector3* turnRate, bool ahead)
        {
            var self = (Spy*)s;
            Calls.Add($"{self->Number}@{time}{(ahead ? "a" : "")}");
            if (position != null) *position = self->Position;
            if (orientation != null) *orientation = self->Orientation;
            if (velocity != null) *velocity = self->Velocity;
            if (speed != null) *speed = self->Speed;
            if (turnRate != null) *turnRate = self->TurnRate;
        }

        private static void SetControls(EnbSpatialState* s, uint time, float* speed, float* a, float* yaw, float* pitch)
            => Calls.Add($"{((Spy*)s)->Number}c{time}:{(speed != null ? *speed : -1f)}");

        private static void LevelOut(EnbSpatialState* s, uint time, float rate) => Calls.Add($"{((Spy*)s)->Number}l{time}:{rate}");
    }

    private static EnbAdvancedPositionalData Update(uint time = 1000) => new() { Time = time, Orientation = Quaternion.Identity };

    private static Vector3 Position(EnbSpatialState* s, uint time)
    {
        Vector3 v;
        s->Vt->GetPosition(s, &v, time);
        return v;
    }

    private static Vector3 Ahead(EnbSpatialState* s, uint time)
    {
        Vector3 v;
        s->Vt->Sample(s, time, &v, null, null, null, null, true);
        return v;
    }

    private static Vector3 Velocity(EnbSpatialState* s, uint time)
    {
        Vector3 v;
        s->Vt->GetVelocity(s, &v, time);
        return v;
    }

    private static Vector3 TurnRate(EnbSpatialState* s, uint time)
    {
        Vector3 v;
        s->Vt->GetTurnRate(s, &v, time);
        return v;
    }

    private static Vector3 TurnTarget(EnbSpatialState* s, uint time)
    {
        Vector3 v;
        s->Vt->GetTurnTarget(s, &v, time);
        return v;
    }

    private static Quaternion Orientation(EnbSpatialState* s, uint time)
    {
        Quaternion q;
        s->Vt->GetOrientation(s, &q, time);
        return q;
    }

    private static void Near(Vector3 expected, Vector3 actual, float within = 1e-4f)
        => Assert.True(Vector3.Distance(expected, actual) <= within, $"{expected} and {actual}");

    [Fact]
    public void ASimpleStateFliesOnAndBack()
    {
        var data = new EnbSimplePositionalData { Time = 1000, Position = new(1f, 2f, 3f), Orientation = new(0.5f, 0.5f, 0.5f, 0.5f), Velocity = new(3f, 4f, 0f) };
        var s = EnbSimpleSpatialState.New(&data);
        Assert.Equal(new Vector3(31f, 42f, 3f), Position(s, 1010));
        Assert.Equal(new Vector3(-29f, -38f, 3f), Position(s, 990));
        Assert.Equal((new Vector3(3f, 4f, 0f), 5f, data.Orientation), (Velocity(s, 5), s->Vt->GetSpeed(s, 5), Orientation(s, 5)));
        Assert.Equal((Vector3.Zero, Vector3.Zero), (TurnRate(s, 5), TurnTarget(s, 5)));
        Assert.True(s->Vt->Resolve(s, uint.MaxValue) == s);
        Assert.Empty(_lines);
        s->Vt->SetControls(s, 1, null, null, null, null);
        s->Vt->LevelOut(s, 1, 1f);
        Assert.Equal([0xEE, 0xF6], _lines);
        EnbSpatialState.Delete(s);
    }

    [Fact]
    public void AKeyframedStateIsMixedBetweenItsSteps()
    {
        var data = Update();
        data.Speed = data.SpeedTarget = 0.05f;
        var s = EnbKeyframedSpatialState.New(&data);
        var state = (EnbKeyframedSpatialState*)s;
        // 0.05 per ms, 5 per step.
        Near(new(0f, 0f, 0f), Position(s, 1000));
        Near(new(2.5f, 0f, 0f), Position(s, 1050));
        Assert.Equal((1000u, 1100u), (state->Current->Time, state->Next->Time));
        Near(new(12.5f, 0f, 0f), Position(s, 1250));
        Assert.Equal((1200u, 1300u), (state->Current->Time, state->Next->Time));
        Near(new(0.05f, 0f, 0f), Velocity(s, 1250), 1e-6f);
        Assert.Equal(0.05f, s->Vt->GetSpeed(s, 1250), 6);
        // Ahead: the state stays where it is, and an earlier time after it starts from a new copy.
        Near(new(50f, 0f, 0f), Ahead(s, 2000));
        Near(new(12f, 0f, 0f), Ahead(s, 1240));
        Assert.Equal((1200u, 1300u, 1200u, 1300u), (state->Current->Time, state->Next->Time, state->CurrentAhead->Time, state->NextAhead->Time));
        // It flies evenly, so an earlier time takes the key back. (1100 - 1200) mod 100 is 96 without a sign: from 1004 to 1104.
        Near(new(9.6f, 0f, 0f), Position(s, 1100));
        Assert.Equal((1000u, 1200u), (state->Current->Time, state->Next->Time));
        Near(new(5f, 0f, 0f), Position(s, 1100));
        Assert.Equal(1100u, state->Current->Time);
        Assert.Empty(_lines);
        EnbSpatialState.Delete(s);
    }

    [Fact]
    public void AShipThatSpeedsUpStopsAtItsTargetAndCannotGoBack()
    {
        var data = Update();
        data.Speed = 0.01f;
        data.SpeedTarget = 0.035f;
        data.Acceleration = 0.0001f;
        var key = EnbShipKey.New(&data);
        var ship = (EnbShipKey*)key;
        // 1 a step at first, 1 more per step, 3.5 at most; the step moves first.
        Assert.True(ship->IsAccelerating);
        float[] speeds = new float[4];
        for (int i = 0; i < 4; i++) { key->Vt->Step(key); speeds[i] = ship->Speed; }
        Assert.Equal([2f, 3f, 3.5f, 3.5f], speeds.Select(v => MathF.Round(v, 4)));
        Near(new(1f + 2f + 3f + 3.5f, 0f, 0f), new(key->Transform.M14, key->Transform.M24, key->Transform.M34));
        key->Vt->MoveTo(key, 1000);
        Assert.Equal(1400u, key->Time);
        EnbSpatialKey.Delete(key);

        // Slower: down to the target.
        data.Speed = 0.035f;
        data.SpeedTarget = 0.01f;
        key = EnbShipKey.New(&data);
        for (int i = 0; i < 5; i++) key->Vt->Step(key);
        Assert.Equal(1f, ((EnbShipKey*)key)->Speed);
        EnbSpatialKey.Delete(key);

        // A target within 1e-4 is no change.
        data.SpeedTarget = data.Speed;
        key = EnbShipKey.New(&data);
        Assert.Equal((false, 0f), (((EnbShipKey*)key)->IsAccelerating, ((EnbShipKey*)key)->Acceleration));
        EnbSpatialKey.Delete(key);
    }

    [Fact]
    public void YawAndPitchTurnTheShipToTheirAngles()
    {
        var data = Update();
        data.YawRate = 0.002f;
        data.YawTarget = 0.5f;
        var key = EnbShipKey.New(&data);
        var ship = (EnbShipKey*)key;
        key->Vt->Step(key);
        Assert.Equal((MathF.Cos(0.2f), MathF.Sin(0.2f), -MathF.Sin(0.2f)), (key->Transform.M11, key->Transform.M21, key->Transform.M12));
        key->Vt->Step(key);
        key->Vt->Step(key);
        Assert.Equal(0.5f, ship->Yaw, 5);
        key->Vt->Step(key);
        Assert.False(ship->IsYawing);
        Vector3 v;
        key->Vt->GetTurnTarget(key, &v);
        Assert.Equal(new Vector3(0f, 0f, 0.5f), v);
        EnbSpatialKey.Delete(key);

        // The pitch: m31 falls when it grows, and it ends at 70 degrees.
        data = Update();
        data.PitchRate = 0.005f;
        data.PitchTarget = 3f;
        key = EnbShipKey.New(&data);
        ship = (EnbShipKey*)key;
        for (int i = 0; i < 3; i++) key->Vt->Step(key);
        Assert.Equal(1.2217305f, ship->Pitch, 5);
        Assert.Equal(-MathF.Sin(1.2217305f), key->Transform.M31, 4);
        key->Vt->Step(key);
        Assert.False(ship->IsPitching);
        Assert.Equal(1400u, key->Time);
        EnbSpatialKey.Delete(key);

        // The pitch it starts with comes from the orientation: its nose down (m31 below 0) is above 0, up below 0.
        foreach (float angle in (float[])[0.3f, -0.3f])
        {
            data = Update();
            data.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle);
            key = EnbShipKey.New(&data);
            Assert.Equal(angle, ((EnbShipKey*)key)->Pitch, 5);
            EnbSpatialKey.Delete(key);
        }
        data = Update();

        // The limits an update's angles get.
        data.PitchRate = -0.001f;
        data.PitchTarget = 3.2f;
        data.YawRate = -0.001f;
        data.YawTarget = 10f;
        key = EnbShipKey.New(&data);
        key->Vt->GetTurnTarget(key, &v);
        Assert.Equal(new Vector3(0f, -3.1415927f, -10f), v);
        EnbSpatialKey.Delete(key);
    }

    [Fact]
    public void DriftAndSpinsDieAway()
    {
        var data = Update();
        data.Drift = new(0.03f, 0.1f, -0.05f);
        data.YawSpin = 0.001f;
        data.RollSpin = 0.001f;
        data.PitchSpin = 0.001f;
        var key = EnbShipKey.New(&data);
        var ship = (EnbShipKey*)key;
        float kept = MathF.Pow(0.5f, 0.1f);
        Assert.Equal(kept, ship->DriftKept, 6);
        Assert.Equal((ship->DriftKept, ship->DriftKept * ship->DriftKept), (ship->YawSpinKept, ship->RollSpinKept));
        key->Vt->Step(key);
        Near(new Vector3(3f, 10f, -5f) * kept, new(key->Transform.M14, key->Transform.M24, key->Transform.M34));
        Assert.Equal(0.1f * kept, ship->YawSpin, 6);
        Assert.Equal(0.1f * kept * kept, ship->PitchSpin, 6);
        // Ten steps are a second: the drift halves.
        for (int i = 0; i < 9; i++) key->Vt->Step(key);
        Assert.Equal(5f, ship->Drift.Y, 3);
        for (int i = 0; i < 400; i++) key->Vt->Step(key);
        Assert.Equal((false, false, false), (ship->IsDrifting, ship->HasYawSpin, ship->HasPitchSpin));
        EnbSpatialKey.Delete(key);
    }

    [Fact]
    public void AYawSpinTurnsTheShip()
    {
        var data = Update();
        data.Drift = new(0f, 0f, 0.05f);
        data.YawSpin = 0.002f;
        var key = EnbShipKey.New(&data);
        var ship = (EnbShipKey*)key;
        key->Vt->Step(key);
        // 0.002 a ms is 0.2 a step, less what a step takes; there is no yaw rate.
        float angle = 0.2f * MathF.Pow(0.5f, 0.1f);
        Near(new(MathF.Cos(angle), MathF.Sin(angle), 0f), new(key->Transform.M11, key->Transform.M21, key->Transform.M31), 1e-6f);
        Assert.Equal(angle, ship->Yaw, 6);
        EnbSpatialKey.Delete(key);
    }

    [Fact]
    public void AShipBeyondTheGreatestPitchTurnsBackOnly()
    {
        var data = Update();
        data.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1.3f);
        data.PitchRate = 0.001f;
        data.PitchTarget = 3f;
        var key = EnbShipKey.New(&data);
        key->Vt->Step(key);
        Assert.Equal(1.3f, ((EnbShipKey*)key)->Pitch, 4);
        Assert.Equal(-MathF.Sin(1.3f), key->Transform.M31, 5);
        Assert.False(((EnbShipKey*)key)->IsPitching);
        EnbSpatialKey.Delete(key);
        data.PitchRate = -0.001f;
        data.PitchTarget = -1f;
        key = EnbShipKey.New(&data);
        key->Vt->Step(key);
        Assert.Equal(1.2f, ((EnbShipKey*)key)->Pitch, 4);
        EnbSpatialKey.Delete(key);
    }

    // The work ends within 20 s, on another thread, so a hang is a red test and not a dead run.
    private static void Ends(Action work) => Assert.True(Task.Run(work).Wait(TimeSpan.FromSeconds(20)), "it does not end");

    [Fact]
    public void ATimeBeforeTheClocksStartIsTheStart()
    {
        // A key of 50 ms and questions before it: a step back would be before 0.
        Ends(() =>
        {
            var data = Update(50);
            data.Speed = data.SpeedTarget = 0.05f;
            var s = EnbKeyframedSpatialState.New(&data);
            Position(s, 20);
            Ahead(s, 20);
            Assert.Equal(50u, ((EnbKeyframedSpatialState*)s)->Current->Time);
            s->Vt->SetControls(s, 20, null, null, null, null);
            Assert.Equal(50u, ((EnbKeyframedSpatialState*)s)->Current->Time);
            EnbSpatialState.Delete(s);
            // From 250 it goes back to 50, two steps of 5.
            data.Time = 250;
            data.Position = new(10f, 0f, 0f);
            s = EnbKeyframedSpatialState.New(&data);
            Position(s, 20);
            var key = ((EnbKeyframedSpatialState*)s)->Current;
            Assert.Equal((50u, 0f), (key->Time, MathF.Round(key->Transform.M14, 4)));
            EnbSpatialState.Delete(s);
        });
        Assert.Empty(_lines);
    }

    [Fact]
    public void AnUpdateMoreThanAnHourAheadIsRefused()
    {
        var client = new EnbClientBase { FrameTime = 1000000 };
        Assert.False(EnbPositionUpdateChecks.RefusesTime(client, 1000000 + 3600000) || EnbPositionUpdateChecks.RefusesTime(client, 1000000));
        // One from before is none ahead.
        Assert.False(EnbPositionUpdateChecks.RefusesTime(client, 999999) || EnbPositionUpdateChecks.RefusesTime(client, 0));
        Assert.Empty(_lines);
        Assert.True(EnbPositionUpdateChecks.RefusesTime(client, 1000000 + 3600001));
        Assert.True(EnbPositionUpdateChecks.RefusesTime(client, 0x80000000));
        Assert.True(EnbPositionUpdateChecks.RefusesTime(client, 0xFFFFFFFF));
        Assert.Equal([0, 0, 0], _lines);
        // Without a time of its own the client refuses none.
        client.FrameTime = 0;
        Assert.False(EnbPositionUpdateChecks.RefusesTime(client, 0xFFFFFFFF));
        Assert.Equal(3, _lines.Count);
        client.Destroy();
    }

    [Fact]
    public void AnUpdateOfLongAgoIsTakenAsOneOfAnHourAgo()
    {
        var client = new EnbClientBase { FrameTime = 600000000 };
        uint limit = 600000000 - 3600000;
        Assert.Equal((limit, limit, limit), (EnbPositionUpdateChecks.TimeToStepFrom(client, 0), EnbPositionUpdateChecks.TimeToStepFrom(client, limit - 1), EnbPositionUpdateChecks.TimeToStepFrom(client, limit)));
        Assert.Equal((limit + 1, 600000000u, 600000001u), (EnbPositionUpdateChecks.TimeToStepFrom(client, limit + 1), EnbPositionUpdateChecks.TimeToStepFrom(client, 600000000), EnbPositionUpdateChecks.TimeToStepFrom(client, 600000001)));
        // Less than an hour after the clock's start there is none so old, and without a time nothing is changed.
        foreach (uint now in (uint[])[0, 1, 3600000])
        {
            client.FrameTime = now;
            Assert.Equal((0u, 5u), (EnbPositionUpdateChecks.TimeToStepFrom(client, 0), EnbPositionUpdateChecks.TimeToStepFrom(client, 5)));
        }
        client.FrameTime = 3600001;
        Assert.Equal(1u, EnbPositionUpdateChecks.TimeToStepFrom(client, 0));
        client.Destroy();
    }

    [Theory]
    [InlineData(0f, 0f, 0f)]
    [InlineData(2.5f, 0f, 0f)]
    [InlineData(0.7f, 0.4f, 0f)]
    [InlineData(-1.9f, -0.8f, 1.2f)]
    public void AShipAtRestStandsTheSameAfterAnHourAndAfterFive(float yaw, float pitch, float roll)
    {
        // The limit on the time is one retail does not have: here is why it does not show.
        const uint now = 600000000;
        var client = new EnbClientBase { FrameTime = now };
        EnbMatrix3D At(uint time)
        {
            var data = new EnbAdvancedPositionalData { Time = time, Position = new(1234.5f, -77.25f, 3f), Orientation = Quaternion.CreateFromYawPitchRoll(pitch, roll, yaw) };
            var s = EnbShipPositionState.New(now, &data);
            EnbMatrix3D m;
            s->Vt->GetTransform(s, &m, now);
            EnbPositionState.Delete(s);
            return m;
        }
        uint old = now - 5 * 3600000 - 40;
        EnbMatrix3D without = At(old), with = At(EnbPositionUpdateChecks.TimeToStepFrom(client, old));
        Assert.True(new ReadOnlySpan<byte>(&without, sizeof(EnbMatrix3D)).SequenceEqual(new ReadOnlySpan<byte>(&with, sizeof(EnbMatrix3D))), $"{without.M11} {without.M21} {without.M31} {without.M33} / {with.M11} {with.M21} {with.M31} {with.M33}");
        Assert.Equal(1234.5f, with.M14);
        client.Destroy();
    }

    [Fact]
    public void ARingIsFoundThroughEveryTransitionAndEachObjectIsLookedAtOnce()
    {
        Ends(() =>
        {
            var client = new EnbClientBase();
            EnbSpatialState* On(uint id)
            {
                var data = new EnbParentRelativeData { ParentObjectId = id };
                return EnbParentRelativeSpatialState.New(client.Address, &data);
            }
            void Hang(EnbClientGameObject obj, EnbSpatialState* node)
            {
                var data = new EnbParentRelativeData();
                EnbPositionState.Delete(obj.PositionState);
                obj.PositionState = EnbShipPositionState.New(client, &data);
                var hung = (EnbOwnedPositionState*)obj.PositionState;
                EnbSpatialState.Delete(hung->State);
                hung->State = node;
            }
            // Sixty objects, each with both sides of a transition on the next: 2^60 ways through.
            for (uint id = 1; id <= 60; id++)
            {
                var obj = new EnbClientGameObject { ObjectId = id };
                client.ClientAddGameObject(obj);
                if (id == 60) continue;
                EnbSpatialState* start = On(id + 1), end = On(id + 1);
                Hang(obj, (id % 3) switch
                {
                    0 => EnbSpatialTransition.New(start, end, 1000, 2000),
                    1 => EnbFixedSpatialTransition.New(start, end, 1000, 2000),
                    _ => EnbCubicSpatialTransition.New(start, end, 1000, 2000),
                });
            }
            Assert.True(EnbPositionUpdateChecks.RefusesLink(client, 60, 1));
            Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 99, 1));
            Assert.True(EnbPositionUpdateChecks.RefusesLink(client, 60, 1));
            // One that nobody asks may hang on it, but not with 2^60 questions: the old sides go, from the last leader on.
            client.ClientAddGameObject(new EnbClientGameObject { ObjectId = 99 });
            Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 99, 1));
            Assert.True(((EnbOwnedPositionState*)client.FindClientObjectByObjectId(1)!.PositionState)->State->Vt == EnbSpatialTransition.Table);
            // Either side of the fixed one alone.
            var a = client.FindClientObjectByObjectId(1)!;
            Hang(a, EnbFixedSpatialTransition.New(On(60), On(77), 1000, 2000));
            Assert.True(EnbPositionUpdateChecks.RefusesLink(client, 60, 1));
            Hang(a, EnbFixedSpatialTransition.New(On(77), On(60), 1000, 2000));
            Assert.True(EnbPositionUpdateChecks.RefusesLink(client, 60, 1));
            Hang(a, EnbFixedSpatialTransition.New(On(77), On(78), 1000, 2000));
            // No ring any more.
            int reports = _lines.Count;
            Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 60, 1));
            Assert.Equal(reports, _lines.Count);
            client.Destroy();
        });
    }

    [Theory]
    [InlineData(8821040u, 1098761931u, 0x3C03888Fu)]
    [InlineData(15035080u, 1305532107u, 0x3C3CAF71u)]
    [InlineData(22470017u, 954708199u, 0x3CC0CE95u)]
    [InlineData(500u, 2000u, 0x3E800000u)]
    public void APartOfALongTimeIsRoundedOnce(uint gone, uint span, uint expected)
        // The first three lie beside the middle of two floats: by way of a double they come out as the other one.
        => Assert.Equal(expected, BitConverter.SingleToUInt32Bits(EnbSpatialState.Fraction(7000 + gone, 7000, 7000 + span)));

    [Fact]
    public void ARingOfObjectsIsRefusedWhereItWouldClose()
    {
        Ends(() =>
        {
            var client = new EnbClientBase();
            EnbClientGameObject Add(uint id)
            {
                var obj = new EnbClientGameObject { ObjectId = id };
                client.ClientAddGameObject(obj);
                return obj;
            }
            // As the handler of a packet does it: ask, then make the state.
            bool Pull(EnbClientGameObject obj, uint to)
            {
                if (EnbPositionUpdateChecks.RefusesLink(client, obj.ObjectId, to)) return false;
                var data = new EnbComponentPositionalData { Time = 1000, Orientation = Quaternion.Identity, PullSpeed = 1f, PulledToObjectId = to };
                EnbPositionState.Delete(obj.PositionState);
                obj.PositionState = EnbComponentPositionState.New(&data, client.Address);
                return true;
            }
            bool Hang(EnbClientGameObject obj, uint on)
            {
                if (EnbPositionUpdateChecks.RefusesLink(client, obj.ObjectId, on)) return false;
                var data = new EnbParentRelativeData { ParentObjectId = on };
                if (obj.PositionState->Vt->Kind(obj.PositionState) == 8) EnbShipPositionState.HangOn(obj.PositionState, client, &data);
                else
                {
                    EnbPositionState.Delete(obj.PositionState);
                    obj.PositionState = EnbShipPositionState.New(client, &data);
                }
                return true;
            }
            void Ask(EnbClientGameObject obj)
            {
                Vector3 v;
                obj.PositionState->Vt->GetPosition(obj.PositionState, &v, 1500);
            }

            EnbClientGameObject a = Add(1), b = Add(2), c = Add(3), d = Add(4);
            var before = a.PositionState;
            Assert.False(Hang(a, 1));
            Assert.False(Pull(a, 1));
            Assert.True(a.PositionState == before);
            Assert.True(Pull(a, 2) && Pull(b, 3) && Pull(c, 0));
            before = b.PositionState;
            Assert.False(Pull(b, 1));
            Assert.True(b.PositionState == before);
            Assert.False(Pull(c, 1) || Hang(c, 1));
            // Behind a transition: d hangs on c first, then on a.
            Assert.True(Hang(d, 3) && Hang(d, 1));
            Assert.False(Hang(c, 4));
            // An object that is not there yet can be asked for; when it comes, the ring closes with it.
            Assert.True(Hang(c, 5));
            var e = Add(5);
            Assert.False(Hang(e, 4));
            // Both sides of a transition count, and of a curve: h goes from f to g.
            EnbClientGameObject f = Add(6), g = Add(7), h = Add(8);
            Assert.True(Hang(h, 6) && Hang(h, 7));
            Assert.False(Hang(f, 8) || Hang(g, 8));
            EnbParentRelativeData six = new() { ParentObjectId = 6 }, seven = new() { ParentObjectId = 7 };
            var hung = (EnbOwnedPositionState*)h.PositionState;
            EnbSpatialState.Delete(hung->State);
            hung->State = EnbCubicSpatialTransition.New(EnbParentRelativeSpatialState.New(client.Address, &six), EnbParentRelativeSpatialState.New(client.Address, &seven), 1000, 2000);
            Assert.False(Hang(f, 8) || Hang(g, 8));
            // The state from before a camera's move counts.
            e.PositionState = EnbLinePositionState.New(default, Vector3.UnitX, 1f, 0, e.PositionState);
            Assert.True(e.PositionState->Vt->KeepsPrevious(e.PositionState));
            foreach (var obj in new[] { a, b, c, d, e }) Ask(obj);
            var planet = new EnbPlanetPositionalData { OrbitedObjectId = 4 };
            var line = e.PositionState;
            EnbPositionState.Delete(line->Vt->GetPrevious(line));
            line->Vt->SetPrevious(line, EnbPlanetPositionState.New(&planet, client.Address));
            Assert.True(EnbPositionUpdateChecks.RefusesLink(client, 4, 5));
            EnbPositionState.Delete(line->Vt->GetPrevious(line));
            line->Vt->SetPrevious(line, null);
            client.Destroy();
        });
        Assert.All(_lines, l => Assert.Equal(0, l));
        Assert.Equal(12, _lines.Count);
    }

    [Fact]
    public void ARollRightsTheShip()
    {
        // m32 pulls the roll back: a ship that lies on its side turns upright again.
        var data = Update();
        data.Drift = new(1f, 0f, 0f);
        data.RollSpin = 0.0001f;
        data.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.5f);
        var key = EnbShipKey.New(&data);
        var ship = (EnbShipKey*)key;
        float m32 = key->Transform.M32, spin = ship->RollSpin;
        key->Vt->Step(key);
        Assert.Equal(ship->RollSpinKept * spin - m32 * (1f / 2048f), ship->RollSpin);
        Assert.Equal((float)(m32 * Math.Cos(ship->RollSpin) + MathF.Cos(0.5f) * Math.Sin(ship->RollSpin)), key->Transform.M32, 5);
        EnbSpatialKey.Delete(key);
    }

    [Fact]
    public void AStepBackUndoesAStep()
    {
        var data = Update();
        data.Speed = data.SpeedTarget = 0.05f;
        data.YawRate = 0.001f;
        data.YawTarget = 100f;
        data.PitchRate = 0.0005f;
        data.PitchTarget = 1f;
        var key = EnbShipKey.New(&data);
        var ship = (EnbShipKey*)key;
        for (int i = 0; i < 5; i++) key->Vt->Step(key);
        var (m, yaw, pitch) = (key->Transform, ship->Yaw, ship->Pitch);
        for (int i = 0; i < 4; i++) key->Vt->Step(key);
        key->Vt->MoveTo(key, 1500);
        Assert.Equal(1500u, key->Time);
        Near(new(m.M14, m.M24, m.M34), new(key->Transform.M14, key->Transform.M24, key->Transform.M34), 1e-3f);
        Near(new(m.M11, m.M21, m.M31), new(key->Transform.M11, key->Transform.M21, key->Transform.M31), 1e-5f);
        Assert.Equal((yaw, pitch), (ship->Yaw, ship->Pitch));
        // Not while it drifts, and not at rest.
        ship->Drift = new(1f, 0f, 0f);
        key->Vt->MoveTo(key, 1000);
        Assert.Equal(1500u, key->Time);
        ship->Drift = default;
        ship->SpeedTarget = 0f;
        key->Vt->MoveTo(key, 1000);
        Assert.Equal(1500u, key->Time);
        EnbSpatialKey.Delete(key);
    }

    [Fact]
    public void AVelocityIsAlongTheShipsNose()
    {
        var data = Update();
        data.Speed = data.SpeedTarget = 0.05f;
        data.Orientation = Quaternion.Normalize(new Quaternion(0.1f, 0.3f, -0.5f, 0.7f));
        data.Drift = new(0f, 0f, 0.01f);
        var key = EnbShipKey.New(&data);
        Vector3 v;
        key->Vt->GetVelocity(key, &v);
        Near(new(5f * key->Transform.M11, 5f * key->Transform.M21, 5f * key->Transform.M31 + 1f), v, 1e-5f);
        EnbSpatialKey.Delete(key);
    }

    [Fact]
    public void ATransformThatIsNoRotationIsRepaired()
    {
        var data = Update();
        data.Position = new(7f, 8f, 9f);
        var key = EnbShipKey.New(&data);
        key->Transform.M11 = 2f;
        key->Transform.M21 = 1f;
        var m = *key->Vt->GetTransform(key);
        // The first row holds, the third is at right angles to the two, the second to both; the place stays.
        Assert.Equal((1f, 0f, 0f, 7f, 0f, 1f, 0f, 8f), (m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24));
        Assert.Equal((0f, 0f, 1f, 9f), (m.M31, m.M32, m.M33, m.M34));
        // The third row nothing: worked out of the other two.
        key->Transform = EnbMatrix3D.Identity;
        key->Transform.M33 = 0f;
        Assert.Equal(EnbMatrix3D.Identity, *key->Vt->GetTransform(key));
        // A row between that comes out too short, and a third row that does, both give the identity.
        key->Transform = new EnbMatrix3D { M11 = 2e-4f, M22 = 1f, M33 = 1f, M14 = 3f };
        Assert.Equal(EnbMatrix3D.Identity, *key->Vt->GetTransform(key));
        key->Transform = new EnbMatrix3D { M11 = 100f, M22 = 5e-7f, M33 = 1f, M14 = 3f };
        Assert.Equal(EnbMatrix3D.Identity, *key->Vt->GetTransform(key));
        // Nothing to go by: the identity, at the origin.
        key->Transform = default;
        key->Transform.M14 = 3f;
        Assert.Equal(EnbMatrix3D.Identity, *key->Vt->GetTransform(key));
        EnbSpatialKey.Delete(key);
    }

    [Fact]
    public void TheControlsChangeTheKeyAtItsLastStep()
    {
        var data = Update();
        data.Speed = data.SpeedTarget = 0.05f;
        var s = EnbKeyframedSpatialState.New(&data);
        float speed = 0.02f, acceleration = 0.0001f, yaw = -0.001f, pitch = 0.0005f;
        s->Vt->SetControls(s, 1250, &speed, &acceleration, &yaw, &pitch);
        var ship = (EnbShipKey*)((EnbKeyframedSpatialState*)s)->Current;
        Assert.Equal(1200u, ship->Base.Time);
        Assert.Equal((2f, true, -1f), (ship->SpeedTarget, ship->IsAccelerating, ship->Acceleration));
        Assert.Equal((-0.1f, -1000f, true), (ship->YawRate, ship->YawTarget, ship->IsYawing));
        Assert.Equal((0.05f, 1.2217305f, true), (ship->PitchRate, ship->PitchTarget, ship->IsPitching));
        // A speed without an acceleration is no change.
        speed = 9f;
        s->Vt->SetControls(s, 1250, &speed, null, null, null);
        Assert.Equal(2f, ship->SpeedTarget);
        // Level: against the pitch there is.
        ship->Pitch = 0.3f;
        s->Vt->LevelOut(s, 1250, 0.001f);
        Assert.Equal((-0.1f, 0f), (ship->PitchRate, ship->PitchTarget));
        ship->Pitch = -0.3f;
        s->Vt->LevelOut(s, 1250, 0.001f);
        Assert.Equal(0.1f, ship->PitchRate);
        // A copy has the current key only.
        Position(s, 1250);
        var copy = (EnbKeyframedSpatialState*)EnbKeyframedSpatialState.Clone(s);
        Assert.True(copy->Current != null && copy->Current != &ship->Base && copy->Next == null && copy->CurrentAhead == null);
        Assert.Equal(1200u, copy->Current->Time);
        EnbSpatialState.Delete(&copy->Base);
        EnbSpatialState.Delete(s);
    }

    [Fact]
    public void AValueThatIsNotFiniteIsReportedAndGiven()
    {
        var data = Update();
        data.Position = new(float.NaN, 0f, 0f);
        var s = EnbKeyframedSpatialState.New(&data);
        Assert.True(float.IsNaN(Position(s, 1000).X));
        Assert.True(float.IsNaN(Position(s, 1050).X));
        Assert.Equal([0x15D, 0x18F], _lines);
        EnbSpatialState.Delete(s);
    }

    [Fact]
    public void ATransitionMixesBothAndEndsAsItsEnd()
    {
        Spy.Deleted = 0;
        Spy.Calls.Clear();
        Spy* a = Spy.New(1, new(0f, 0f, 0f), new(1f, 0f, 0f), 1f), b = Spy.New(10, new(10f, 20f, 30f), new(3f, 0f, 0f), 5f);
        var s = EnbSpatialTransition.New(&a->Base, &b->Base, 1000, 3000);
        Assert.Equal(new Vector3(0f, 0f, 0f), Position(s, 1000));
        Assert.Equal(new Vector3(2.5f, 5f, 7.5f), Position(s, 1500));
        Assert.Equal(new Vector3(10f, 20f, 30f), Position(s, 3000));
        // Both are asked at the time itself, and only outside one alone.
        Assert.Equal(["1@1000", "1@1500", "10@1500", "10@3000"], Spy.Calls);
        // The velocity is mixed, the speed is the end's: (5 - 5) * 0.25 + 5 (00712AC0).
        Assert.Equal((5f, new Vector3(1.5f, 0f, 0f)), (s->Vt->GetSpeed(s, 1500), Velocity(s, 1500)));
        float speed = 4f;
        Spy.Calls.Clear();
        s->Vt->SetControls(s, 7, &speed, null, null, null);
        s->Vt->LevelOut(s, 8, 2f);
        Assert.Equal(["1c7:4", "10c7:4", "1l8:2", "10l8:2"], Spy.Calls);
        Assert.True(s->Vt->Resolve(s, 2999) == s);
        Assert.Equal(0, Spy.Deleted);
        Assert.True(s->Vt->Resolve(s, 3000) == &b->Base);
        Assert.Equal(1, Spy.Deleted);
        // One inside another: the inner one ends first.
        var inner = EnbSpatialTransition.New(&Spy.New(100)->Base, &b->Base, 3000, 4000);
        var outer = EnbSpatialTransition.New(inner, &Spy.New(1000)->Base, 3500, 5000);
        Assert.True(outer->Vt->Resolve(outer, 4000) == outer);
        Assert.True(((EnbSpatialTransition*)outer)->Start == &b->Base);
        Assert.Equal(101, Spy.Deleted);
        EnbSpatialState.Delete(outer);
        Assert.Equal(1111, Spy.Deleted);
        Assert.Empty(_lines);
    }

    [Fact]
    public void AFixedTransitionAsksItsEndsOnce()
    {
        Spy.Calls.Clear();
        Spy* a = Spy.New(1, new(0f, 0f, 0f), new(1f, 0f, 0f), 1f), b = Spy.New(10, new(10f, 0f, 0f), new(3f, 0f, 0f), 5f);
        var s = EnbFixedSpatialTransition.New(&a->Base, &b->Base, 1000, 2000);
        Assert.Equal(["1@1000a", "10@2000a"], Spy.Calls);
        Spy.Calls.Clear();
        b->Position = new(99f, 0f, 0f);
        Assert.Equal((new Vector3(5f, 0f, 0f), 3f), (Position(s, 1500), s->Vt->GetSpeed(s, 1500)));
        Assert.Empty(Spy.Calls);
        // New controls: from where it is, to where the end is now.
        b->Position = new(20f, 0f, 0f);
        s->Vt->SetControls(s, 1500, null, null, null, null);
        Assert.Equal(["1c1500:-1", "10c1500:-1", "10@2000a"], Spy.Calls);
        var t = (EnbFixedSpatialTransition*)s;
        Assert.Equal((new Vector3(5f, 0f, 0f), 1500u, 2000u), (t->From.Position, t->Base.StartTime, t->Base.EndTime));
        Assert.Equal(new Vector3(12.5f, 0f, 0f), Position(s, 1750));
        s->Vt->LevelOut(s, 1750, 1f);
        Assert.Equal((new Vector3(12.5f, 0f, 0f), 1750u), (t->From.Position, t->Base.StartTime));
        Assert.True(s->Vt->Resolve(s, 2000) == &b->Base);
        EnbSpatialState.Delete(&b->Base);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ACubicTransitionLeavesAndArrivesWithTheVelocitiesOfItsEnds()
    {
        Spy* a = Spy.New(1, new(1f, 0f, 0f), new(0.02f, 0f, 0f), 0.02f), b = Spy.New(10, new(11f, 10f, 4f), new(0f, 0.03f, 0f), 0.03f);
        a->TurnRate = new(0f, 0f, 1f);
        b->TurnRate = new(0f, 0f, 3f);
        var s = EnbCubicSpatialTransition.New(&a->Base, &b->Base, 1000, 2000);
        Near(new(1.02f, 0f, 0f), Position(s, 1001), 1e-3f);
        Near(new(0.02f, 0f, 0f), Velocity(s, 1001), 2e-4f);
        Near(new(11f, 9.97f, 4f), Position(s, 1999), 1e-3f);
        Near(new(0f, 0.03f, 0f), Velocity(s, 1999), 2e-4f);
        // Half way: half the distance and an eighth of the slopes' difference; the slope there.
        Near(new(1f + 5f + 20f / 8f, 5f - 30f / 8f, 2f), Position(s, 1500));
        var v = new Vector3(10f * 1.5f - 20f / 4f, 10f * 1.5f - 30f / 4f, 4f * 1.5f) / 1000f;
        Near(v, Velocity(s, 1500), 1e-6f);
        Assert.Equal(v.Length(), s->Vt->GetSpeed(s, 1500), 6);
        Assert.Equal(new Vector3(0f, 0f, 2f), TurnRate(s, 1500));
        // It looks along the curve.
        var nose = EnbMatrix3D.FromQuaternion(Orientation(s, 1500));
        Near(Vector3.Normalize(v), new(nose.M11, nose.M21, nose.M31));
        // Below a hundredth per ms it keeps the way it looked.
        a->Velocity = b->Velocity = default;
        b->Position = a->Position + new Vector3(0f, 1f, 0f);
        var slow = EnbCubicSpatialTransition.New(&a->Base, &b->Base, 1000, 2000);
        nose = EnbMatrix3D.FromQuaternion(Orientation(slow, 1500));
        Near(Vector3.UnitX, new(nose.M11, nose.M21, nose.M31));
        ((EnbCubicSpatialTransition*)slow)->Start = ((EnbCubicSpatialTransition*)slow)->End = null;
        EnbSpatialState.Delete(slow);
        b->Position = new(11f, 10f, 4f);
        a->Velocity = new(0.02f, 0f, 0f);
        b->Velocity = new(0f, 0.03f, 0f);
        // Changed controls hold it at the start's answer.
        s->Vt->SetControls(s, 1500, null, null, null, null);
        var cubic = (EnbCubicSpatialTransition*)s;
        Assert.True(cubic->IsHeld);
        Near(new(8.5f, 1.25f, 2f), cubic->StartPosition);
        Near(new(2.5f, 8.75f, 2f), cubic->Distance);
        Near(v * 500f, cubic->StartVelocity);
        Assert.Equal(new Vector3(1f, 0f, 0f), Position(s, 1999));
        Assert.True(s->Vt->Resolve(s, 2000) == &b->Base);
        EnbSpatialState.Delete(&b->Base);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ACubicTransitionBackwardsLooksAgainstItsCurve()
    {
        Spy* a = Spy.New(1, default, new(0f, 1f, 0f), -1f), b = Spy.New(10, new(0f, 1000f, 0f), new(0f, 1f, 0f), -1f);
        var s = EnbCubicSpatialTransition.New(&a->Base, &b->Base, 0, 1000);
        var m = EnbMatrix3D.FromQuaternion(Orientation(s, 500));
        Near(new(0f, -1f, 0f), new(m.M11, m.M21, m.M31));
        Assert.Equal(-1f, s->Vt->GetSpeed(s, 500), 5);
        EnbSpatialState.Delete(s);
        // One forwards and one backwards is reported.
        s = EnbCubicSpatialTransition.New(&Spy.New(1)->Base, &Spy.New(1, speed: -1f)->Base, 0, 1000);
        Assert.Equal([0x4BE], _lines);
        s->Vt->SetControls(s, 10, null, null, null, null);
        EnbSpatialState.Delete(s);
        _lines.Clear();
        EnbSpatialState.Delete(EnbSpatialTransition.New(&Spy.New(1)->Base, null, 5, 4));
        Assert.Equal([0x598, 0x599], _lines);
    }

    private static (EnbClientBase Client, EnbClientGameObject Obj) World(uint id, EnbTestPositionState* state)
    {
        var client = new EnbClientBase();
        var obj = new EnbClientGameObject { ObjectId = id };
        EnbTestPositionState.Give(obj, state);
        client.ClientAddGameObject(obj);
        return (client, obj);
    }

    [Fact]
    public void APlanetGoesRoundItsObject()
    {
        var sun = EnbTestPositionState.New(EnbMatrix3D.Identity);
        sun->Position = new(100f, 200f, 5f);
        var (client, _) = World(7, sun);
        var data = new EnbPlanetPositionalData
        {
            Time = 1000, Position = new(1f, 2f, 3f), OrbitedObjectId = 7, OrbitRadius = 10f, OrbitAngle = 0.25f, OrbitRate = 0.001f,
            SpinAngle = 0.1f, SpinRate = 0.002f, Tilt = 0.4f,
        };
        var s = EnbPlanetSpatialState.New(&data, client.Address);
        Near(new(100f + 10f * MathF.Cos(0.75f), 200f + 10f * MathF.Sin(0.75f), 5f), Position(s, 1500));
        Assert.Equal(1500u, sun->PeekTime);
        // Across the radius; for a rate above 0 against the way it goes.
        Near(new(0.01f * MathF.Sin(0.75f), -0.01f * MathF.Cos(0.75f), 0f), Velocity(s, 1500), 1e-6f);
        ((EnbPlanetSpatialState*)s)->OrbitRate = -0.001f;
        Near(new(0.01f * MathF.Sin(-0.25f), -0.01f * MathF.Cos(-0.25f), 0f), Velocity(s, 1500), 1e-6f);
        ((EnbPlanetSpatialState*)s)->OrbitRate = 0.001f;
        Position(s, 1500);
        Assert.Equal(0.001f * 10f, s->Vt->GetSpeed(s, 1500));
        var q = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.4f) * Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.1f + 0.002f * 500f);
        Assert.True(MathF.Abs(Quaternion.Dot(q, Orientation(s, 1500))) > 0.99999f);
        // Ahead does not move it; without its sun it stays where it was last.
        Ahead(s, 9000);
        client.ClientRemoveGameObject(7);
        Near(new(100f + 10f * MathF.Cos(0.75f), 200f + 10f * MathF.Sin(0.75f), 5f), Position(s, 9999));
        EnbSpatialState.Delete(s);

        data.OrbitedObjectId = 0;
        data.OrbitRate = -0.001f;
        s = EnbPlanetSpatialState.New(&data, client.Address);
        Assert.Equal(new Vector3(1f, 2f, 3f), Position(s, 1500));
        Assert.Equal(new Vector3(0.002f, -0.001f, 0f), Velocity(s, 1500));
        EnbSpatialState.Delete(s);
        client.DeleteSplines();
    }

    [Fact]
    public void AnObjectOnAnotherStandsInItsSpace()
    {
        var m = new EnbMatrix3D { M12 = -1f, M21 = 1f, M33 = 1f, M14 = 10f, M24 = 20f, M34 = 30f };
        var ship = EnbTestPositionState.New(m);
        ship->Velocity = new(1f, 2f, 2f);
        ship->TurnRate = new(0f, 0f, 4f);
        var (client, _) = World(7, ship);
        client.FrameTime = 555;
        var data = new EnbParentRelativeData { ParentObjectId = 7, Offset = new(1f, 2f, 3f) };
        var s = EnbParentRelativeSpatialState.New(client.Address, &data);
        Assert.Equal(new Vector3(8f, 21f, 33f), Position(s, 1500));
        Assert.Equal(1500u, ship->TransformTime);
        Assert.Equal(MathF.Sqrt(0.5f), Orientation(s, 1500).Z, 6);
        // The parent's velocity of the frame; the speed is its square.
        Assert.Equal((new Vector3(1f, 2f, 2f), 9f, new Vector3(0f, 0f, 4f)), (Velocity(s, 1500), s->Vt->GetSpeed(s, 1500), TurnRate(s, 1500)));
        Assert.Equal(555u, ship->VelocityTime);
        s->Vt->SetControls(s, 1, null, null, null, null);
        s->Vt->LevelOut(s, 1, 1f);
        client.ClientRemoveGameObject(7);
        Assert.Equal((Vector3.Zero, Quaternion.Identity, 0f), (Position(s, 1500), Orientation(s, 1500), s->Vt->GetSpeed(s, 1500)));
        Assert.Empty(_lines);
        EnbSpatialState.Delete(s);
        client.DeleteSplines();
    }

    [Fact]
    public void AComponentIsPulledToItsObject()
    {
        var ship = EnbTestPositionState.New(EnbMatrix3D.Identity);
        ship->Position = new(0f, 100f, 0f);
        var (client, _) = World(7, ship);
        var data = new EnbComponentPositionalData
        {
            Time = 1000, Orientation = Quaternion.Identity, Velocity = new(20f, 0f, 0f), VelocityKept = 5f, PullSpeed = 30f, PulledToObjectId = 7,
        };
        var s = EnbKeyframedSpatialState.New(&data, client.Address);
        // 3 a step towards it, and 2 that halve with every step.
        Near(new(2f, 3f, 0f), Position(s, 1100));
        Assert.Equal(1000u, ship->PeekTime);
        Vector3 v = Velocity(s, 1100), way = Vector3.Normalize(new Vector3(-2f, 97f, 0f)) * 3f;
        Near(new Vector3(1f + way.X, way.Y, 0f) * 0.01f, v, 1e-6f);
        Assert.Equal((Vector3.Zero, Vector3.Zero), (TurnRate(s, 1100), TurnTarget(s, 1100)));
        client.ClientRemoveGameObject(7);
        Near(new(3f, 3f, 0f), Position(s, 1200));
        // It takes no controls.
        s->Vt->SetControls(s, 1200, null, null, null, null);
        Assert.Equal([0xEE], _lines);
        EnbSpatialState.Delete(s);
        client.DeleteSplines();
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

    [Fact]
    public void NoKeyAndNoStateIsLeftBehind()
    {
        Assert.Equal(0, BlocksLeft(() =>
        {
            var data = Update();
            data.Speed = data.SpeedTarget = 0.05f;
            var s = EnbKeyframedSpatialState.New(&data);
            for (uint t = 1000; t < 3000; t += 130) Position(s, t);
            for (uint t = 5000; t > 4000; t -= 130) Ahead(s, t);
            s = EnbCubicSpatialTransition.New(s, EnbKeyframedSpatialState.New(&data), 3000, 4000);
            s = EnbFixedSpatialTransition.New(s, EnbKeyframedSpatialState.New(&data), 3000, 4000);
            EnbSpatialState.Delete(s);
        }));
        // An object owns its position state.
        Assert.Equal(0, BlocksLeft(() => new EnbClientGameObject().Destroy()));
    }

    [Fact]
    public void AFlightMakesNoGarbage()
    {
        long before = 0;
        for (int round = 0; round < 3; round++)
        {
            if (round == 1) before = GC.GetAllocatedBytesForCurrentThread();
            var data = Update();
            data.Speed = 0.05f;
            data.YawRate = 0.001f;
            data.YawTarget = 1f;
            var s = EnbKeyframedSpatialState.New(&data);
            for (uint i = 1; i < 20; i++)
            {
                data.Time = 1000 + i * 250;
                s = i % 2 == 0 ? EnbFixedSpatialTransition.New(s, EnbKeyframedSpatialState.New(&data), data.Time, data.Time + 500)
                    : EnbSpatialTransition.New(s, EnbKeyframedSpatialState.New(&data), data.Time, data.Time + 500);
                for (uint t = 0; t < 250; t += 16)
                {
                    s = s->Vt->Resolve(s, data.Time + t);
                    Position(s, data.Time + t);
                    Orientation(s, data.Time + t);
                    Velocity(s, data.Time + t);
                }
            }
            EnbSpatialState.Delete(s);
        }
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Empty(_lines);
    }
}
