using System.Diagnostics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The sclient's debug text object +0x13C4 as the overlay calls it (009738E0 / 009721E0 / vt+4 ports the
/// object).</summary>
public interface IEnbDebugTextObject
{
    /// <summary>009738E0(this, text, colour): a line of text.</summary>
    void AddText(ReadOnlySpan<byte> text, uint colour);
    /// <summary>009721E0(this): the text quads drawn.</summary>
    void RenderText();
    /// <summary>vt+4, called on every 0050D520.</summary>
    void Vt4();
}

/// <summary>The sclient's debug text pair as IEnbDebugTextObject: +0x13C8 the Font3DInstanceClass and +0x13C4 the
/// Render2DTextClass over it (both 0 in the sclient constructor 007405E0, 00740877 / 0074087D); made and let go with
/// the parts of the client (EnbSClient.MakeParts, ReleaseParts).</summary>
public sealed class EnbSClientDebugText : IEnbDebugTextObject
{
    /// <summary>sclient +0x13C8.</summary>
    public EnbFont3DInstanceClass? Font13C8;
    /// <summary>sclient +0x13C4.</summary>
    public EnbRender2DTextRenderer? Text13C4;

    /// <summary>00741180 from 0074184D: a 0x820 block made into a Font3DInstanceClass (009829C0("font_med10.tga",
    /// 00B985E0)); the handle 00405777 (00755C00) takes it without a reference; its reference + 1, the old +0x13C8
    /// released (inline), +0x13C8 = it; the handle released (inline). At 007418E9 a 0x610 block made into a
    /// Render2DTextClass (00972FA0(+0x13C8)) and +0x13C4 = it; Set_Coordinate_Range 0096FD40(00C07550, the screen
    /// rectangle); Enable_Alpha 0096FC90(1); vt+4 (Reset 00973360).</summary>
    public void Make()
    {
        var font = new EnbFont3DInstanceClass("font_med10.tga");
        var handle = font;
        handle.AddRef();
        Font13C8?.ReleaseRef();
        Font13C8 = handle;
        handle.ReleaseRef();
        Text13C4 = new EnbRender2DTextRenderer(Font13C8);
        Text13C4.SetCoordinateRange(EnbRender2DRenderer.ScreenResolution);
        Text13C4.EnableAlpha(true);
        Text13C4.Reset();
    }

    /// <summary>00741BB0 at 007422F3: +0x13C8 released (inline) when set and 0; +0x13C4's vt+0(1) (the destructor
    /// 00973110, freed) when set and 0.</summary>
    public void Release()
    {
        Font13C8?.ReleaseRef();
        Font13C8 = null;
        Text13C4?.Destruct();
        Text13C4 = null;
    }

    /// <summary>009738E0(+0x13C4, text, colour).</summary>
    public void AddText(ReadOnlySpan<byte> text, uint colour) => Text13C4!.DrawText(text, colour);

    /// <summary>009721E0(+0x13C4).</summary>
    public void RenderText() => Text13C4!.Render();

    /// <summary>+0x13C4 vt+4 (Reset 00973360).</summary>
    public void Vt4() => Text13C4!.Reset();
}

/// <summary>The audio manager DAT_00C404D8 as 00750260 reads it (WWAudio).</summary>
public interface IEnbDebugAudioSamples
{
    /// <summary>+0xD4: the 2D sample count.</summary>
    int Sample2DCount { get; }
    /// <summary>+0xEC: the 3D sample count.</summary>
    int Sample3DCount { get; }
    /// <summary>009F49D0(index) (Get_2D_Sample): null outside 0..count, else the sound object of the handle +0xC8[index]
    /// (null for none).</summary>
    IEnbDebugAudioSample? Get2DSample(int index);
    /// <summary>009F4A20(index) (Get_3D_Sample): the same over +0xEC / +0xE0.</summary>
    IEnbDebugAudioSample? Get3DSample(int index);
}

