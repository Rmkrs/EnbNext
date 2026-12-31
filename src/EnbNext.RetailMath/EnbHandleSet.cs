using System.Runtime.InteropServices;

namespace EnbNext.RetailMath;

/// <summary>The live handles of <see cref="EnbManagedHandles.Check"/>, a set of numbers that are not 0. It is a tool of the tests and lies outside the GC heap: a set of the BCL grew now and then in the middle of a test that
/// counts the bytes of its thread (58 MB at 1.4 million handles). Places are looked for one after the other from the hash on; what is taken out leaves no gap. Not for two threads at once.</summary>
internal sealed unsafe class EnbHandleSet
{
    private nint* _places;
    private nuint _mask;
    private nuint _count;

    public EnbHandleSet(int room) => Take(Math.Max(16, System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Math.Max(room, 1)) * 2ul));

    public long Count => (long)_count;

    private void Take(ulong places)
    {
        _places = (nint*)NativeMemory.AllocZeroed((nuint)places, (nuint)sizeof(nint));
        _mask = (nuint)places - 1;
    }

    private nuint PlaceOf(nint handle) => (nuint)((ulong)handle * 0x9E3779B97F4A7C15 >> 20) & _mask;

    public bool Add(nint handle)
    {
        if ((_count + 1) * 2 > _mask + 1) Grow();
        nuint i = PlaceOf(handle);
        for (; _places[i] != 0; i = i + 1 & _mask)
            if (_places[i] == handle) return false;
        _places[i] = handle;
        _count++;
        return true;
    }

    public bool Remove(nint handle)
    {
        nuint i = PlaceOf(handle);
        for (; _places[i] != handle; i = i + 1 & _mask)
            if (_places[i] == 0) return false;
        // What stands behind it and would not be found over the gap comes forward.
        for (nuint next = i + 1 & _mask; _places[next] != 0; next = next + 1 & _mask)
        {
            nuint home = PlaceOf(_places[next]);
            if ((next - home & _mask) < (next - i & _mask)) continue;
            _places[i] = _places[next];
            i = next;
        }

        _places[i] = 0;
        _count--;
        return true;
    }

    private void Grow()
    {
        var (before, places) = ((nint)_places, _mask + 1);
        Take(places * 2);
        _count = 0;
        for (nuint i = 0; i < places; i++)
            if (((nint*)before)[i] != 0) Add(((nint*)before)[i]);
        NativeMemory.Free((void*)before);
    }

    /// <summary>The memory; nothing after it.</summary>
    public void Free()
    {
        NativeMemory.Free(_places);
        _places = null;
    }
}
