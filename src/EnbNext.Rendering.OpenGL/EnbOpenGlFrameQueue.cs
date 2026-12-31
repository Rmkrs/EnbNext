using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: InternalsVisibleTo("EnbNext.Net7.Tests")]

[assembly: InternalsVisibleTo("EnbNext.TestSupport")]
namespace EnbNext.Rendering.OpenGL;

/// <summary>How many frames the card may lie behind: two are handed over, a third waits until the older one is drawn. It is what
/// D3D8's Present does while its queue is full (retail presents with interval 0): it blocks, and no frame is left out. One frame is
/// the whole picture with everything the views draw in it: the application enters before the first draw and leaves before the swap,
/// and each view enters inside it, which counts no more.
/// <para>Two things end the wait early, a lost device and a closing window; then nothing of the frame is drawn or shown.</para></summary>
public static class EnbOpenGlFrameQueue
{
    private static long timeouts;
    private static readonly object timeoutGate=new();
    private static readonly System.Collections.Generic.Queue<TimeoutEvent> timeoutEvents=new();
    public sealed record TimeoutEvent(DateTime Utc, string Role, int ManagedThread, double? WaitMs, int? Polls);
    public static TimeoutEvent[] SnapshotTimeoutEvents(){lock(timeoutGate)return timeoutEvents.ToArray();}
    private static void RecordTimeout(string role)
    {
        Interlocked.Increment(ref timeouts);
        var item=new TimeoutEvent(DateTime.UtcNow,role,Environment.CurrentManagedThreadId,LastWaitMilliseconds,EnbGlFenceWait.LastPolls);
        lock(timeoutGate){if(timeoutEvents.Count==16)timeoutEvents.Dequeue();timeoutEvents.Enqueue(item);}
    }
    /// <summary>How long this thread's last wait took.</summary>
    public static double LastWaitMilliseconds=>EnbGlFenceWait.LastWaitTicks*1000.0/Stopwatch.Frequency;
    public static Scope Enter(GlInterface gl)
        => TryEnter(gl,out var scope) ? scope : throw new InvalidOperationException("The wait for the GL frame queue was given up.");
    /// <summary>Waits for room and enters. False: <paramref name="closing"/> said so while it waited, and nothing may be drawn. A lost
    /// device throws, now and at every later call. An enclosing frame's scope never waits.</summary>
    public static bool TryEnter(GlInterface gl,out Scope scope,string role="view",Func<bool>? closing=null)
    {
        var queue=gl.FrameQueue ??= Create(gl);
        queue.SetOwner(role,closing);
        if(!queue.TryBegin()){scope=default;return false;}
        scope=new Scope(queue);return true;
    }
    /// <summary>The wait of <see cref="TryEnter"/> alone, before a frame begins: entering then does not wait. Present blocks at the
    /// end of a frame in retail, before the next one reads its input and the packets; nothing of the frame is held meanwhile.</summary>
    public static bool WaitForRoom(GlInterface gl,Func<bool>? closing=null)
    {
        var queue=gl.FrameQueue ??= Create(gl);
        queue.SetOwner("frame",closing);
        return queue.MakeRoom();
    }
    /// <summary>The end of the context, by who made it: the views of a frame do not own the queue.</summary>
    public static void Release(GlInterface gl, bool contextLost = false)
    {
        if (gl.FrameQueue is not {} queue) return;
        gl.FrameQueue=null;
        queue.Release(contextLost);
    }
    /// <summary>A wait or a fence of this context failed: its queue takes no frame any more.</summary>
    public static bool HasFailed(GlInterface gl)=>gl.FrameQueue is {Failed:true};
    private static Queue Create(GlInterface gl)
    {
        T Load<T>(string name) where T : Delegate
        {
            nint address = gl.GetProcAddress(name);
            if (address == 0) throw new NotSupportedException("Required frame queue entry point: " + name);
            return gl.Procedure<T>(name);
        }
        var operations = new GlOperations(Load<FenceProc>("glFenceSync"), Load<WaitProc>("glClientWaitSync"),
            Load<DeleteProc>("glDeleteSync"), Load<FlushProc>("glFlush"),
            gl.GetProcAddress("glGetGraphicsResetStatusEXT") != 0 ? gl.Procedure<ResetStatusProc>("glGetGraphicsResetStatusEXT") : null);
        EnbGlFenceWait.Prepare(); // the queue is created on its render thread
        return new(operations);
    }
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate nint FenceProc(uint condition, uint flags);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint WaitProc(nint sync, uint flags, ulong timeout);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void DeleteProc(nint sync);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void FlushProc();
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint ResetStatusProc();
    /// <summary>The fence calls a queue makes, on its own context's render thread.</summary>
    internal interface IOperations { nint Fence(); uint Poll(nint sync, uint flags); bool Lost(); void Delete(nint sync); void Flush(); }
    // The context's typed procedures themselves.
    private sealed class GlOperations(FenceProc fence, WaitProc wait, DeleteProc delete, FlushProc flush, ResetStatusProc? resetStatus) : IOperations
    {
        public nint Fence() => fence(0x9117, 0);
        public uint Poll(nint sync, uint flags) => wait(sync, flags, 0);
        // The context was not made to report a reset, so ANGLE answers 0 here; but it looks at its device, and when that is gone
        // the next Poll fails (0x911D).
        public bool Lost() => resetStatus is not null && resetStatus() != 0;
        public void Delete(nint sync) => delete(sync);
        public void Flush() => flush();
    }
    public readonly struct Scope : IDisposable
    {
        private readonly Queue? queue;
        internal Scope(Queue queue) { this.queue = queue; } // which has been entered
        public void Dispose() => queue?.End();
    }
    // All calls are made with this context current on its render thread. Nested
    // scanner/host passes share the outer frame and do not insert extra fences.
    internal sealed class Queue(IOperations operations, Func<long>? clock=null, Action? sleep=null) : IFencePoll
    {
        internal string Role="view";
        private Func<bool>? closing;
        private readonly nint[] pending = new nint[2];
        private int head, count, depth;
        private bool failed, lost;
        internal bool Failed=>failed;
        internal void SetOwner(string role,Func<bool>? closing) { Role=role; this.closing=closing; } // for the wait of the call that follows
        uint IFencePoll.Poll(nint sync,uint flags)=>operations.Poll(sync,flags);
        bool IFencePoll.GiveUp()=>(lost=operations.Lost())||closing?.Invoke()==true;
        internal bool TryBegin()
        {
            if (!MakeRoom()) return false;
            depth++;
            return true;
        }
        internal bool MakeRoom()
        {
            if (failed) throw new InvalidOperationException("GL frame queue failed; recreate the context before submitting more work.");
            if (count == 2) // never inside an open frame, which had room
            {
                uint result = clock is null ? EnbGlFenceWait.Wait(pending[head], this)
                    : EnbGlFenceWait.Wait(pending[head], this, clock, sleep!, Stopwatch.Frequency/10);
                if(EnbGlFenceWait.LastWaitTicks>=Stopwatch.Frequency)RecordTimeout(Role);
                // The window closes: both fences stay, nothing is submitted; a later frame waits again.
                if(result==0x911B&&!lost)return false;
                if (result is not (0x911A or 0x911C))
                {
                    failed = true;
                    throw new InvalidOperationException(lost?"The graphics device is lost.":$"GL frame queue wait failed: 0x{result:X}");
                }
                operations.Delete(pending[head]); pending[head] = 0;
                head = (head + 1) % 2; count--;
            }
            return true;
        }
        internal void End()
        {
            if (--depth != 0) return;
            nint sync = operations.Fence();
            if (sync == 0) { failed = true; throw new InvalidOperationException("glFenceSync failed for frame queue."); }
            int slot=(head + count) % 2;
            pending[slot] = sync; count++;
            operations.Flush();
        }
        internal void Release(bool lost)
        {
            if (!lost) foreach (nint sync in pending) if (sync != 0) operations.Delete(sync);
            Array.Clear(pending); count = depth = head = 0; failed = true;
        }
    }
}