/// <summary>A sound object as 00750260 reads it.</summary>
public interface IEnbDebugAudioSample
{
    /// <summary>vt+0xC0: the name (0-terminated bytes).</summary>
    ReadOnlySpan<byte> Name { get; }
}

/// <summary>A WWProfile hierarchy node (ProfileScopeNodeCtor 009E9FB0(name, parent): +0x10 / +0x14 / +0x18 0, +0 the
/// name, +0x20 the parent, +0x24 / +0x28 / +4 / +8 0): +0 the name, +4 the total calls, +8 the total time, +0x10 the
/// start stamp, +0x18 the recursion counter, +0x20 the parent, +0x24 the first child, +0x28 the next sibling.</summary>
public sealed class EnbProfileNode
{
    /// <summary>+0: the name (char*; null prints "(null)").</summary>
    public byte[]? Name;
    /// <summary>+4</summary>
    public int TotalCalls;
    /// <summary>+8</summary>
    public float TotalTime;
    /// <summary>+0x10 / +0x14: the time stamp the node's call started at.</summary>
    public long StartTime;
    /// <summary>+0x18</summary>
    public int RecursionCounter;
    /// <summary>+0x1C: the id 009E9FB0 gives the node's name (the name-to-id registry DAT_00C40478).</summary>
    public int Id;
    /// <summary>+0x20</summary>
    public EnbProfileNode? Parent;

    /// <summary>ProfileScopeNodeCtor 009E9FB0(name, parent) (thiscall): +0x10 / +0x14 / +0x18 = 0, +0 = the name, +0x20 = the
    /// parent, +0x24 / +0x28 / +4 / +8 = 0. The name copied into a string (the bytes up to its NUL); with buckets
    /// (DAT_00C40478 set) the chain of its bucket (00412DA0 = 0048E940 &amp; DAT_00C40484 - 1) compared byte for byte, a
    /// match's id (+8 of the entry) stored to +0x1C and the node done. Otherwise +0x1C = the counter DAT_00C40418, which goes
    /// up by 1, and the name goes into the registry (EnbProfileManager.AddName).</summary>
    public EnbProfileNode(byte[]? name, EnbProfileNode? parent)
    {
        Name = name;
        Parent = parent;
        string key = EnbProfileManager.NameKey(name);
        if (EnbProfileManager.NameBuckets is { } buckets)
        {
            var entries = EnbProfileManager.NameEntries!;
            for (int i = buckets[EnbW3DAssetManager.TextureNameHash(key) & (uint)(EnbProfileManager.NameBucketCount - 1)]; i != -1; i = entries[i].Next)
                if (string.CompareOrdinal(entries[i].Name, key) == 0)
                {
                    Id = entries[i].Id;
                    return;
                }
        }
        Id = EnbProfileManager.NextId;
        EnbProfileManager.NextId = EnbProfileManager.NextId + 1;
        EnbProfileManager.AddName(key, Id);
    }
    /// <summary>+0x24</summary>
    public EnbProfileNode? Child;
    /// <summary>+0x28</summary>
    public EnbProfileNode? Sibling;

    /// <summary>009EA850 (fastcall), the node's Return: +0x18 - 1; at 0 with +4 not 0 the time stamp (RDTSC) less +0x10
    /// (a qword, FILD) times DAT_00C1EBF0 plus +8 stored to +8 (x87 at 24-bit precision). True when +0x18 is
    /// 0.</summary>
    public bool Return()
    {
        if (--RecursionCounter == 0 && TotalCalls != 0)
        {
            long ticks = EnbProfileManager.ReadTimeStamp() - StartTime;
            float elapsed = (float)(ticks * EnbProfileManager.TickPeriod);
            TotalTime = elapsed + TotalTime;
        }
        return RecursionCounter == 0;
    }

