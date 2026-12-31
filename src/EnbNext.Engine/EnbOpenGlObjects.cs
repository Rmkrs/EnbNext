using System.Runtime.InteropServices;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Engine;

/// <summary>A texture, cube texture or buffer of the adapter: its bytes are its own, only its GL side is the context's.</summary>
internal interface IEnbOpenGlObject
{
    /// <summary>Its place in <see cref="EnbOpenGlObjects"/>, which alone sets it.</summary>
    int Place { get; set; }

    /// <summary>Makes the GL side: at the start, and again on another context, there with the contents.</summary>
    void MakeGl(EnbGlApi gl);
}

/// <summary>All that a device has on its GL context, for the day when that context is gone: Direct3D 8 gives a managed resource back
/// by itself after a Reset, from the copy that it has in memory, and the client counts on it. Here each object has that copy (the
/// bytes that Lock hands out), and this list makes their GL side again.
/// <para>It does not keep them: one that nobody released still goes with the garbage collector, and its place at the next look.</para></summary>
internal sealed class EnbOpenGlObjects(EnbGlApi gl)
{
    private readonly List<GCHandle> _objects = [];
    private int _look = 256;

    /// <summary>The context's entry points.</summary>
    internal EnbGlApi Gl { get; private set; } = gl;

    /// <summary>What the context has from the adapter.</summary>
    internal EnbOpenGlSent Sent { get; } = new();

    /// <summary>The context that the names belong to is gone and nothing is made on the new one yet: a name must not be deleted, bound
    /// or written, for on the new one it is nobody's, or another's.</summary>
    internal bool Gone { get; private set; }

    internal int Count
    {
        get
        {
            Look();
            return _objects.Count;
        }
    }

    internal void Add(IEnbOpenGlObject made)
    {
        if (_objects.Count >= _look)
        {
            Look();
            _look = Math.Max(256, _objects.Count * 2);
        }
        made.Place = _objects.Count;
        _objects.Add(GCHandle.Alloc(made, GCHandleType.Weak));
        if (!Gone) made.MakeGl(Gl);
    }

    // The places of those that are no more go.
    private void Look()
    {
        for (int i = _objects.Count - 1; i >= 0; i--)
            if (_objects[i].Target is null) TakeOut(i);
    }

    private void TakeOut(int place)
    {
        _objects[place].Free();
        int last = _objects.Count - 1;
        if (place != last)
        {
            _objects[place] = _objects[last];
            if (_objects[place].Target is IEnbOpenGlObject moved) moved.Place = place;
        }
        _objects.RemoveAt(last);
    }

    /// <summary>At its last Release.</summary>
    internal void Remove(IEnbOpenGlObject released) => TakeOut(released.Place);

    /// <summary>There is another context, bound now; the old one's names are nothing any more.</summary>
    internal void Leave(EnbGlApi next) {
        (Gl, Gone) = (next, true);
        Sent.Forget();
    }

    // The list goes with its device; the handles are the process's.
    ~EnbOpenGlObjects()
    {
        foreach (var handle in _objects) handle.Free();
    }

    /// <summary>The GL side of all of them on the new context.</summary>
    internal void MakeAgain()
    {
        Gone = false;
        Sent.Forget();
        foreach (var handle in _objects) (handle.Target as IEnbOpenGlObject)?.MakeGl(Gl);
    }
}
