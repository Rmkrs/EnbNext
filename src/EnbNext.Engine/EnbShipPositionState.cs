using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The vtable of the two ship states (00B02854, 00B028A4; 15 slots).</summary>
public unsafe struct EnbShipPositionStateVt
{
    /// <summary>+0..+0x2C</summary>
    public EnbPositionStateVt Base;
    /// <summary>+0x30 (time, update)</summary>
    public delegate*<EnbShipPositionState*, uint, EnbAdvancedPositionalData*, void> Update;
    /// <summary>+0x34 (time, update, blend): over to the update in that many ms; 0 is at once.</summary>
    public delegate*<EnbShipPositionState*, uint, EnbAdvancedPositionalData*, uint, void> Replace;
    /// <summary>+0x38 (time): how many ms behind the time the ship is shown.</summary>
    public delegate*<EnbShipPositionState*, uint, int> GetTimeOffset;
}

/// <summary>The state of another's ship (0x1C bytes, vtable 00B02854, kind 8), made by the advanced update, packet 0x003E, or by the one that hangs
/// it on another object. It shows the ship a while behind the time; how far moves from one offset to the next, two ms for each ms of
/// difference. The switches 00B9489C..00B948A1 are 1 in the file and only read, so what retail does with them at 0 is not ported.</summary>
public unsafe struct EnbShipPositionState
{
    /// <summary>00B028A0: the square of 2500; farther than that a ship is not blended but put.</summary>
    internal const float JumpDistance2 = 6250000f;
    /// <summary>00AE7928: a speed or a squared drift above it counts.</summary>
    private const float Tiny = 1e-6f;
    /// <summary>00B026D0 squared, and 00B0289C: how far apart (squared) the two ends of a curve are.</summary>
    private const float NearestCurve = 150f * 150f, NearestCurveOfAnother = 1000000f;

    /// <summary>+0, +4</summary>
    public EnbOwnedPositionState Owned;
    /// <summary>+8 / +0xC: the time the offset starts to move, and the offset then.</summary>
    public uint OffsetStart;
    /// <summary>+0xC</summary>
    public int OffsetFrom;
    /// <summary>+0x10 / +0x14: the time it has arrived, and the offset then.</summary>
    public uint OffsetEnd;
    /// <summary>+0x14</summary>
    public int OffsetTo;
    /// <summary>+0x18</summary>
    public bool IsLocalPlayer;

    private static readonly EnbShipPositionStateVt* s_table = MakeTable();