    /// <summary>009EA7E0 (fastcall): for this node and each sibling after it: +4 = +8 = 0 and the first child (+0x24)
    /// reset the same way when set.</summary>
    public void Reset()
    {
        var node = this;
        do
        {
            node.TotalCalls = 0;
            node.TotalTime = 0f;
            node.Child?.Reset();
            node = node.Sibling;
        } while (node != null);
    }

    /// <summary>009EA260 (fastcall): the first child (+0x24) released this way and freed (00412B7A), then the next
    /// sibling (+0x28) the same; the fields are not cleared.</summary>
    public void ReleaseTree()
    {
        if (Child is { } child) child.ReleaseTree();
        if (Sibling is { } sibling) sibling.ReleaseTree();
    }
}

/// <summary>The 8-byte profile iterator 009EADC0 allocates: +0 the parent, +4 the current child.</summary>
public sealed class EnbProfileIterator(EnbProfileNode parent, EnbProfileNode? current)
{
    /// <summary>+0</summary>
    public EnbProfileNode Parent = parent;
    /// <summary>+4</summary>
    public EnbProfileNode? Current = current;

    /// <summary>009EB9C0: +4 = the parent's +0x24.</summary>
    public void First() => Current = Parent.Child;

    /// <summary>009EB9D0: +4 = the current's +0x28.</summary>
    public void Next() => Current = Current!.Sibling;

    /// <summary>009EB9E0: +4 is null.</summary>
    public bool IsDone() => Current == null;
}

/// <summary>The WWProfile manager's statics the overlay reads.</summary>
public static class EnbProfileManager
{
    /// <summary>A 12-byte registry entry: +0 next (-1 none), +4 the name (a string), +8 the id.</summary>
    public struct NameEntry
    {
        public int Next;
        public string Name;
        public int Id;
    }

    // The name-to-id registry, set by the static initialiser 009E9EF0 before the root's 009EA8C0: DAT_00C40478 /
    // 00C4047C null, DAT_00C40480 = -1, DAT_00C40484 = 0; its exit handler 009E9F20 frees the two blocks.
    /// <summary>DAT_00C40478: the bucket heads (entry index, -1 none; null until the first grow).</summary>
    public static int[]? NameBuckets;
    /// <summary>DAT_00C4047C: the 12-byte entries.</summary>
    public static NameEntry[]? NameEntries;
    /// <summary>DAT_00C40480: the first unused entry.</summary>
    public static int NameFreeHead = -1;
    /// <summary>DAT_00C40484: the bucket count (a power of two; 0 at first).</summary>
    public static int NameBucketCount;
    /// <summary>DAT_00C40418: the next node id.</summary>
    public static int NextId;
    /// <summary>DAT_00C40474: bit 0 set once the exit handler 009EA8E0 has run.</summary>
    public static byte ExitFlags;

    /// <summary>DAT_00C40420: the root node, built by the static constructor 009EA8C0: ProfileScopeNodeCtor
    /// 009E9FB0(&amp;root, "Root" (00BCB0C0), no parent); then its exit handler 009EA8E0 registered (atexit 00A25F00; here
    /// the process exit).</summary>
    public static readonly EnbProfileNode Root = MakeRoot();

    private static EnbProfileNode MakeRoot()
    {
        var root = new EnbProfileNode("Root"u8.ToArray(), null);
        AppDomain.CurrentDomain.ProcessExit += static (_, _) => Exit();
        return root;
    }

    /// <summary>The registry key 009E9FB0 builds from a name: the bytes up to the first NUL (empty for no name).</summary>
    public static string NameKey(byte[]? name)
    {
        if (name is null) return "";
        int n = Array.IndexOf(name, (byte)0);
        return System.Text.Encoding.Latin1.GetString(name, 0, n < 0 ? name.Length : n);
    }

