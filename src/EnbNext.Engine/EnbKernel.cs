using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the kernel runs (the base class of kernel.cpp's tasks, vtable 00AE7614; constructor 00443050, destructor 004430A0). Of its slots +8 to +0x24 each gives null or the task itself as one of its kinds, which C# asks with "is";
/// the first (004430E0) does nothing. Type: +0xC.</summary>
public abstract class EnbKernelTask
{
    /// <summary>+4: the kernel that has it, or null.</summary>
    public EnbKernel? Kernel04 { get; internal set; }

    /// <summary>+8: when it ran last (0 before).</summary>
    public int LastRun08 { get; internal set; }

    /// <summary>vt+4(1): the end of the task.</summary>
    public virtual void Destroy() { }

    /// <summary>vt+0x28 (004440A0): it can be the task in front, and it is now if so.</summary>
    public virtual bool ComeToFront() => false;

    /// <summary>vt+0x2C (004440C0): it leaves the front; false: it stays.</summary>
    public virtual bool LeaveFront() => true;

    /// <summary>vt+0x30 (004440E0): its turn.</summary>
    public virtual void Run() { }

    /// <summary>vt+0x34 (none in the base): the milliseconds between two turns.</summary>
    public abstract int Interval { get; }

    /// <summary>vt+0x38 (00444100): before the turn of the task in front.</summary>
    public virtual void BeforeRun() { }

    /// <summary>vt+0x3C (00444120): the picture of the task in front.</summary>
    public virtual void Render() { }

    /// <summary>vt+0x40 (00444140): it ends; the return is not read.</summary>
    public virtual bool Shutdown() => true;

    /// <summary>vt+0x44 (none in the base): it goes when the kernel lets go of it.</summary>
    public abstract bool IsKernels { get; }
}

/// <summary>What the kernel needs of the system: the messages of the window, the clock and the waiting.</summary>
public interface IEnbKernelSystem
{
    /// <summary>00443728 to 0044377D: every message of the window is dealt with; true: the last one of the program was among them (WM_QUIT).</summary>
    bool DealWithMessages();
    /// <summary>GetMillisecondsSinceTimerOrigin 004A3B40.</summary>
    int Milliseconds => (int)EnbTimerOrigin.GetMilliseconds();
    /// <summary>Sleep.</summary>
    void Sleep(int milliseconds) => Thread.Sleep(milliseconds);
}

/// <summary>The kernel of the client (kernel.cpp, vtable 00AE766C): it runs the tasks in the order they came, each when its time has come; one of them is in front, and only that one is drawn. Its scopes of the profiler are left out. Managed: it
/// is made once and lives as long as the client; a place in the list is made when a task comes. Type: +0x24.</summary>
public sealed class EnbKernel : IEnbBackLinked
{
    private const uint File = 0x00B6FAA8, False = 0x00B6F5E0, NoKernel = 0x00B6FA94, NoPendingDelete = 0x00B6FAD8, ContainsTask = 0x00B6FB8C;

    private sealed class Place(EnbKernelTask? task)
    {
        public Place Next = null!, Previous = null!;
        public readonly EnbKernelTask? Task = task;
    }

    /// <summary>00BDADBC (00443250): the one kernel.</summary>
    public static EnbKernel? Instance { get; private set; }

    /// <summary>+4: the task in front (00443BF0).</summary>
    public EnbKernelTask? Front04 { get; private set; }
    object? IEnbBackLinked.Field4 => Front04;
    // +8: the task that let go of itself while it ran, until its turn is over.
    private EnbKernelTask? _pendingDelete08;
    /// <summary>+0xC: the client ends.</summary>
    public bool Ends0C;
    /// <summary>+0xD: the window is the one of the player, so there are pictures.</summary>
    public bool Draws0D;
    /// <summary>+0xE: the device was there for the last picture.</summary>
    public bool DeviceReady0E { get; internal set; }
    // +0x14 the list's own node, +0x18 how many.
    private readonly Place _head14 = new(null);
    public int Count18 { get; private set; }
    // +0x1C the task whose turn it is, +0x20 where the kernel is in the list. Retail does not set them before the first turn.
    private EnbKernelTask? _running1C;
    private Place? _at20;
    private readonly IEnbKernelSystem _system;
    /// <summary>Not in the original client: what a turn was made of, for the reports about lag. Null: nobody asks.</summary>
    public EnbTurnMarks? Marks;

    /// <summary>00443100.</summary>
    public EnbKernel(IEnbKernelSystem system)
    {
        _system = system;
        _head14.Next = _head14.Previous = _head14;
        if (Instance != null) EnbRetailReport.ReportAssertionFailure(NoKernel, File, 0x4A);
        Instance = this;
    }

    /// <summary>004431C0: the places go, not the tasks (<see cref="Shutdown"/> before it lets go of those).</summary>
    public void Destroy()
    {
        Instance = null;
        Clear();
    }

    private void Clear()
    {
        while (_head14.Next != _head14) TakeOut(_head14.Next);
    }

    private void TakeOut(Place place)
    {
        place.Previous.Next = place.Next;
        place.Next.Previous = place.Previous;
        Count18--;
    }

    private Place Find(EnbKernelTask task)
    {
        var place = _head14.Next;
        while (place != _head14 && place.Task != task) place = place.Next;
        return place;
    }

    /// <summary>00443270, vt+0: a task comes to the front, if there is one, and the asset manager loads what is asked for and not there (+0x4074).</summary>
    public void Start()
    {
        BringNextToFront();
        if (EnbW3DAssetManager.Instance is { } assets) assets.AutoLoad = true;
    }

    /// <summary>004432A0, vt+4: every task ends, and all that the asset manager has made goes (its vt+0x10). False: the task in front does not leave it, and nothing is done. Left out: _heapmin.</summary>
    public bool Shutdown()
    {
        if (Front04 is { } front && !front.LeaveFront()) return false;
        LeaveAll();
        return true;
    }

    /// <summary>The same without asking the task in front. Retail asks, and when it is still a film or the login it ends the kernel without its tasks, which keep all they have until the process is gone. A task that throws does not keep the others
    /// from their end; the first fault is thrown behind them.</summary>
    public void LeaveAll()
    {
        System.Runtime.ExceptionServices.ExceptionDispatchInfo? first = null;
        Front04 = null;
        for (var place = _head14.Next; place != _head14; place = place.Next)
        {
            var task = place.Task!;
            try { task.Shutdown(); }
            catch (Exception fault) { first ??= System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(fault); }
            try { if (task.IsKernels) task.Destroy(); }
            catch (Exception fault) { first ??= System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(fault); }
        }
        Clear();
        EnbW3DAssetManager.Instance?.FreeAssets();
        first?.Throw();
    }

    /// <summary>00443380: the task has its place behind the others; it is in front when none is. False: it is there already (asserted, line 0x9D).</summary>
    public bool Add(EnbKernelTask task)
    {
        if (Find(task) != _head14)
        {
            EnbRetailReport.ReportAssertionFailure(False, File, 0x9D);
            return false;
        }
        var place = new Place(task) { Next = _head14, Previous = _head14.Previous };
        _head14.Previous = place;
        place.Previous.Next = place;
        Count18++;
        task.Kernel04 = this;
        if (Front04 == null && task.ComeToFront()) Front04 = task;
        return true;
    }

    /// <summary>00443490: the task goes, and another one comes to the front when it was there. False: it does not leave the front. One that is not there is asserted (line 0xC4). A task of the kernel's own ends with it; the one whose turn it is
    /// ends when the turn is over.</summary>
    public bool Remove(EnbKernelTask? task)
    {
        if (task == null || Find(task) == _head14)
        {
            EnbRetailReport.ReportAssertionFailure(False, File, 0xC4);
            return true;
        }
        if (Front04 == task)
        {
            if (!task.LeaveFront()) return false;
            Front04 = null;
        }
        if (_at20?.Task == task)
        {
            var next = _at20.Next;
            TakeOut(_at20);
            _at20 = next;
        }
        else TakeOut(Find(task));       // retail looks at all of them, but no task is there twice
        task.Kernel04 = null;
        if (task.IsKernels)
        {
            if (task == _running1C)
            {
                if (_pendingDelete08 != null) EnbRetailReport.ReportAssertionFailure(NoPendingDelete, File, 0xE1);
                _pendingDelete08 = task;
            }
            else
            {
                task.Shutdown();
                task.Destroy();
            }
        }
        if (task == _running1C) _running1C = null;
        if (Front04 == null) BringNextToFront();
        return true;
    }

    /// <summary>00443CD0: that task comes to the front. False: it does not, or the one there does not leave.</summary>
    public bool BringToFront(EnbKernelTask task)
    {
        if (Find(task) == _head14) EnbRetailReport.ReportAssertionFailure(ContainsTask, File, 0x1DA);
        if (Front04 is { } front && !front.LeaveFront()) return false;
        Front04 = null;
        if (task.ComeToFront())
        {
            Front04 = task;
            return true;
        }
        BringNextToFront();
        return Front04 == task;
    }

    /// <summary>00443C10: the next task behind the one in front that can be there, from the first again after the last. When only the one that left could, and cannot any more, there is none.</summary>
    public void BringNextToFront()
    {
        if (Front04 is { } front && !front.LeaveFront()) return;
        var place = _head14.Next;
        while (place != _head14 && place.Task != Front04) place = place.Next;
        for (place = place.Next; place != _head14; place = place.Next)
        {
            if (!place.Task!.ComeToFront()) continue;
            Front04 = place.Task;
            return;
        }
        for (place = _head14.Next; place != _head14; place = place.Next)
        {
            if (place.Task!.ComeToFront())
            {
                Front04 = place.Task;
                return;
            }
            if (place.Task == Front04)
            {
                Front04 = null;
                return;
            }
        }
    }

    /// <summary>004436C0: until the client ends.</summary>
    public void RunAll()
    {
        while (ProcessMessages() && Tick() && IsAlive) { }
    }

    /// <summary>00443B90, vt+0x10.</summary>
    public bool IsAlive => !Ends0C && Count18 != 0;

    /// <summary>00443710, vt+8: the messages of the window, then the next event of the player, if the kernel takes it or no task is in front that could; any other stays for that one.</summary>
    public bool ProcessMessages()
    {
        if (_system.DealWithMessages()) Ends0C = true;
        if (EnbInputHandlers.PeekEvent(out var e) && (HandleInput(e) || Front04 == null)) EnbInputHandlers.GetEvent(out _);
        Marks?.Messages();
        return true;
    }

    /// <summary>00443E20, vt+0x14: with 0x6A (the star of the number pad) the next task comes to the front; with Escape everything ends when no task is there.</summary>
    public bool HandleInput(in EnbInputEvent e)
    {
        if ((e.Flags & 0x1000) != 0) return false;
        if (e.Key == 0x1B)
        {
            if (Front04 != null) return false;
            Shutdown();
            return true;
        }
        if (e.Key != 0x6A) return false;
        var before = Front04;
        BringNextToFront();
        return before != Front04;
    }

    /// <summary>TaskGraphRuntime::Tick 00443820, vt+0xC: it waits until the first task has its time, then each whose time has come has its turn; the one in front also its picture, when the window is the player's and the device is there (009179D0
    /// at 004439B6, which gets a lost one back).</summary>
    public bool Tick()
    {
        if (Count18 == 0) return true;
        int now = _system.Milliseconds, wait = int.MaxValue;
        for (_at20 = _head14.Next; _at20 != _head14; _at20 = _at20.Next)
        {
            var task = _at20.Task!;
            _running1C = task;
            int left = unchecked(task.Interval + (task.LastRun08 - now));
            if (left <= wait) wait = left;
        }
        if (wait > 0)
        {
            _system.Sleep(wait);
            now = _system.Milliseconds;
        }
        Marks?.Slept();
        for (_at20 = _head14.Next; _at20 != _head14;)
        {
            var task = _at20!.Task!;
            _running1C = task;
            if (unchecked(task.Interval + task.LastRun08) <= now)
            {
                task.LastRun08 = now;
                if (task == Front04)
                {
                    task.BeforeRun();
                    _running1C?.Run();
                    Marks?.Ran();
                    if (_running1C != null && Draws0D)
                    {
                        DeviceReady0E = EnbWW3D.MeshRenderer is { } renderer && EnbWW3D.RecoverDevice(renderer.Dx8) == 0;
                        if (DeviceReady0E) _running1C.Render();
                        Marks?.Drawn();
                    }
                }
                else task.Run();
                if (_pendingDelete08 is { } gone)
                {
                    gone.Shutdown();
                    gone.Destroy();
                    _pendingDelete08 = null;
                }
                now = _system.Milliseconds;
            }
            if (_running1C != null) _at20 = _at20.Next;     // a task that let go of itself has moved it on (00443490)
        }
        _running1C = null;
        return true;
    }

    /// <summary>00445420 (WM_ACTIVATEAPP): the window is the player's or another one is. The sound and the screen of retail's own window, which the handler also turns on and off, belong to whoever has the window.
    /// <para>The host of Next does not pass on that another window is in front, as retail does: its own limit in the background and its multibox set the pace.</para></summary>
    public static void WindowIsActive(bool active)
    {
        if (Instance is { } kernel) kernel.Draws0D = active;
    }

    /// <summary>004454A0 (WM_DESTROY).</summary>
    public static void WindowIsGone()
    {
        if (Instance is not { } kernel) return;
        kernel.Draws0D = false;
        kernel.Ends0C = true;
    }
}
