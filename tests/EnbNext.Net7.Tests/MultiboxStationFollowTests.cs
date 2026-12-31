using System.Collections.Immutable;
using System.Numerics;
using System.Text.Json;
using EnbNext.App;
using EnbNext.Client;
using EnbNext.Presentation;
using EnbNext.Rendering;

namespace EnbNext.Net7.Tests;

public sealed class MultiboxStationFollowTests
{

    [Fact]
    public void StationPlaceAndSpawnDrawCrossTheLocalBus()
    {
        var state=new MultiboxState(Guid.NewGuid(),"test",Guid.NewGuid(),1,"Pilot",8,null,false,true,[7],"Sector",null,false)
            {StationPose=new(10651,2,1.5f,-2,3,true),StationSpawn=new(10651,4,17)};
        var input=new EnbMultiboxInput(Guid.NewGuid(),"dock",99,new(1,8,8,12,4)){SpawnDraw=.375};
        var message=new MultiboxMessage(MultiboxPeer.Version,"command",state.Instance,input.Id,"dock",state,input);
        var copy=JsonSerializer.Deserialize<MultiboxMessage>(JsonSerializer.SerializeToUtf8Bytes(message))!;
        Assert.Equal(state.StationPose,copy.State!.StationPose);
        Assert.Equal(state.StationSpawn,copy.State.StationSpawn);
        Assert.Equal(.375,copy.Command!.SpawnDraw);
    }
}
