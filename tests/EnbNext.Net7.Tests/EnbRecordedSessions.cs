using System.Security.Cryptography;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Protocol;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>The sessions with the server that Next recorded on this PC (*.enbcap.jsonl: ENBNEXT_RECORDINGS names the folders with them, and single files, with what separates the folders in PATH between them), as the frames the port's proxy part
/// makes of them for the client. They stay where they are, and nothing of a frame may be printed but its opcode, its length and counts.</summary>
internal static unsafe class EnbRecordedSessions
{
    /// <summary>What a test says that has no recordings to play.</summary>
    public const string NotSet = "ENBNEXT_RECORDINGS is not set: no recorded session is played.";

    public delegate void FrameReader(int opcode, ReadOnlySpan<byte> body, uint milliseconds);

    /// <summary>None when the variable is not set. When it is and there is no recording, or one that it names is gone, the test fails: it must not do nothing without a word. No name of a file is told, for a player may stand in it.</summary>
    public static string[] Files()
    {
        if (Environment.GetEnvironmentVariable("ENBNEXT_RECORDINGS") is not { Length: > 0 } named) return [];
        string[] places = named.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        int gone = places.Count(static p => !Directory.Exists(p) && !File.Exists(p));
        Assert.True(gone == 0, $"{gone} of the {places.Length} places in ENBNEXT_RECORDINGS are not there.");
        string[] files = [.. places.SelectMany(static p => File.Exists(p) ? (IEnumerable<string>)[p] : Directory.GetFiles(p, "*.enbcap.jsonl", SearchOption.AllDirectories).Order(StringComparer.Ordinal))];
        Assert.True(files.Length > 0, "ENBNEXT_RECORDINGS is set, and there is no recorded session.");
        return files;
    }

    /// <summary>Every file that is not a copy of another one: <paramref name="begin"/>, then its frames. The answer says how much there was.</summary>
    public static string Play(Action begin, FrameReader read)
    {
        string[] files = Files();
        if (files.Length == 0) return NotSet;
        var seen = new HashSet<string>();
        long datagrams = 0;
        foreach (string file in files)
        {
            var frames = EnbWireFile.ReadFrames(file);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach (var frame in frames) hash.AppendData(frame.WireBytes);
            if (!seen.Add(Convert.ToHexString(hash.GetHashAndReset()))) continue;
            begin();
            datagrams += Session(frames, read);
        }
        return $"{files.Length} files, {seen.Count} of them different, {datagrams} datagrams of 0x2016 and 0x201A";
    }

    /// <summary>One of them.</summary>
    public static void Play(string file, FrameReader read) => Session(EnbWireFile.ReadFrames(file), read);