    /// <summary>009E9FB0's insert (009EA167..009EA1E9): no unused entry (DAT_00C40480 -1) grows the table (009ECE50); the
    /// unused head taken (DAT_00C40480 = its next), the key's bucket (00412DA0 &amp; DAT_00C40484 - 1), the entry's name
    /// assigned (004114C8), its id = the node's +0x1C, its next = the bucket's head, the bucket = the entry.</summary>
    public static void AddName(string key, int id)
    {
        if (NameFreeHead == -1) GrowNames();
        int index = NameFreeHead;
        var entries = NameEntries!;
        NameFreeHead = entries[index].Next;
        uint bucket = EnbW3DAssetManager.TextureNameHash(key) & (uint)(NameBucketCount - 1);
        entries[index].Name = key;
        entries[index].Id = id;
        entries[index].Next = NameBuckets![bucket];
        NameBuckets[bucket] = index;
    }

    /// <summary>009ECE50 (fastcall on DAT_00C40478): twice the bucket count (at least 4) of entries (empty names) and
    /// buckets, all -1; with an old table its entries moved bucket by bucket, chain by chain, into consecutive entries
    /// (name, id), each pushed at the head of its new bucket (0048E940), the old blocks freed; the rest chained as the
    /// unused list (the last -1); DAT_00C40480 = the first unused, then the new blocks and count stored.</summary>
    private static void GrowNames()
    {
        int count = NameBucketCount << 1;
        if (count < 4) count = 4;
        var entries = new NameEntry[count];
        for (int i = 0; i < count; i++) entries[i].Name = "";
        var buckets = new int[count];
        for (int i = 0; i < count; i++)
        {
            entries[i].Next = -1;
            buckets[i] = -1;
        }
        int used = 0;
        if (NameBucketCount != 0)
        {
            var old = NameEntries!;
            for (int b = 0; b < NameBucketCount; b++)
                for (int i = NameBuckets![b]; i != -1; i = old[i].Next)
                {
                    uint h = (uint)(count - 1) & EnbW3DAssetManager.TextureNameHash(old[i].Name);
                    entries[used].Name = old[i].Name;
                    entries[used].Id = old[i].Id;
                    entries[used].Next = buckets[h];
                    buckets[h] = used;
                    used++;
                }
        }
        for (int i = used; i < count; i++) entries[i].Next = i + 1;
        entries[count - 1].Next = -1;
        NameFreeHead = used;
        NameBuckets = buckets;
        NameEntries = entries;
        NameBucketCount = count;
    }

    /// <summary>The exit handler 009EA8E0: once (DAT_00C40474 bit 0): the root's first child (DAT_00C40444) released
    /// (009EA260) and freed when set, then its next sibling (DAT_00C40448) the same; the root's fields are not
    /// cleared.</summary>
    public static void Exit()
    {
        if ((ExitFlags & 1) != 0) return;
        ExitFlags |= 1;
        if (Root.Child is { } child) child.ReleaseTree();
        if (Root.Sibling is { } sibling) sibling.ReleaseTree();
    }
    /// <summary>DAT_00BCB098: the thread 009EAB50 records.</summary>
    public static int ThreadId;
    /// <summary>GetCurrentThreadId (through 00C43E88): the host's thread id.</summary>
    public static Func<int> ReadThreadId = () => Environment.CurrentManagedThreadId;
    /// <summary>DAT_00C4048C: the frame counter (0 after 009EAB50).</summary>
    public static int FrameCounter;
    /// <summary>DAT_00C40490 / 00C40494: the time stamp of the last reset.</summary>
    public static long ResetTime;
    /// <summary>DAT_00C1EBF0: the time per time-stamp tick (a double).</summary>
    public static double TickPeriod;
    /// <summary>RDTSC: the host's time stamp counter.</summary>
    public static Func<long> ReadTimeStamp = Stopwatch.GetTimestamp;

    /// <summary>009EADC0: an 8-byte iterator {&amp;root, the root's +0x24} (AllocateMemory(8); 0 when it fails).</summary>
    public static EnbProfileIterator GetIterator() => new(Root, Root.Child);

