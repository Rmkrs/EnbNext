namespace EnbNext.RetailRender;

/// <summary>A link of retail's intrusive task lists: +0 next, +4 previous. A list object is its own sentinel (an empty list
/// links to itself), and every task carries the list it is on at +8.</summary>
public abstract class EnbTextureTaskLink
{
    /// <summary>+0: the next link (the list itself after the last task).</summary>
    public EnbTextureTaskLink? Next;
    /// <summary>+4: the previous link (the list itself before the first task).</summary>
    public EnbTextureTaskLink? Prev;
}

/// <summary>One of the loader's task lists (C01208 free, C01218 to the device thread, C01280 to the loader thread): +0
/// first, +4 last, +0xC its spin lock (C01224 for C01218, C0128C for C01280).</summary>
public sealed class EnbTextureTaskList : EnbTextureTaskLink
{
    /// <summary>+0xC: the list's spin lock (0 free).</summary>
    public int Lock;

    /// <summary>An empty list: both links point at the list.</summary>
    public EnbTextureTaskList()
    {
        Next = this;
        Prev = this;
    }

    /// <summary>The list holds no task (+0 is the list itself).</summary>
    public bool IsEmpty => ReferenceEquals(Next, this);

    /// <summary>00948800: the task linked at the head (next = the old first, previous = the list, +8 = the list).</summary>
    public void PushFront(EnbTextureLoadTask task)
    {
        task.Next = Next;
        task.Prev = this;
        task.List = this;
        Next!.Prev = task;
        Next = task;
    }

    /// <summary>009488E0: PushFront under the list's lock (+0xC).</summary>
    public void LockedPushFront(EnbTextureTaskLink task)
    {
        EnbTextureLoader.Acquire(ref Lock);
        PushFront((EnbTextureLoadTask)task);
        EnbTextureLoader.Release(ref Lock);
    }

    /// <summary>The inline tail append (00949260, 009493F0, 00949FA0): next = the list, previous = the old last, +8 = the
    /// list, the old last's next = the task, last = the task.</summary>
    public void AppendTail(EnbTextureLoadTask task)
    {
        task.Next = this;
        task.Prev = Prev;
        task.List = this;
        Prev!.Next = task;
        Prev = task;
    }

    /// <summary>009488A0: a task on this list (+8) is unlinked and its three links cleared; any other task is left.</summary>
    public void Unlink(EnbTextureLoadTask task)
    {
        if (!ReferenceEquals(task.List, this)) return;
        task.Prev!.Next = task.Next;
        task.Next!.Prev = task.Prev;
        task.Prev = null;
        task.Next = null;
        task.List = null;
    }

    /// <summary>The head popped with 009488A0, or null when empty.</summary>
    public EnbTextureLoadTask? PopFront()
    {
        if (IsEmpty) return null;
        var task = (EnbTextureLoadTask)Next!;
        Unlink(task);
        return task;
    }
}

/// <summary>The loader thread object C01228 (009DEC70 "Texture loader thread", vtable 00B119C8: slot 0 the destructor
/// 00948B00, slot 4 Run 00949FA0). Each start has one of its own, so nothing sets a thread going again that was told to end.</summary>
public sealed class EnbTextureLoaderThread
{
    /// <summary>+4: the running byte (009DEE60 sets it; the stop 009DEF60 clears it).</summary>
    public volatile bool Running;
    /// <summary>+5: the thread's name.</summary>
    public readonly string Name = "Texture loader thread";
    /// <summary>+0x48: the thread id (009DEE60).</summary>
    public int ThreadId;
    /// <summary>+0x50: the thread (handle in retail).</summary>
    public Thread? Handle;
    /// <summary>+0x54: the priority 009DEF40 sets.</summary>
    public int Priority;

