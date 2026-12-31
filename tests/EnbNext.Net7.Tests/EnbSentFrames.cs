using EnbNext.Engine;
using EnbNext.Net7.Retail;

namespace EnbNext.Net7.Tests;

/// <summary>A sclient with a line of its own, and what it writes on it: the frames as they go out, "opcode body". Its ids are 01020304 (the player's), 31323334 (his ship's) and 11121314 (the start's).</summary>
internal sealed unsafe class EnbSentFrames : IDisposable
{
    private readonly EnbClientLine* _line = EnbClientLine.Create(0);
    private readonly EnbPacketCacheConnection* _connection;
    private readonly EnbNext.RetailRender.IEnbFileFactory? _files = EnbClientGameObject.Files;
    public readonly EnbSClient Client;

    public EnbSentFrames()
    {
        // The client asks for its files when it is made. What another test left there may have none, not even one that does not open.
        var none = new EnbNext.RetailRender.EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        EnbClientGameObject.Files = none;
        _connection = EnbPacketCacheConnection.Create(EnbTcpConnection.Create(_line));
        Client = new() { FrameTime = 1000, PlayerObjectId = 0x01020304, ShipObjectId = 0x31323334, StartId1138 = 0x11121314, Connection1124 = _connection };
        EnbClientGameObject.Files = _files ?? none;
    }

    public EnbConnection* Connection => &_connection->Base.Base;

    /// <summary>What has gone out since the last time. The sizes in the headers have to fit.</summary>
    public string[] Take()
    {
        var wire = new byte[0x4000];
        int size;
        fixed (byte* to = wire) size = _line->TakeWritten(to, wire.Length);
        var frames = new List<string>();
        for (int at = 0; at < size;)
        {
            int length = BitConverter.ToInt16(wire, at);
            Assert.InRange(length, 4, size - at);
            frames.Add($"{BitConverter.ToInt16(wire, at + 2):X2} {Convert.ToHexString(wire.AsSpan(at + 4, length - 4))}");
            at += length;
        }
        return [.. frames];
    }

    public void Dispose()
    {
        Client.Destroy();
        EnbConnection.Delete(Connection);
        EnbClientLine.Release(_line);
        EnbClientGameObject.Files = _files;
    }
}
