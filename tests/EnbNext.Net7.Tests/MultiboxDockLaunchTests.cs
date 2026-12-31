using EnbNext.App;
using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

public sealed class MultiboxDockLaunchTests
{
    [Fact]
    public void DockLandAndLaunchFollowTheirOwnOptInAndContext()
    {
        var space=new EnbMultiboxContext(1,8,8,12,4);
        var station=new EnbMultiboxContext(1,8,0,0,0x5000);
        var alt=new EnbMultiboxContext(2,7,7,21,4);
        var altStation=new EnbMultiboxContext(2,7,0,0,0x5000);
        var leader=new MultiboxState(Guid.NewGuid(),"test",Guid.NewGuid(),1,"Pilot",8,null,false,true,[7],"Sector",null,false)
            {Context=space,StationContext=station};
        var options=new EnbMultiboxOptions(true);
        foreach(string action in new[]{"dock","land"})
        {
            var input=new EnbMultiboxInput(Guid.NewGuid(),action,99,space);
            var command=new MultiboxMessage(MultiboxPeer.Version,"command",leader.Instance,input.Id,action,null,input,alt);
            Assert.False(command.Allows(leader,alt,"test",options));
            Assert.False(command.Allows(leader,alt,"test",options with {FollowLeaderLaunch=true,FollowLeaderTarget=true}));
            Assert.True(command.Allows(leader,alt,"test",options with {FollowLeaderDock=true}));
            Assert.False(command.Allows(leader with {Context=space with {Owner=1}},alt,"test",options with {FollowLeaderDock=true}));
        }
        var launch=new EnbMultiboxInput(Guid.NewGuid(),"launch",0x5000,station);
        var message=new MultiboxMessage(MultiboxPeer.Version,"command",leader.Instance,launch.Id,"launch",null,launch,altStation);
        Assert.False(message.Allows(leader,altStation,"test",options with {FollowLeaderDock=true}));
        Assert.True(message.Allows(leader,altStation,"test",options with {FollowLeaderLaunch=true}));
        // A space identity of the leader never authorizes a station command.
        Assert.False(message.Allows(leader with {StationContext=null},altStation,"test",options with {FollowLeaderLaunch=true}));
        Assert.False(message.Allows(leader,altStation with {Sector=0x5001},"test",options with {FollowLeaderLaunch=true}));
        var peer=leader with {FollowDock=true,FollowLaunch=false};
        Assert.Equal(station,peer.ContextFor("launch"));Assert.Equal(space,peer.ContextFor("dock"));
        Assert.True(peer.Follows("land"));Assert.False(peer.Follows("launch"));
    }
}
