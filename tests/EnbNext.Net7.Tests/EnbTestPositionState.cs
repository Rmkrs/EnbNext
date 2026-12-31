using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>A position state that says what a test puts in it and remembers the times it was asked for.</summary>
internal unsafe struct EnbTestPositionState
{
    public EnbPositionState Base;
    public int KindValue;
    public EnbMatrix3D Transform;
    public Vector3 Position, Velocity, TurnRate;
    public uint TransformTime, PositionTime, VelocityTime, PeekTime;
    public int TransformCalls;

    private static readonly EnbPositionStateVt* s_table = MakeTable();

    private static EnbPositionStateVt* MakeTable()
    {
        var t = EnbPositionState.MakeTable(typeof(EnbTestPositionState));
        t->Kind = &Kind;
        t->GetTransform = &GetTransform;
        t->GetPosition = &GetPosition;
        t->GetVelocity = &GetVelocity;
        t->GetTurnRate = &GetTurnRate;
        t->PeekPosition = &PeekPosition;
        return t;
    }

    public static EnbTestPositionState* New(EnbMatrix3D transform)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbTestPositionState>();
        *self = default;
        self->Base.Vt = s_table;
        self->Transform = transform;
        return self;
    }

    /// <summary>The object gets the state in place of the one it has.</summary>
    public static void Give(EnbClientGameObject obj, EnbTestPositionState* state)
    {
        EnbPositionState.Delete(obj.PositionState);
        obj.PositionState = &state->Base;
    }

    private static int Kind(EnbPositionState* s) => ((EnbTestPositionState*)s)->KindValue;

    private static void GetTransform(EnbPositionState* s, EnbMatrix3D* result, uint time)
    {
        var self = (EnbTestPositionState*)s;
        self->TransformTime = time;
        self->TransformCalls++;
        *result = self->Transform;
    }

    private static void GetPosition(EnbPositionState* s, Vector3* result, uint time)
    {
        ((EnbTestPositionState*)s)->PositionTime = time;
        *result = ((EnbTestPositionState*)s)->Position;
    }

    private static void GetVelocity(EnbPositionState* s, Vector3* result, uint time)
    {
        ((EnbTestPositionState*)s)->VelocityTime = time;
        *result = ((EnbTestPositionState*)s)->Velocity;
    }

    private static void GetTurnRate(EnbPositionState* s, Vector3* result, uint time) => *result = ((EnbTestPositionState*)s)->TurnRate;

    private static void PeekPosition(EnbPositionState* s, Vector3* result, uint time)
    {
        ((EnbTestPositionState*)s)->PeekTime = time;
        *result = ((EnbTestPositionState*)s)->Position;
    }
}
