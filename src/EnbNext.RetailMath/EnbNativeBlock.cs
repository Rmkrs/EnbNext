using System.Buffers;
using System.Runtime.InteropServices;

namespace EnbNext.RetailMath;

/// <summary>One block of memory of the system's own, for what in retail belongs to Direct3D (the levels of a texture, the contents of a vertex or index buffer) or to its file
/// layer, and not to the game's heap: made with its owner, exactly as large as asked for, freed by the owner's last release and by nobody else. Without memory there is no block, and the owner answers
/// as Direct3D does (D3DERR_OUTOFVIDEOMEMORY: retail lets old textures go and asks again) or as a file that cannot be read. The garbage collector neither moves nor scans it.
/// After Free it has no bytes: a Memory somebody kept throws then, it does not read what is no longer there. It has no finalizer (a Span
/// may still look at it then); an owner that can be dropped without its release has one.</summary>
public sealed unsafe class EnbNativeBlock : MemoryManager<byte>
{
    private byte* _bytes;
    [ThreadStatic] private static int s_live, s_made;

    /// <summary>How many blocks this thread has made and not freed.</summary>
    public static int LiveOfThread => s_live;

    /// <summary>How many this thread has made since it began (a texture or a buffer that is made in a frame counts here).</summary>
    public static int MadeByThread => s_made;

    private EnbNativeBlock(byte* bytes, int length)
    {
        _bytes = bytes;
        Length = length;
    }

    /// <summary>The bytes it has; 0 after Free.</summary>
    public int Length { get; private set; }

    /// <summary>The first byte.</summary>
    public byte* Pointer => _bytes;

    /// <summary>A block of zeroes, or none when it is no size (below 1, above 2 GB) or the system has no memory for it.</summary>
    public static EnbNativeBlock? TryMake(long length)
    {
        if (length is <= 0 or > int.MaxValue) return null;
        void* bytes;
        try { bytes = NativeMemory.AllocZeroed((nuint)length); }
        catch (OutOfMemoryException) { return null; }
        s_live++;
        s_made++;
        return new EnbNativeBlock((byte*)bytes, (int)length);
    }

    /// <summary>The owner's last release; a second one does nothing.</summary>
    public void Free()
    {
        if (_bytes == null) return;
        NativeMemory.Free(_bytes);
        _bytes = null;
        Length = 0;
        s_live--;
    }

    public override Span<byte> GetSpan() => new(_bytes, Length);
    public override Memory<byte> Memory => Length == 0 ? default : CreateMemory(Length);
    public override MemoryHandle Pin(int elementIndex = 0) => new(_bytes + elementIndex, default, this);
    public override void Unpin() { }
    protected override void Dispose(bool disposing) => Free();
}
