using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace EnbNext.Net7.Retail;

// The client's frames that the proxy makes itself (00401DA0 .. 004032C0), each behind the ones collected.
internal sealed unsafe partial class EnbProxy
{
    /// <summary>00401DA0: 0x0092, the camera on an object.</summary>
    private static void AddCamera(EnbProxyClient c, ref int used, int id)
    {
        int* body = stackalloc int[] { 0x3000000, Net(id) };
        Collect(c, ref used, 0x92, body, 8);
    }

    /// <summary>00401E60: 0x0004.</summary>
    private static void AddCreate(EnbProxyClient c, ref int used, int id, int scale, ushort asset, byte type, int h, int s, int v)
    {
        byte* body = stackalloc byte[0x17];
        *(int*)body = id;
        *(int*)(body + 4) = scale;
        *(ushort*)(body + 8) = asset;
        body[0x0A] = type;
        *(int*)(body + 0x0B) = h;
        *(int*)(body + 0x0F) = s;
        *(int*)(body + 0x13) = v;
        Collect(c, ref used, 0x04, body, 0x17);
    }

    /// <summary>00401EF0 with 0 as its last argument: 0x0089.</summary>
    private static void AddRelationship(EnbProxyClient c, ref int used, int id, int relation)
    {
        byte* body = stackalloc byte[9];
        *(int*)body = Net(id);
        *(int*)(body + 4) = relation;
        body[8] = 0;
        Collect(c, ref used, 0x89, body, 9);
    }

    /// <summary>00401DD0: 0x0040; the place is x, y, z and the four of the turn.</summary>
    private static void AddConstantPosition(EnbProxyClient c, ref int used, int id, int* place)
    {
        int* body = stackalloc int[8];
        body[0] = id;
        for (int i = 0; i < 7; i++) body[1 + i] = place[i];
        Collect(c, ref used, 0x40, body, 0x20);
    }

    /// <summary>00402190: 0x0046; no time is the proxy's own.</summary>
    private void AddComponentPosition(EnbProxyClient c, ref int used, int id, int time, int* position, int speed, int source, int effect)
    {
        int* body = stackalloc int[0x10];
        new Span<int>(body, 0x10).Clear();
        body[0] = id;
        body[1] = time != 0 ? time : (int)Now;
        body[2] = position[0];
        body[3] = position[1];
        body[4] = position[2];
        body[5] = 0x3F800000;
        body[12] = BitConverter.SingleToInt32Bits(9.8f);        // 0043FAC4
        body[13] = speed;
        body[14] = source;
        body[15] = effect;
        Collect(c, ref used, 0x46, body, 0x40);
    }

    /// <summary>004020D0: 0x001B with an object's name.</summary>
    private static void AddItemName(EnbProxyClient c, ref int used, int id, byte* name)
    {
        byte* body = stackalloc byte[0x80];
        int count = TextLength(name);
        *(int*)body = id;
        *(ushort*)(body + 4) = (ushort)(count + 4);
        *(ushort*)(body + 6) = 0x1201;
        *(ushort*)(body + 8) = (ushort)count;
        NativeMemory.Copy(name, body + 10, (nuint)count);
        Collect(c, ref used, 0x1B, body, count + 10);
    }

    /// <summary>00401F50: 0x001B with an object's name, for type 0x25 also a flag and its signature, and with bit 4 of the flags
    /// a navigation frame 0x0099.</summary>
    private static void AddObjectName(EnbProxyClient c, ref int used, int id, byte* name, int signature, byte type, byte flags)
    {
        byte* body = stackalloc byte[0x100];
        int count = TextLength(name), rest = type == 0x25 ? 9 : 4;
        *(int*)body = id;
        *(ushort*)(body + 4) = (ushort)(rest + count);
        body[6] = 1;
        body[7] = type == 0x25 ? (byte)0x72 : (byte)0x12;
        *(ushort*)(body + 8) = (ushort)count;
        NativeMemory.Copy(name, body + 10, (nuint)count);
        if (type == 0x25)
        {
            body[10 + count] = (byte)(flags >> 5 & 1);
            *(int*)(body + 11 + count) = signature;
        }
        Collect(c, ref used, 0x1B, body, count + 6 + rest);
        if ((flags & 0x10) == 0) return;
        *(int*)body = id;
        *(int*)(body + 4) = signature;
        body[8] = (byte)(flags >> 7);
        *(int*)(body + 9) = flags & 0xF;
        body[13] = (byte)(flags >> 6 & 1);
        Collect(c, ref used, 0x99, body, 14);
    }

    /// <summary>004023D0, case 0: 0x001B, a skill of the player started at this time.</summary>
    private static void AddSkillStart(EnbProxyClient c, ref int used, int time)
    {
        byte* body = stackalloc byte[0x1B];
        new Span<byte>(body, 0x1B).Clear();
        *(int*)(body + 4) = 0x1000015;
        *(int*)(body + 8) = 0x59000000;
        *(ushort*)(body + 0x0C) = 0x0B;
        *(int*)(body + 0x0F) = time;
        Collect(c, ref used, 0x1B, body, 0x1B);
    }

    /// <summary>004023D0, case 1: 0x001B, two skills of the player are valid.</summary>
    private static void AddSkillValid(EnbProxyClient c, ref int used)
    {
        byte* body = stackalloc byte[0x23];
        new Span<byte>(body, 0x23).Clear();
        *(int*)(body + 4) = 0x200001D;
        *(int*)(body + 8) = 0x15000000;
        *(int*)(body + 0x0C) = 0x0C;
        *(uint*)(body + 0x10) = 0xF5000001;
        *(int*)(body + 0x14) = 0x0C;
        *(int*)(body + 0x18) = 1;
        Collect(c, ref used, 0x1B, body, 0x23);
    }

    /// <summary>00402310: 0x001D; the length counts the closing 0.</summary>
    private static void AddMessage(EnbProxyClient c, ref int used, ReadOnlySpan<byte> text, byte type)
    {
        byte* body = stackalloc byte[0x200];
        *(short*)body = (short)(text.Length + 1);
        body[2] = type;
        text.CopyTo(new Span<byte>(body + 3, text.Length));
        body[3 + text.Length] = 0;
        Collect(c, ref used, 0x1D, body, text.Length + 4);
    }

    /// <summary>00403260 / 004032C0 through 00402FD0: 0x000B with the effect's id and time, and its duration when it has one. No name is
    /// one 0. A name is written WITHOUT its 0 (004019E0 copies and counts strlen), so the client reads the id's bytes as more of
    /// it, up to the first 0 among them: the proxy's own behaviour.</summary>
    private void AddLinkedEffect(EnbProxyClient c, ref int used, int source, int target, ReadOnlySpan<byte> name, ushort definition,
        int effect, int time, int duration)
    {
        byte* body = stackalloc byte[0x80];
        *(ushort*)body = duration != 0 ? (ushort)7 : (ushort)3;
        *(int*)(body + 2) = source;
        *(int*)(body + 6) = target;
        *(ushort*)(body + 10) = definition;
        int at = 12;
        if (name.IsEmpty) body[at++] = 0;
        else
        {
            name.CopyTo(new Span<byte>(body + at, name.Length));
            at += name.Length;
        }
        *(int*)(body + at) = effect;
        *(int*)(body + at + 4) = time != 0 ? time : (int)Now;
        at += 8;
        if (duration != 0)
        {
            *(ushort*)(body + at) = (ushort)duration;
            at += 2;
        }
        Collect(c, ref used, 0x0B, body, at);
    }
}
