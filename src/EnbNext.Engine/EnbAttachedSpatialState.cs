using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a planet's positional update holds from +0x10 on; rates per ms.</summary>
public struct EnbPlanetPositionalData
{
    /// <summary>+0x10</summary>
    public uint Time;
    /// <summary>+0x14: where it is without an object to go round.</summary>
    public Vector3 Position;
    /// <summary>+0x20: the object it goes round, or 0.</summary>
    public uint OrbitedObjectId;
    /// <summary>+0x24</summary>
    public float OrbitRadius;
    /// <summary>+0x28 / +0x2C: the angle at the time, and its rate.</summary>
    public float OrbitAngle, OrbitRate;
    /// <summary>+0x30 / +0x34: the same of its own turn.</summary>
    public float SpinAngle, SpinRate;
    /// <summary>+0x38</summary>
    public float Tilt;
}

/// <summary>A planet on its circle in the xy plane (0x34 bytes, constructor 00713520, vtable 00B02560).</summary>
public unsafe struct EnbPlanetSpatialState
{
    /// <summary>+0</summary>
    public EnbSpatialState Base;
    /// <summary>+4</summary>
    public uint Time;
    /// <summary>+8: the client (<see cref="EnbClientBase.Address"/>).</summary>
    public nint Client;
    /// <summary>+0xC: where it was last; it stays there when the object it goes round is not there.</summary>
    public Vector3 Position;
    /// <summary>+0x18</summary>
    public uint OrbitedObjectId;
    /// <summary>+0x1C..+0x30</summary>
    public float OrbitRadius, OrbitAngle, OrbitRate, SpinAngle, SpinRate, Tilt;

    internal static readonly EnbSpatialStateVt* Table = MakeTable();

    private static EnbSpatialStateVt* MakeTable()
    {
        var t = EnbSpatialState.MakeTable(typeof(EnbPlanetSpatialState));
        t->Delete = &EnbSpatialState.DeletePlain;
        t->Sample = &Sample;
        return t;
    }

    public static EnbSpatialState* New(EnbPlanetPositionalData* data, nint client)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbPlanetSpatialState>();
        self->Time = data->Time;
        self->Client = client;
        self->Position = data->Position;
        self->OrbitedObjectId = data->OrbitedObjectId;
        self->OrbitRadius = data->OrbitRadius;
        self->OrbitAngle = data->OrbitAngle;
        self->OrbitRate = data->OrbitRate;
        self->SpinAngle = data->SpinAngle;
        self->SpinRate = data->SpinRate;
        self->Tilt = data->Tilt;
        self->Base.Vt = Table;
        return &self->Base;
    }

    /// <summary>SamplePlanetOrbitalSpatialStateAtTime 00713670. The matrix that placed the planet is turned back and used again for
    /// the orientation, so what the two turns lose stays in it. The velocity is that of its movement for a rate below 0; above 0 it
    /// points the other way, as in retail (raw 0071396D..007139DC).</summary>
    private static void Sample(EnbSpatialState* node, uint time, Vector3* position, Quaternion* orientation, Vector3* velocity, float* speed,
        Vector3* turnRate, bool ahead)
    {
        var self = (EnbPlanetSpatialState*)node;
        float t = (int)(time - self->Time);
        var m = EnbMatrix3D.Identity;
        float x = 0f, y = 0f;
        Vector3 centre = default;
        if (position != null || velocity != null)
        {
            float z;
            bool there = false;
            if (self->OrbitedObjectId != 0 && EnbSpatialState.FindObject(self->Client, self->OrbitedObjectId) is { } orbited && EnbSpatialState.BeginsAsking())
            {
                try { orbited.PositionState->Vt->PeekPosition(orbited.PositionState, &centre, time); }
                finally { there = EnbSpatialState.EndsAsking(); }
                if (!there) centre = default;
            }
            if (there)
            {
                float angle = t * self->OrbitRate + self->OrbitAngle;
                m.M14 = ((m.M13 * centre.Z + m.M12 * centre.Y) + m.M11 * centre.X) + m.M14;
                m.M24 = ((m.M23 * centre.Z + m.M22 * centre.Y) + m.M21 * centre.X) + m.M24;
                m.M34 = ((centre.Z * m.M33 + m.M32 * centre.Y) + m.M31 * centre.X) + m.M34;
                EnbMatrix3D.ApplyRotationB(ref m, angle);
                m.M14 = self->OrbitRadius * m.M11 + m.M14;
                m.M24 = m.M21 * self->OrbitRadius + m.M24;
                m.M34 = m.M31 * self->OrbitRadius + m.M34;
                EnbMatrix3D.ApplyRotationB(ref m, -angle);
                (x, y, z) = (m.M14, m.M24, m.M34);
            }
            else (x, y, z) = (self->Position.X, self->Position.Y, self->Position.Z);
            if (!ahead) self->Position = new Vector3(x, y, z);
            if (position != null) *position = new Vector3(x, y, z);
        }
        if (orientation != null)
        {
            EnbMatrix3D.ApplyRotationA(ref m, self->Tilt);
            EnbMatrix3D.ApplyRotationB(ref m, t * self->SpinRate + self->SpinAngle);
            *orientation = EnbParticleEmitterClass.ExtractOrientation(m);
        }
        if (velocity != null)
        {
            float dx = centre.X - x, dy = centre.Y - y, rate = self->OrbitRate;
            if (rate > 0f) dy = -dy;
            else dx = -dx;
            *velocity = new Vector3(dy * rate, rate * dx, 0f);
        }
        if (speed != null) *speed = self->OrbitRate * self->OrbitRadius;
        if (turnRate != null) *turnRate = Vector3.Zero;
    }
}