    /// <summary>Run 00949FA0, while +4 is set: when C01280 is not empty, lock C011FC and, still not empty, pop its head
    /// under C0128C; copy the pixels as 0094A480 does (the DDS copy for a compressible texture +0x0E, else or on failure
    /// the image copy), state 2, appended to C01218's tail under C01224; unlock C011FC. Then, with work or without (0094A06B), 009DF050: so one task a round, and
    /// a millisecond between two.
    /// <para>Not retail's: a thread told to end does not wait for C011FC any longer (retail holds it in 00948C70, waits 3000 ms and
    /// ends the thread with TerminateThread); and a copy that throws leaves its task to the device thread, which gives the missing
    /// texture, where the exception would end the process.</para></summary>
    public void Run()
    {
        var toLoader = EnbTextureLoader.ToLoader;
        while (Running)
        {
            if (!toLoader.IsEmpty)
            {
                while (Interlocked.CompareExchange(ref EnbTextureLoader.LoaderLock, 1, 0) != 0)
                {
                    if (!Running) return;
                    EnbTextureLoader.WaitForRetry();
                }
                if (Running && !toLoader.IsEmpty)
                {
                    EnbTextureLoader.Acquire(ref toLoader.Lock);
                    var task = toLoader.PopFront();
                    EnbTextureLoader.Release(ref toLoader.Lock);
                    if (task is not null)
                    {
                        try { task.Copy(); }
                        catch (Exception e) { (task.Failure, task.State) = (e, 2); }
                        var toDevice = EnbTextureLoader.ToDevice;
                        EnbTextureLoader.Acquire(ref toDevice.Lock);
                        toDevice.AppendTail(task);
                        EnbTextureLoader.Release(ref toDevice.Lock);
                    }
                }
                EnbTextureLoader.Release(ref EnbTextureLoader.LoaderLock);
            }
            EnbTextureLoader.WaitForRetry();
        }
    }
}

/// <summary>The texture loader's process globals (00948C40 start, 00948C70 stop, 009493F0 request, 00949990 per-frame
/// update, 0094B770 age-out).</summary>
public static class EnbTextureLoader
{
    /// <summary>C01208: the free task list.</summary>
    public static readonly EnbTextureTaskList FreeTasks = new();
    /// <summary>C01218: the tasks for the device thread (lock C01224).</summary>
    public static readonly EnbTextureTaskList ToDevice = new();
    /// <summary>C01280: the tasks for the loader thread (lock C0128C).</summary>
    public static readonly EnbTextureTaskList ToLoader = new();
    /// <summary>C01200: the update lock.</summary>
    public static int UpdateLock;
    /// <summary>C011FC: the loader lock.</summary>
    public static int LoaderLock;
    /// <summary>C011F8: the update is suspended.</summary>
    public static bool UpdateSuspended;
    /// <summary>C01290: the age-out argument the update passes (0 from 00948C40).</summary>
    public static uint AgeOutArgument;
    /// <summary>C01294: the previous frame's foreground load count (0094B770 copies C01418 here).</summary>
    public static int PreviousForegroundCount;
    /// <summary>C01228: the loader thread object.</summary>
    public static EnbTextureLoaderThread LoaderThread { get; private set; } = new();
    /// <summary>Told on the device thread: the texture whose copy threw on the loader's thread, and what was thrown.</summary>
    public static Action<string, Exception>? LoadFailed;

    /// <summary>009DF050 (raw): WaitForSingleObject on the event 00C1ECC4, which nobody sets, for one millisecond. It is a wait and no yield: a thread that only yields takes all the processor there is.</summary>
    internal static void WaitForRetry() => Thread.Sleep(1);

    /// <summary>AcquireAllocatorSpinLock 009CEFF0 (raw): LOCK BTS, and 009DF050 behind each time that it was held.</summary>
    public static void Acquire(ref int spinLock)
    {
        while (Interlocked.CompareExchange(ref spinLock, 1, 0) != 0) WaitForRetry();
    }

