using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.Net7.Transport;
using EnbNext.RetailMath;

namespace EnbNext.Net7.Tests;

/// <summary>No piece of a name, a password or a ticket stays on the stack of a thread. What memmove has moved last is still in the vector registers, and the first call of a method saves them on the stack. In a process that has
/// run for a while every method was called before, so such a piece is seen only when a test runs alone; here the method that is called next is always a new one.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbSecretBytesTests
{
    private const int Letters = 24, Depth = 0x10000;

    private static int s_made;

    // A method nobody has called yet.
    private static nint Fresh()
    {
        string name = "Fresh" + Interlocked.Increment(ref s_made);
        var type = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(name), AssemblyBuilderAccess.Run).DefineDynamicModule(name).DefineType(name, TypeAttributes.Public);
        type.DefineMethod("Do", MethodAttributes.Public | MethodAttributes.Static, typeof(void), Type.EmptyTypes).GetILGenerator().Emit(OpCodes.Ret);
        return type.CreateType().GetMethod("Do")!.MethodHandle.GetFunctionPointer();
    }

    // Far down the stack, so that what the thread does afterwards does not write over it.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Deep(Action step, nint fresh)
    {
        byte* room = stackalloc byte[Depth];
        room[0] = 1;
        step();
        ((delegate* managed<void>)fresh)();
        room[Depth - 1] = room[0];
    }

    // The step gets the letters with a 0 behind them; what it has made is cleared by after. Answers where pieces of them stand while the thread waits.
    private static List<string> Left(Action<nint> step, Action after)
    {
        var masked = new byte[Letters];
        for (int i = 0; i < Letters; i++) masked[i] = (byte)((byte)('a' + RandomNumberGenerator.GetInt32(26)) ^ EnbLoginTaskTests.Mask);
        using ManualResetEvent done = new(false), over = new(false);
        nint fresh = Fresh();
        Exception? fault = null;
        var thread = new Thread(() =>
        {
            byte* text = (byte*)NativeMemory.AllocZeroed(Letters + 1);
            try
            {
                for (int i = 0; i < Letters; i++) text[i] = (byte)(masked[i] ^ EnbLoginTaskTests.Mask);
                Deep(() => step((nint)text), fresh);
                after();
            }
            catch (Exception ex) { fault = ex; }
            for (int i = 0; i < Letters; i++) text[i] = 0;
            NativeMemory.Free(text);
            done.Set();
            over.WaitOne();
        });
        thread.Start();
        done.WaitOne();
        var found = EnbLoginTaskTests.Find(masked);
        over.Set();
        thread.Join();
        Assert.Null(fault);
        return found;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_search_sees_what_memmove_leaves()
    {
        byte* to = (byte*)NativeMemory.Alloc(Letters);
        Assert.NotEmpty(Left(text => NativeMemory.Copy((void*)text, to, Letters), () => new Span<byte>(to, Letters).Clear()));
        NativeMemory.Free(to);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void A_copy_leaves_nothing()
    {
        byte* to = (byte*)NativeMemory.Alloc(Letters);
        Assert.Empty(Left(text => EnbSecretBytes.Copy((byte*)text, to, Letters), () => new Span<byte>(to, Letters).Clear()));
        int at = 0;
        Assert.Empty(Left(text => at = EnbSecretBytes.IndexOf(new ReadOnlySpan<byte>((byte*)text, Letters + 1), 0) + EnbSecretBytes.Text((byte*)text).Length, () => { }));
        Assert.Equal(2 * Letters, at);
        bool same = false;
        Assert.Empty(Left(text => same = EnbSecretBytes.Same(new ReadOnlySpan<byte>((byte*)text, Letters), new ReadOnlySpan<byte>((byte*)text, Letters)), () => { }));
        Assert.True(same);
        NativeMemory.Free(to);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void The_way_of_a_login_leaves_nothing()
    {
        // The line between the client and the proxy part: in, and out again in two pieces, the second of which moves down first.
        var queue = (EnbByteChunkQueue*)NativeMemory.AllocZeroed((nuint)sizeof(EnbByteChunkQueue));
        byte* to = (byte*)NativeMemory.AllocZeroed(Letters);
        Assert.Empty(Left(text => queue->Append((byte*)text, Letters), () => queue->Clear()));
        Assert.Empty(Left(text =>
        {
            queue->Append((byte*)text, Letters);
            queue->Consume(to, Letters);
        }, () => new Span<byte>(to, Letters).Clear()));
        Assert.Empty(Left(text =>
        {
            queue->Append((byte*)text, Letters);
            queue->Consume(to, 1);
        }, () =>
        {
            queue->Clear();
            new Span<byte>(to, Letters).Clear();
            queue->Destruct();
        }));
        NativeMemory.Free(queue);
        NativeMemory.Free(to);
        // The packet with the ticket, and what it is written into.
        var packet = (EnbGlobalConnectPacket*)NativeMemory.AllocZeroed((nuint)sizeof(EnbGlobalConnectPacket));
        Assert.Empty(Left(text => EnbGlobalConnectPacket.Construct(packet, (byte*)text, (byte*)text), () => EnbGlobalConnectPacket.Destruct(packet)));
        NativeMemory.Free(packet);
        var buffer = (EnbByteBuffer*)NativeMemory.AllocZeroed((nuint)sizeof(EnbByteBuffer));
        buffer->Construct(0x40, 0x40);
        Assert.Empty(Left(text => buffer->Append((void*)text, Letters), () => new Span<byte>(buffer->Data, 0x40).Clear()));
        buffer->Destruct();
        NativeMemory.Free(buffer);
        // The name and the password of the login task.
        byte* copy = null;
        Assert.Empty(Left(text => copy = EnbRuntimeHeap.StrDup((byte*)text), () =>
        {
            new Span<byte>(copy, Letters).Clear();
            EnbRuntimeHeap.Free(copy);
        }));
    }

    [Fact]
    public void It_copies_and_finds_as_the_others_do()
    {
        Span<byte> from = stackalloc byte[80], one = stackalloc byte[80], other = stackalloc byte[80];
        for (int n = 0; n <= 70; n++)
        {
            RandomNumberGenerator.Fill(from);
            one.Fill(7);
            other.Fill(7);
            EnbSecretBytes.Copy(from[..n], one);
            from[..n].CopyTo(other);
            Assert.True(one.SequenceEqual(other));
            Assert.True(EnbSecretBytes.Same(one[..n], from[..n]));
            Assert.False(EnbSecretBytes.Same(one[..n], from[..(n + 1)]));
            for (int at = 0; at < 9; at++)
            {
                from.CopyTo(one);
                from.CopyTo(other);
                fixed (byte* p = one) EnbSecretBytes.Copy(p + at, p, n);
                other.Slice(at, n).CopyTo(other);
                Assert.True(one.SequenceEqual(other));
            }
            Assert.Equal(from[..n].IndexOf(from[n / 2]), EnbSecretBytes.IndexOf(from[..n], from[n / 2]));
            one[..n].Fill(1);
            one[n] = 0;
            fixed (byte* p = one) Assert.Equal(n, EnbSecretBytes.Text(p).Length);
            if (n == 0) continue;
            from[..n].CopyTo(one);
            one[n - 1] ^= 1;
            Assert.False(EnbSecretBytes.Same(one[..n], from[..n]));
        }
        Assert.Equal(-1, EnbSecretBytes.IndexOf("abc"u8, (byte)'d'));
        Assert.True(EnbSecretBytes.Text(null).IsEmpty);
        Assert.Throws<ArgumentOutOfRangeException>(() => EnbSecretBytes.Copy("abc"u8, new byte[2]));
    }

    /// <summary>What moves many letters at once is not called anywhere on the way of the three.</summary>
    [Fact]
    public void Nothing_on_the_way_of_a_login_moves_many_letters_at_once()
    {
        const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        static IEnumerable<Type> WithNested(Type type) => type.GetNestedTypes(all).SelectMany(WithNested).Prepend(type);
        IEnumerable<MethodBase> Of(Type type, params string[] names)
        {
            foreach (string name in names) Assert.Contains(type.GetMethods(all), m => m.Name == name);
            return names.Length != 0 ? type.GetMethods(all).Where(m => names.Contains(m.Name))
                : WithNested(type).SelectMany(t => t.GetMethods(all).Concat<MethodBase>(t.GetConstructors(all)));
        }
        MethodBase[] way =
        [
            .. Of(typeof(EnbSecretBytes)), .. Of(typeof(EnbTicketAnswer)), .. Of(typeof(EnbGlobalServerLink), "Run", "Send", "SendAll"), .. Of(typeof(EnbTicketErrands)), .. Of(typeof(EnbSecureTicketFetch), "Fetch", "WriteQuestion", "ReadAnswer", "Split", "Understand", "WriteEscaped", "EscapedLength"), .. Of(typeof(EnbClientLine)),
            .. Of(typeof(EnbProxy), "Answer"),
            .. Of(typeof(EnbByteChunkQueue), "Append", "Consume"), .. Of(typeof(EnbByteBuffer), "Append", "AppendCString"),
            .. Of(typeof(EnbNetworkSession), "Read"), .. Of(typeof(EnbGlobalConnectPacket)), .. Of(typeof(EnbRuntimeHeap), "StrDup"),
        ];
        string[] never = ["Copy", "CopyTo", "TryCopyTo", "MemoryCopy", "CopyBlock", "CopyBlockUnaligned", "IndexOf", "IndexOfAny", "SequenceEqual", "StartsWith", "ToArray", "CreateReadOnlySpanFromNullTerminated"];
        int calls = 0;
        var found = new List<string>();
        foreach (var method in way)
            foreach (var target in Calls(method))
            {
                calls++;
                if (target.DeclaringType?.Namespace?.StartsWith("System", StringComparison.Ordinal) == true && never.Contains(target.Name)) found.Add($"{method.DeclaringType!.Name}.{method.Name}: {target.DeclaringType.Name}.{target.Name}");
            }
        Assert.Empty(found);
        Assert.True(calls > 200, calls.ToString()); // the way was read
    }

    private static readonly OpCode[] s_codes = [.. typeof(OpCodes).GetFields().Select(f => (OpCode)f.GetValue(null)!)];

    private static IEnumerable<MethodBase> Calls(MethodBase method)
    {
        byte[] il = method.GetMethodBody()?.GetILAsByteArray() ?? [];
        for (int at = 0; at < il.Length;)
        {
            int value = il[at] == 0xFE ? 0xFE00 | il[at + 1] : il[at];
            var code = s_codes.First(c => (ushort)c.Value == value);
            Assert.NotEqual(OpCodes.Cpblk, code);
            at += code.Size;
            if (code.OperandType == OperandType.InlineMethod)
                yield return method.Module.ResolveMethod(BitConverter.ToInt32(il, at), method.DeclaringType!.IsGenericType ? method.DeclaringType.GetGenericArguments() : null, method.IsGenericMethod ? method.GetGenericArguments() : null)!;
            at += code.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, at),
                _ => 4,
            };
        }
    }
}
