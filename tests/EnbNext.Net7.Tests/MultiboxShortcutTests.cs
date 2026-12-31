using EnbNext.App;
using EnbNext.Presentation;
namespace EnbNext.Net7.Tests;
public sealed class MultiboxShortcutTests
{
    [Fact]
    public async Task ShortcutPresentationSurvivesFramingWithAllTwelveSlots()
    {
        var slots=Enumerable.Range(0,12).Select(i=>new EnbRemoteShortcut(i,"Skill"+i,"Tooltip\n"+i,"icon.tga",.2f,.4f,.6f,i%2==0,i%3==0,i%4==0){RangeFrame=i,RangeAngle=i*.1f}).ToArray();
        var state=new MultiboxState(Guid.NewGuid(),"server",Guid.NewGuid(),1,"Pilot",8,null,false,false,[],"Sector",null,false){Shortcuts=slots};
        var message=new MultiboxMessage(MultiboxPeer.Version,"state",state.Instance,Guid.Empty,"",state);
        using var stream=new MemoryStream();await MultiboxPeer.WriteAsync(stream,message,default);stream.Position=0;
        var received=await MultiboxPeer.ReadAsync(stream,default);
        Assert.Equal(slots,received.State!.Shortcuts);
    }
    [Fact]
    public void ExplicitShortcutRequiresParticipationLeaderContextAndBoundedSlot()
    {
        var source=new EnbMultiboxContext(1,8,8,12,4);
        var recipient=new EnbMultiboxContext(2,7,7,21,4);
        var leader=new MultiboxState(Guid.NewGuid(),"test",Guid.NewGuid(),1,"Pilot",8,null,false,true,[7],"Sector",null,false){Context=source};
        var input=new EnbMultiboxInput(Guid.NewGuid(),"shortcut",11,source);
        var command=new MultiboxMessage(MultiboxPeer.Version,"command",leader.Instance,input.Id,"shortcut",null,input,recipient);
        var options=new EnbMultiboxOptions(Enabled:true);
        Assert.True(command.Allows(leader,recipient,"test",options));
        Assert.False(command.Allows(leader,recipient,"test",options with {Enabled=false}));
        Assert.False(command.Allows(leader with {Leader=false},recipient,"test",options));
        Assert.False(command.Allows(leader with {GroupMembers=[]},recipient,"test",options));
        Assert.False(command.Allows(leader,recipient with {Sector=5},"test",options));
        Assert.False(command.Allows(leader,recipient,"another",options));
        Assert.False((command with {Command=input with {Target=12}}).Allows(leader,recipient,"test",options));
        Assert.False((command with {Command=input with {Target=uint.MaxValue}}).Allows(leader,recipient,"test",options));
    }
    [Fact]
    public void FeedbackRejectsOlderDiscoveryAndForeignContextsWithoutChangingAuthority()
    {
        var context=new EnbMultiboxContext(1,8,8,12,4);
        var known=new MultiboxState(Guid.NewGuid(),"test",Guid.NewGuid(),1,"Pilot",8,null,false,false,[7],"Sector",null,false){Context=context,ShortcutRevision=4};
        var slot=new EnbRemoteShortcut(0,"Buff","Buff","icon",1,1,1,true,true,false){RangeFrame=15};
        var newer=known with {ShortcutRevision=5,Shortcuts=[slot],Leader=true,GroupMembers=[]};
        var merged=MultiboxPeer.MergeShortcutFeedback(known,newer);
        Assert.Equal(slot,Assert.Single(merged.Shortcuts));Assert.False(merged.Leader);Assert.Equal(known.GroupMembers,merged.GroupMembers);
        Assert.Same(merged,MultiboxPeer.MergeShortcutFeedback(merged,known));
        Assert.Same(known,MultiboxPeer.MergeShortcutFeedback(known,newer with {Instance=Guid.NewGuid()}));
        Assert.Same(known,MultiboxPeer.MergeShortcutFeedback(known,newer with {Shortcuts=[slot with {Slot=12}]}));
    }
    [Fact]
    public void UnchangedDiscoveryKeepsKnownStatesAndArray()
    {
        var context=new EnbMultiboxContext(1,8,9,10,5);
        var slot=new EnbRemoteShortcut(0,"Buff","Buff","icon",1,1,1,true,false,false);
        var a=new MultiboxState(Guid.NewGuid(),"test",Guid.NewGuid(),1,"Pilot",8,null,false,true,[7,8],"Sector",null,false){Context=context,Shortcuts=[slot]};
        var b=new MultiboxState(Guid.NewGuid(),"test",Guid.NewGuid(),2,"Other",7,null,false,false,[7,8],"Sector",null,false){Context=context};
        MultiboxState[] known=[a,b];
        // A round reads every state again: equal contents in new arrays and records.
        var again=MultiboxPeer.MergeDiscovered(known,[a with {GroupMembers=[7,8],Shortcuts=[slot with {}],Context=context with {}},b with {GroupMembers=[7,8]}]);
        Assert.Same(known,again);
        // One changed peer: a new array with the unchanged peer's known instance.
        var moved=MultiboxPeer.MergeDiscovered(known,[a with {GroupMembers=[7,8]},b with {Sector="Other"}]);
        Assert.NotSame(known,moved);Assert.Same(a,moved[0]);Assert.Equal("Other",moved[1].Sector);
        // A peer gone: a new, shorter array.
        Assert.Same(a,Assert.Single(MultiboxPeer.MergeDiscovered(known,[a with {}])));
        Assert.False(MultiboxPeer.SameState(a,a with {GroupMembers=[7]}));
        Assert.False(MultiboxPeer.SameState(a,a with {Shortcuts=[slot with {Usable=false}]}));
    }
}