    /// <summary>The lock released by storing 0.</summary>
    public static void Release(ref int spinLock) => Volatile.Write(ref spinLock, 0);

    /// <summary>00948C40: the global thumbnail manager (0091B840), the thread started (009DEF10 -> 009DEE60: +4 = 1, +0x48
    /// = the thread id, Run), its priority -4 (009DEF40), C01290 = 0. SetThreadPriority(-4) fails: -4 is not a
    /// Win32 priority (-15, -2, -1, 0, 1, 2, 15), so the thread keeps normal priority. The call and its failure are
    /// retail's; the port records the effective result, Normal.</summary>
    public static void Start()
    {
        EnbThumbnailManager.CreateGlobal();
        EndThread();
        var thread = LoaderThread = new EnbTextureLoaderThread();
        thread.Running = true;
        thread.Handle = new Thread(() =>
        {
            thread.ThreadId = Environment.CurrentManagedThreadId;
            thread.Run();
            thread.ThreadId = 0;
        })
        { Name = thread.Name, IsBackground = true };
        thread.Handle.Start();
        thread.Priority = -4;
        thread.Handle.Priority = ThreadPriority.Normal;
        AgeOutArgument = 0;
    }

    // 009DEF60 clears +4, waits 3000 ms and then ends the thread by force (TerminateThread), which .NET has not: a thread left alive
    // would go on beside what follows. So this waits until it has ended, which takes the one file it is in at most.
    private static void EndThread()
    {
        var thread = LoaderThread;
        thread.Running = false;
        thread.Handle?.Join();
        thread.Handle = null;
    }

    /// <summary>00948C70: lock C011FC; the thread stopped (009DEF60; here before the lock is taken, since EndThread waits without an end and the thread may be waiting for that lock); the thumbnail
    /// managers freed (0091B920); then every task on the free list C01208 unlinked, its
    /// texture's task slot (+0x50 for kind 1, +0x4C for kind 2) cleared and the texture dropped, and the task freed;
    /// unlock C011FC.</summary>
    public static void Stop()
    {
        EndThread();
        Acquire(ref LoaderLock);
        try
        {
            EnbThumbnailManager.FreeAll();
            while (FreeTasks.PopFront() is { } task)
            {
                task.Release();
            }
        }
        finally { Release(ref LoaderLock); }
    }

    // A task from the free list C01208 (unlinked) or a new one (0094A080).
    private static EnbTextureLoadTask TakeTask() => FreeTasks.PopFront() ?? new EnbTextureLoadTask();

    /// <summary>00948DC0(name, hsv): the thumbnail (0091AD40); none -> the missing texture (009AF0F0). Else a texture of
    /// the thumbnail's size (+8, +0x0C) in the format 009689A0(7, 0) chooses for A4R4G4B4, all levels, pool 1 (00925980);
    /// every level locked (vt+0x40); then, unless there is one level, for each level i below the last: 0099B250 at the
    /// size (w, h) from the source (first the thumbnail's pixels, +4, format 7 at pitch w * 2; after that level i - 1 at
    /// its pitch and the chosen format) into level i, its 2x2 averages into level i + 1, with the hsv for the first level
    /// only (then 0); w and h halved (unsigned) after each. Every level unlocked (vt+0x44).</summary>
    public static IEnbDX8Texture MakeThumbnailTexture(EnbDX8Wrapper dx8, string name, float[] hsv)
    {
        var thumbnail = EnbThumbnailManager.Lookup(name);
        if (thumbnail is null) return dx8.GetMissingTexture();
        int srcPitch = thumbnail.Width << 1;
        int format = dx8.ChooseTextureFormat(7, false);
        var texture = dx8.CreateTexture(thumbnail.Width, thumbnail.Height, format, 0, 1);
        int levels = texture!.GetLevelCount();
        var bits = new Memory<byte>[levels];
        var pitches = new int[levels];
        for (int level = 0; level < levels; level++) bits[level] = texture.LockRect(level, out pitches[level]);
        Memory<byte> src = thumbnail.PixelBlock.AsMemory(thumbnail.PixelOffset);
        int srcFormat = 7;
        uint w = (uint)thumbnail.Width, h = (uint)thumbnail.Height;
        var shift = (float[])hsv.Clone();
        if (texture.GetLevelCount() != 1)
        {
            uint level = 0;
            do
            {
                EnbTextureLoadTask.CopyAndHalve((int)w, (int)h, bits[level].Span, pitches[level], format, src.Span, srcPitch, srcFormat,
                    bits[level + 1].Span, pitches[level + 1], shift);
                src = bits[level];
                srcPitch = pitches[level];
                srcFormat = format;
                Array.Clear(shift);
                w >>= 1;
                h >>= 1;
                level++;
            } while (level < (uint)(texture.GetLevelCount() - 1));
        }
        for (int level = 0; level < texture.GetLevelCount(); level++) texture.UnlockRect(level);
        return texture;
    }

