using EnbNext.Net7.Retail;

namespace EnbNext.Net7.Tests;

/// <summary>The switches of the ported proxy part are the launcher's, /POPT and /EXREORDER, and the Master login 0x2008 tells the server
/// (00414B70 of net7proxy.exe).</summary>
public sealed unsafe class EnbProxyFeatureTests
{
    private static string Login(Net7FeatureFlags features, byte[]? answer, out short port, out int sector, out int cursor)
    {
        var sent = new List<string>();
        using var proxy = new EnbProxy(features, (_, port, at, length) => sent.Add(port + ":" + Convert.ToHexString(new ReadOnlySpan<byte>(at + 2, 2)) + Convert.ToHexString(new ReadOnlySpan<byte>(at + 12, length - 12))));
        proxy.Sleep = _ =>
        {
            if (answer == null) return;
            byte[] datagram = [(byte)(12 + answer.Length), 0, 0x09, 0x20, 5, 0, 0, 0, 0, 0, 0, 0, .. answer];
            fixed (byte* at = datagram) proxy.Receive(proxy.Sector, at, datagram.Length, 0);
        };
        port = proxy.MasterLogin(proxy.Sector, 5, 0x01020304, out sector);
        cursor = proxy.Sector.Cursor;
        Assert.Equal((5, 5), (proxy.Sector.Id, proxy.Control.Id));
        Assert.Equal("0:0F20", sent[0]);
        Assert.Equal(answer == null ? 21 : 2, sent.Count);
        return sent[1];
    }

    [Fact]
    public void TheDefaultIsTheLaunchersAndTheLiveSessionKeepsItsOwn()
    {
        var options = new Net7ServerOptions();
        using var proxy = new EnbProxy(options, static (_, _, _, _) => { });
        Assert.True(proxy.Optimise && proxy.Reorder);
        Assert.Equal(5, (int)proxy.Features);
        using var plain = new EnbProxy(options with { ProxyFeatures = Net7FeatureFlags.None }, static (_, _, _, _) => { });
        Assert.False(plain.Optimise || plain.Reorder);
    }

    [Theory]
    [InlineData(5, "3808:0820" + "04030201" + "05")]
    [InlineData(1, "3808:0820" + "04030201" + "01")]
    [InlineData(4, "3808:0820" + "04030201" + "04")]
    [InlineData(7, "3808:0820" + "04030201" + "07")]
    [InlineData(0, "3808:0820" + "04030201")]
    public void TheMasterLoginHasAFifthByteForTheSwitches(int features, string expected)
    {
        Assert.Equal(expected, Login((Net7FeatureFlags)features, [0x11, 0x22, 0, 0, 0x90, 0x0E], out short port, out int sector, out int cursor));
        Assert.Equal((3728, 0x2211, -1), (port, sector, cursor));
    }

    [Fact]
    public void WithoutAnAnswerThereIsNoSector()
    {
        Login((Net7FeatureFlags)5, null, out short port, out int sector, out int cursor);
        Assert.Equal((-1, 0, -1), (port, sector, cursor));
        Login((Net7FeatureFlags)5, [1, 2, 3, 4], out port, out sector, out _);
        Assert.Equal((-1, 0), (port, sector));
    }
}
