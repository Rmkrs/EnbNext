using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The base of the position states that own a state node (postate.cpp, vtable 00B027A0): they answer with what the node says. The
/// constructor of the base alone (00715620) has no caller.</summary>
public unsafe struct EnbOwnedPositionState
{
    /// <summary>+0</summary>
    public EnbPositionState Base;
    /// <summary>+4: its own.</summary>
    public EnbSpatialState* State;

    /// <summary>The slots of 00B027A0; the kind is the class's own.</summary>
    internal static void Fill(EnbPositionStateVt* t)
    {
        EnbPositionState.Fill(t);
        t->Delete = &DeleteThis;
        t->GetTransform = &GetTransform;
        t->GetPosition = &GetPosition;
        t->GetVelocity = &GetVelocity;
        t->GetTurnRate = &GetTurnRate;
        t->GetTurnTarget = &GetTurnTarget;
        t->PeekPosition = &PeekPosition;
        t->PeekTransform = &PeekTransform;
    }

    /// <summary>00715670; the same body in 00715BA0, 00715DE0, 00716000, 00717140 and 00718000.</summary>
    internal static void* DeleteThis(EnbPositionState* s, byte flags)
    {
        var self = (EnbOwnedPositionState*)s;
        EnbSpatialState.Delete(self->State);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return s;
    }

    // The start of every question that moves the state on: a node that is over is replaced by the one that follows it.
    internal static EnbSpatialState* Resolve(EnbOwnedPositionState* self, uint time)
        => self->State = self->State->Vt->Resolve(self->State, time);

    /// <summary>007156F0, and 00716CA0 with the time already set back.</summary>
    internal static void GetTransform(EnbPositionState* s, EnbMatrix3D* result, uint time)
    {
        var self = (EnbOwnedPositionState*)s;
        if (self->State == null)
        {
            *result = EnbMatrix3D.Identity;
            return;
        }
        Vector3 position;
        Quaternion orientation;
        var node = Resolve(self, time);
        node->Vt->Sample(node, time, &position, &orientation, null, null, null, false);
        *result = EnbSpatialKey.Place(orientation, position);
    }

    /// <summary>00715800, and 00716B50 with the time already set back.</summary>
    internal static void GetPosition(EnbPositionState* s, Vector3* result, uint time)
    {
        var self = (EnbOwnedPositionState*)s;
        if (self->State == null)
        {
            *result = Vector3.Zero;
            return;
        }
        var node = Resolve(self, time);
        node->Vt->GetPosition(node, result, time);
    }

    /// <summary>00715850, and 00716BC0 with the time already set back.</summary>
    internal static void GetVelocity(EnbPositionState* s, Vector3* result, uint time)
    {
        var self = (EnbOwnedPositionState*)s;
        if (self->State == null)
        {
            *result = Vector3.Zero;
            return;
        }
        var node = Resolve(self, time);
        node->Vt->GetVelocity(node, result, time);
    }

    /// <summary>007158A0, and 00716C30 with the time already set back.</summary>
    internal static void GetTurnRate(EnbPositionState* s, Vector3* result, uint time)
    {
        var self = (EnbOwnedPositionState*)s;
        if (self->State == null)
        {
            *result = Vector3.Zero;
            return;
        }
        var node = Resolve(self, time);
        node->Vt->GetTurnRate(node, result, time);
    }

    /// <summary>007158F0: the ships have it too, so there the time is not set back.</summary>
    private static void GetTurnTarget(EnbPositionState* s, Vector3* result, uint time)
    {
        var node = ((EnbOwnedPositionState*)s)->State;
        if (node == null) *result = Vector3.Zero;
        else node->Vt->GetTurnTarget(node, result, time);
    }

    /// <summary>00715930, and 00716DC0 with the time already set back: asked ahead, and no node is replaced.</summary>
    internal static void PeekPosition(EnbPositionState* s, Vector3* result, uint time)
    {
        Vector3 position = default;
        var node = ((EnbOwnedPositionState*)s)->State;
        if (node != null) node->Vt->Sample(node, time, &position, null, null, null, null, true);
        *result = position;
    }

    /// <summary>007159C0, and 00716E60 with the time already set back.</summary>
    internal static void PeekTransform(EnbPositionState* s, EnbMatrix3D* result, uint time)
    {
        var node = ((EnbOwnedPositionState*)s)->State;
        if (node == null)
        {
            *result = EnbMatrix3D.Identity;
            return;
        }
        Vector3 position;
        Quaternion orientation;
        node->Vt->Sample(node, time, &position, &orientation, null, null, null, true);
        *result = EnbSpatialKey.Place(orientation, position);
    }
}