    /// <summary>Load_Locked_Surface 00949260(tex), under C01200: nothing when the texture has a surface (+0x34). On the
    /// device thread (00948D10): the thumbnail texture 00948DC0(+0x3C, or +0x38 when +0x3C is empty: PathName; the
    /// hsv +0x20) given to the texture (vt+0xC(thumb, 0, 0)) and released; a task in
    /// +0x50 is unlinked from C01218 when it is there (under C01224), its texture let go (0094A3A0's steps) and the task
    /// pushed on C01208. Off the device thread: nothing when a task is in +0x50 or the +0x4C task's state is above 1;
    /// else a task from C01208 or new, 0094A2D0(task, tex, kind 1, not foreground), appended to C01218 under C01224.</summary>
    public static void LoadLockedSurface(EnbTextureClass texture)
    {
        Acquire(ref UpdateLock);
        try
        {
            if (texture.Surface is not null) return;
            var task = texture.LockedSurfaceTask;
            if (texture.Dx8.IsDeviceThread())
            {
                GiveThumbnail(texture);
                if (task is null) return;
                Acquire(ref ToDevice.Lock);
                ToDevice.Unlink(task);
                Release(ref ToDevice.Lock);
                task.Release();
                FreeTasks.PushFront(task);
                return;
            }
            if (task is not null) return;
            if (texture.BackgroundTask is { } background && background.State > 1) return;
            task = TakeTask();
            task.Setup(texture, 1, false);
            Acquire(ref ToDevice.Lock);
            ToDevice.AppendTail(task);
            Release(ref ToDevice.Lock);
        }
        finally { Release(ref UpdateLock); }
    }

    // The step 00949260 and 00949990 share: the thumbnail texture 00948DC0 given to the texture (vt+0xC(thumb, 0, 0)), which
    // takes its own reference, and released (vt+8).
    private static void GiveThumbnail(EnbTextureClass texture)
    {
        var thumbnail = MakeThumbnailTexture(texture.Dx8, texture.PathName, texture.HsvShift);
        texture.SetD3DTexture(thumbnail, false, false);
        thumbnail.Release();
    }

