using System.Collections.Immutable;
using EnbNext.Engine;
using EnbNext.Presentation;
using Xunit;
namespace EnbNext.Net7.Tests;
public sealed class TrackedMissionsTests
{
    private static (int Id,bool CanClear) Mission(int id,bool done=false)=>(id,done);
    private static List<int> Ids(params (int Id,bool CanClear)[] log)=>[.. log.Select(m=>m.Id)];
    [Fact] public void TerminalAndVanishedMissionsDropOut()
    {
        var tracked=new List<int>{1,2,3};(int,bool)[] before=[Mission(1),Mission(2),Mission(3)];
        Assert.False(EnbTrackedMissions.Update(tracked,before,[],[],false));
        Assert.True(EnbTrackedMissions.Update(tracked,[Mission(1),Mission(2,done:true)],Ids(before),[],false));
        Assert.Equal([1],tracked);
        // An empty log (not yet received / resync) never prunes.
        Assert.False(EnbTrackedMissions.Update(tracked,[],Ids(Mission(1)),[],false));
        Assert.Equal([1],tracked);
    }
    [Fact] public void UnseenTrackedMissionWaitsForTheLog()
    {
        var tracked=new List<int>{5};
        Assert.False(EnbTrackedMissions.Update(tracked,[Mission(1)],[],[],false));
        Assert.Equal([5],tracked);
    }
    [Fact] public void NewMissionsTrackOnlyWithAutoTrack()
    {
        var tracked=new List<int>();(int Id,bool CanClear)[] log=[Mission(1),Mission(2)];
        Assert.False(EnbTrackedMissions.Update(tracked,log,Ids(log),[log[0]],false));
        Assert.Empty(tracked);
        Assert.True(EnbTrackedMissions.Update(tracked,log,Ids(log),[log[1]],true));
        Assert.Equal([2],tracked);
        Assert.False(EnbTrackedMissions.Update(tracked,log,Ids(log),[log[1]],true));
        Assert.False(EnbTrackedMissions.Update(tracked,[Mission(1),Mission(2),Mission(3,done:true)],Ids(log),[Mission(3,done:true)],true));
    }
}
