using System.Runtime.InteropServices;
using System.Security.Cryptography;
using EnbNext.Net7.Retail;
using EnbNext.Net7.Transport;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>Whether a ticket (made up) still stands in the memory of the process behind the queues and lines of the network; the ways a login can go: EnbSecureTicketTests, the line to the global server: EnbGlobalServerLinkTests. <para>They are made of pieces of eight
/// letters that all begin alike, so one look through the memory finds any piece of any of them, as bytes or as a text. What the test itself needs of them is masked.</para></summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[Trait("Category", "Heavy")]
public sealed unsafe class EnbLoginSecretsTests(ITestOutputHelper output)
{
    private const byte Mask = 0xA5;
    private const int Letters = 24, Part = 7, Room = 1 << 20, Name = 0, Password = 1, Ticket = 2;
    private static readonly byte* s_room = (byte*)NativeMemory.Alloc(Room), s_needle = (byte*)NativeMemory.AllocZeroed(32);

    [StructLayout(LayoutKind.Sequential)]
    private struct Region { public nuint Base, AllocationBase; public uint AllocationProtect; public ushort Partition; public nuint Size; public uint State, Protect, Type; }
    [DllImport("kernel32")] private static extern nuint VirtualQuery(nuint address, Region* region, nuint size);
    [DllImport("kernel32")] private static extern int ReadProcessMemory(nint process, nuint address, byte* to, nuint size, nuint* read);
    [DllImport("kernel32")] private static extern nint GetCurrentProcess();

    private readonly byte[] _begin = [.. Enumerable.Range(0, Part).Select(_ => (byte)((byte)('a' + RandomNumberGenerator.GetInt32(26)) ^ Mask))];

    // The kind in the last letter of each piece: A to C.
    private byte Letter(int kind, int i) => i % 8 < Part ? (byte)(_begin[i % 8] ^ Mask) : (byte)('A' + kind);

    private void Write(int kind, Span<byte> to)
    {
        for (int i = 0; i < Letters; i++) to[i] = Letter(kind, i);
    }

    /// <summary>How many pieces of each stand somewhere: name, password, ticket.</summary>
    private int[] Find()
    {
        int[] found = new int[3];
        for (int step = 1; step < 3; step++)
        {
            var needle = new Span<byte>(s_needle, 32);
            needle.Clear();
            for (int i = 0; i < Part; i++) needle[i * step] = Letter(0, i);
            needle = needle[..(Part * step)];
            Region r;
            for (nuint at = 0; VirtualQuery(at, &r, (nuint)sizeof(Region)) != 0; at = r.Base + r.Size)
            {
                if (r.State != 0x1000 || (r.Protect & 0x101) != 0 || r.Type == 0x1000000) continue;
                for (nuint o = 0; o < r.Size; o += Room - 32)
                {
                    nuint size = Math.Min(r.Size - o, Room), read = 0, from = r.Base + o;
                    if (from < (nuint)s_room + Room && (nuint)s_room < from + size) continue;
                    if (ReadProcessMemory(GetCurrentProcess(), from, s_room, size, &read) == 0) continue;
                    var here = new Span<byte>(s_room, (int)read);
                    for (int i, base_ = 0; (i = here[base_..].IndexOf(needle)) >= 0; base_ += i + 1)
                    {
                        int last = base_ + i + Part * step;
                        if (from + (nuint)(base_ + i) == (nuint)s_needle || last >= here.Length) continue;
                        if (here[last] - 'A' is >= 0 and < 3 and var kind) found[kind]++;
                    }
                    here.Clear();
                }
            }
            new Span<byte>(s_needle, 32).Clear();
        }
        return found;
    }

    // What is on its way out of a thread has a moment.
    private int[] Settled(int[] expected)
    {
        int[] found = [];
        for (int i = 0; i < 5; i++)
        {
            found = Find();
            if (found.SequenceEqual(expected)) break;
            Thread.Sleep(150);
        }
        return found;
    }

    private void Check(string way, string when, int name, int ticket = 0)
    {
        int[] expected = [name, 0, ticket], found = Settled(expected);
        output.WriteLine($"{way}, {when}: name {found[Name]} password {found[Password]} ticket {found[Ticket]}");
        Assert.Equal(expected, found);
    }

    [Fact]
    public void WhatWaitsToBeSentLeavesNothing()
    {
        if (!OperatingSystem.IsWindows()) return;
        var box = new EnbHostOutbox();
        void Put()
        {
            Span<byte> ticket = stackalloc byte[Letters];
            Write(Ticket, ticket);
            box.Put(box, 1, ticket);
            ticket.Clear();
        }
        Put();
        box.Put(box, 1, new byte[0x8000]);          // it needs more room, so it moves
        box.Send((_, _, _) => { }, _ => { });
        Check("outbox", "sent", 0);
        Put();
        box.Dispose();
        Check("outbox", "the end", 0);
    }

    [Fact]
    public void WhatIsTakenOutOfALineInPartsLeavesNothing()
    {
        if (!OperatingSystem.IsWindows()) return;
        var line = EnbClientLine.Create(0);
        byte* ticket = stackalloc byte[Letters + 1];
        Write(Ticket, new Span<byte>(ticket, Letters));
        ticket[Letters] = 9;
        Assert.Equal(Letters + 1, line->Write(ticket, Letters + 1));
        for (int i = 0; i < Letters / 4; i++) Assert.Equal(4, line->TakeWritten(ticket, 4));
        new Span<byte>(ticket, Letters + 1).Clear();
        Check("line", "all but one byte is out", 0);
        Assert.Equal(1, line->TakeWritten(ticket, 4));
        Assert.Equal(9, ticket[0]);
        EnbClientLine.Release(line);
        EnbClientLine.Release(line);
    }

    [Fact]
    public unsafe void WhatIsTakenOutOfAChunkIsGoneFromIt()
    {
        EnbByteChunkQueue queue = default;
        queue.Construct();
        byte* bytes = stackalloc byte[100];
        new Span<byte>(bytes, 100).Fill(0x55);
        queue.Append(bytes, 100);
        byte* data = **(byte***)((EnbWwPointerVector*)&queue)->Items;
        Assert.Equal(40, queue.Consume(bytes, 40));
        Assert.True(new ReadOnlySpan<byte>(data, 60).IndexOfAnyExcept((byte)0x55) < 0);
        Assert.True(new ReadOnlySpan<byte>(data + 60, 40).IndexOfAnyExcept((byte)0) < 0);
        Assert.Equal(60, queue.Consume(bytes, 100));
        Assert.True(new ReadOnlySpan<byte>(data, 100).IndexOfAnyExcept((byte)0) < 0); // the emptied chunk is still at hand
        queue.Destruct();
    }
}