    /// <summary>00949550 RequestForeground(tex) (cdecl), under C01200: a loaded texture (+0x0C) returns. The tasks in +0x4C
    /// (load) and +0x50 (locked surface). Off the device thread, under C011FC: the +0x50 task's state 4; no +0x4C task: one from
    /// C01208 or new, 0094A2D0(task, tex, 2, foreground), appended to C01218 under C01224; one there: moved from C01280 (under
    /// C0128C) to C01218's tail (under C01224) when it is on the former, and its foreground byte (+0x98) set. On the device
    /// thread: the +0x50 task taken off C01218, let go (0094A3A0) and pushed on C01208; the +0x4C task taken off C01218 and
    /// C01280 under C011FC (so the loader thread is not copying it), or one from C01208 or new, 0094A2D0(task, tex, 2,
    /// foreground). By its state: 0 open and create 0094A3F0, failing the missing texture (009AF0F0) through 0094A6C0(task, 1),
    /// else as 1: the copy 0094A480 and the finish 0094A4B0; 2 the finish; any other nothing. Then the task let go (0094A3A0)
    /// and pushed on C01208.</summary>
    public static void RequestForeground(EnbTextureClass texture)
    {
        Acquire(ref UpdateLock);
        try
        {
            if (texture.Loaded) return;
            var task = texture.BackgroundTask;
            var locked = texture.LockedSurfaceTask;
            if (!texture.Dx8.IsDeviceThread())
            {
                Acquire(ref LoaderLock);
                try
                {
                    if (locked is not null) locked.State = 4;
                    if (task is null)
                    {
                        task = TakeTask();
                        task.Setup(texture, 2, true);
                        Acquire(ref ToDevice.Lock);
                        ToDevice.AppendTail(task);
                        Release(ref ToDevice.Lock);
                    }
                    else
                    {
                        if (ReferenceEquals(task.List, ToLoader))
                        {
                            Acquire(ref ToLoader.Lock);
                            ToLoader.Unlink(task);
                            Release(ref ToLoader.Lock);
                            Acquire(ref ToDevice.Lock);
                            ToDevice.AppendTail(task);
                            Release(ref ToDevice.Lock);
                        }
                        task.Foreground = true;
                    }
                }
                finally { Release(ref LoaderLock); }     // also when no task can be made
                return;
            }
            if (locked is not null)
            {
                Acquire(ref ToDevice.Lock);
                ToDevice.Unlink(locked);
                Release(ref ToDevice.Lock);
                locked.Release();
                FreeTasks.PushFront(locked);
            }
            if (task is null)
            {
                task = TakeTask();
                task.Setup(texture, 2, true);
            }
            else
            {
                Acquire(ref LoaderLock);
                Acquire(ref ToDevice.Lock);
                ToDevice.Unlink(task);
                Release(ref ToDevice.Lock);
                Acquire(ref ToLoader.Lock);
                ToLoader.Unlink(task);
                Release(ref ToLoader.Lock);
                Release(ref LoaderLock);
            }
            switch (task.State)
            {
                case 0:
                    if (task.OpenAndCreate())
                    {
                        task.Copy();
                        task.Finish();
                    }
                    else
                    {
                        task.D3DTexture = texture.Dx8.GetMissingTexture();
                        task.GiveTexture(true);
                    }
                    break;
                case 1:
                    task.Copy();
                    task.Finish();
                    break;
                case 2:
                    task.Finish();
                    break;
            }
            task.Release();
            FreeTasks.PushFront(task);
        }
        finally { Release(ref UpdateLock); }
    }

    /// <summary>009493F0 RequestBackground(tex), under C01200: only for a texture not loaded (+0x0C) with no task in
    /// +0x4C. A task from C01208 or new, 0094A2D0(task, tex, kind 2, not foreground). On the device thread (00948D10):
    /// created by the DDS create 0094A6F0 (compressible +0x0E) or the image create 0094AA80; neither -> the missing texture
    /// 009AF0F0 into +0x10, 0094A6C0(task, 1), 0094A3A0 and the task back on C01208; created -> 0094AB50 (every level
    /// locked), state 1, pushed on C01280 under its lock (009488E0). Off the device thread: appended to C01218 under
    /// C01224.</summary>
    public static void RequestBackground(EnbTextureClass texture)
    {
        Acquire(ref UpdateLock);
        try
        {
            if (!texture.Loaded && texture.BackgroundTask is null)
            {
                var task = TakeTask();
                task.Setup(texture, 2, false);
                if (texture.Dx8.IsDeviceThread())
                {
                    if ((texture.AllowCompression && task.CreateFromDds()) || task.CreateFromImage())
                    {
                        task.LockLevels();
                        task.State = 1;
                        ToLoader.LockedPushFront(task);
                    }
                    else
                    {
                        task.D3DTexture = texture.Dx8.GetMissingTexture();
                        task.GiveTexture(true);
                        task.Release();
                        FreeTasks.PushFront(task);
                    }
                }
                else
                {
                    Acquire(ref ToDevice.Lock);
                    ToDevice.AppendTail(task);
                    Release(ref ToDevice.Lock);
                }
            }
        }
        finally { Release(ref UpdateLock); } // also when a file cannot be read: every later request would wait for ever
    }

