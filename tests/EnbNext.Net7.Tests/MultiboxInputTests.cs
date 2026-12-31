using EnbNext.App;
using EnbNext.Presentation;

namespace EnbNext.Net7.Tests;

public sealed class MultiboxInputTests
{
    [Fact]
    public void AdmissionRequiresEachOptInLeaderMembershipAndBothLifetimes()
    {
        var source=new EnbMultiboxContext(1,8,8,12,4);
        var recipient=new EnbMultiboxContext(2,7,7,21,4);
        var input=new EnbMultiboxInput(Guid.NewGuid(),"target",99,source);
        var leader=new MultiboxState(Guid.NewGuid(),"test",Guid.NewGuid(),1,"Pilot",8,null,false,true,[7],"Sector",null,false){Context=source};
        var command=new MultiboxMessage(MultiboxPeer.Version,"command",leader.Instance,input.Id,"target",null,input,recipient);
        var options=new EnbMultiboxOptions(true,false,false,true,false);
        Assert.True(command.Allows(leader,recipient,"test",options));
        Assert.False(command.Allows(leader,recipient,"test",options with {Enabled=false}));
        Assert.False(command.Allows(leader,recipient,"test",options with {FollowLeaderTarget=false,FollowLeaderFire=true}));
        Assert.False(command.Allows(leader with {Leader=false},recipient,"test",options));
        Assert.False(command.Allows(leader with {GroupMembers=[]},recipient,"test",options));
        Assert.False(command.Allows(leader with {Context=source with {Owner=13}},recipient,"test",options));
        Assert.False(command.Allows(leader,recipient with {Session=Guid.NewGuid()},"test",options));
        Assert.False(command.Allows(leader,recipient,"other",options));
        Assert.False((command with {Input=Guid.NewGuid()}).Allows(leader,recipient,"test",options));
        var fire=command with {Action="fire",Command=input with {Action="fire"}};
        Assert.False(fire.Allows(leader,recipient,"test",options));
        Assert.True(fire.Allows(leader,recipient,"test",options with {FollowLeaderFire=true,FollowLeaderTarget=false}));
    }
}
