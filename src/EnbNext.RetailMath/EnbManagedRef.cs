using System.Runtime.InteropServices;

namespace EnbNext.RetailMath;

/// <summary>A class of the port that has retail's reference count (RefCountClass 00AE7FB0) and is a managed object. The count is
/// the object's own one; this only lets <see cref="EnbManagedRef"/> reach it.</summary>
public interface IEnbRefCounted
{
    /// <summary>Retail's inline add: count + 1.</summary>
    void AddRef();

    /// <summary>Retail's inline release: count - 1, and at 0 vt+0.</summary>
    void ReleaseRef();
}

/// <summary>A field of an object on the retail heap in which retail has a COUNTED pointer to an object whose class is managed in the
/// port. It holds one normal GC handle; 0 is retail's null. Never copy it with <c>=</c>: two fields would free one handle. <see
/// cref="MoveTo"/> moves it.</summary>
public struct EnbManagedRef
{
    private nint _handle;

    /// <summary>Whether retail's pointer is null.</summary>
    public readonly bool IsNull => _handle == 0;

    /// <summary>The object, or null.</summary>
    public readonly T? Get<T>() where T : class => _handle == 0 ? null : (T?)GCHandle.FromIntPtr(_handle).Target;

    /// <summary>The same where the field can hold nothing else, for what is read at every mesh of a picture: nobody asks what it is.</summary>
    public readonly T? Known<T>() where T : class => _handle == 0 ? null : GCHandle<T>.FromIntPtr(_handle).Target;

    /// <summary>A constructor's <c>field = 0</c>: what the memory held before is not looked at.</summary>
    public void Construct() => _handle = 0;

    /// <summary>Writes a pointer into a field that holds none, and counts it: <c>field = p; if (p) p->count += 1</c>. What the
    /// field held is not looked at, so it may be memory a constructor has not written yet.</summary>
    public void Take(IEnbRefCounted? value)
    {
        value?.AddRef();
        _handle = EnbManagedHandles.Make(value);
    }

    /// <summary>Writes a pointer whose count the caller already has and hands over (what a retail function that returns a counted
    /// pointer gave), without counting it again.</summary>
    public void TakeOver(IEnbRefCounted? value) => _handle = EnbManagedHandles.Make(value);

    /// <summary><c>if (field) { release; field = 0 }</c>: the field still names the object while its destructor runs, as in
    /// retail. A destructor that lets this very field go has freed its handle; what the field holds after it is freed, so no
    /// handle is freed twice.</summary>
    public void Release()
    {
        if (_handle == 0) return;
        ((IEnbRefCounted)GCHandle.FromIntPtr(_handle).Target!).ReleaseRef();
        nint handle = _handle;
        _handle = 0;
        if (handle != 0) EnbManagedHandles.Free(handle);
    }

    /// <summary>Retail's REF_PTR_SET: the new one is counted, the old one released, then the field written. The same object may stand
    /// on both sides.</summary>
    public void Set(IEnbRefCounted? value)
    {
        value?.AddRef();
        Release();
        _handle = EnbManagedHandles.Make(value);
    }

    /// <summary>The pointer goes to another field with its count, and this field is 0 after it. What the other field held is not
    /// looked at.</summary>
    public void MoveTo(out EnbManagedRef to)
    {
        nint handle = _handle;
        _handle = 0;
        to._handle = handle;
    }
}

/// <summary>The same for a pointer retail does NOT count: the object's count stays as it is. The owner still has to
/// <see cref="Clear"/> it where the field dies, or the handle stays.</summary>
public struct EnbManagedPointer
{
    private nint _handle;

    /// <summary>Whether retail's pointer is null.</summary>
    public readonly bool IsNull => _handle == 0;

    /// <summary>The object, or null.</summary>
    public readonly T? Get<T>() where T : class => _handle == 0 ? null : (T?)GCHandle.FromIntPtr(_handle).Target;

    /// <summary>The same where the field can hold nothing else, for what is read at every mesh of a picture: nobody asks what it is.</summary>
    public readonly T? Known<T>() where T : class => _handle == 0 ? null : GCHandle<T>.FromIntPtr(_handle).Target;

    /// <summary>A constructor's <c>field = 0</c>: what the memory held before is not looked at.</summary>
    public void Construct() => _handle = 0;

    /// <summary><c>field = p</c>. The field must have been constructed.</summary>
    public void Set(object? value)
    {
        nint handle = _handle;
        _handle = EnbManagedHandles.Make(value);
        if (handle != 0) EnbManagedHandles.Free(handle);
    }

    /// <summary><c>field = 0</c>, and where the owner is destructed.</summary>
    public void Clear() => Set(null);
}

/// <summary>Makes and frees the handles of <see cref="EnbManagedRef"/> and <see cref="EnbManagedPointer"/>, and counts them: a handle
/// that is never freed keeps its object for good. Any thread.</summary>
public static class EnbManagedHandles
{
    private static int s_live;
    private static EnbHandleSet? s_checked;

    /// <summary>The handles made and not freed yet, of the whole process.</summary>
    public static int Live => Volatile.Read(ref s_live);

    /// <summary>From here on a free of a handle that is not live throws: .NET itself would then give one handle to two fields without a
    /// word. The test projects ask for it when they are loaded, before the first handle is made; the game does not.</summary>
    /// <param name="room">So many handles may live before its list grows.</param>
    public static void Check(int room)
    {
        var list = new EnbHandleSet(room);
        if (Interlocked.CompareExchange(ref s_checked, list, null) is not null) list.Free();
    }

    internal static nint Make(object? value)
    {
        if (value == null) return 0;
        nint handle = GCHandle.ToIntPtr(GCHandle.Alloc(value));
        if (s_checked is { } live) lock (live) live.Add(handle);
        Interlocked.Increment(ref s_live);
        return handle;
    }

    internal static void Free(nint handle)
    {
        if (s_checked is { } live)
            lock (live)
                if (!live.Remove(handle)) throw new InvalidOperationException("A managed reference is freed that is not live: a field was copied or freed twice.");
        GCHandle.FromIntPtr(handle).Free();
        Interlocked.Decrement(ref s_live);
    }
}