    /// <summary>EnbTextureLoaderUpdate 00949990(callback), per frame from WW3DBeginRender 00917AC0: nothing while C011F8 is
    /// set. Under C01200, with t = timeGetTime(): each task popped from C01218's head (under C01224); with a callback and
    /// more than 20 ms since t, the callback and t = now. Kind 2, foreground (+0x98): state 0 -> 0094A3F0, failing ->
    /// the missing texture + 0094A6C0(task, 1), else the copy 0094A480 and the finish 0094A4B0; state 1 -> copy and
    /// finish; state 2 -> finish; then 0094A3A0 and back on C01208. Not foreground: state 0 -> 0094A3F0, true -> pushed on
    /// C01280 for the loader (009488E0), false -> the missing texture + 0094A6C0(task, 1), 0094A3A0, C01208; state 2 ->
    /// 0094ABB0, 0094A6C0(task, 1), state 3, 0094A3A0, C01208; other states, and kinds other than 1 and 2, leave the task
    /// where it is (off every list). Kind 1 (the locked-surface task of 00949260): state 0 -> the thumbnail texture
    /// 00948DC0(the name, the hsv +0x20) given to the texture (vt+0xC(thumb, 0, 0)) and released; state 4 -> nothing;
    /// both then 0094A3A0's steps and back on C01208; other states leave the task off every list. After the drain the
    /// age-out 0094B770(C01290) and C01200 = 0.</summary>
    public static void Update(Action? callback)
    {
        if (UpdateSuspended) return;
        Acquire(ref UpdateLock);
        try { Drain(callback, false); }
        finally { Release(ref UpdateLock); }
    }

    /// <summary>009497B0, the flush of the loader queues (from the texture reduction set 00918CB0): loop { under C011FC,
    /// both C01280 and C01218 empty: unlock and return; unlock; with C011F8 clear, under C01200 the drain of Update
    /// 00949990 with no callback (its timeGetTime read unused), except that a task not in the foreground in state 2 is
    /// only finished (0094A4B0) before 0094A3A0 and C01208; then 0094B770(C01290) and C01200 = 0; then
    /// 009DF050 (0094997C) }.</summary>
    public static void FlushPendingLoadTasks()
    {
        while (true)
        {
            Acquire(ref LoaderLock);
            bool empty = ToLoader.IsEmpty && ToDevice.IsEmpty;
            Release(ref LoaderLock);
            if (empty) return;
            if (!UpdateSuspended)
            {
                Acquire(ref UpdateLock);
                try { Drain(null, true); }
                finally { Release(ref UpdateLock); }
            }
            WaitForRetry();
        }
    }

    /// <summary>timeGetTime (the import at 00C44340), read at 009499AE, 00949A05 and 00949802. Tests give another.</summary>
    public static Func<uint> TimeGetTime = EnbNext.RetailMath.EnbSystemTimer.TimeGetTime;

