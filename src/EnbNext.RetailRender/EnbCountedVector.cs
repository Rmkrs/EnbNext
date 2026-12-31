using System.Runtime.CompilerServices;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>What a slot with an <see cref="EnbManagedRef"/> needs where retail writes or drops a counted pointer without counting: for
/// that moment it is an <see cref="EnbManagedPointer"/>, which is the same one handle.</summary>
public static class EnbCountedSlot
{
    /// <summary>The slot's memory goes, or is written over, without a release: the object is not touched, the handle is freed.</summary>
    public static void Forget(ref EnbManagedRef slot) => Unsafe.As<EnbManagedRef, EnbManagedPointer>(ref slot).Clear();

    /// <summary>Retail's plain <c>slot = p</c>: neither the old object nor the new one is counted.</summary>
    public static void Store(ref EnbManagedRef slot, IEnbRefCounted? value) => Unsafe.As<EnbManagedRef, EnbManagedPointer>(ref slot).Set(value);
}

/// <summary>A pointer to a DynamicVectorClass of counted pointers inside an object on the retail heap (00B11A80, 00B11A68: the vertex
/// materials and the textures of a material info). As in retail the vector itself counts nothing: who adds a pointer has
/// counted it, and a slot is written over without a release. A slot nothing was stored in is null; retail's holds what the
/// memory held.</summary>
public readonly unsafe struct EnbCountedVector<T> where T : EnbRefCountClass
{
    private readonly EnbHeapDynamicVector<EnbManagedRef>* _vector;

    internal EnbCountedVector(EnbHeapDynamicVector<EnbManagedRef>* vector) => _vector = vector;

    /// <summary>+0x10.</summary>
    public int Count => _vector->ActiveCount;
    /// <summary>+8.</summary>
    public int VectorMax => _vector->VectorMax;
    /// <summary>+0xC.</summary>
    public bool IsValid => _vector->IsValid;
    /// <summary>+0xD.</summary>
    public ref bool IsAllocated => ref _vector->IsAllocated;
    /// <summary>+0x14.</summary>
    public ref int GrowthStep => ref _vector->GrowthStep;
    /// <summary>Whether +4 is set.</summary>
    public bool HasBlock => _vector->Vector != null;

    // Without a block it is retail's null read.
    private ref EnbManagedRef Slot(int i)
    {
        if (_vector->Vector == null) return ref *_vector->Vector;
        return ref new Span<EnbManagedRef>(_vector->Vector, _vector->VectorMax)[i];
    }

    /// <summary>The object of the slot at i, no reference taken; also of the spare capacity.</summary>
    public T this[int i] => Slot(i).Get<T>()!;

    /// <summary>A plain write into the slot at i, also of the spare capacity (00495FD0): nothing is counted.</summary>
    public void Store(int i, T? value) => EnbCountedSlot.Store(ref Slot(i), value);

    /// <summary>The object of the slot released when there is one, the slot 0.</summary>
    public void ReleaseSlot(int i) => Slot(i).Release();

    /// <summary>The add; the reference the caller counted goes with the pointer. False when the vector cannot grow: then nothing
    /// is stored and the reference stays with the object.</summary>
    public bool Add(T? value)
    {
        var slot = default(EnbManagedRef);
        slot.TakeOver(value);
        int count = _vector->ActiveCount, max = _vector->VectorMax;
        if (count < max) EnbCountedSlot.Forget(ref _vector->Vector[count]);
        if (!_vector->Add(slot))
        {
            EnbCountedSlot.Forget(ref slot);
            return false;
        }
        for (int i = Math.Max(max, count + 1); i < _vector->VectorMax; i++) _vector->Vector[i].Construct();
        return true;
    }

    /// <summary>vt+8: the slots that do not go along are dropped without a release.</summary>
    public bool Resize(int n)
    {
        int max = _vector->VectorMax;
        for (int i = Math.Max(n, 0); i < max; i++) EnbCountedSlot.Forget(ref _vector->Vector[i]);
        _vector->Resize(n);
        for (int i = max; i < _vector->VectorMax; i++) _vector->Vector[i].Construct();
        return true;
    }

    /// <summary>vt+0xC: the slots are dropped without a release.</summary>
    public void Clear()
    {
        ForgetAll();
        _vector->Clear();
    }

    internal void Free()
    {
        ForgetAll();
        _vector->Destruct();
    }

    private void ForgetAll()
    {
        if (_vector->Vector == null) return;
        for (int i = 0; i < _vector->VectorMax; i++) EnbCountedSlot.Forget(ref _vector->Vector[i]);
    }

    /// <summary>The slots below the count, in order, without an object.</summary>
    public Enumerator GetEnumerator() => new(this);

    /// <summary>The objects as a managed array.</summary>
    public T[] ToArray()
    {
        var items = new T[Count];
        for (int i = 0; i < items.Length; i++) items[i] = this[i];
        return items;
    }

    /// <summary>Walks the slots below the count.</summary>
    public struct Enumerator
    {
        private readonly EnbCountedVector<T> _of;
        private int _index;
        internal Enumerator(EnbCountedVector<T> of) { _of = of; _index = -1; }
        public readonly T Current => _of[_index];
        public bool MoveNext() => ++_index < _of.Count;
    }
}

/// <summary>A pointer to a row of counted pointers inside an object on the retail heap (the textures and the vertex materials of a
/// material description).</summary>
public readonly unsafe struct EnbCountedSlots<T> where T : EnbRefCountClass
{
    private readonly EnbManagedRef* _slots;

    internal EnbCountedSlots(EnbManagedRef* slots, int length)
    {
        _slots = slots;
        Length = length;
    }

    /// <summary>The number of slots.</summary>
    public int Length { get; }

    private Span<EnbManagedRef> Slots => new(_slots, Length);

    /// <summary>The object of the slot, no reference taken.</summary>
    public T? this[int i] => Slots[i].Get<T>();

    /// <summary>The new one counted, the old one released, then the slot written.</summary>
    public void Set(int i, T? value) => Slots[i].Set(value);

    /// <summary>A plain write: the caller has counted the object and hands that count over; what the slot held is not
    /// released.</summary>
    public void Store(int i, T? value) => EnbCountedSlot.Store(ref Slots[i], value);

    /// <summary>The object released when there is one, the slot 0.</summary>
    public void Release(int i) => Slots[i].Release();

    /// <summary>The objects as a managed array.</summary>
    public T?[] ToArray()
    {
        var items = new T?[Length];
        for (int i = 0; i < items.Length; i++) items[i] = this[i];
        return items;
    }
}
