using EnbNext.Rendering.OpenGL;
using EnbNext.RetailRender.Tests;
using Xunit;
namespace EnbNext.Net7.Tests;
public class GlFenceWaitTests
{
    private readonly struct FuncPoll(Func<nint,uint,uint> poll,Func<bool>? giveUp=null) : IFencePoll
    { public uint Poll(nint sync,uint flags)=>poll(sync,flags); public bool GiveUp()=>giveUp?.Invoke()==true; }
    [Fact] public void PendingQuerySleepsAndCompletesWithoutFalseTimeout()
    {
        long now=0;int calls=0,sleeps=0;var flags=new List<uint>();
        uint result=EnbGlFenceWait.Wait(1,new FuncPoll((_,f)=>{flags.Add(f);return ++calls==3?0x911Cu:0x911Bu;}),()=>now,()=>{sleeps++;now+=1;},50);
        Assert.Equal(0x911Cu,result);Assert.Equal(2,sleeps);Assert.Equal(new uint[]{1,0,0},flags);
    }
    [Fact] public void OnlyGivingUpEndsAWaitThatNeverSignals()
    {
        long now=0;int sleeps=0,asked=0;
        uint result=EnbGlFenceWait.Wait(1,new FuncPoll((_,_)=>0x911Bu,()=>++asked==4),()=>now,()=>{sleeps++;now+=5;},50);
        Assert.Equal(0x911Bu,result);Assert.Equal(200,now);Assert.Equal(40,sleeps);
        Assert.Equal(200,EnbGlFenceWait.LastWaitTicks);
        EnbGlFenceWait.Wait(1,new FuncPoll((_,_)=>0x911Cu),()=>now,()=>{},50);
        Assert.Equal(0,EnbGlFenceWait.LastWaitTicks);
    }
    [Theory][InlineData(0x911A)][InlineData(0x911D)]
    public void ReadyAndFailedReturnWithoutSleeping(uint result)
        =>Assert.Equal(result,EnbGlFenceWait.Wait(1,new FuncPoll((_,_)=>result),()=>0,()=>throw new Exception("Unexpected sleep"),50));
    [ThreadStatic] private static int pendingPolls;
    [Fact] public void APreparedThreadSleepsOnItsFirstPendingFenceWithoutAllocating()
    {
        uint result=0;int polls=0;Exception? failure=null;
        var thread=new Thread(()=>
        {
            Func<nint,uint,uint> poll=static (_,_)=>pendingPolls++==0?0x911Bu:0x911Au;
            EnbGlFenceWait.Prepare();
            pendingPolls=0; // this thread's static block exists before measuring
            Action wait=()=>{result=EnbGlFenceWait.Wait(1,new FuncPoll(poll));polls=EnbGlFenceWait.LastPolls;};
            // The thread's first wait is the one that counts: nothing is done before it. A failure names the types.
            try{EnbAllocations.None(1,wait);}catch(Exception e){failure=e;}
        });
        thread.Start();thread.Join();
        if(failure is not null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
        Assert.Equal(0x911Au,result);Assert.Equal(2,polls);
    }
}
