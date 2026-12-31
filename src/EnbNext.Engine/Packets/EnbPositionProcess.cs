using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine.Packets;

/// <summary>What the handlers of the positional packets share (client/cpacket.cpp): the finite test, and how the position state (+0x98) of an object is made
/// or changed. <para>Three things are not in retail (<see cref="EnbPositionUpdateChecks"/>): an update whose time is far ahead of the client's, or whose
/// offset is too large, and one that would make a ring of objects, leave the object the state it has; and a ship's or a component's update of long ago is
/// taken as one of an hour ago. A refused update does all that retail does before it comes to the state, because that is what puts a wrong offset right: it
/// counts for the player's own ship, and for a drift of its own (<see cref="EnbClientBase.CountDrift"/>).</para></summary>
internal static unsafe class EnbPositionProcess
{
    /// <summary>The kinds of the states (vt+4).</summary>
    public const int Fixed = 1, Simple = 3, LocalPlayer = 4, Planet = 5, Ship = 8, Component = 0xB;

    /// <summary>00447BF0 for each number, as it is inline and called in the handlers.</summary>
    public static bool AreFinite(float* numbers, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if ((*(uint*)(numbers + i) & 0x7F800000) == 0x7F800000) return false;
        }
        return true;
    }

    /// <summary>The object's state of the kind changed, or another one deleted and a new one made. (The new one first, not as in retail: when it cannot be made the object keeps the place it has. An object that rests is stepped again: <see cref="EnbObjectFaults"/>.)</summary>
    public static void Put<T>(EnbClientGameObject obj, int kind, EnbClientBase client, T* data,
        delegate*<EnbPositionState*, EnbClientBase, T*, void> update, delegate*<EnbClientBase, T*, EnbPositionState*> make) where T : unmanaged
    {
        EnbObjectFaults.Wake(obj);
        var state = obj.PositionState;
        if (state != null && state->Vt->Kind(state) == kind)
        {
            update(state, client, data);
            return;
        }
        var made = make(client, data);
        obj.DropPositionStates();
        obj.PositionState = made;
    }

    /// <summary>The same for ships (packets 0x3E and 0x41): a state that keeps the one before it (vt+0x2C, a jump along a line for one)
    /// stays, and that one is changed or made anew.</summary>
    public static void PutUnder<T>(EnbClientGameObject obj, int kind, EnbClientBase client, T* data,
        delegate*<EnbPositionState*, EnbClientBase, T*, void> update, delegate*<EnbClientBase, T*, EnbPositionState*> make) where T : unmanaged
    {
        var state = obj.PositionState;
        if (state == null || state->Vt->Kind(state) == kind || !state->Vt->KeepsPrevious(state))
        {
            Put(obj, kind, client, data, update, make);
            return;
        }
        EnbObjectFaults.Wake(obj);
        var previous = state->Vt->GetPrevious(state);
        if (previous != null)
        {
            if (previous->Vt->Kind(previous) == kind)
            {
                update(previous, client, data);
                return;
            }
        }
        var made = make(client, data);
        if (previous != null) EnbPositionState.DeleteAll(previous);
        state->Vt->SetPrevious(state, made);
    }
}