/// <summary>The state of the simple update, packet 0x0008 (8 bytes, vtable 00B027DC, kind 3).</summary>
public unsafe struct EnbSimplePositionState
{
    /// <summary>+0, +4</summary>
    public EnbOwnedPositionState Owned;

    private static readonly EnbPositionStateVt* s_table = MakeTable();

    private static EnbPositionStateVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbPositionStateVt>(typeof(EnbSimplePositionState));
        EnbOwnedPositionState.Fill(t);
        t->Kind = &Kind;
        return t;
    }

    /// <summary>SimplePositionalUpdateControllerCtor 00715AB0</summary>
    public static EnbPositionState* New(EnbSimplePositionalData* data)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbSimplePositionState>();
        self->Owned.Base.Vt = s_table;
        self->Owned.State = EnbSimpleSpatialState.New(data);
        return &self->Owned.Base;
    }

    /// <summary>00715B50</summary>
    private static int Kind(EnbPositionState* s) => 3;

    /// <summary>UpdateSimplePositionalInterpolatorFromPacket 00715C20: over to the new update in 2 s, from the update's time on.</summary>
    public static void Update(EnbPositionState* s, EnbSimplePositionalData* data)
    {
        var self = (EnbSimplePositionState*)s;
        self->Owned.State = EnbSpatialTransition.New(self->Owned.State, EnbSimpleSpatialState.New(data), data->Time, data->Time + 2000);
    }
}

/// <summary>The state of a planet's update (0xC bytes, vtable 00B02818, kind 5).</summary>
public unsafe struct EnbPlanetPositionState
{
    /// <summary>+0, +4</summary>
    public EnbOwnedPositionState Owned;
    /// <summary>+8: the client (<see cref="EnbClientBase.Address"/>).</summary>
    public nint Client;

    private static readonly EnbPositionStateVt* s_table = MakeTable();

    private static EnbPositionStateVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbPositionStateVt>(typeof(EnbPlanetPositionState));
        EnbOwnedPositionState.Fill(t);
        t->Kind = &Kind;
        return t;
    }

    /// <summary>00715CF0</summary>
    public static EnbPositionState* New(EnbPlanetPositionalData* data, nint client)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbPlanetPositionState>();
        self->Client = client;
        self->Owned.Base.Vt = s_table;
        self->Owned.State = EnbPlanetSpatialState.New(data, client);
        return &self->Owned.Base;
    }

    /// <summary>00715D90</summary>
    private static int Kind(EnbPositionState* s) => 5;

    /// <summary>00715E60: the old node goes first, then the new one is made; the planet jumps.</summary>
    public static void Update(EnbPositionState* s, EnbPlanetPositionalData* data)
    {
        var self = (EnbPlanetPositionState*)s;
        EnbSpatialState.Delete(self->Owned.State);
        self->Owned.State = null;
        self->Owned.State = EnbPlanetSpatialState.New(data, self->Client);
    }
}

/// <summary>The state of a loose part, a component (0x10 bytes, vtable 00B028F0, kind 0xB).</summary>
public unsafe struct EnbComponentPositionState
{
    /// <summary>+0, +4</summary>
    public EnbOwnedPositionState Owned;
    /// <summary>+8 / +0xC: +0x4C and +0x50 of the last update.</summary>
    public uint PulledToObjectId, Word50;

    private static readonly EnbPositionStateVt* s_table = MakeTable();

    private static EnbPositionStateVt* MakeTable()
    {
        var t = EnbRetailHeap.StaticTable<EnbPositionStateVt>(typeof(EnbComponentPositionState));
        EnbOwnedPositionState.Fill(t);
        t->Kind = &Kind;
        return t;
    }

    /// <summary>00717EF0</summary>
    public static EnbPositionState* New(EnbComponentPositionalData* data, nint client)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbComponentPositionState>();
        self->Owned.Base.Vt = s_table;
        self->Owned.State = EnbKeyframedSpatialState.New(data, client);
        self->PulledToObjectId = data->PulledToObjectId;
        self->Word50 = data->Word50;
        return &self->Owned.Base;
    }

    /// <summary>00717FB0</summary>
    private static int Kind(EnbPositionState* s) => 0xB;

    /// <summary>00718080: over to the new update in 250 ms, from the update's time on.</summary>
    public static void Update(EnbPositionState* s, EnbComponentPositionalData* data, nint client)
    {
        var self = (EnbComponentPositionState*)s;
        self->Owned.State = EnbSpatialTransition.New(self->Owned.State, EnbKeyframedSpatialState.New(data, client), data->Time, data->Time + 250);
        self->PulledToObjectId = data->PulledToObjectId;
        self->Word50 = data->Word50;
    }
}
