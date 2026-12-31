using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>The delayed release of WWAudio (009FB8D0, its thread 009FBA30, its stop 009FB890): a sound buffer Miles may still be
/// mixing, or a sound that left the scene, loses its reference some time later, on a thread of its own, while Miles is held by its mutex.
/// <para>So the destructor of a sound can run on that thread, and it calls Miles. The thread takes AIL_lock before its own list and the
/// mutex, which retail does not: the client asks for the list inside AIL_lock (a sound that gets another buffer), and the mixing thread for
/// the mutex, so the other order could stop the game for good.</para></summary>
public static unsafe class EnbSoundDelayedRelease
{
    /// <summary>One waiting release (0x10 bytes of AllocateMemory in retail).</summary>
    private struct Entry
    {
        public EnbHeapRefCountClass* Object;   // +0x0
        public uint Due;                       // +0x4
        public Entry* Next;                    // +0x8
        public Entry* Previous;                // +0xC
    }

    private static readonly object s_lock = new();   // 00C40530, a critical section (a thread may take it again)
    private static Entry* s_head;                    // 00C40544
    private static bool s_stopped;                   // 00C40548: from then on a release is done at once
    private static Thread? s_thread;                 // 00BCB6D8 (null: -1)
    private static volatile AutoResetEvent? s_stop;  // 00BCB6DC (null: -1)

    /// <summary>009FB8D0(object, delay): the caller's reference goes when the delay is over. The first call starts the
    /// thread; after the stop the reference goes at once.</summary>
    public static void Release(EnbHeapRefCountClass* counted, uint delay)
    {
        if (s_stopped)
        {
            if (counted != null) EnbHeapRefCountClass.ReleaseRef(counted);
            return;
        }
        if (s_thread is null)
        {
            s_stop = new AutoResetEvent(false);
            s_thread = new Thread(Run) { IsBackground = true, Name = "WWAudio delayed release" };
            s_thread.Start();
        }
        lock (s_lock)
        {
            Entry* entry = EnbRetailHeap.AllocateMemory<Entry>();
            entry->Object = counted;
            entry->Due = EnbSoundClock.Now() + delay;
            entry->Next = s_head;
            entry->Previous = null;
            if (s_head != null) s_head->Previous = entry;
            s_head = entry;
        }
    }

    /// <summary>009FB890(milliseconds): the thread is told to stop (it releases all that waits) and waited for, at most that
    /// long. When the wait runs out during a round of the thread, the event is gone before the thread looks at it again: it goes
    /// on waking and releasing, and nothing is marked as stopped.</summary>
    public static void Stop(uint milliseconds)
    {
        if (s_thread is null) return;
        s_stop!.Set();
        s_thread.Join((int)milliseconds);
        s_stop = null;
        s_thread = null;
    }

    // 009FBA30. Its rand() is the C runtime's, whose seed is each thread's own and starts at 1.
    private static void Run()
    {
        uint seed = 1;
        while (!StopAsked(Rand(ref seed) % 1000 + 2000))
        {
            try { if (EnbMiles.Device.AIL_background() == 0) ReleaseDue(); }
            catch (Exception e) { EnbProblemReports.Report("Sound release", e.ToString()); }
        }
        try { ReleaseAll(); }
        catch (Exception e) { EnbProblemReports.Report("Sound release", e.ToString()); }
    }

    // The event is read again for each wait. Without one retail waits on the handle -1, the process itself: the time runs out.
    private static bool StopAsked(int milliseconds)
    {
        if (s_stop is { } stop) return stop.WaitOne(milliseconds);
        Thread.Sleep(milliseconds);
        return false;
    }

    private static int Rand(ref uint seed)
    {
        seed = seed * 214013 + 2531011;
        return (int)(seed >> 16 & 0x7FFF);
    }

    /// <summary>009FBA71..009FBB27: every entry whose time has come.</summary>
    internal static void ReleaseDue()
    {
        IEnbMilesDevice device = EnbMiles.Device;
        device.AIL_lock();
        try { ReleaseDueLocked(device); }
        finally { device.AIL_unlock(); }
    }

    private static void ReleaseDueLocked(IEnbMilesDevice device)
    {
        lock (s_lock)
        {
            device.AIL_lock_mutex();
            try
            {
                uint now = EnbSoundClock.Now();
                for (Entry* entry = s_head; entry != null;)
                {
                    Entry* next = entry->Next, previous = entry->Previous;
                    if (now >= entry->Due)
                    {
                        if (entry == s_head) s_head = next;
                        if (previous != null) previous->Next = next;
                        if (next != null) next->Previous = previous;
                        ReleaseEntry(entry);
                    }
                    entry = next;
                }
            }
            finally { device.AIL_unlock_mutex(); }
        }
    }

    // 009FBB55..009FBBB1 (and 009FB9C0, which nothing calls).
    private static void ReleaseAll()
    {
        IEnbMilesDevice device = EnbMiles.Device;
        device.AIL_lock();
        try
        {
            lock (s_lock)
            {
                s_stopped = true;
                for (Entry* entry = s_head; entry != null;)
                {
                    Entry* next = entry->Next;
                    ReleaseEntry(entry);
                    entry = next;
                }
                s_head = null;
            }
        }
        finally { device.AIL_unlock(); }
    }

    private static void ReleaseEntry(Entry* entry)
    {
        // Sounds are destructed here. One that fails is reported, and the next one gets its turn: an exception would end the process on this thread.
        try { if (entry->Object != null) EnbHeapRefCountClass.ReleaseRef(entry->Object); }
        catch (Exception e) { EnbProblemReports.Report("Sound release", e.ToString()); }
        entry->Object = null;
        EnbRetailHeap.FreeMemory(entry);
    }

    /// <summary>Tests only: as before the first release of the process (retail never goes back).</summary>
    internal static void StartOver()
    {
        Stop(10000);
        s_stopped = false;
    }

    /// <summary>Tests only: each entry names the one before it.</summary>
    internal static bool LinksHold()
    {
        lock (s_lock)
        {
            Entry* before = null;
            for (Entry* entry = s_head; entry != null; before = entry, entry = entry->Next)
                if (entry->Previous != before) return false;
            return true;
        }
    }
}
