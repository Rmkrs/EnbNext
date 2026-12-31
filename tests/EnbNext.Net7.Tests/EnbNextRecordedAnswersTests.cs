using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>What the handlers of the port answer by themselves in the recorded sessions, beside what Next answered there.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[Trait("Category", "Heavy")]
public sealed unsafe class EnbNextRecordedAnswersTests(ITestOutputHelper output) : EnbEffectPacketTestBase
{
    // What Next sent, by opcode, in the order of its files; in how many of its answers to 0x05 the question for the time stands right before the answer.
    private static (Dictionary<int, int> Sent, int Pairs) FromNext()
    {
        var sent = new Dictionary<int, int>();
        int pairs = 0;
        var seen = new HashSet<string>();
        foreach (string file in EnbRecordedSessions.Files())
        {
            var frames = EnbWireFile.ReadFrames(file);
            using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
            foreach (var frame in frames) hash.AppendData(frame.WireBytes);
            if (!seen.Add(Convert.ToHexString(hash.GetHashAndReset()))) continue;
            int before = 0;
            foreach (var frame in frames)
            {
                if (frame.Direction == EnbWireDirection.Inbound || frame.Transport == EnbWireTransport.Tcp || frame.WireBytes.Length < 12) continue;
                int opcode = BitConverter.ToUInt16(frame.WireBytes, 2);
                sent[opcode] = sent.GetValueOrDefault(opcode) + 1;
                if (opcode == 0x06 && before == 0x44) pairs++;
                if (opcode is 0x06 or 0x44) before = opcode;
            }
        }
        return (sent, pairs);
    }

    [Fact]
    public void ASectorIsAnsweredAsNextAnswersIt()
    {
        if (EnbRecordedSessions.Files().Length == 0)
        {
            output.WriteLine(EnbRecordedSessions.NotSet);
            return;
        }
        int starts = 0;
        EnbRecordedSessions.Play(() => { }, (opcode, body, now) =>
        {
            if (opcode != 0x05) return;
            starts++;
            EnbPacketTestClient.Sent.Clear();
            byte* frame = (byte*)EnbRetailHeap.AllocateMemory((uint)body.Length + 4);
            *(short*)frame = (short)(body.Length + 4);
            *(short*)(frame + 2) = (short)opcode;
            body.CopyTo(new Span<byte>(frame + 4, body.Length));
            var packet = EnbPacketFactory.FromFrame(frame);
            EnbRetailHeap.FreeMemory(frame);
            Assert.True(packet->Vt->ProcessPacket(packet, Client));
            EnbPacket.Delete(packet);
            // First the question for the time, then the id the server gave (00733440).
            Assert.Equal([0x44, 0x06], EnbPacketTestClient.Sent.Select(static x => (int)x.Item1));
            Assert.True(body[..4].SequenceEqual(EnbPacketTestClient.Sent[1].Item2));
        });
        var (next, pairs) = FromNext();
        string report = $"0x05 {starts}; Next 06 x{next.GetValueOrDefault(0x06)}, 44 x{next.GetValueOrDefault(0x44)}, 44 before 06 in {pairs}";
        output.WriteLine(report);
        Assert.True(starts > 0, report);
        Assert.Equal((starts, starts), (next.GetValueOrDefault(0x06), pairs));
    }
}
