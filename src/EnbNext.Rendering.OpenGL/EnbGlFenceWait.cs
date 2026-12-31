using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
namespace EnbNext.Rendering.OpenGL;

// The bundled ANGLE D3D11 implementation truncates a sub-second glClientWaitSync
// timeout to zero, so the wait polls without a driver wait and sleeps in between.
/// <summary>A fence query that does not wait (glClientWaitSync with a zero timeout), and whether there is a reason not to wait on.</summary>
internal interface IFencePoll { uint Poll(nint sync,uint flags); bool GiveUp(); }

internal static class EnbGlFenceWait
{
    [ThreadStatic] private static Sleeper? sleeper;
    [ThreadStatic] internal static int LastPolls;
    /// <summary>How long this thread's last wait took.</summary>
    [ThreadStatic] internal static long LastWaitTicks;
    private static readonly Func<long> clock=Stopwatch.GetTimestamp;
    private static readonly Action pause=()=> (sleeper??=new()).Wait();
    [ThreadStatic] private static int preparePolls;
    /// <summary>Creates this render thread's sleeper and runs one pending wait through it up front, so the
    /// first fence that must sleep allocates nothing.</summary>
    internal static void Prepare()
    {
        if(sleeper is not null)return;
        sleeper=new();
        preparePolls=0;
        Wait(0,new PreparePoll());
        LastPolls=0;
    }
    private readonly struct PreparePoll : IFencePoll
    { public uint Poll(nint sync,uint flags)=>preparePolls++==0?0x911Bu:0x911Au; public bool GiveUp()=>false; }
    internal static uint Wait<TPoll>(nint sync,TPoll poll) where TPoll:IFencePoll =>
        Wait(sync,poll,clock,pause,Stopwatch.Frequency/10);
    /// <summary>Sleeps until the fence signals, however long that takes. Each <paramref name="askEvery"/> it asks
    /// <see cref="IFencePoll.GiveUp"/>; only then does it answer GL_TIMEOUT_EXPIRED (0x911B).</summary>
    internal static uint Wait<TPoll>(nint sync,TPoll poll,Func<long> timestamp,Action sleep,long askEvery) where TPoll:IFencePoll
    {
        long start=timestamp(),asked=start;LastPolls=0;
        while(true)
        {
            uint result=poll.Poll(sync,LastPolls++==0?1u:0u);
            long now=timestamp();LastWaitTicks=now-start;
            if(result!=0x911B)return result;
            if(now-asked>=askEvery){asked=now;if(poll.GiveUp())return result;}
            sleep();
        }
    }
    private sealed class Sleeper
    {
        private readonly EventWaitHandle? timer;
        internal Sleeper()
        {
            if(!OperatingSystem.IsWindows())return;
            var handle=CreateWaitableTimerExW(0,null,2,0x1F0003);
            if(handle.IsInvalid){handle.Dispose();return;}
            timer=new(false,EventResetMode.AutoReset){SafeWaitHandle=handle};
        }
        internal void Wait()
        {
            long due=-2500; // 250 microseconds, sleeping in the kernel.
            if(timer is not null && SetWaitableTimer(timer.SafeWaitHandle,ref due,0,0,0,false))timer.WaitOne();
            else Thread.Sleep(1);
        }
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    private static extern SafeWaitHandle CreateWaitableTimerExW(nint attributes,string? name,uint flags,uint access);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer,ref long dueTime,int period,nint callback,nint argument,[MarshalAs(UnmanagedType.Bool)]bool resume);
}