    // The datagrams of the server through the proxy part's order and its walk over the records. The account's frames came over TCP and are frames as they are.
    internal static int Session(IReadOnlyList<EnbWireFrame> frames, FrameReader read)
    {
        var line = EnbClientLine.Create(0);
        uint clock = 50000;
        int datagrams = 0;
        // The recordings were made with splits at 512 bytes, so without /POPT.
        using (var proxy = new EnbProxy(false, false, static (_, _, _, _) => { }, () => clock) { Line = line, ReRequest = static _ => { } })
        {
            proxy.Sector.Id = proxy.Control.Id = 1;
            proxy.Sector.Cursor = -1;
            byte[] buffer = new byte[0x20000];
            int have = 0;
            foreach (var frame in frames)
            {
                if (frame.Direction != EnbWireDirection.Inbound) continue;
                byte[] wire = frame.WireBytes;
                uint now = (uint)(frame.ElapsedMicroseconds / 1000);
                if (frame.Transport == EnbWireTransport.Tcp)
                {
                    if (wire.Length >= 4 && BitConverter.ToInt16(wire, 0) == wire.Length) read(BitConverter.ToUInt16(wire, 2), wire.AsSpan(4), now);
                    continue;
                }
                if (wire.Length < 12) continue;
                int outer = BitConverter.ToUInt16(wire, 2);
                clock = 50000 + now;
                if (outer is not (0x2016 or 0x201A))
                {
                    if (outer is > 0 and <= 0xFE) read(outer, wire.AsSpan(12), now);
                    continue;
                }
                proxy.Sector.Forwards = true;               // the host's, after a handoff
                if (datagrams++ == 0 && BitConverter.ToInt32(wire, 8) is > 0 and var number) proxy.Sector.Cursor = number;      // begun in the middle of a sector
                // A frame of more than 512 bytes that is whole: without /POPT the proxy takes it for the start of a split and waits for ever; with it, as it is played now, it does not.
                if (wire.Length > 12 + 512 && outer == 0x2016 && BitConverter.ToInt16(wire, 12) == wire.Length - 12)
                {
                    read(BitConverter.ToUInt16(wire, 14), wire.AsSpan(16), now);
                    wire = [12, 0, .. wire.AsSpan(2, 10)];
                }
                fixed (byte* at = wire) proxy.Arrive(proxy.Sector, at, wire.Length, outer == 0x201A ? (byte)1 : (byte)0);
                while (proxy.Step()) { }
                fixed (byte* to = buffer)
                {
                    int got;
                    while ((got = line->Read(to + have, buffer.Length - have)) > 0)
                    {
                        have += got;
                        int done = 0;
                        while (have - done >= 4 && *(short*)(to + done) is var length && length >= 4 && length <= have - done)
                        {
                            read(*(ushort*)(to + done + 2), new ReadOnlySpan<byte>(to + done + 4, length - 4), now);
                            done += length;
                        }
                        Buffer.MemoryCopy(to + done, to, buffer.Length, have - done);
                        have -= done;
                    }
                }
            }
        }
        EnbClientLine.Release(line);
        EnbClientLine.Release(line);
        return datagrams;
    }
}

/// <summary>The recorded sessions through the ported handlers. What the port refuses of senseless data must refuse nothing of a real session. Every
/// base asset is an object that shows nothing here, so this is about the packets, not the models.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[Trait("Category", "Heavy")]
public sealed unsafe class EnbRecordedSessionHandlerTests(ITestOutputHelper output) : EnbEffectPacketTestBase
{
    // What this client has not, by opcode and retail's line: the definitions of effects and damage texts, avatardef.ini, the decals, the font, the bridge, the main view, a station. And one that is the
    // server's: 110 trees whose last value is not whole (0x6E), which retail reports too.
    private static readonly string[] s_known =
    [
        "09 report 0x3C0", "0A report 0x3C0", "0B report 0x3C0", "0E report 0x3C0",       // no such effect: there is no effect.ini here
        "09 report 0x267", "0A report 0x283", "0B report 0x29E", "0B report 0x2AF", "0B report 0x2B0", "0B report 0x3B6", "0E report 0x2F7", "10 report 0x0", "11 report 0x0", "1B report 0x6E",
        "52 report 0x26D", "61 NullReferenceException for the player, without a bridge", "61 report 0x26D", "64 report 0x6BF", "70 report 0x26D", "81 report 0x0", "83 report 0x0", "9C report 0x8F1", "BD report 0xC3D",
        "B2 ArgumentOutOfRangeException in the font",
    ];

