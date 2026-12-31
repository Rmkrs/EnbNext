using System.Runtime.InteropServices;

namespace EnbNext.Net7.Retail;

// The proxy starts a thread for everything that happens later (__beginthread, Sleep, one step, the end). Here each of them is a
// job in native memory with the time its Sleep ends, and one thread runs them: those due at the same moment in the order they were
// made. In the proxy that order is the scheduler's.
internal sealed unsafe partial class EnbProxy
{
    private enum JobKind : byte
    {
        RemoveEffect,       // 0040FA10
        RemoveObject,       // 0040F9C0
        EndWarp,            // 0040FA60
        Quit,               // 0040FB40
        OrderedStep,        // 00414180
        ReRequest,          // 00412DA0
        RepeatAction,       // 0040FB80
        RepeatLeave,        // 0040FC30
        Heartbeat,          // 0040EF50
        EffectTick,         // 00407A90, the main loop
    }

    private struct Job
    {
        public Job* Next;
        public uint Due;
        public JobKind Kind;
        public int Id;
        public int Round;
        public fixed uint Data[9];
    }

    private Job* _jobs;

    /// <summary>Hears of an exception on one of the proxy part's own threads. In retail the proxy is a process of its own, whose end leaves the game
    /// running; here nothing of it may end the client. Called with the lock held or not: it may only keep a note.</summary>
    internal Action<Exception>? Fault;

    // So many passes of one kind that fail one after another are the end of the connection.
    private const int FaultLimit = 20;
    private readonly int[] _faultsInARow = new int[(int)JobKind.EffectTick + 1];

    /// <summary>0044E611: the proxy ends. Its host closes the sockets then.</summary>
    public bool Quit { get; private set; }

    private static Job* MakeJob(JobKind kind, int id)
    {
        var job = (Job*)NativeMemory.AllocZeroed((nuint)sizeof(Job));
        job->Kind = kind;
        job->Id = id;
        return job;
    }

    private Job* StartJob(JobKind kind, uint delay, int id)
    {
        Job* job = MakeJob(kind, id);
        SleepJob(job, delay);
        return job;
    }

    private void SleepJob(Job* job, uint delay)
    {
        job->Due = _tickCount() + delay;
        fixed (Job** head = &_jobs)
        {
            Job** at = head;
            while (*at != null && (int)(job->Due - (*at)->Due) >= 0) at = &(*at)->Next;
            job->Next = *at;
            *at = job;
        }
        if (Monitor.IsEntered(_lock)) Monitor.PulseAll(_lock);
    }

    /// <summary>Runs what is due; answers the milliseconds until the next job, or -1 when there is none. With <paramref name="goOn"/>, as the workers'
    /// thread calls it, an exception of a job goes to <see cref="Fault"/> and the next ones run: a job that repeats by itself comes again, any other
    /// is over. When one kind fails time after time the proxy part ends (<see cref="Quit"/>), and the client hears that its connection is lost.</summary>
    internal int RunDueJobs(bool goOn = false)
    {
        using (Hold())
        {
            while (_jobs != null && !_ended)
            {
                int left = (int)(_jobs->Due - _tickCount());
                if (left > 0) return left;
                Job* job = _jobs;
                _jobs = job->Next;
                bool again;
                int kind = (int)job->Kind;
                try
                {
                    again = RunJob(job);
                    _faultsInARow[kind] = 0;
                }
                catch (Exception fault)
                {
                    uint delay = job->Kind switch
                    {
                        JobKind.OrderedStep or JobKind.Heartbeat or JobKind.EffectTick => 100,
                        JobKind.ReRequest => 500,
                        JobKind.RepeatAction => 1500,
                        JobKind.RepeatLeave => 1000,
                        _ => 0,
                    };
                    again = SleepIf(delay != 0, job, delay);
                    if (!again) NativeMemory.Free(job);
                    if (!goOn) throw;
                    if (++_faultsInARow[kind] >= FaultLimit) End();
                    Fault?.Invoke(fault);
                    continue;
                }
                if (!again) NativeMemory.Free(job);
            }
            return -1;
        }
    }