    /// <summary>009EADF0(iterator) (cdecl): the iterator freed (00412B7A).</summary>
    public static void ReleaseIterator(EnbProfileIterator? iterator)
    {
    }

    /// <summary>Reset 009EAB50: DAT_00BCB098 = GetCurrentThreadId; the root's +4 / +8 = 0; its first child (DAT_00C40444)
    /// and next sibling (DAT_00C40448) reset by 009EA7E0 when set; the frame counter DAT_00C4048C = 0; the reset stamp
    /// DAT_00C40490 = RDTSC.</summary>
    public static void Reset()
    {
        ThreadId = ReadThreadId();
        Root.TotalCalls = 0;
        Root.TotalTime = 0f;
        Root.Child?.Reset();
        Root.Sibling?.Reset();
        FrameCounter = 0;
        ResetTime = ReadTimeStamp();
    }

    /// <summary>009EAD70: (RDTSC - the reset stamp) FILD as a qword times DAT_00C1EBF0, returned on ST0 (the callers
    /// store it as a float).</summary>
    public static float GetTimeSinceReset() => (float)((ReadTimeStamp() - ResetTime) * TickPeriod);
}

/// <summary>The sclient's debug overlay producers (IEnbMainViewDebugOverlay): Render2DAnd3DProfilerSampleOverlay 00408170
/// (thunk to 00750260) and 00510440 (thunk 0040E6CE) on MainView.</summary>
public sealed class EnbMainViewDebugOverlay(IEnbMainViewSClient sclient) : IEnbMainViewDebugOverlay
{
    /// <summary>DAT_00C404D8: the audio manager (null before it is made).</summary>
    public static IEnbDebugAudioSamples? AudioManager;
    /// <summary>DAT_00BE7D94: 16 name slots of 0x20 bytes for the 2D samples (.bss).</summary>
    public static readonly byte[] SampleNames2D = new byte[0x200];
    /// <summary>DAT_00BE7F94: the same for the 3D samples.</summary>
    public static readonly byte[] SampleNames3D = new byte[0x200];
    /// <summary>"NONE" (00B9A708).</summary>
    public static ReadOnlySpan<byte> None => "NONE\0"u8;

    public void ProfilerSampleOverlay(bool flag) => RenderSampleOverlay(sclient, flag);

    public void ProfileData(EnbMainView view) => view.RenderProfileData();

    /// <summary>0050D520's 009738E0(sclient +0x13C4, line, colour): the line's bytes (Latin-1) and a terminator.</summary>
    public void AddText(string text, uint colour)
    {
        Span<byte> bytes = stackalloc byte[text.Length + 1];
        Encoding.Latin1.GetBytes(text, bytes);
        bytes[^1] = 0;
        sclient.Text13C4!.AddText(bytes[..^1], colour);
    }

    public void RenderText() => sclient.Text13C4!.RenderText();

    public void Vt4() => sclient.Text13C4!.Vt4();

    /// <summary>strncpy 00A26770(dst, src, 0x1F): up to 0x1F bytes, the rest of the 0x1F zero-filled; no terminator when
    /// the source is as long (byte 0x1F of the slot keeps what it held).</summary>
    private static void CopyName(Span<byte> slot, ReadOnlySpan<byte> name)
    {
        int i = 0;
        for (; i < 0x1F && i < name.Length && name[i] != 0; i++) slot[i] = name[i];
        for (; i < 0x1F; i++) slot[i] = 0;
    }

    /// <summary>009CF640(string, format, ...): the 0x200-byte stack buffer zeroed, _vsnprintf, then the copy.</summary>
    private static void Format(ref EnbStringClass target, Span<byte> stack, scoped ref EnbCrtSnprintf printf)
    {
        printf.End();
        target.SetFormatted(stack);
    }

