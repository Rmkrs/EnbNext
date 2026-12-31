using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>SlotDataClass (slot_data.cpp; 0x50 bytes, vtable 00AFD758, its count at +0x18 with the vtable 00AFD74C): what stands in the slots of a window, read from the AuxData of one object: two
/// lists of numbers, one for each slot, and an event when they change. The items (inv_data.cpp) and the skills (skill_data.cpp) are made from it. A window makes one when it is made. Managed: it
/// stands in the list of a game object; its two lists and its key are on the retail heap. Type: +0x18C.</summary>
public abstract unsafe class EnbSlotDataBase : EnbRefCountClass, IEnbSlotData
{
    /// <summary>The event's kinds: what a slot holds is new; the slots themselves are.</summary>
    public const int ContentsChanged = 1, SlotsChanged = 2;

    private sealed class Listener(EnbSlotDataBase owner) : EnbObjectUpdateListener
    {
        protected override void ObjectRemoved(EnbClientGameObject obj) => owner.OnObjectRemoved();
    }

    // +8: in the list of the object at +4.
    private readonly Listener _listener08;

    /// <summary>+4: the object it reads and listens to, not counted.</summary>
    public EnbClientGameObject? Object04;
    /// <summary>+0x20: the client.</summary>
    public IEnbInterfaceClient? Client20;
    /// <summary>+0x24: the object's AuxData; null until <see cref="Find1C"/> finds it.</summary>
    public EnbAuxDataObject* AuxData24;
    /// <summary>+0x30: what is in each slot that is shown (its place among those that passed the filter), -1 for an empty one; +0x40: the slot of the AuxData each one is.</summary>
    public EnbHeapVector<int> Items30, Keys40;

    /// <summary>Its address in retail: a block of the class's size.</summary>
    public nuint SignalKey { get; private set; }

    /// <summary>006A7420(client) (RET 4; raw). <paramref name="size"/>: retail's size of the class.</summary>
    protected EnbSlotDataBase(IEnbInterfaceClient? client, uint size)
    {
        _listener08 = new Listener(this);
        SignalKey = EnbSignalMap.NewKey(size);
        Client20 = client;
        Items30.Construct();
        Keys40.Construct();
    }

    /// <summary>006A7530: the lists freed, out of the object's list.</summary>
    protected override void Destruct()
    {
        Client20 = null;
        AuxData24 = null;
        Keys40.Destruct();
        Items30.Destruct();
        _listener08.Listen(null);
        EnbSignalMap.FreeKey(SignalKey);
        SignalKey = 0;
        base.Destruct();
    }

    /// <summary>vt+8 0057DBF0(object) (RET 4; raw): that object from now on, or none.</summary>
    public void Listen(EnbClientGameObject? obj)
    {
        Object04 = obj;
        _listener08.Listen(obj);
    }

    /// <summary>vt+4 0057DC20 (RET 4; raw): the object goes.</summary>
    private void OnObjectRemoved()
    {
        Lose();
        Listen(null);
    }

    /// <summary>vt+0xC 006A76A0 (raw): nothing to read any more, no slots.</summary>
    public virtual void Lose()
    {
        AuxData24 = null;
        Listen(null);
        Clear();
        Tell(SlotsChanged);
    }

    /// <summary>vt+0x18: what it reads has changed since the last frame.</summary>
    public abstract bool IsNew18();
    /// <summary>vt+0x1C: looks for the object, listens to it (vt+8) and takes its AuxData; null: not there yet.</summary>
    protected abstract EnbAuxDataObject* Find1C();
    /// <summary>vt+0x20: the lists made anew; true: other slots than before.</summary>
    protected abstract bool Fill20();

    /// <summary>vt+0x24 006A7A40 (raw): both lists empty; their blocks stay.</summary>
    public virtual void Clear()
    {
        Items30.Clear();
        Keys40.Clear();
    }

    /// <summary>006A7730 (raw): once a frame; true when it told of a change.</summary>
    public bool Step()
    {
        if (AuxData24 == null)
        {
            AuxData24 = Find1C();
            if (AuxData24 == null) return false;
        }
        else if (!IsNew18()) return false;
        Tell(Fill20() ? SlotsChanged : ContentsChanged);
        return true;
    }

    /// <summary>RefreshSlotData 006A7860 (raw): looked for and read anew, at once.</summary>
    public void Refresh()
    {
        AuxData24 = null;
        Listen(null);
        Clear();
        Step();
    }

    private void Tell(int kind)
    {
        var e = new EnbSlotDataChangeEvent { Kind = kind };
        EnbSlotSignals.Map.Emit(SignalKey, this, ref e);
    }

    /// <summary>GetSlotKeyCount 006A7990.</summary>
    public int GetSlotCount() => Keys40.Count;

    /// <summary>006A79C0(slot) (RET 4; raw): -1 behind the end.</summary>
    public int GetItem(int slot) => (uint)slot < (uint)Items30.Count ? Items30[slot] : -1;

    /// <summary>GetSlotKeyByIndex 006A7A00(slot) (RET 4; raw): -1 behind the end.</summary>
    public int GetKey(int slot) => (uint)slot < (uint)Keys40.Count ? Keys40[slot] : -1;
}
