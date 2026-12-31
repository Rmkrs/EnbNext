using System.Runtime.InteropServices;
using System.Text;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>One directory entry of a MIX1 package (12 bytes, read as a block by 009D7A60): +0 the name's CRC (009E53A0,
/// seed 0), +4 the member's offset from the package's data base, +8 its size.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct EnbMixSubBlock
{
    /// <summary>+0: 009E53A0 of the member's name.</summary>
    public uint Crc;
    /// <summary>+4.</summary>
    public int Offset;
    /// <summary>+8.</summary>
    public int Size;
}

/// <summary>MixFileFactoryClass (vtable 00B14A30, 0x68 bytes): a file factory over one MIX1 package, opened through a base
/// factory. +4 the base factory, +8 the directory (a DynamicVectorClass of 12-byte entries, vtable 00B14A54, Resize vt+8
/// 009D9660; its VectorMax at +0x10 is the entry count Get_File searches), +0x20 the package's name, +0x24 the data base
/// offset, +0x28 the file count, +0x2C the name table's offset, +0x30 the valid flag, +0x34 a DynamicVectorClass of names
/// (vtable 00AEC5FC, growth 1000), +0x4C a DynamicVectorClass of 8-byte entries (vtable 00B14A3C, growth 10; nothing in
/// the ported functions fills it), +0x64 a byte flag (0).</summary>
public sealed class EnbMixFileFactoryClass : IEnbFileFactory
{
    /// <summary>+0x3158494D at 00BC8F74: the "MIX1" magic a package's header opens with.</summary>
    public const uint Mix1Magic = 0x3158494D;

    /// <summary>+4: the factory the package itself is opened through.</summary>
    public IEnbFileFactory BaseFactory;
    /// <summary>+8: the directory, sorted by CRC as stored.</summary>
    public EnbHeapDynamicVector<EnbMixSubBlock> SubBlocks = EnbHeapDynamicVector<EnbMixSubBlock>.Empty;
    /// <summary>+0x20: the package's name, handed to the base factory.</summary>
    public string MixFileName = "";
    /// <summary>+0x24: added to every member's offset (0 once loaded).</summary>
    public int BaseOffset;
    /// <summary>+0x28: the directory count read from the package.</summary>
    public int FileCount;
    /// <summary>+0x2C: where the name table starts (the header's third dword).</summary>
    public int NamesOffset;
    /// <summary>+0x30: the package was read.</summary>
    public bool IsValid;
    /// <summary>+0x34: a name vector (004E6F10, then growth 1000).</summary>
    public readonly EnbDynamicVectorClass<string> Names = new() { GrowthStep = 10 };
    /// <summary>+0x4C: the 8-byte entry vector (009DAA00, growth 10).</summary>
    public EnbHeapDynamicVector<ulong> Block8 = EnbHeapDynamicVector<ulong>.Empty;

    /// <summary>009D7A60(name, base factory): the members set up (+0x34's growth 10 then 1000); the name kept; the package
    /// asked of the base factory (vt+4): none, or not available (Is_Available(0)), and the factory stays invalid (the
    /// file is not handed back in the second case, as retail). Otherwise Open(1); valid = a 12-byte header was read and
    /// opens with "MIX1"; +0x28 = 0; when valid: Seek(header dword 1, 0), the count read into +0x28 (valid = 4 bytes),
    /// the directory resized to it (vt+8) and count * 12 bytes read into it (valid = all of them); then +0x24 = 0 and +0x2C
    /// = header dword 2. Any failure resizes the directory to 0. The package goes back to the base factory (vt+8) without
    /// a Close of its own.</summary>
    public EnbMixFileFactoryClass(string name, IEnbFileFactory baseFactory)
    {
        MixFileName = name;
        BaseFactory = baseFactory;
        Names.GrowthStep = 1000;
        Block8.GrowthStep = 10;
        IEnbFileClass? file = baseFactory.GetFile(name);
        if (file is null) return;
        if (!file.IsAvailable(0)) return;
        file.Open(1);
        IsValid = true;
        Span<byte> header = stackalloc byte[12];
        header.Clear();
        IsValid = file.Read(header) == 12;
        if (IsValid) IsValid = MemoryMarshal.Read<uint>(header) == Mix1Magic;
        FileCount = 0;
        bool loaded = false;
        if (IsValid)
        {
            file.Seek(MemoryMarshal.Read<int>(header[4..]), 0);
            Span<byte> count = stackalloc byte[4];
            count.Clear();
            // +0x28 was zeroed first: a short read leaves the bytes it did not fill 0.
            int n = file.Read(count);
            FileCount = MemoryMarshal.Read<int>(count);
            // Not in retail: a directory larger than the package is no package.
            IsValid = n == 4 && FileCount >= 0 && FileCount * 12L <= file.Size();
            if (IsValid)
            {
                SubBlocks.Resize(FileCount);
                int bytes = FileCount * 12;
                Span<byte> into = MemoryMarshal.AsBytes(SubBlocks.All);
                IsValid = file.Read(into[..Math.Min(bytes, into.Length)]) == bytes;
                if (IsValid)
                {
                    BaseOffset = 0;
                    NamesOffset = MemoryMarshal.Read<int>(header[8..]);
                    loaded = true;
                }
            }
        }
        if (!loaded) SubBlocks.Resize(0);
        baseFactory.ReturnFile(file);
    }