    /// <summary>00750260(this = sclient, reset) (thiscall, RET 4). reset set: "NONE" copied into the 16 slots of both
    /// name tables (00B9A708, strlen + 1 bytes each). Then only with +0x14EC == 2, a text object +0x13C4 and the audio
    /// manager DAT_00C404D8: the 2D count +0xD4 differing from the 3D count +0xEC -> ReportFailIfTriggered(00B9A688,
    /// 00B98684, 0x140A); else not 16 -> ReportFailIfTriggered(00B9A640, 00B98684, 0x140B). Else two stack strings, the
    /// line (009CF040(0xFF, 1)) and the text (009CF040(0x800, 1)), byte 0 of each from DAT_00C1DD7C; the line = the
    /// rule (00B9A5EC) appended to the text; per 2D index 0..15 009F49D0(i): a sample -> its name (vt+0xC0) strncpy'd
    /// into slot i (0x1F) and "2D Sample %d: %s\n" (00B9A5D4), none -> "2D Sample %d: *%s\n" (00B9A5BC), both with (i,
    /// slot i), each appended; the rule 00B9A574 appended; the same for 3D (009F4A20, 00B9A55C / 00B9A544); the rule
    /// again; 009738E0(+0x13C4, text, 0xFFFFFFFF); both strings freed (009CF4B0), the text first.</summary>
    public static void RenderSampleOverlay(IEnbMainViewSClient sclient, bool reset)
    {
        if (reset)
        {
            for (int k = 0; k < 0x200; k += 0x20)
            {
                None.CopyTo(SampleNames2D.AsSpan(k));
                None.CopyTo(SampleNames3D.AsSpan(k));
            }
        }
        if (sclient.DebugPage14EC != 2 || sclient.Text13C4 == null) return;
        var audio = AudioManager;
        if (audio == null) return;
        int count2D = audio.Sample2DCount;
        if (count2D != audio.Sample3DCount)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9A688, 0x00B98684, 0x140A);
            return;
        }
        if (count2D != 0x10)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9A640, 0x00B98684, 0x140B);
            return;
        }
        var line = new EnbStringClass(0xFF, true);
        var text = new EnbStringClass(0x800, true);
        Span<byte> stack = stackalloc byte[0x200];

        stack.Clear();
        var p = new EnbCrtSnprintf(stack, "\n\n\n\n\n\n\n\n\n\n\n\n------------------------------------------------------\n"u8);
        Format(ref line, stack, ref p);
        text.Append(line);
        for (int i = 0; i < 0x200 / 0x20; i++)
        {
            var slot = SampleNames2D.AsSpan(i * 0x20, 0x20);
            var sample = audio.Get2DSample(i);
            stack.Clear();
            if (sample == null) p = new EnbCrtSnprintf(stack, "2D Sample %d: *%s\n"u8);
            else
            {
                CopyName(slot, sample.Name);
                p = new EnbCrtSnprintf(stack, "2D Sample %d: %s\n"u8);
            }
            p.Int(i);
            p.Str(SampleNames2D.AsSpan(i * 0x20));
            Format(ref line, stack, ref p);
            text.Append(line);
        }
        stack.Clear();
        p = new EnbCrtSnprintf(stack, "--------------------------------------------------------\n"u8);
        Format(ref line, stack, ref p);
        text.Append(line);
        for (int i = 0; i < 0x200 / 0x20; i++)
        {
            var slot = SampleNames3D.AsSpan(i * 0x20, 0x20);
            var sample = audio.Get3DSample(i);
            stack.Clear();
            if (sample == null) p = new EnbCrtSnprintf(stack, "3D Sample %d: *%s\n"u8);
            else
            {
                CopyName(slot, sample.Name);
                p = new EnbCrtSnprintf(stack, "3D Sample %d: %s\n"u8);
            }
            p.Int(i);
            p.Str(SampleNames3D.AsSpan(i * 0x20));
            Format(ref line, stack, ref p);
            text.Append(line);
        }
        stack.Clear();
        p = new EnbCrtSnprintf(stack, "--------------------------------------------------------\n"u8);
        Format(ref line, stack, ref p);
        text.Append(line);
        sclient.Text13C4!.AddText(text.Text, 0xFFFFFFFF);
        text.Free();
        line.Free();
    }
}