    private static EnbShipPositionStateVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbShipPositionStateVt>(typeof(EnbShipPositionState));
        Fill(t);
        t->Base.Kind = &Kind;
        t->Replace = &Replace;
        t->GetTimeOffset = &GetTimeOffset;
        return t;
    }

    /// <summary>The slots both ships have.</summary>
    internal static void Fill(EnbShipPositionStateVt* t)
    {
        EnbOwnedPositionState.Fill(&t->Base);
        t->Base.GetTransform = &GetTransform;
        t->Base.GetPosition = &GetPosition;
        t->Base.GetVelocity = &GetVelocity;
        t->Base.GetTurnRate = &GetTurnRate;
        t->Base.PeekPosition = &PeekPosition;
        t->Base.PeekTransform = &PeekTransform;
        t->Update = &UpdateBase;
    }

    internal readonly EnbShipPositionStateVt* Vt => (EnbShipPositionStateVt*)Owned.Base.Vt;

    /// <summary>ConstructRemoteShipSpatialStateProviderFromAdvancedUpdate 00715EF0. The end is twice the offset itself behind the time, so an
    /// offset below 0 has arrived from the start.</summary>
    public static EnbPositionState* New(uint time, EnbAdvancedPositionalData* data)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbShipPositionState>();
        self->Construct(time, data);
        return &self->Owned.Base;
    }

    internal void Construct(uint time, EnbAdvancedPositionalData* data)
    {
        OffsetTo = data->TimeOffset;
        OffsetStart = time;
        OffsetFrom = 0;
        OffsetEnd = time + (uint)(data->TimeOffset * 2);
        IsLocalPlayer = false;
        Owned.Base.Vt = &s_table->Base;
        Owned.State = EnbKeyframedSpatialState.New(data);
    }

    /// <summary>00716080: hung on another object from the start.</summary>
    public static EnbPositionState* New(EnbClientBase client, EnbParentRelativeData* data)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbShipPositionState>();
        self->Construct(client, data);
        return &self->Owned.Base;
    }

    internal void Construct(EnbClientBase client, EnbParentRelativeData* data)
    {
        OffsetStart = OffsetEnd = 0;
        OffsetFrom = OffsetTo = 0;
        IsLocalPlayer = false;
        Owned.Base.Vt = &s_table->Base;
        Owned.State = EnbParentRelativeSpatialState.New(client.Address, data);
    }

    /// <summary>GetRemoteShipSpatialProviderKind 00715FB0</summary>
    private static int Kind(EnbPositionState* s) => 8;

    // The six questions 00716CA0, 00716B50, 00716BC0, 00716C30, 00716DC0 and 00716E60: the time set back by the offset.
    private static uint Shown(EnbPositionState* s, uint time) => time - (uint)((EnbShipPositionState*)s)->Vt->GetTimeOffset((EnbShipPositionState*)s, time);

    private static void GetTransform(EnbPositionState* s, EnbMatrix3D* result, uint time) => EnbOwnedPositionState.GetTransform(s, result, Shown(s, time));
    private static void GetPosition(EnbPositionState* s, Vector3* result, uint time) => EnbOwnedPositionState.GetPosition(s, result, Shown(s, time));
    private static void GetVelocity(EnbPositionState* s, Vector3* result, uint time) => EnbOwnedPositionState.GetVelocity(s, result, Shown(s, time));
    private static void GetTurnRate(EnbPositionState* s, Vector3* result, uint time) => EnbOwnedPositionState.GetTurnRate(s, result, Shown(s, time));
    private static void PeekPosition(EnbPositionState* s, Vector3* result, uint time) => EnbOwnedPositionState.PeekPosition(s, result, Shown(s, time));
    private static void PeekTransform(EnbPositionState* s, EnbMatrix3D* result, uint time) => EnbOwnedPositionState.PeekTransform(s, result, Shown(s, time));

    // The same steps in 00716140, 00716220 and 00716F70 (raw): the times compared without a sign, the time gone by without a sign (FILD qword), the
    // time there is and the difference with one (FIDIV, FIMUL dword), each rounded to 24 bits, then cut off to a whole number of 64 bits, of which
    // the low 32 count (00A264EC).
    private readonly int OffsetAt(uint time)
    {
        if (time <= OffsetStart) return OffsetFrom;
        if (time >= OffsetEnd) return OffsetTo;
        float moved = EnbX87.MulI32(OffsetTo - OffsetFrom, EnbSpatialState.Fraction(time, OffsetStart, OffsetEnd));
        return unchecked((int)(long)moved) + OffsetFrom;
    }

    /// <summary>GetRemoteShipSpatialTimeOffsetAtClientTime 00716F70</summary>
    private static int GetTimeOffset(EnbShipPositionState* self, uint time) => self->OffsetAt(time);

    /// <summary>UpdateRemoteShipSpatialStateProviderTiming 00716140: the update taken (vt+0x30), then, when it has another offset, the offset moves
    /// there from where it is now, two ms for each ms of difference.</summary>
    public static void Update(EnbPositionState* s, uint time, EnbAdvancedPositionalData* data)
    {
        var self = (EnbShipPositionState*)s;
        self->Vt->Update(self, time, data);
        int to = data->TimeOffset;
        if (to == self->OffsetTo) return;
        int now = self->OffsetAt(time);
        int difference = to - now;
        int sign = difference >> 31;
        self->OffsetStart = time;
        self->OffsetFrom = now;
        self->OffsetEnd = time + (uint)(((difference ^ sign) - sign) * 2);
        self->OffsetTo = to;
    }

    /// <summary>BeginParentRelativeSpatialTransition 00716220: onto another object in 5 s; the offset goes to 0 in as many ms as it is.</summary>
    public static void HangOn(EnbPositionState* s, EnbClientBase client, EnbParentRelativeData* data)
    {
        var self = (EnbShipPositionState*)s;
        uint time = client.FrameTime;
        var node = EnbParentRelativeSpatialState.New(client.Address, data);
        self->Owned.State = EnbSpatialTransition.New(self->Owned.State, node, time, time + 5000);
        int now = self->OffsetAt(time);
        self->OffsetStart = time;
        self->OffsetFrom = now;
        self->OffsetEnd = (uint)now + time;
        self->OffsetTo = 0;
    }

    /// <summary>(z*z + y*y) + x*x of the difference</summary>
    internal static float Distance2(Vector3 a, Vector3 b)
    {
        float x = a.X - b.X, y = a.Y - b.Y, z = a.Z - b.Z;
        return z * z + y * y + x * x;
    }

    /// <summary>00716760: at once when the update is far from where the ship is at its time, else over as many ms as the ship is behind.</summary>
    private static void UpdateBase(EnbShipPositionState* self, uint time, EnbAdvancedPositionalData* data)
    {
        Vector3 position;
        float speed;
        var node = self->Owned.State;
        node->Vt->Sample(node, data->Time, &position, null, null, &speed, null, true);
        if (Distance2(position, data->Position) > JumpDistance2) self->Vt->Replace(self, time, data, 0);
        else self->Vt->Replace(self, time, data, (uint)self->Vt->GetTimeOffset(self, time));
    }

    /// <summary>00716400 (raw): whether the way from the state there is to the new one can be a curve. Not when both are within 150, when one flies
    /// forwards and the other backwards, or when just one of them moves; another's ship also not within 1000.</summary>
    private readonly bool CanCurve(EnbSpatialState* next, uint start, uint end)
    {
        Vector3 from = default, to = default;
        float speed = 0f, nextSpeed = 0f;
        var node = Owned.State;
        node->Vt->Sample(node, start, &from, null, null, &speed, null, true);
        next->Vt->Sample(next, end, &to, null, null, &nextSpeed, null, true);
        float distance2 = Distance2(from, to);
        if (NearestCurve > distance2) return false;
        if (!(nextSpeed * speed >= 0f)) return false;
        if (speed > Tiny != nextSpeed > Tiny) return false;
        return IsLocalPlayer || distance2 >= NearestCurveOfAnother;
    }

    /// <summary>The end of 007168A0 and of 00717CC0: a mix between what both say at the two ends when the start is before the update's own time
    /// (another's ship, set back by its offset) or when just one flies forwards; else a straight mix of both.</summary>
    internal static EnbSpatialState* Blend(EnbSpatialState* from, EnbSpatialState* next, uint updateTime, uint start, uint end)
    {
        if (start >= updateTime)
        {
            float speed = 0f, nextSpeed = 0f;
            from->Vt->Sample(from, start, null, null, null, &speed, null, true);
            next->Vt->Sample(next, end, null, null, null, &nextSpeed, null, true);
            if (speed > Tiny == nextSpeed > Tiny) return EnbSpatialTransition.New(from, next, start, end);
        }
        return EnbFixedSpatialTransition.New(from, next, start, end);
    }

    /// <summary>007168A0 (raw). The start is the time, or the update's when that is later, less the offset of the time.</summary>
    private static void Replace(EnbShipPositionState* self, uint time, EnbAdvancedPositionalData* data, uint blend)
    {
        if (blend == 0)
        {
            EnbSpatialState.Delete(self->Owned.State);
            self->Owned.State = null;
            self->Owned.State = EnbKeyframedSpatialState.New(data);
            return;
        }
        var next = EnbKeyframedSpatialState.New(data);
        int offset = self->Vt->GetTimeOffset(self, time);
        uint start = (time > data->Time ? time : data->Time) - (uint)offset;
        uint end = blend + start;
        if (!(DriftSquared(data) > Tiny) && self->CanCurve(next, start, end))
            self->Owned.State = EnbCubicSpatialTransition.New(self->Owned.State, next, start, end);
        else self->Owned.State = Blend(self->Owned.State, next, data->Time, start, end);
    }

    /// <summary>(x*x + y*y) + z*z</summary>
    internal static float DriftSquared(EnbAdvancedPositionalData* data)
        => data->Drift.X * data->Drift.X + data->Drift.Y * data->Drift.Y + data->Drift.Z * data->Drift.Z;
}

