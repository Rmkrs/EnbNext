using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>What a frame of the server does not have is not said; no field of a packet holds what its block held before. Every packet the client can be sent, from frames that end early.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbShortFrameTests
{
    private const uint Old = 0x5A5A5A5A;
    private const int Count = EnbGlobalAvatarListPacket.AvatarCount;

    // The free blocks that come next, of every size a packet can have.
    private static void LeaveOldMemory()
    {
        var blocks = stackalloc nint[4];
        for (uint size = 12; size < 0x7F0; size += 16)
        {
            for (int i = 0; i < 4; i++)
            {
                blocks[i] = (nint)EnbRetailHeap.AllocateMemory(size);
                new Span<byte>((void*)blocks[i], (int)size).Fill(0x5A);
            }
            for (int i = 0; i < 4; i++) EnbRetailHeap.FreeMemory((void*)blocks[i]);
        }
    }

    [Fact]
    public void NoFieldHoldsOldMemory()
    {
        byte* frame = stackalloc byte[0x100];
        var held = new List<string>();
        int made = 0;
        for (int opcode = 1; opcode < 0x200; opcode++)
        {
            if (EnbClientStubPacket.Find((short)opcode) != null) continue;      // what only the server gets
            foreach (int body in new[] { 0, 1, 2, 3, 4, 5, 6, 8, 11, 12, 16, 20, 33, 64 })
            {
                new Span<byte>(frame, 0x100).Clear();
                *(short*)frame = (short)(body + 4);
                *(short*)(frame + 2) = (short)opcode;
                LeaveOldMemory();
                var packet = EnbPacketFactory.FromFrame(frame);
                if (packet == null) break;
                made++;
                // The block's own size stands before it.
                int size = (int)(*((uint*)packet - 1) - 4);
                for (int at = 0; at + 4 <= size; at += 4)
                    if (*(uint*)((byte*)packet + at) == Old) held.Add($"{opcode:X} with {body} bytes: +{at:X}");
                EnbPacket.Delete(packet);
            }
        }
        Assert.True(made > 1000, $"{made} packets");
        Assert.True(held.Count == 0, string.Join("\n", held.Take(40)));
    }

    // The first byte of these entries that is still old. Not looked at are the addresses in them, for one of those can have any byte: the table at the start of an entry, and the characters of its text when it has one there.
    private static int FindOld(void* entries, int size, int text)
    {
        var bytes = new ReadOnlySpan<byte>(entries, Count * size);
        for (int i = 0; i < bytes.Length; i++)
        {
            int at = i % size;
            if (at < sizeof(nint) || text != 0 && at >= text && at < text + sizeof(nint)) continue;
            if (bytes[i] == 0x5A) return i;
        }
        return -1;
    }

    // The characters of the global server's list lie in two blocks beside the packet, too large for the pages of the heap.
    [Fact]
    public void TheCharactersOfTheListHoldNone()
    {
        int infos = Count * sizeof(EnbAvatarInfo), looks = Count * sizeof(EnbAvatarData);
        LeaveOldMemory();
        byte* one = (byte*)EnbRetailHeap.AllocateMemory((uint)infos), other = (byte*)EnbRetailHeap.AllocateMemory((uint)looks);
        new Span<byte>(one, infos).Fill(0x5A);
        new Span<byte>(other, looks).Fill(0x5A);
        EnbRetailHeap.FreeMemory(one);
        EnbRetailHeap.FreeMemory(other);
        var packet = new EnbPacketTestFrame().Make<EnbGlobalAvatarListPacket>(0x70);
        // The same blocks again, so what was in them would be seen.
        Assert.Equal((-1, -1), (FindOld(packet->Infos, sizeof(EnbAvatarInfo), 0), FindOld(packet->Avatars, sizeof(EnbAvatarData), (int)((byte*)&packet->Avatars->Text.Ptr - (byte*)packet->Avatars))));
        // The byte in an address is no old memory; beside one it is.
        void* table = packet->Infos[1].Vt;
        *((byte*)(packet->Infos + 1) + 4) = 0x5A;
        Assert.Equal(-1, FindOld(packet->Infos, sizeof(EnbAvatarInfo), 0));
        packet->Infos[1].Vt = (EnbPacketPartVt*)table;
        packet->Infos[4].Bytes3C[0x50] = 0x5A;
        Assert.Equal(4 * sizeof(EnbAvatarInfo) + (int)(packet->Infos->Bytes3C + 0x50 - (byte*)packet->Infos), FindOld(packet->Infos, sizeof(EnbAvatarInfo), 0));
        EnbPacket.Delete(&packet->Base);
    }

    [Fact]
    public void AnAnswerWithoutAStatusSaysNone()
    {
        LeaveOldMemory();
        var packet = new EnbPacketTestFrame().Int(13).Make<EnbJobAcceptReplyPacket>(0x96);
        Assert.Equal((13, EnbJobAcceptReplyPacket.NotSaid, 0), (packet->JobId, packet->AcceptStatus, packet->SecondsRemaining));
        EnbPacket.Delete(&packet->Base);
        packet = new EnbPacketTestFrame().Int(13, 0).Make<EnbJobAcceptReplyPacket>(0x96);
        Assert.Equal(0, packet->AcceptStatus);
        EnbPacket.Delete(&packet->Base);
    }
}