/// <summary>What the update that hangs an object on another holds from +0x10 on.</summary>
public struct EnbParentRelativeData
{
    /// <summary>+0x10</summary>
    public uint ParentObjectId;
    /// <summary>+0x14: in the parent's space.</summary>
    public Vector3 Offset;
}

/// <summary>A state at a fixed place of another object (0x48 bytes, constructor 00714340, vtable 00B02628). It has no time.</summary>
public unsafe struct EnbParentRelativeSpatialState
{
    /// <summary>+0</summary>
    public EnbSpatialState Base;
    /// <summary>+4: the client (<see cref="EnbClientBase.Address"/>).</summary>
    public nint Client;
    /// <summary>+8</summary>
    public uint ParentObjectId;
    /// <summary>+0xC</summary>
    public Vector3 Offset;
    /// <summary>+0x18: the identity; it is the answer when the parent is not there, and nothing reached writes it.</summary>
    public EnbMatrix3D Transform;
    /// <summary>Not in retail: where it was last, for an answer that is stopped (<see cref="EnbSpatialState.BeginsAsking"/>).</summary>
    public Vector3 LastPosition;
    public Quaternion LastOrientation;
    public bool HasLastPosition, HasLastOrientation;

    internal static readonly EnbSpatialStateVt* Table = MakeTable();

    private static EnbSpatialStateVt* MakeTable()
    {
        var t = EnbSpatialState.MakeTable(typeof(EnbParentRelativeSpatialState));
        t->Delete = &EnbSpatialState.DeletePlain;
        t->Sample = &Sample;
        t->SetControls = &Ignore;
        t->LevelOut = &Ignore;
        return t;
    }

    public static EnbSpatialState* New(nint client, EnbParentRelativeData* data)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbParentRelativeSpatialState>();
        self->Client = client;
        self->ParentObjectId = data->ParentObjectId;
        self->Offset = data->Offset;
        self->Transform = EnbMatrix3D.Identity;
        self->HasLastPosition = self->HasLastOrientation = false;
        self->Base.Vt = Table;
        return &self->Base;
    }

    /// <summary>007147B0</summary>
    private static void Ignore(EnbSpatialState* node, uint time, float* speed, float* acceleration, float* yawRate, float* pitchRate) { }

    /// <summary>007147D0</summary>
    private static void Ignore(EnbSpatialState* node, uint time, float rate) { }

    /// <summary>SampleParentRelativeSpatialStateAtTime 00714410. The velocities are the parent's at the frame's time, not at the time
    /// asked, and the speed is the square of it: retail takes no root.</summary>
    private static void Sample(EnbSpatialState* node, uint time, Vector3* position, Quaternion* orientation, Vector3* velocity, float* speed,
        Vector3* turnRate, bool ahead)
    {
        var self = (EnbParentRelativeSpatialState*)node;
        var parent = EnbSpatialState.FindObject(self->Client, self->ParentObjectId);
        bool there = parent != null, answered = false;
        if (parent != null && EnbSpatialState.BeginsAsking())
        {
            try { Ask(self, parent, time, position, orientation, velocity, speed, turnRate, ahead); }
            finally { answered = EnbSpatialState.EndsAsking(); }
        }
        if (answered)
        {
            if (position != null && (!ahead || !self->HasLastPosition)) (self->LastPosition, self->HasLastPosition) = (*position, true);
            if (orientation != null && (!ahead || !self->HasLastOrientation)) (self->LastOrientation, self->HasLastOrientation) = (*orientation, true);
            return;
        }
        if (position != null) *position = there && self->HasLastPosition ? self->LastPosition : new Vector3(self->Transform.M14, self->Transform.M24, self->Transform.M34);
        if (orientation != null) *orientation = there && self->HasLastOrientation ? self->LastOrientation : EnbParticleEmitterClass.ExtractOrientation(self->Transform);
        if (velocity != null) *velocity = Vector3.Zero;
        if (speed != null) *speed = 0f;
        if (turnRate != null) *turnRate = Vector3.Zero;
    }

    private static void Ask(EnbParentRelativeSpatialState* self, EnbClientGameObject parent, uint time, Vector3* position, Quaternion* orientation, Vector3* velocity, float* speed, Vector3* turnRate,
        bool ahead)
    {
        var state = parent.PositionState;
        if (position != null || orientation != null)
        {
            EnbMatrix3D m;
            if (ahead) state->Vt->PeekTransform(state, &m, time);
            else state->Vt->GetTransform(state, &m, time);
            if (position != null)
            {
                var p = self->Offset;
                *position = new Vector3(
                    m.M14 + ((m.M11 * p.X + m.M13 * p.Z) + m.M12 * p.Y),
                    m.M24 + ((m.M23 * p.Z + m.M22 * p.Y) + m.M21 * p.X),
                    m.M34 + ((m.M33 * p.Z + m.M32 * p.Y) + m.M31 * p.X));
            }
            if (orientation != null) *orientation = EnbParticleEmitterClass.ExtractOrientation(m);
        }
        uint now = EnbClientBase.FromAddress(self->Client).FrameTime;
        if (velocity != null || speed != null)
        {
            Vector3 v;
            state->Vt->GetVelocity(state, &v, now);
            if (velocity != null) *velocity = v;
            if (speed != null) *speed = (v.Z * v.Z + v.Y * v.Y) + v.X * v.X;
        }
        if (turnRate != null) state->Vt->GetTurnRate(state, turnRate, now);
    }
}