    /// <summary>vt+4 Get_File (009D8030): null with no directory (+0x10 VectorMax 0); the name's CRC (009E53A0, seed 0)
    /// searched in the directory (half = n / 2; an entry with CRC not above the key: equal -> found, else the search goes on
    /// above it over n - 1 - half; else over half), none -> null; found: the package asked of the base factory (vt+4,
    /// none -> null) and biased to the member (vt+0x4C Bias(offset + +0x24, size)).</summary>
    public IEnbFileClass? GetFile(string name)
    {
        if (SubBlocks.VectorMax == 0) return null;
        uint key = EnbW3DAssetManager.HashName(name);
        Span<EnbMixSubBlock> blocks = SubBlocks.All;
        int at = 0;
        int n = SubBlocks.VectorMax;
        if (n < 1) return null;
        do
        {
            int half = n / 2;
            ref EnbMixSubBlock e = ref blocks[at + half];
            if (e.Crc <= key)
            {
                if (e.Crc == key)
                {
                    IEnbFileClass? file = BaseFactory.GetFile(MixFileName);
                    if (file is null) return null;
                    file.Bias(e.Offset + BaseOffset, e.Size);
                    return file;
                }
                at += half + 1;
                half = n + (-1 - half);
            }
            n = half;
        } while (n >= 1);
        return null;
    }

    /// <summary>vt+8 Return_File (009D80E0): a file handed to the base factory's Return_File.</summary>
    public void ReturnFile(IEnbFileClass file)
    {
        if (file is not null) BaseFactory.ReturnFile(file);
    }

    /// <summary>009D7E20(list): the package's name table into a caller's DynamicVectorClass of names. Invalid -> false.
    /// The package asked of the base factory (vt+4) and opened (Open(1)); either failing -> false (an unopened file is
    /// not handed back). Otherwise the result is true: Seek(+0x2C, 0); a 4-byte count (0 when the read is short; not 4
    /// bytes -> done); per name while the last one went through: a length byte (not 1 byte read -> stop), that many
    /// bytes (a short read -> stop) as a string up to its first NUL, added at the end of the list (the inline Add: a full
    /// list grows by its GrowthStep through Resize unless it holds a block it does not own or the step is below 1; a
    /// refused add drops the name and goes on). The package goes back to the base factory (vt+8).</summary>
    public bool GetNames(EnbDynamicVectorClass<string> list)
    {
        if (!IsValid) return false;
        IEnbFileClass? file = BaseFactory.GetFile(MixFileName);
        if (file is null) return false;
        if (file.Open(1) == 0) return false;
        file.Seek(NamesOffset, 0);
        Span<byte> word = stackalloc byte[4];
        word.Clear();
        if (file.Read(word) == 4)
        {
            int count = MemoryMarshal.Read<int>(word);
            Span<byte> length = stackalloc byte[1];
            Span<byte> text = stackalloc byte[255];
            bool go = true;
            for (int i = 0; i < count && go; i++)
            {
                go = false;
                length[0] = 0;
                if (file.Read(length) != 1) continue;
                int len = length[0];
                text[..len].Clear();
                if (file.Read(text[..len]) != len) continue;
                int end = text[..len].IndexOf((byte)0);
                list.Insert(list.ActiveCount, Encoding.Latin1.GetString(text[..(end < 0 ? len : end)]));
                go = true;
            }
        }
        BaseFactory.ReturnFile(file);
        return true;
    }

    /// <summary>009D7D50 (the destructor; 009D7C80 is its deleting form): the directory resized to 0 (vt+8), the 8-byte
    /// and name vectors' own blocks freed with VectorMax 0, the name freed, the directory's block freed with VectorMax
    /// 0.</summary>
    public void Destruct()
    {
        SubBlocks.Resize(0);
        Block8.Destruct();
        Names.VectorDestruct();
        MixFileName = "";
        SubBlocks.Destruct();
    }
}