/// <summary>00510440 (fastcall on MainView; thunk 0040E6CE).</summary>
public sealed partial class EnbMainView
{
    /// <summary>+0x1E8: the profile iterator (009EADC0; made and freed with the view's render resources).</summary>
    public EnbProfileIterator? ProfileIterator1E8;

    /// <summary>DAT_00BE59D8: the guard bits of 00510440's two static strings.</summary>
    public static int ProfileGuard;
    /// <summary>DAT_00BE59E0: the page text (009CF040(0x400, 1) at first use).</summary>
    public static EnbStringClass ProfileText = new();
    /// <summary>DAT_00BE59DC: the line (009CF040(0xFF, 1) at first use).</summary>
    public static EnbStringClass ProfileLine = new();
    /// <summary>DAT_00BE59E8: the WW3D sync time of the last rebuild.</summary>
    public static uint ProfileTime;
    /// <summary>DAT_00BDA908: the empty .data string both are reset to.</summary>
    private static ReadOnlySpan<byte> EmptyBDA908 => "\0"u8;

    /// <summary>00510440: first use of each static string -> its guard bit, the empty string, 009CF040(0x400 / 0xFF, 1),
    /// byte 0 from DAT_00C1DD7C (the exit handlers 00510D20 / 00510D00 registered). With the sclient's (+0x4C vt+0x18)
    /// +0x14EC == 3: 009738E0(+0x13C4, the page text as it stands, 0xFF00FF00); then only when the sync time DAT_00BFAE3C
    /// is 0xFA or more past DAT_00BE59E8 (unsigned): that stamped, both strings set to DAT_00BDA908 (EnsureCapacity(len
    /// + 1), the length, len + 1 bytes); p = the iterator +0x1E8's parent, its +8 kept (pt) and the remainder r = pt;
    /// text = "...PROFILE DATA for %s\n\n" (00B76530) of its name, line = the header (00B764D4) appended; t = 009EAD70
    /// (stored as a float), f = DAT_00C4048C: f &gt; 0 and t &gt; 0 (FCOMP, TEST AH,0x41) -> First, and per child c (k from
    /// 0) in the asm order: r = r - c+8; "%-2d %-25s" (00B764C4) of (k, name); a = c+8 * 100 (00AEA214, FST float); pt
    /// not equal to 0 (TEST AH,0x40: 0 or unordered takes the other) -> " %-6.2f   %-6.2f" (00B764B0) of (a / pt, a /
    /// t), else "   --     %-6.2f" (00B7649C) of a / t; m = c+8 * 1000 (00AE73B4, FST float), "  %-6.2f" (00B76490)
    /// of m / (float)f; calls +4 above 0 -> " %-6.2f    %-4d (%4d)\n" (00B76474) of (m / calls, calls / f (IDIV),
    /// calls), else "   --       -- \n" (00B76460); each appended. After the children (or none), pt &gt; 0 -> "   %-25s
    /// %-6.2f   %-6.2f  %-6.2f\n" (00B76428) of ("MISSING TIME" 00B76450, (r * 100) / pt, (r * 100) / t, (r * 1000) /
    /// f (FIDIV)) appended through 00405A1A.</summary>
    public void RenderProfileData()
    {
        if ((ProfileGuard & 1) == 0)
        {
            ProfileGuard |= 1;
            ProfileText = new EnbStringClass(0x400, true);
        }
        if ((ProfileGuard & 2) == 0)
        {
            ProfileGuard |= 2;
            ProfileLine = new EnbStringClass(0xFF, true);
        }
        var client = (IEnbMainViewClient)Client!;
        if (client.GetSClient()!.DebugPage14EC != 3) return;
        client.GetSClient()!.Text13C4!.AddText(ProfileText.Text, 0xFF00FF00);
        uint now = (uint)EnbW3DAssetManager.Instance!.Dx8!.TextureClock;
        if (now - ProfileTime < 0xFA) return;
        ProfileTime = now;
        ProfileText.AssignCString(EmptyBDA908);
        ProfileLine.AssignCString(EmptyBDA908);
        var iterator = ProfileIterator1E8!;
        var parent = iterator.Parent;
        float parentTotal = parent.TotalTime;
        Span<byte> stack = stackalloc byte[0x200];
        stack.Clear();
        var p = new EnbCrtSnprintf(stack, "\n\n\n\n\n\n\n\n\n\n\n\n\n\n\nPROFILE DATA for %s\n\n"u8);
        p.Str(parent.Name, parent.Name == null);
        p.End();
        ProfileText.SetFormatted(stack);
        stack.Clear();
        p = new EnbCrtSnprintf(stack, "   Name                      %%parent  %%total  ms/f   ms/call   calls/f\n\n"u8);
        p.End();
        ProfileLine.SetFormatted(stack);
        ProfileText.Append(ProfileLine);
        int k = 0;
        float total = EnbProfileManager.GetTimeSinceReset();
        int frames = EnbProfileManager.FrameCounter;
        float remainder = parentTotal;
        if (frames <= 0 || !(total > 0f)) return;
        iterator.First();
        if (!iterator.IsDone())
        {
            float framesF = frames;
            do
            {
                var child = iterator.Current!;
                float childTotal = child.TotalTime;
                int calls = child.TotalCalls;
                remainder = remainder - childTotal;
                stack.Clear();
                p = new EnbCrtSnprintf(stack, "%-2d %-25s"u8);
                p.Int(k);
                p.Str(child.Name, child.Name == null);
                p.End();
                ProfileLine.SetFormatted(stack);
                ProfileText.Append(ProfileLine);
                float a = childTotal * 100f;
                float ofTotal = a / total;
                stack.Clear();
                if (parentTotal == 0f || float.IsNaN(parentTotal))
                {
                    p = new EnbCrtSnprintf(stack, "   --     %-6.2f"u8);
                    p.Float(ofTotal);
                }
                else
                {
                    p = new EnbCrtSnprintf(stack, " %-6.2f   %-6.2f"u8);
                    p.Float(a / parentTotal);
                    p.Float(ofTotal);
                }
                p.End();
                ProfileLine.SetFormatted(stack);
                ProfileText.Append(ProfileLine);
                float m = childTotal * 1000f;
                stack.Clear();
                p = new EnbCrtSnprintf(stack, "  %-6.2f"u8);
                p.Float(m / framesF);
                p.End();
                ProfileLine.SetFormatted(stack);
                ProfileText.Append(ProfileLine);
                stack.Clear();
                if (calls > 0)
                {
                    p = new EnbCrtSnprintf(stack, " %-6.2f    %-4d (%4d)\n"u8);
                    p.Float(m / calls);
                    p.Int(calls / frames);
                    p.Int(calls);
                }
                else p = new EnbCrtSnprintf(stack, "   --       -- \n"u8);
                p.End();
                ProfileLine.SetFormatted(stack);
                ProfileText.Append(ProfileLine);
                k++;
                iterator.Next();
            } while (!iterator.IsDone());
        }
        if (!(parentTotal > 0f)) return;
        float r100 = remainder * 100f;
        float r1000 = remainder * 1000f;
        stack.Clear();
        p = new EnbCrtSnprintf(stack, "   %-25s %-6.2f   %-6.2f  %-6.2f\n"u8);
        p.Str("MISSING TIME\0"u8);
        p.Float(r100 / parentTotal);
        p.Float(r100 / total);
        p.Float(r1000 / frames);
        p.End();
        ProfileLine.SetFormatted(stack);
        ProfileText.Append(ProfileLine);
    }
}