    /// <summary>The threads the proxy has from its start on.</summary>
    internal void StartWorkers()
    {
        using (Hold())
        {
            if (_ended) return;
            StartJob(JobKind.Heartbeat, 0, 0);
            StartJob(JobKind.EffectTick, 50, 0);
            StartOrderedSteps();
        }
    }

    /// <summary>Starts the workers on their thread, which ends with <see cref="Quit"/>; <see cref="Dispose"/> waits for it.</summary>
    public void Start()
    {
        using (Hold())
        {
            if (_ended || _workers != null) return;
            StartWorkers();
            _workers = new Thread(RunWorkers) { IsBackground = true, Name = "proxy part" };
            _workers.Start();       // under the lock: who ends the proxy part finds a thread that runs, or none
        }
    }

    private void RunWorkers()
    {
        using (Hold())
            try
            {
                while (!Quit)
                {
                    int left = RunDueJobs(goOn: true);
                    if (Quit) break;
                    int depth = _depth;
                    _depth = 0;
                    Monitor.Wait(_lock, left);
                    _depth = depth;
                }
            }
            catch (Exception fault)
            {
                // The thread cannot go on, so the connection is over.
                End();
                Fault?.Invoke(fault);
            }
    }

    // True when the job sleeps again.
    private bool RunJob(Job* job)
    {
        int id = job->Id;
        switch (job->Kind)
        {
            case JobKind.RemoveEffect:
                SendToClient(0x0F, &id, 4);
                return false;
            case JobKind.RemoveObject:
                SendToClient(0x07, &id, 4);
                return false;
            case JobKind.EndWarp:
                EndWarp(job->Data);
                return false;
            case JobKind.OrderedStep:
                SleepJob(job, OrderedPass());
                return true;
            case JobKind.ReRequest:
                return SleepIf(ReRequestRound(job), job, 500);
            case JobKind.RepeatAction:
                return SleepIf(RepeatRound(job, 5, 0x2C, Sector.Repeated + 9, 16), job, 1500);
            case JobKind.RepeatLeave:
                return SleepIf(RepeatRound(job, 10, 0x4E, Sector.Repeated, 9), job, 1000);
            case JobKind.Heartbeat:
                SleepJob(job, HeartbeatRound(job));
                return true;
            case JobKind.EffectTick:
                TickEffects();
                SleepJob(job, 50);
                return true;
            default:
                Quit = true;
                return false;
        }
    }

    // What waits for a sector: the ends of its effects, objects and warps, and the repeated actions.
    private const uint OfASector = 1u << (int)JobKind.RemoveEffect | 1u << (int)JobKind.RemoveObject | 1u << (int)JobKind.EndWarp | 1u << (int)JobKind.RepeatAction | 1u << (int)JobKind.RepeatLeave;
    // What waits for a number of the stream.
    private const uint OfAStream = 1u << (int)JobKind.ReRequest;

    /// <summary>Not as in the proxy, whose threads know nothing of a handoff: 00412DA0 goes on for three seconds and then gives up the same number of the new sector, which can be the next
    /// handoff, and the player hangs in the gate. Here the jobs of these kinds end with what they are for. Not from a job of such a kind.</summary>
    private void EndJobs(uint kinds)
    {
        fixed (Job** head = &_jobs)
            for (Job** at = head; *at != null;)
            {
                Job* job = *at;
                if ((kinds >> (int)job->Kind & 1) == 0)
                {
                    at = &job->Next;
                    continue;
                }
                *at = job->Next;
                NativeMemory.Free(job);
            }
    }

    private bool SleepIf(bool again, Job* job, uint delay)
    {
        if (again) SleepJob(job, delay);
        return again;
    }

    private void FreeJobs()
    {
        for (Job* next; _jobs != null; _jobs = next)
        {
            next = _jobs->Next;
            NativeMemory.Free(_jobs);
        }
        Monitor.PulseAll(_lock);
    }
}
