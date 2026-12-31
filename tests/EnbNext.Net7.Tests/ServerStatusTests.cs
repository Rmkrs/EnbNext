using System.Net;
using System.Net.Sockets;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

[Collection(LoadSensitiveCollection.Name)]
public sealed class ServerStatusTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(35)]
    [InlineData(-1)]
    public async Task LauncherPacketsAndSignedCountAreExact(short count)
    {
        using var server=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        var check=Net7ServerStatusClient.CheckEndpointAsync((IPEndPoint)server.Client.LocalEndPoint!,CancellationToken.None);
        var status=await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal("10000010000000000000000000000040",Convert.ToHexString(status.Buffer));
        await server.SendAsync(new byte[]{4,0,1,16},status.RemoteEndPoint);
        var players=await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal("1000005000000000000000002C010000",Convert.ToHexString(players.Buffer));
        byte[] reply=new byte[14];System.Buffers.Binary.BinaryPrimitives.WriteInt16LittleEndian(reply.AsSpan(12),count);
        await server.SendAsync(reply,players.RemoteEndPoint);
        var result=await check;Assert.True(result.Online);Assert.False(result.Starting);
        Assert.Equal(count==-1?(short?)null:count,result.Players);
    }
    [Theory]
    [InlineData("04000B10",true)]
    [InlineData("04000210",false)]
    [InlineData("040001",false)]
    public async Task NonOnlineReplyDoesNotRequestCount(string hex,bool starting)
    {
        using var server=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));
        var check=Net7ServerStatusClient.CheckEndpointAsync((IPEndPoint)server.Client.LocalEndPoint!,CancellationToken.None);
        var request=await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(2));
        await server.SendAsync(Convert.FromHexString(hex),request.RemoteEndPoint);
        var result=await check;Assert.False(result.Online);Assert.Equal(starting,result.Starting);Assert.Null(result.Players);
        Assert.Equal(0,server.Available);
    }
    [Fact]
    public async Task CancellationClosesPendingQuery()
    {
        using var server=new UdpClient(new IPEndPoint(IPAddress.Loopback,0));using var stop=new CancellationTokenSource();
        var check=Net7ServerStatusClient.CheckEndpointAsync((IPEndPoint)server.Client.LocalEndPoint!,stop.Token);
        await server.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(2));stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>check);
    }
}
