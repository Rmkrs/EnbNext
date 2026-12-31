using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The vtable of a position state (postate.cpp; base 00B00768; 12 slots; the names are this port's).</summary>
public unsafe struct EnbPositionStateVt
{
    /// <summary>+0</summary>
    public delegate*<EnbPositionState*, byte, void*> Delete;
    /// <summary>+4: the kind; 0xC, 0xD and 0xE are not held inside the sector (006F4610).</summary>
    public delegate*<EnbPositionState*, int> Kind;
    /// <summary>+8 (result, time)</summary>
    public delegate*<EnbPositionState*, EnbMatrix3D*, uint, void> GetTransform;
    /// <summary>+0xC</summary>
    public delegate*<EnbPositionState*, Vector3*, uint, void> GetPosition;
    /// <summary>+0x10: per ms.</summary>
    public delegate*<EnbPositionState*, Vector3*, uint, void> GetVelocity;
    /// <summary>+0x14: per ms; z is the yaw's (006F3ED0, 006F4290).</summary>
    public delegate*<EnbPositionState*, Vector3*, uint, void> GetTurnRate;
    /// <summary>+0x18: the angles the turn ends at.</summary>
    public delegate*<EnbPositionState*, Vector3*, uint, void> GetTurnTarget;
    /// <summary>+0x1C / +0x20: as +0xC / +8, without the state moving on.</summary>
    public delegate*<EnbPositionState*, Vector3*, uint, void> PeekPosition;
    /// <summary>+0x20</summary>
    public delegate*<EnbPositionState*, EnbMatrix3D*, uint, void> PeekTransform;
    /// <summary>+0x24 / +0x28: the state that was there before this one.</summary>
    public delegate*<EnbPositionState*, EnbPositionState*, void> SetPrevious;
    /// <summary>+0x28</summary>
    public delegate*<EnbPositionState*, EnbPositionState*> GetPrevious;
    /// <summary>+0x2C: whether it can have one.</summary>
    public delegate*<EnbPositionState*, bool> KeepsPrevious;
}

/// <summary>What a game object has at +0x98 and owns: it answers where the object is (postate.cpp, base vtable 00B00768). On the retail
/// heap; the positional packets make and change it.</summary>
public unsafe struct EnbPositionState
{
    /// <summary>+0</summary>
    public EnbPositionStateVt* Vt;

    /// <summary>It goes, and what stands behind it. Not as in retail, which loses that: a camera leaves the ship on its line with the state from before behind it, the one of the gate even a line on a line,
    /// until the sector is left or a packet brings another state.</summary>
    public static void DeleteAll(EnbPositionState* self)
    {
        while (self != null)
        {
            var previous = self->Vt->KeepsPrevious(self) ? self->Vt->GetPrevious(self) : null;
            Delete(self);
            self = previous;
        }
    }

    /// <summary>vt+0(1); nothing for null.</summary>
    public static void Delete(EnbPositionState* self)
    {
        if (self != null) self->Vt->Delete(self, 1);
    }

    /// <summary>The slots a class keeps from 00B00768; +4 to +0x14 are always its own.</summary>
    internal static EnbPositionStateVt* MakeTable(Type owner)
    {
        var t = EnbRetailHeap.StaticTable<EnbPositionStateVt>(owner);
        Fill(t);
        return t;
    }

    /// <summary>As <see cref="MakeTable"/>, for a table that lies in a larger one.</summary>
    internal static void Fill(EnbPositionStateVt* t)
    {
        t->Delete = &DeletePlain;
        t->GetTurnTarget = &Zero;
        t->PeekPosition = &PositionItself;
        t->PeekTransform = &TransformItself;
        t->SetPrevious = &NoPrevious;
        t->GetPrevious = &NoPrevious;
        t->KeepsPrevious = &No;
    }

    /// <summary>006F2FB0, 006F2F60 and the destructor of every state that owns nothing.</summary>
    internal static void* DeletePlain(EnbPositionState* self, byte flags)
    {
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    /// <summary>006F2D40, 006F2EA0, 006F2ED0, 006F2F00</summary>
    internal static void Zero(EnbPositionState* self, Vector3* result, uint time) => *result = Vector3.Zero;
    /// <summary>006F2D70</summary>
    private static void PositionItself(EnbPositionState* self, Vector3* result, uint time) => self->Vt->GetPosition(self, result, time);
    /// <summary>006F2DA0</summary>
    private static void TransformItself(EnbPositionState* self, EnbMatrix3D* result, uint time) => self->Vt->GetTransform(self, result, time);
    /// <summary>006F2DD0</summary>
    private static void NoPrevious(EnbPositionState* self, EnbPositionState* previous) { }
    /// <summary>006F2DF0</summary>
    private static EnbPositionState* NoPrevious(EnbPositionState* self) => null;
    /// <summary>006F2E10</summary>
    private static bool No(EnbPositionState* self) => false;
    /// <summary>007182E0, 00718690, 00718EA0</summary>
    internal static bool Yes(EnbPositionState* self) => true;

    /// <summary>Inline at every use: each part times 00447C40 of the squared length, which the caller adds up in its own order; as it is when
    /// that is 0 or unordered (TEST AH,0x40).</summary>
    internal static Vector3 Normalized(float x, float y, float z, float length2)
    {
        if (length2 == 0f || float.IsNaN(length2)) return new Vector3(x, y, z);
        float k = EnbCollisionMath.InvSqrt(length2);
        return new Vector3(x * k, y * k, z * k);
    }
}

/// <summary>The state an object is made with (006F2820; 4 bytes, vtable 00B006B8): it stands at the origin.</summary>
public unsafe struct EnbNullPositionState
{
    /// <summary>+0</summary>
    public EnbPositionState Base;

    private static readonly EnbPositionStateVt* s_table = MakeTable();

    private static EnbPositionStateVt* MakeTable()
    {
        var t = EnbPositionState.MakeTable(typeof(EnbNullPositionState));
        t->Kind = &Kind;
        t->GetTransform = &GetTransform;
        t->GetPosition = &EnbPositionState.Zero;
        t->GetVelocity = &EnbPositionState.Zero;
        t->GetTurnRate = &EnbPositionState.Zero;
        return t;
    }

    public static EnbPositionState* New()
    {
        var self = EnbRetailHeap.AllocateMemory<EnbNullPositionState>();
        self->Base.Vt = s_table;
        return &self->Base;
    }

    /// <summary>006F2E30</summary>
    private static int Kind(EnbPositionState* self) => 0;

    /// <summary>006F2E50</summary>
    private static void GetTransform(EnbPositionState* self, EnbMatrix3D* result, uint time) => *result = EnbMatrix3D.Identity;
}