    // The drain shared by 00949990 and 009497B0 (flushing), ending with the age-out 0094B770(C01290).
    private static void Drain(Action? callback, bool flushing)
    {
        {
            uint t = TimeGetTime();
            while (!ToDevice.IsEmpty)
            {
                Acquire(ref ToDevice.Lock);
                var task = ToDevice.PopFront();
                Release(ref ToDevice.Lock);
                if (task is null) break;
                if (callback is not null)
                {
                    uint now = TimeGetTime();
                    if (now - t > 20)
                    {
                        callback();
                        t = now;
                    }
                }
                if (task.Kind == 1)
                {
                    if (task.State == 0)
                    {
                        var texture = task.Texture!;
                        GiveThumbnail(texture);
                    }
                    else if (task.State != 4) continue;
                    task.Release();
                    FreeTasks.PushFront(task);
                    continue;
                }
                if (task.Kind != 2) continue;
                if (task.Foreground)
                {
                    switch (task.State)
                    {
                        case 0:
                            if (task.OpenAndCreate())
                            {
                                task.Copy();
                                task.Finish();
                            }
                            else
                            {
                                task.D3DTexture = task.Texture!.Dx8.GetMissingTexture();
                                task.GiveTexture(true);
                            }
                            break;
                        case 1:
                            task.Copy();
                            task.Finish();
                            break;
                        case 2:
                            task.Finish();
                            break;
                    }
                }
                else if (task.State == 0)
                {
                    if (task.OpenAndCreate())
                    {
                        ToLoader.LockedPushFront(task);
                        continue;
                    }
                    task.D3DTexture = task.Texture!.Dx8.GetMissingTexture();
                    task.GiveTexture(true);
                }
                else if (task.State == 2)
                {
                    if (flushing) task.Finish();
                    else
                    {
                        task.UnlockLevels();
                        task.GiveTexture(true);
                        task.State = 3;
                    }
                }
                else continue;
                task.Release();
                FreeTasks.PushFront(task);
            }
            AgeOut(AgeOutArgument);
        }
    }

    /// <summary>0094B770(arg), once per frame: C01294 = C01418, C01418 = 0. With BB9654 set, every texture of the asset
    /// manager's name table (DAT_00BFAEE0 +0x407C buckets, +0x4080 entries, +0x4088 capacity; bucket 0 .. n-1, each chain)
    /// that is loaded (+0x0C) with an inactivity time (+0x10) != 0: age = BFAE3C - +0x1C (unsigned); aged when arg is 0
    /// and +0x10 + +0x14 &lt; age, or arg != 0 and arg &lt; age. An aged texture: with +0x18 set, +0x14 = +0x10 * 3 when
    /// BFAE3C - +0x18 &lt; +0x10, and +0x18 = 0; with no task in +0x50 / +0x4C and +0x0F clear, its surface +0x34 released
    /// (vt+8) and cleared, +0x0C = 0 and +0x1C = BFAE3C; then +0x18 = BFAE3C.</summary>
    public static void AgeOut(uint arg)
    {
        var manager = EnbW3DAssetManager.Instance;
        var dx8 = manager?.Dx8;
        if (dx8 is null) return;
        PreviousForegroundCount = dx8.ForegroundInitCount;
        dx8.ForegroundInitCount = 0;
        if (!dx8.InGame) return;
        uint now = dx8.TextureClock;
        foreach (var texture in manager!.WalkTextures())
        {
            uint inactivity = texture.InactivityTime;
            if (!texture.Loaded || inactivity == 0) continue;
            uint age = now - texture.LastUsed;
            bool aged = arg == 0 ? inactivity + texture.AgeExtension < age : arg < age;
            if (!aged) continue;
            if (texture.AgedAt != 0)
            {
                if (dx8.TextureClock - texture.AgedAt < inactivity) texture.AgeExtension = inactivity * 3;
                texture.AgedAt = 0;
            }
            if (texture.LockedSurfaceTask is null && texture.BackgroundTask is null && !texture.Byte0F)
            {
                texture.ReleaseSurface();
                texture.Loaded = false;
                texture.LastUsed = dx8.TextureClock;
            }
            texture.AgedAt = now;
        }
    }
}
