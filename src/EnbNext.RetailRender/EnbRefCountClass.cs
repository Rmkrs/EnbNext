using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>RefCountClass (vtable 00AE7FB0, the last vtable every walled destructor writes): +0x04 the reference count,
/// 1 after the constructor. Every walled vtable's vt+0 is 0045CC10 (Delete_This: vt+4(1)) and vt+4 is the class's
/// scalar deleting destructor (its destructor body, then FreeMemory when the flag's bit 0 is set). Retail's release is
/// inline at every site: <c>if (--obj-&gt;+4 == 0) obj-&gt;vt[0]()</c>; its add is <c>obj-&gt;+4 += 1</c>.</summary>
public abstract class EnbRefCountClass : IEnbRefCounted
{
    /// <summary>+0x04: 1 after the constructor.</summary>
    public int RefCount = 1;

    /// <summary>FreeMemory of the scalar deleting destructor: the object is gone in retail; nothing may use it after.</summary>
    public bool Freed { get; private set; }

    /// <summary>The inline add: +0x04 + 1.</summary>
    public void AddRef() => RefCount++;

    /// <summary>The inline release: +0x04 - 1, and at 0 vt+0 (Delete_This).</summary>
    public void ReleaseRef()
    {
        if (--RefCount == 0) DeleteThis();
    }

    /// <summary>vt+0 0045CC10 (Delete_This): vt+4(1).</summary>
    public void DeleteThis() => ScalarDeletingDestructor(1);

    /// <summary>vt+4: the destructor body (<see cref="Destruct"/>), then FreeMemory when (flags &amp; 1).</summary>
    public void ScalarDeletingDestructor(byte flags)
    {
        Destruct();
        if ((flags & 1) != 0) Freed = true;
    }

    /// <summary>The class's destructor body, in retail's order. The base (00AE7FB0) has none.</summary>
    protected virtual void Destruct() { }
}
