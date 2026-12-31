using System.Net;
using System.Net.Sockets;
using System.Text;
using EnbNext.Net7.LocalData;

namespace EnbNext.Net7.Tests;

[Collection(LoadSensitiveCollection.Name)]
public sealed class EnbClientSectorEntryTests
{
    [InstalledRetailFact]
    public void EmbeddedCurrentLocalDataIsPinnedAndReadyWithoutExternalPaths()
    {
        Assert.Equal(19, Net7LocalDataAssets.CurrentGalaxyMap.Systems.Count);
        Assert.Equal(86, Net7LocalDataAssets.CurrentGalaxyMap.Sectors.Count);
        Assert.Equal(199, Net7LocalDataAssets.CurrentGalaxyMap.Gates.Count);
        Assert.Equal(5_530, Net7LocalDataAssets.CurrentCData.RecordCount);
    }

    private sealed class ClientEntryHarness : IAsyncDisposable
    {
        private readonly TcpListener _accountListener;

        private ClientEntryHarness(UdpClient masterUdp, UdpClient handoffUdp, UdpClient gameplayUdp, TcpListener accountListener)
        {
            MasterUdp = masterUdp;
            HandoffUdp = handoffUdp;
            GameplayUdp = gameplayUdp;
            _accountListener = accountListener;
        }

        public UdpClient MasterUdp { get; }
        public UdpClient HandoffUdp { get; }
        public UdpClient GameplayUdp { get; }
        public int GameplayPort => ((IPEndPoint)GameplayUdp.Client.LocalEndPoint!).Port;

        public static Task<ClientEntryHarness> CreateAsync()
        {
            var master = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            var handoff = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            var gameplay = BindGameplayPort();
            var account = new TcpListener(IPAddress.Loopback, 0);
            account.Start();
            return Task.FromResult(new ClientEntryHarness(master, handoff, gameplay, account));
        }

        public ValueTask DisposeAsync()
        {
            _accountListener.Stop();
            MasterUdp.Dispose();
            HandoffUdp.Dispose();
            GameplayUdp.Dispose();
            return ValueTask.CompletedTask;
        }

        private static UdpClient BindGameplayPort()
        {
            for (int port = 3501; port <= 4000; port++)
            {
                try { return new UdpClient(new IPEndPoint(IPAddress.Loopback, port)); }
                catch (SocketException) { }
            }
            throw new InvalidOperationException("No loopback gameplay port available in 3501..4000.");
        }

        private static async Task ReadExactAsync(NetworkStream stream, Memory<byte> destination)
        {
            int offset = 0;
            while (offset < destination.Length)
            {
                int read = await stream.ReadAsync(destination[offset..]);
                if (read == 0)
                    throw new EndOfStreamException("Loopback account client disconnected unexpectedly.");
                offset += read;
            }
        }
    }

    private static async Task<string> WaitForCaptureStopAsync(string path)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(2);
        while (DateTimeOffset.UtcNow < deadline)
        {
            string text = ReadCaptureText(path);
            if (text.Contains("\"capture-stop\"", StringComparison.Ordinal))
                return text;
            await Task.Delay(20);
        }

        throw new TimeoutException($"Capture did not stop within the expected test window: {path}");
    }

    private static string ReadCaptureText(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