/// <summary>The state of the player's own ship (0x28 bytes, vtable 00B028A4, kind 4). It is not shown behind the time, and the player's controls
/// change it at once: the ship goes over to a copy of its newest movement that has them, in the time a packet needs to the server and
/// back.</summary>
public unsafe struct EnbLocalPlayerPositionState
{
    /// <summary>00B0C160 (a double of this float) and 00B0C158</summary>
    private const float Still = 1e-5f;
    /// <summary>00AEDC40 and 00B028EC</summary>
    private const float PerMs = 0.001f, PerMs2 = 1e-6f;

    /// <summary>+0..+0x18</summary>
    public EnbShipPositionState Ship;
    /// <summary>+0x1C: how many controls it has had; the server's updates tell how many it knows of.</summary>
    public uint Sequence;
    /// <summary>+0x20: controls that no update has answered yet.</summary>
    public bool HasOwnControls;
    /// <summary>+0x24: the keyframed node of the newest movement, somewhere inside +4 and owned there; null while the ship hangs on
    /// another object.</summary>
    public EnbSpatialState* Newest;

    private static readonly EnbShipPositionStateVt* s_table = MakeTable();

    private static EnbShipPositionStateVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbShipPositionStateVt>(typeof(EnbLocalPlayerPositionState));
        EnbShipPositionState.Fill(t);
        t->Base.Kind = &Kind;
        t->Replace = &Replace;
        t->GetTimeOffset = &NoTimeOffset;
        return t;
    }

    /// <summary>ConstructLocalPlayerSpatialStateProviderFromAdvancedUpdate 00717010</summary>
    public static EnbPositionState* New(uint time, EnbAdvancedPositionalData* data)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbLocalPlayerPositionState>();
        self->Ship.Construct(time, data);
        self->Sequence = data->Sequence;
        self->Newest = self->Ship.Owned.State;
        self->HasOwnControls = false;
        self->Ship.Owned.Base.Vt = &s_table->Base;
        self->Ship.IsLocalPlayer = true;
        return &self->Ship.Owned.Base;
    }

    /// <summary>007171C0: hung on another object from the start.</summary>
    public static EnbPositionState* New(EnbClientBase client, EnbParentRelativeData* data)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbLocalPlayerPositionState>();
        self->Ship.Construct(client, data);
        self->Sequence = 0;
        self->HasOwnControls = false;
        self->Newest = null;
        self->Ship.Owned.Base.Vt = &s_table->Base;
        self->Ship.IsLocalPlayer = true;
        return &self->Ship.Owned.Base;
    }

    /// <summary>GetLocalPlayerSpatialProviderKind 007170F0</summary>
    private static int Kind(EnbPositionState* s) => 4;

    /// <summary>GetLocalShipSpatialTimeOffset 00717ED0</summary>
    private static int NoTimeOffset(EnbShipPositionState* self, uint time) => 0;

    /// <summary>008ADB20: it flies, wants to, or drifts.</summary>
    private static bool Moves(EnbAdvancedPositionalData* data)
        => MathF.Abs(data->Speed) > Still || MathF.Abs(data->SpeedTarget) > Still || EnbShipPositionState.DriftSquared(data) > Still;

    /// <summary>UpdateLocalPlayerSpatialStateProviderFromAdvancedUpdate 00717290 (raw). At once when the update is far away. Else, after the
    /// player's own controls, one that knows of fewer controls is left out, and so is one that knows of just as many when the ship lies still
    /// within the root of 10 of it. The rest over 500 ms, or 2 s for a ship that moves.</summary>
    public static void Update(EnbPositionState* s, EnbAdvancedPositionalData* data, uint time)
    {
        var self = (EnbLocalPlayerPositionState*)s;
        bool moves = Moves(data);
        Vector3 position;
        float speed;
        var node = self->Ship.Owned.State;
        node->Vt->Sample(node, data->Time, &position, null, null, &speed, null, true);
        float distance2 = EnbShipPositionState.Distance2(position, data->Position);
        if (distance2 > EnbShipPositionState.JumpDistance2)
        {
            self->Sequence = data->Sequence;
            self->HasOwnControls = false;
            self->Ship.Vt->Replace(&self->Ship, time, data, 0);
            return;
        }
        bool liesThere = !(speed >= 1e-4f) && !moves && !(distance2 >= 10f);
        if (self->HasOwnControls && (data->Sequence < self->Sequence || (data->Sequence == self->Sequence && liesThere))) return;
        self->Sequence = data->Sequence;
        self->HasOwnControls = false;
        self->Ship.Vt->Replace(&self->Ship, time, data, moves ? 2000u : 500u);
    }

    /// <summary>00717400: onto another object.</summary>
    public static void HangOn(EnbPositionState* s, EnbParentRelativeData* data, EnbClientBase client)
    {
        EnbShipPositionState.HangOn(s, client, data);
        ((EnbLocalPlayerPositionState*)s)->Newest = null;
    }

    /// <summary>00717CC0 (raw): as 007168A0 without the offset and without a curve.</summary>
    private static void Replace(EnbShipPositionState* ship, uint time, EnbAdvancedPositionalData* data, uint blend)
    {
        var self = (EnbLocalPlayerPositionState*)ship;
        if (blend == 0)
        {
            EnbSpatialState.Delete(ship->Owned.State);
            ship->Owned.State = self->Newest = null;
            self->Newest = EnbKeyframedSpatialState.New(data);
            ship->Owned.State = self->Newest;
            return;
        }
        if (time <= data->Time) time = data->Time;
        uint end = time + blend;
        self->Newest = EnbKeyframedSpatialState.New(data);
        ship->Owned.State = EnbShipPositionState.Blend(ship->Owned.State, self->Newest, data->Time, time, end);
    }

    // The value of a rate or speed in the ship's AuxData; false when it is not there or not valid.
    private static bool TryRead(EnbAuxDataObject* auxData, byte* property, out float value)
    {
        EnbAuxDataName name = default;
        name.Construct(property);
        var found = EnbAuxDataTrees.FindValidValue<float>(auxData, &name);
        value = found != null ? found->Value : 0f;
        return found != null;
    }

    // From the way it is on to the copy, from now on in the time to the server and back.
    private void GoOverTo(EnbSpatialState* copy, uint time, uint roundTrip)
    {
        Ship.Owned.State = EnbFixedSpatialTransition.New(Ship.Owned.State, copy, time, time + roundTrip);
        Newest = copy;
    }

    /// <summary>00717430 (raw): the player steers. <paramref name="yaw"/> and <paramref name="pitch"/> are parts of the ship's MaxTurnRate and MaxTiltRate,
    /// <paramref name="direction"/> is 1 for MaxSpeed, -1 for MinSpeed, 0 to stop; <paramref name="fast"/> takes 10 a ms instead. Each may be null. The
    /// controls hold from half the way to the server and back on. A speed without the ship's Acceleration is no change and does not
    /// count. Retail gets the sector's bounds (client +0x10D4) here and does not read them; the port gets the client, whose
    /// round trip is a global in retail.</summary>
    public static void Steer(EnbPositionState* s, EnbClientBase client, EnbAuxDataObject* auxData, uint time, float* yaw, float* pitch, int* direction, bool fast)
    {
        const uint file = 0x00B948B4, directionText = 0x00B948E4;
        var self = (EnbLocalPlayerPositionState*)s;
        float yawRate, pitchRate, speed = 0f, acceleration;
        float* yawAt = null, pitchAt = null, speedAt = null, accelerationAt = null;
        uint count = 0;
        if (yaw != null && TryRead(auxData, EnbAuxDataNames.MaxTurnRate, out float value))
        {
            yawRate = -(value * *yaw) * PerMs;
            yawAt = &yawRate;
            count = 1;
        }
        if (pitch != null && TryRead(auxData, EnbAuxDataNames.MaxTiltRate, out value))
        {
            pitchRate = -(value * *pitch) * PerMs;
            pitchAt = &pitchRate;
            count++;
        }
        if (direction != null)
        {
            bool known = true;
            if (*direction == 1 || *direction == -1)
            {
                if (fast) speed = *direction == 1 ? 10f : -10f;
                else
                {
                    known = TryRead(auxData, *direction == 1 ? EnbAuxDataNames.MaxSpeed : EnbAuxDataNames.MinSpeed, out value);
                    speed = value * PerMs;
                }
            }
            else if (*direction != 0) EnbRetailReport.ReportAssertionFailure(directionText, file, 0x3D1);
            if (known)
            {
                speedAt = &speed;
                if (TryRead(auxData, EnbAuxDataNames.Acceleration, out value))
                {
                    acceleration = value * PerMs2;
                    accelerationAt = &acceleration;
                    count++;
                }
            }
        }
        if (count == 0) return;
        if (self->Newest == null)
        {
            var node = self->Ship.Owned.State;
            node->Vt->SetControls(node, time, speedAt, accelerationAt, yawAt, pitchAt);
        }
        else
        {
            uint roundTrip = client.RoundTripTime;
            var copy = EnbKeyframedSpatialState.Clone(self->Newest);
            copy->Vt->SetControls(copy, (roundTrip >> 1) + time, speedAt, accelerationAt, yawAt, pitchAt);
            self->GoOverTo(copy, time, roundTrip);
        }
        self->HasOwnControls = true;
        self->Sequence += count;
    }

    /// <summary>007179A0 (raw): the player lets go. <paramref name="stopTurn"/> ends the turn; <paramref name="levelOut"/> turns the ship level at its
    /// MaxTiltRate when it has AutoLevel, and holds its pitch when not.</summary>
    public static void LetGo(EnbPositionState* s, EnbClientBase client, EnbAuxDataObject* auxData, uint time, bool stopTurn, bool levelOut)
    {
        var self = (EnbLocalPlayerPositionState*)s;
        float none = 0f, levelRate = 0f;
        if (levelOut)
        {
            EnbAuxDataName name = default;
            name.Construct(EnbAuxDataNames.AutoLevel);
            var autoLevel = EnbAuxDataTrees.FindValidValue<byte>(auxData, &name);
            if (autoLevel != null && autoLevel->Value != 0 && TryRead(auxData, EnbAuxDataNames.MaxTiltRate, out float rate)) levelRate = rate * PerMs;
        }
        if (self->Newest == null)
        {
            var node = self->Ship.Owned.State;
            if (stopTurn) node->Vt->SetControls(node, time, null, null, &none, null);
            if (levelOut) node->Vt->LevelOut(node, time, levelRate);
        }
        else
        {
            uint roundTrip = client.RoundTripTime;
            var copy = EnbKeyframedSpatialState.Clone(self->Newest);
            if (stopTurn) copy->Vt->SetControls(copy, (roundTrip >> 1) + time, null, null, &none, null);
            if (levelOut) copy->Vt->LevelOut(copy, (roundTrip >> 1) + time, levelRate);
            self->GoOverTo(copy, time, roundTrip);
        }
        if (stopTurn) self->Sequence++;
        if (levelOut) self->Sequence++;
        self->HasOwnControls = true;
    }
}