    [Fact]
    public void NothingOfARealSessionIsRefused()
    {
        var assets = new StringBuilder();
        for (int i = 0; i < 6000; i++) assets.Append("[BASE-").Append(i).Append("]\nNULLOBJECT=1\n");
        assets.Append("[BASE-19206]\nNULLOBJECT=1\n");       // when two players trade in a station
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse(assets.ToString());
        var said = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var done = new SortedDictionary<int, int>();
        void Add(string what) => said[what] = said.GetValueOrDefault(what) + 1;
        Client.LocalPlayer.Initialize(1);
        using var files = new EnbInterfaceTextTestSetup();         // the galaxy asks for its layout
        var galaxy = Client.Galaxy12A0 = EnbRetailHeap.AllocateMemory<EnbGalaxyMapClient>();
        EnbGalaxyMapClient.Construct(galaxy, false);
        using var login = new EnbLoginPacketTests.LoginTask();       // the client of what the global server sends
        bool timed = false;
        string how = EnbRecordedSessions.Play(() =>
        {
            Client.DeleteGameObjects();
            Client.LocalPlayer.Destroy();
            Client.LocalPlayer.Initialize(1);
            timed = false;
        }, (opcode, body, now) =>
        {
            Client.FrameTime = 10000 + now;
            if (opcode == 0x34 && body.Length >= 12)
            {
                Client.ServerTimeOffset = (long)BitConverter.ToUInt32(body[8..]) - Client.FrameTime;     // 0x34 itself is not here
                timed = true;
            }
            if (!timed && opcode is 0x08 or 0x3E or 0x3F or 0x46) return;
            byte* frame = (byte*)EnbRetailHeap.AllocateMemory((uint)body.Length + 4);
            *(short*)frame = (short)(body.Length + 4);
            *(short*)(frame + 2) = (short)opcode;
            body.CopyTo(new Span<byte>(frame + 4, body.Length));
            Lines.Clear();
            var packet = EnbPacketFactory.FromFrame(frame);
            EnbRetailHeap.FreeMemory(frame);
            if (packet == null) { Add($"{opcode:X2} no packet"); return; }
            try
            {
                if (!packet->Vt->ProcessPacket(packet, opcode is 0x01 or 0x6F or 0x70 or 0x75 or 0x76 or 0x78 ? login : Client)) Add($"{opcode:X2} waits");
                done[opcode] = done.GetValueOrDefault(opcode) + 1;
            }
            catch (NotSupportedException) { Add($"{opcode:X2} is of a later chunk"); }
            catch (Exception fault)
            {
                // Not the first line of the trace for what is known: the JIT puts small methods into their callers when a run is long.
                string where = opcode == 0x61 && Client.Bridge128C is null && body.Length >= 4 && BitConverter.ToUInt32(body) == Client.PlayerObjectId ? "for the player, without a bridge"
                    : opcode == 0xB2 && fault.StackTrace?.Contains("EnbInterfaceFont", StringComparison.Ordinal) == true ? "in the font"
                    : "at " + fault.StackTrace?.Split('\n')[0].Trim().Split('(')[0];
                Add($"{opcode:X2} {fault.GetType().Name} {where}");
            }
            EnbPacket.Delete(packet);
            if (opcode == 0x97)
            {
                uint command = Net7GalaxyMapUpdates.Command(body, out _);
                if (command != 4) Add($"97 of type {command}");
            }
            foreach (int line in Lines) Add($"{opcode:X2} report 0x{line:X}");
            if (opcode == 0x3A) Client.DeleteGameObjects();
        });
        Client.DeleteGameObjects();
        Client.LocalPlayer.Destroy();
        EnbGalaxyMapClient.Destruct(galaxy);
        EnbRetailHeap.FreeMemory(galaxy);
        Client.Galaxy12A0 = null;
        string report = how + "\nhandled: " + string.Join(", ", done.Select(static d => $"{d.Key:X2} {d.Value}")) + "\n" + string.Join("\n", said.Select(static s => $"{s.Key}: {s.Value}"));
        output.WriteLine(report);
        if (Environment.GetEnvironmentVariable("ENB_7F_REPORT") is { Length: > 0 } file) File.AppendAllText(file, "HANDLERS\n" + report + "\n");
        string[] unknown = [.. said.Keys.Where(static k => !k.EndsWith("later chunk", StringComparison.Ordinal) && !s_known.Contains(k))];
        Assert.Empty(unknown);
    }
}
