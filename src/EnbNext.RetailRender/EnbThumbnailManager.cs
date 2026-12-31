using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>A thumbnail (0x2C bytes; made by the load 00919DD0, or by 00919300 on demand): a texture's size, mip count and
/// format, and its small A4R4G4B4 image.</summary>
public sealed class EnbThumbnailRecord
{
    /// <summary>+0: the texture's file name.</summary>
    public string Name = "";
    /// <summary>+4: the pixels: the manager's pixel block (+0x28) at PixelOffset (the entry's offset less the file's base).</summary>
    public byte[]? PixelBlock;
    /// <summary>The offset +4 points at inside PixelBlock.</summary>
    public int PixelOffset;
    /// <summary>+8: the thumbnail's width.</summary>
    public int Width;
    /// <summary>+0x0C: the thumbnail's height.</summary>
    public int Height;
    /// <summary>+0x10: the texture's width.</summary>
    public int SourceWidth;
    /// <summary>+0x14: the texture's height.</summary>
    public int SourceHeight;
    /// <summary>+0x18: the texture's mip count.</summary>
    public int MipCount;
    /// <summary>+0x1C: the texture's format.</summary>
    public int Format;
    /// <summary>+0x20: the texture file's date (vt+0x3C) when the thumbnail was made.</summary>
    public uint Stamp;
    /// <summary>+0x24: the pixels are the record's own allocation (0 for records loaded from a .th6, whose pixels are in
    /// the manager's block).</summary>
    public bool OwnsPixels;
    /// <summary>+0x28: the manager holding the record.</summary>
    public EnbThumbnailManager? Manager;
}

/// <summary>BFAE98: the list of package thumbnail managers (+4 head BFAE9C, +8 tail BFAEA0).</summary>
public sealed class EnbThumbnailManagerList
{
    /// <summary>+4 (BFAE9C): the first manager.</summary>
    public EnbThumbnailManager? Head;
    /// <summary>+8 (BFAEA0): the last manager.</summary>
    public EnbThumbnailManager? Tail;
}

/// <summary>A thumbnail manager (0x34 bytes): the records of one .th6 file in the client's mixfiles folder, found by the
/// texture name's key. The global manager (BFAE90) reads global.th6; one manager per mix package reads that package's
/// .th6 (RegisterAssetPackageIfMissing 0091A990).</summary>
public sealed class EnbThumbnailManager
{
    /// <summary>One hash entry (12 bytes): +0 the next entry's index (-1 ends the chain), +4 the key, +8 the record.</summary>
    public struct Entry
    {
        /// <summary>+0</summary>
        public int Next;
        /// <summary>+4: the key string's bytes, as many as its length field says (see MakeKey).</summary>
        public byte[] Key;
        /// <summary>+8</summary>
        public EnbThumbnailRecord? Record;
    }

    /// <summary>+0: the next manager on the list.</summary>
    public EnbThumbnailManager? Next;
    /// <summary>+4: the previous manager on the list.</summary>
    public EnbThumbnailManager? Prev;
    /// <summary>+8: the list holding the manager (BFAE98), or none (the global manager).</summary>
    public EnbThumbnailManagerList? Owner;
    /// <summary>+0x0C: the load 00919DD0 checks each entry against its texture file's date. 0091B840 sets it after the
    /// global manager's load; package managers keep 0.</summary>
    public bool CheckStamps;
    /// <summary>+0x10: the .th6 file's name.</summary>
    public string Name;
    /// <summary>+0x14: the mix package's name (RegisterAssetPackageIfMissing's second argument; empty for the global
    /// manager).</summary>
    public string Package;
    /// <summary>+0x18: the hash buckets (entry indices, -1 empty), or none before the first insert.</summary>
    public int[]? Buckets;
    /// <summary>+0x1C: the hash entries.</summary>
    public Entry[]? Entries;
    /// <summary>+0x20: the first free entry, -1 when the table must grow.</summary>
    public int FreeHead = -1;
    /// <summary>+0x24: the bucket (and entry) count, a power of two.</summary>
    public int BucketCount;
    /// <summary>+0x28: the pixel block of the .th6 file (one allocation the loaded records point into).</summary>
    public byte[]? PixelBlock;
    /// <summary>+0x2C: an entry was added since the .th6 file was read (set per kept entry by 00919DD0 and cleared at its
    /// end; 0091A220 writes the file back when it is set).</summary>
    public bool Modified;
    /// <summary>+0x30: the .th6 file's date (vt+0x3C).</summary>
    public uint Stamp;

    /// <summary>The 0x34-byte allocation as 0091B840 and 0091A990 fill it: links 0, +0x0C 0, the two names, the table
    /// empty (+0x20 = -1), no pixel block, +0x2C 0, +0x30 0.</summary>
    public EnbThumbnailManager(string name, string package)
    {
        Name = name;
        Package = package;
    }

    /// <summary>BFAE90: the global manager (0091B840), or none.</summary>
    public static EnbThumbnailManager? Global;
    /// <summary>BFAE98: the package managers.</summary>
    public static readonly EnbThumbnailManagerList Packages = new();
    /// <summary>BFAEA5: a texture with no thumbnail gets one made on demand (00919300); written only by 00442AC0.</summary>
    public static bool MakeOnDemand;
    /// <summary>Not in retail: the host's records, asked before all others (a texture pack of the player); none: null.</summary>
    public static Func<string, EnbThumbnailRecord?>? Front;
    /// <summary>The path object the thumbnail code opens .th6 and mix files with: 009D0C60 over "..\data\client\mixfiles\"
    /// (00B7021C), relative to the working directory.</summary>
    public static IEnbFileFactory MixfileFiles = new EnbRawFileFactory(@"..\data\client\mixfiles\");
    /// <summary>The 4 bytes at *(00BB9718) = 00BB971C that open a .th6 file: the ASCII text "THU6".</summary>
    public static ReadOnlySpan<byte> Magic => "THU6"u8;

    private static IEnbFileFactory Files
        => EnbW3DAssetManager.Instance!.FileFactory!;

    /// <summary>0091B840: the global manager over "global.th6" (00BB986C), loaded (00919DD0), then +0x0C = 1.</summary>
    public static void CreateGlobal()
    {
        var manager = new EnbThumbnailManager("global.th6", "");
        manager.Load();
        Global = manager;
        manager.CheckStamps = true;
    }

    /// <summary>RegisterAssetPackageIfMissing 0091A990(name, package): nothing when a package manager or the global one
    /// already has that name (strcmp with +0x10); else the package's .th6 is checked (0091B310), a manager made (+0x0C 0)
    /// and loaded (00919DD0), and appended at the tail of BFAE98.</summary>
    public static void RegisterPackage(string name, string package)
    {
        for (var m = Packages.Head; m is not null; m = m.Next)
            if (m.Name == name) return;
        if (Global is { } global && global.Name == name) return;
        CheckPackage(package, false);
        var manager = new EnbThumbnailManager(name, package);
        manager.Load();
        manager.Owner = Packages;
        if (Packages.Tail is not { } tail)
        {
            Packages.Head = Packages.Tail = manager;
            manager.Next = manager.Prev = null;
            return;
        }
        manager.Prev = tail;
        manager.Next = tail.Next;
        if (tail.Next is { } after) after.Prev = manager;
        tail.Next = manager;
        Packages.Tail = manager;
    }

    /// <summary>BFAEA4: the "Updating texture thumbnails" notice was given (set once by 0091B310).</summary>
    public static bool UpdateNoticeGiven;

    /// <summary>0091B310(package, notify): the package and its .th6 (the package name with its last three characters
    /// "th6"), both through the mixfiles path object, both opened (Open(1)). Package not available: an available .th6 is
    /// deleted (vt+0x10). Package available: its date (vt+0x3C); an available .th6 with another date is deleted, then
    /// (deleted or not) its magic read (vt+0x24, 4 bytes into a local nothing wrote before: 0 where the read does not
    /// fill it) and a magic other than "THU6" deletes it. When the .th6 is then not available: with notify set and BFAEA4
    /// clear, BFAEA4 = 1 and MessageBoxA(0, 00BB9780, 00BB9834, 0) (the only caller 0091A990 passes 0, so the box is never
    /// shown and the port gives none); a manager of the .th6 and the package (0x34 bytes as 0091A990 fills it) loaded
    /// (00919DD0), +0x30 = the package's date, built (00919A50), written (0091A220(this, 1)) and freed (0091A730). Both
    /// files closed (vt+0x38) and returned (009D0EC0).</summary>
    public static void CheckPackage(string? package, bool notify)
    {
        if (package is null) return;
        string th6Name = string.Concat(package.AsSpan(0, package.Length - 3), "th6");
        // 009D0C60 always makes a file; a factory that has none for a name stands for one that is not available.
        var mix = MixfileFiles.GetFile(package);
        var th6 = MixfileFiles.GetFile(th6Name);
        mix?.Open(1);
        th6?.Open(1);
        if (mix is null || !mix.IsAvailable(0))
        {
            if (th6 is not null && th6.IsAvailable(0)) th6.Delete();
        }
        else
        {
            uint stamp = mix.GetDateTime();
            if (th6 is not null && th6.IsAvailable(0))
            {
                if (stamp != th6.GetDateTime()) th6.Delete();
                Span<byte> magic = stackalloc byte[4];
                magic.Clear();
                th6.Read(magic);
                if (!magic.SequenceEqual(Magic)) th6.Delete();
            }
            if (th6 is null || !th6.IsAvailable(0))
            {
                if (notify && !UpdateNoticeGiven) UpdateNoticeGiven = true;
                var manager = new EnbThumbnailManager(th6Name, package);
                manager.Load();
                manager.Stamp = stamp;
                manager.Build();
                manager.Write(true);
                manager.Free();
            }
        }
        mix?.Close();
        th6?.Close();
        if (mix is not null) MixfileFiles.ReturnFile(mix);
        if (th6 is not null) MixfileFiles.ReturnFile(th6);
    }

    /// <summary>Peek_Thumbnail_Instance_From_Any_Manager 0091AD40(name): the key (00919D30) looked up (0091BBA0) in each
    /// package manager in list order, then in the global one; the first record. With none, BFAEA5 set and a global
    /// manager, one is made (AllocateMemory(0x2C), 00919300 over the global manager). A made thumbnail without pixels (+4 0)
    /// is taken out again: its own pixels freed when +0x24 (FreeMemory of the 0 in +4), its manager's +0x2C = 1, its key
    /// (00919D30 of its name) removed from that manager's table (0091BA50), its name released and the thumbnail freed; none
    /// is returned. Otherwise the made thumbnail. Without BFAEA5 or a global manager: none.</summary>
    public static EnbThumbnailRecord? Lookup(string name)
    {
        if (Front?.Invoke(name) is { } own) return own;
        for (var m = Packages.Head; m is not null; m = m.Next)
            if (m.Find(MakeKey(name)) is { } record) return record;
        if (Global is { } global && global.Find(MakeKey(name)) is { } found) return found;
        if (MakeOnDemand && Global is { } owner)
        {
            var made = MakeRecord(owner, name);
            if (made.PixelBlock is null)
            {
                var manager = made.Manager!;
                manager.Modified = true;
                manager.Remove(MakeKey(made.Name));
                return null;
            }
            return made;
        }
        return null;
    }

    /// <summary>ThumbnailClass 00919300(record, manager, name): +0 the name, +4..+0x20 0, +0x24 0, +0x28 the manager. The
    /// DDS reader 009A0870(name, reduction 3) over PTR_00BC77DC; with level sizes (+0x24) and its data loaded (009A0B80):
    /// +0x20 = the reader's +0x14, the name's last three characters made "dds", +0x10 / +0x14 its full size, +0x18 its
    /// level count, +0x1C its format, +8 / +0xC level 0's width and height (009A0AE0 / 009A0B00), +4 = AllocateMemory(w * h
    /// * 2) with +0x24 = 1, and level 0 copied into it as format 7 at pitch w * 2 with a zero HSV shift (009A0D30). Retail
    /// first steps a level from 0 while level width or height is over 0x20 and the level is below the count
    /// (009193F1..00919416), then copies level 0: that level is never read, so the loop has nothing to port. Otherwise the
    /// TGA reader (009D28E0) opened (009D2980(name, 0); 009D39D0 returns its argument); a failure closes it (009D2920) and
    /// the thumbnail is returned as it is. Its descriptor's 0x20 toggled, the thumbnail format (009688E0; 0 -> closed and
    /// returned); +0x10 / +0x14 = the signed header width / height, +8 / +0xC the same shifted right by 3 (as shorts), +0x1C
    /// the format, +0x18 = 1 grown by one per doubling (unsigned: a = c = 1; width over 1: while c is below the height, a
    /// and c doubled and +0x18 + 1, until a reaches the width); +8 / +0xC quartered (unsigned) while either is over 0x20,
    /// then each rounded up to a power of two (1 doubled while below it). A 1024-byte palette (009D34B0, the frame's
    /// buffer), the pixels loaded (009D2EA0(name, 1, 0); a failure closes and returns as above). Then the texture file
    /// through PTR_00BC77DC (ResolveFile 009D0720, Open(1), +0x20 = vt+0x3C, Close, ReleaseResolvedFile 009D0770), the
    /// name's tail made "tga", +4 = AllocateMemory(w * h * 2) with +0x24 = 1, 0099C510 into it (format 7, pitch w * 2,
    /// from the TGA's pixels at the header size and pitch width * bytes, the file format, the TGA palette and its entry
    /// bits / 8, no mip flag, a zero HSV shift) and the TGA closed (009D2920). On both made paths the manager's +0x2C = 1
    /// and the thumbnail is pushed at the head of its key's bucket (00919D30 of the new name; 0091BFB0 when +0x20 is -1, the
    /// same growth as 0091BD20; 0048E940). The DDS reader is dropped (009A0AB0) on every exit.</summary>
    public static EnbThumbnailRecord MakeRecord(EnbThumbnailManager manager, string name)
    {
        var record = new EnbThumbnailRecord { Name = name, Manager = manager };
        var files = Files;
        var dds = new EnbDdsImage(files, name, 3);
        try { if (ReadDds(manager, record, dds)) return record; }
        finally { dds.Free(); }
        var image = new EnbTargaImage(files);
        var palette = EnbNativeBlock.TryMake(0x400); // on retail's stack
        try
        {
            if (palette is not null) ReadTarga(manager, record, files, image, palette);
            return record;
        }
        finally
        {
            image.Close();
            palette?.Free();
        }
    }

    // The two halves of 00919300; what they read into goes in MakeRecord, also when a damaged picture ends the reading.
    private static bool ReadDds(EnbThumbnailManager manager, EnbThumbnailRecord record, EnbDdsImage dds)
    {
        if (dds.LevelSizes is not null && dds.LoadData())
        {
            record.Stamp = (uint)dds.FileSize;
            record.Name = WithTail(record.Name, "dds");
            record.SourceWidth = dds.FullWidth;
            record.MipCount = dds.Levels;
            record.SourceHeight = dds.FullHeight;
            record.Format = dds.Format;
            record.Width = dds.LevelWidth(0);
            record.Height = dds.LevelHeight(0);
            record.PixelBlock = new byte[record.Height * record.Width * 2];
            record.OwnsPixels = true;
            dds.CopyLevel(0, 7, record.Width, record.Height, record.PixelBlock, record.Width * 2, Vector3.Zero);
            manager.Insert(record);
            return true;
        }
        return false;
    }

    private static void ReadTarga(EnbThumbnailManager manager, EnbThumbnailRecord record, IEnbFileFactory files, EnbTargaImage image, EnbNativeBlock palette)
    {
        string name = record.Name;
        if (image.Open(name, 0) != 0) return;
        image.Descriptor ^= 0x20;
        EnbTargaImage.GetThumbnailFormat(image, out int format, out int bytesPerPixel);
        if (format == 0) return;
        int sw = image.Width;
        int sh = image.Height;
        record.Width = (short)(image.Width >> 3);
        record.Height = (short)(image.Height >> 3);
        record.SourceWidth = sw;
        record.SourceHeight = sh;
        record.Format = format;
        record.MipCount = 1;
        uint a = 1, c = 1;
        if ((uint)sw > a)
        {
            do
            {
                if (c >= (uint)sh) break;
                a += a;
                c += c;
                record.MipCount++;
            } while (a < (uint)sw);
        }
        while ((uint)record.Width > 0x20 || (uint)record.Height > 0x20)
        {
            record.Width = (int)((uint)record.Width >> 2);
            record.Height = (int)((uint)record.Height >> 2);
        }
        uint pw = 1;
        if ((uint)record.Width > pw)
            do pw <<= 1; while (pw < (uint)record.Width);
        uint ph = 1;
        if ((uint)record.Height > ph)
            do ph <<= 1; while (ph < (uint)record.Height);
        record.Width = (int)pw;
        record.Height = (int)ph;
        image.SetPalette(palette.Memory);
        if (image.Load(name, 1, false) != 0) return;
        var source = files.GetFile(name);
        if (source is not null)
        {
            source.Open(1);
            record.Stamp = source.GetDateTime();
            source.Close();
            files.ReturnFile(source);
        }
        record.Name = WithTail(record.Name, "tga");
        record.PixelBlock = new byte[record.Height * record.Width * 2];
        record.OwnsPixels = true;
        EnbTextureLoadTask.ConvertSurfacePixels(record.PixelBlock, record.Width, record.Height, record.Width * 2, 7,
            image.Pixels.Span, sw, sh, sw * bytesPerPixel, format, image.Palette.Span, (sbyte)image.ColorMapEntryBits >> 3, false,
            stackalloc float[3]);
        image.Close();
        manager.Insert(record);
    }

    // The three bytes written over a name's last three characters (00919300: "dds" / "tga").
    private static string WithTail(string name, string tail)
        => name.Length >= 3 ? string.Concat(name.AsSpan(0, name.Length - 3), tail) : name;

    /// <summary>The insert of 00919300 (LAB_00919719): +0x2C = 1; the key (00919D30 of the record's name); the free head
    /// taken (the table grown first when +0x20 is -1: 0091BFB0, the same growth as 0091BD20, see AllocateEntry); the key and
    /// the thumbnail put in it and the entry pushed at the head of the bucket hash &amp; (count - 1) (0048E940).</summary>
    public void Insert(EnbThumbnailRecord record)
    {
        Modified = true;
        var key = MakeKey(record.Name);
        int index = AllocateEntry();
        uint bucket = Hash(key) & (uint)(BucketCount - 1);
        Entries![index].Key = key;
        Entries[index].Record = record;
        Entries[index].Next = Buckets![bucket];
        Buckets[bucket] = index;
    }

    /// <summary>0091BA50(table +0x18, key): with buckets, the chain of bucket hash &amp; (count - 1) walked with strcmp; the
    /// first match unlinked (from the bucket, or from the entry before it) and pushed on the free list (+0x20); its key and
    /// thumbnail are left in the entry. No match: nothing.</summary>
    public void Remove(byte[] key)
    {
        if (Buckets is null) return;
        uint bucket = Hash(key) & (uint)(BucketCount - 1);
        int previous = -1;
        for (int i = Buckets[bucket]; i != -1; previous = i, i = Entries![i].Next)
        {
            if (StrCmp(Entries![i].Key, key) != 0) continue;
            if (previous == -1) Buckets[bucket] = Entries[i].Next;
            else Entries[previous].Next = Entries[i].Next;
            Entries[i].Next = FreeHead;
            FreeHead = i;
            return;
        }
    }

    /// <summary>0091B920: each package manager freed (0091A730) from the head, then the global one, and BFAE90 = 0.</summary>
    public static void FreeAll()
    {
        while (Packages.Head is { } head) head.Free();
        if (Global is { } global)
        {
            global.Free();
            Global = null;
        }
    }

    /// <summary>00919D30(key, name): the name's bytes (as many as its length), a 0 written over the fourth byte from the
    /// end (the length kept: the key's bytes after that 0 stay, and the hash of a key shorter than 8 reads them), then
    /// A-Z folded to a-z up to the 0 (00A27F25). A name shorter than 4 is kept whole (the write lands in its length
    /// field, on a byte that is already 0).</summary>
    public static byte[] MakeKey(string name)
    {
        var key = Encoding.Latin1.GetBytes(name);
        if (key.Length >= 4) key[^4] = 0;
        for (int i = 0; i < key.Length && key[i] != 0; i++)
            if (key[i] is >= (byte)'A' and <= (byte)'Z') key[i] += 'a' - 'A';
        return key;
    }

    /// <summary>The key hash (0048E940, inlined in 0091BBA0): n = the key's length; n &lt; 8: h = h * 38 + b over its n
    /// bytes; else x = the dword at n - 8 and h = (x &gt;&gt; 5) + (x &gt;&gt; 10) + x + (x &gt;&gt; 20).</summary>
    public static uint Hash(byte[] key)
    {
        if (key.Length < 8)
        {
            uint h = 0;
            foreach (byte b in key) h = b + h * 0x26;
            return h;
        }
        uint x = BinaryPrimitives.ReadUInt32LittleEndian(key.AsSpan(key.Length - 8));
        return (x >> 5) + (x >> 10) + x + (x >> 20);
    }

    private static int StrCmp(byte[] a, byte[] b)
    {
        for (int i = 0; ; i++)
        {
            byte x = i < a.Length ? a[i] : (byte)0, y = i < b.Length ? b[i] : (byte)0;
            if (x != y) return x < y ? -1 : 1;
            if (x == 0) return 0;
        }
    }

    /// <summary>0091BBA0(table +0x18, key): with buckets, the chain of bucket hash &amp; (count - 1) compared by strcmp; the
    /// first match's record, or none.</summary>
    public EnbThumbnailRecord? Find(byte[] key)
    {
        if (Buckets is null) return null;
        for (int i = Buckets[Hash(key) & (uint)(BucketCount - 1)]; i != -1; i = Entries![i].Next)
            if (StrCmp(Entries![i].Key, key) == 0) return Entries[i].Record;
        return null;
    }

    /// <summary>0091BD20: with no free entry, the table grows to twice the count (at least 4): new buckets and entries
    /// (all -1, empty keys); the old entries moved bucket by bucket, chain by chain, into consecutive entries, each pushed
    /// at the head of its new bucket (0048E940); the rest chained as the free list (the last -1). Then the free head is
    /// taken: its index returned, +0x20 = its next.</summary>
    public int AllocateEntry()
    {
        if (FreeHead == -1)
        {
            int count = Math.Max(4, BucketCount << 1);
            var entries = new Entry[count];
            var buckets = new int[count];
            for (int i = 0; i < count; i++)
            {
                entries[i] = new Entry { Next = -1, Key = [] };
                buckets[i] = -1;
            }
            int used = 0;
            if (BucketCount != 0)
            {
                for (int b = 0; b < BucketCount; b++)
                    for (int i = Buckets![b]; i != -1; i = Entries![i].Next)
                    {
                        uint h = Hash(Entries![i].Key) & (uint)(count - 1);
                        entries[used] = new Entry { Next = buckets[h], Key = (byte[])Entries[i].Key.Clone(), Record = Entries[i].Record };
                        buckets[h] = used;
                        used++;
                    }
            }
            for (int i = used; i < count; i++) entries[i].Next = i + 1;
            entries[count - 1].Next = -1;
            BucketCount = count;
            FreeHead = used;
            Buckets = buckets;
            Entries = entries;
        }
        int index = FreeHead;
        FreeHead = Entries![index].Next;
        return index;
    }

    /// <summary>00919A50: the package (+0x14) as a MixFileFactoryClass over the mixfiles path object (009D7A60) put in
    /// place of the file factory PTR_00BC77DC. When the mix is valid (+0x30): its names (009D7E20) into a
    /// DynamicVectorClass of names (004E6F10: no block, count 0, growth 1000); per name ending ".tga" (00BB974C) or ".dds"
    /// (00BB9744), compared case-insensitively over its last four characters (_stricmp 00A2A9A0; a name shorter than four
    /// is compared from the bytes before it and never matches): no thumbnail of its key (00919D30, 0091BBA0) here -> one made
    /// (AllocateMemory(0x2C) and 00919300 over this manager, the textures read from the mix); and the global manager's
    /// thumbnail of that key (BFAE90 set) dropped: its own pixels freed (+0x24), 0091B190 on its manager, the thumbnail freed.
    /// The names freed, the file factory put back and the mix destroyed (009D7D50).</summary>
    public void Build()
    {
        var assets = EnbW3DAssetManager.Instance!;
        var mix = new EnbMixFileFactoryClass(Package, MixfileFiles);
        IEnbFileFactory? saved = assets.FileFactory;
        assets.FileFactory = mix;
        try { Build(mix); }
        finally
        {
            assets.FileFactory = saved;
            mix.Destruct();
        }
    }

    /// <summary>Not in retail: behind each texture that <see cref="Build()"/> has looked at; the host hears its window there.</summary>
    public static Action? Made;

    private void Build(EnbMixFileFactoryClass mix)
    {
        if (mix.IsValid)
        {
            var names = new EnbDynamicVectorClass<string> { GrowthStep = 1000 };
            mix.GetNames(names);
            for (int i = 0; i < names.ActiveCount; i++)
            {
                string name = names.Vector![i];
                if (!EndsWithNoCase(name, ".tga") && !EndsWithNoCase(name, ".dds")) continue;
                if (Find(MakeKey(name)) is null) MakeRecord(this, name);
                if (Global is { } global && global.Find(MakeKey(name)) is { } dropped) DropRecord(dropped);
                Made?.Invoke();
            }
            names.Clear();
        }
    }

    private static bool EndsWithNoCase(string name, string tail)
        => name.Length >= 4 && name.AsSpan(name.Length - 4).Equals(tail, StringComparison.OrdinalIgnoreCase);

    // A thumbnail taken out and freed: its own pixels freed when +0x24, 0091B190 on its manager (+0x28), its name released
    // and the 0x2C bytes freed.
    private static void DropRecord(EnbThumbnailRecord record)
    {
        if (record.OwnsPixels) record.PixelBlock = null;
        record.Manager!.RemoveRecord(record);
    }

    /// <summary>0091B190(record): +0x2C = 1 and the key of the record's name (00919D30's steps) taken out of the table
    /// (the unlink of 0091BA50: the entry pushed on the free list +0x20).</summary>
    public void RemoveRecord(EnbThumbnailRecord record)
    {
        Modified = true;
        Remove(MakeKey(record.Name));
    }

    // The iterator 0091B970 over the table: bucket by bucket from 0, each chain from its head; -1 when none is left.
    private int FirstLive(ref int bucket)
    {
        for (; bucket < BucketCount; bucket++)
            if (Buckets![bucket] != -1) return Buckets[bucket];
        return -1;
    }

    private int NextLive(int entry, ref int bucket)
    {
        int next = Entries![entry].Next;
        if (next != -1) return next;
        bucket++;
        return FirstLive(ref bucket);
    }

    /// <summary>0091A220(this, force): nothing unless +0x2C or force. +0x2C = 0. Over the table (0091B970's order): the
    /// thumbnail count, the header size from 0x10 (+0x24 and the name's length per record) and the pixel size (w * h * 2 per
    /// record). The .th6 (+0x10) through the mixfiles path object (009D0C60): deleted (vt+0x10) when available, created
    /// (vt+0xC) and opened for writing (Open(2)). Written (vt+0x34): the magic (*00BB9718, 4 bytes), the count, the header
    /// size, the pixel size; per thumbnail its date (+0x20), its pixel offset (from the header size, w * h * 2 further per
    /// record), +8, +0xC, +0x10, +0x14, +0x18, +0x1C, the name's length and the name; then each record's pixels (+4, w * h *
    /// 2 bytes) in the same order. A date (+0x30) not 0 is set on the file (vt+0x40). Close (vt+0x38) and the file
    /// returned (009D0EC0).</summary>
    public void Write(bool force)
    {
        if (!Modified && !force) return;
        Modified = false;
        int count = 0, header = 0x10, pixels = 0;
        int bucket = 0;
        for (int e = Buckets is null ? -1 : FirstLive(ref bucket); e != -1; e = NextLive(e, ref bucket))
        {
            var r = Entries![e].Record!;
            header += 0x24 + NameLength(r.Name);
            count++;
            pixels += r.Width * r.Height * 2;
        }
        var file = MixfileFiles.GetFile(Name)!;
        if (file.IsAvailable(0)) file.Delete();
        file.Create();
        file.Open(2);
        Span<byte> word = stackalloc byte[4];
        file.Write(Magic);
        WriteDword(file, word, count);
        WriteDword(file, word, header);
        WriteDword(file, word, pixels);
        int offset = header;
        Span<byte> scratch = stackalloc byte[0x400];
        bucket = 0;
        for (int e = Buckets is null ? -1 : FirstLive(ref bucket); e != -1; e = NextLive(e, ref bucket))
        {
            var r = Entries![e].Record!;
            int n = NameLength(r.Name);
            WriteDword(file, word, (int)r.Stamp);
            WriteDword(file, word, offset);
            WriteDword(file, word, r.Width);
            WriteDword(file, word, r.Height);
            WriteDword(file, word, r.SourceWidth);
            WriteDword(file, word, r.SourceHeight);
            WriteDword(file, word, r.MipCount);
            WriteDword(file, word, r.Format);
            WriteDword(file, word, n);
            Span<byte> name = n <= scratch.Length ? scratch[..n] : new byte[n];
            Encoding.Latin1.GetBytes(r.Name.AsSpan(0, n), name);
            file.Write(name);
            offset += r.Width * r.Height * 2;
        }
        bucket = 0;
        for (int e = Buckets is null ? -1 : FirstLive(ref bucket); e != -1; e = NextLive(e, ref bucket))
        {
            var r = Entries![e].Record!;
            file.Write(r.PixelBlock.AsSpan(r.PixelOffset, r.Width * r.Height * 2));
        }
        if (Stamp != 0) file.SetDateTime(Stamp);
        file.Close();
        MixfileFiles.ReturnFile(file);
    }

    // strlen of the record's name (+0): up to its first NUL.
    private static int NameLength(string name)
    {
        int end = name.IndexOf('\0');
        return end < 0 ? name.Length : end;
    }

    private static void WriteDword(IEnbFileClass file, Span<byte> word, int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(word, value);
        file.Write(word);
    }

    /// <summary>00919DD0: +0x30 = 0; the .th6 (+0x10) through the mixfiles path object (009D0C60); when available:
    /// Open(1), +0x30 = its date (vt+0x3C), the magic dword compared byte by byte with 00BB971C. On a match: the count,
    /// a base and the pixel block's size (dwords); a count of 0 reads nothing more. Else +0x28 = the block (the size)
    /// and per entry eight dwords (e0 date, e1 pixel offset, e2 / e3 thumbnail size, e4 / e5 texture size, e6 mips, e7
    /// format), a name length n and n name bytes (0 after them). With +0x0C set the texture file (the name, through the
    /// file factory PTR_00BC77DC) must be available and its date (Open(1), vt+0x3C, Close) equal e0, else the entry is
    /// skipped. A kept entry becomes a record (+4 = the block at e1 - base, +0x24 = 0, +0x28 = this), +0x2C = 1, and is
    /// pushed at the head of its key's bucket (00919D30, 0091BD20, 0048E940). After the entries the pixel block is read
    /// (the size). The file is closed (vt+0x38) after a mismatch or the block; then +0x2C = 0 and the file is returned
    /// (009D0EC0). A short read leaves the bytes it did not reach as they were, as retail's reads into its locals do.</summary>
    public void Load()
    {
        Stamp = 0;
        var file = MixfileFiles.GetFile(Name);
        if (file is not null && file.IsAvailable(0))
        {
            file.Open(1);
            Stamp = file.GetDateTime();
            int magic = 0;
            ReadDword(file, ref magic);
            Span<byte> read = stackalloc byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(read, magic);
            if (read.SequenceEqual(Magic))
            {
                int count = 0, @base = 0, size = 0;
                ReadDword(file, ref count);
                ReadDword(file, ref @base);
                ReadDword(file, ref size);
                if (count != 0)
                {
                    PixelBlock = new byte[size];
                    int e0 = 0, e1 = 0, e2 = 0, e3 = 0, e4 = 0, e5 = 0, e6 = 0, e7 = 0, n = 0;
                    var nameBuffer = new byte[0x110];
                    for (int i = 0; i < count; i++)
                    {
                        ReadDword(file, ref e0);
                        ReadDword(file, ref e1);
                        ReadDword(file, ref e2);
                        ReadDword(file, ref e3);
                        ReadDword(file, ref e4);
                        ReadDword(file, ref e5);
                        ReadDword(file, ref e6);
                        ReadDword(file, ref e7);
                        ReadDword(file, ref n);
                        if (n + 1 > nameBuffer.Length) Array.Resize(ref nameBuffer, n + 1);
                        file.Read(nameBuffer.AsSpan(0, n));
                        nameBuffer[n] = 0;
                        string name = Encoding.Latin1.GetString(nameBuffer, 0, Array.IndexOf(nameBuffer, (byte)0));
                        if (CheckStamps && !SourceStampMatches(name, (uint)e0)) continue;
                        var record = new EnbThumbnailRecord
                        {
                            Name = name, PixelBlock = PixelBlock, PixelOffset = e1 - @base, Width = e2, Height = e3,
                            SourceWidth = e4, SourceHeight = e5, MipCount = e6, Format = e7, Stamp = (uint)e0,
                            OwnsPixels = false, Manager = this,
                        };
                        Modified = true;
                        var key = MakeKey(record.Name);
                        int index = AllocateEntry();
                        uint bucket = Hash(key) & (uint)(BucketCount - 1);
                        Entries![index].Key = key;
                        Entries[index].Record = record;
                        Entries[index].Next = Buckets![bucket];
                        Buckets[bucket] = index;
                    }
                    file.Read(PixelBlock);
                }
            }
            file.Close();
        }
        Modified = false;
        if (file is not null) MixfileFiles.ReturnFile(file);
    }

    private static void ReadDword(IEnbFileClass file, ref int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        file.Read(bytes);
        value = BinaryPrimitives.ReadInt32LittleEndian(bytes);
    }

    // The stamp check of 00919DD0: ResolveFile through PTR_00BC77DC, Is_Available(0), Open(1), vt+0x3C, Close, the file
    // returned (ReleaseResolvedFile).
    private static bool SourceStampMatches(string name, uint stamp)
    {
        var files = Files;
        var source = files.GetFile(name);
        if (source is null) return false;
        bool keep = false;
        if (source.IsAvailable(0))
        {
            source.Open(1);
            keep = source.GetDateTime() == stamp;
            source.Close();
        }
        files.ReturnFile(source);
        return keep;
    }

    /// <summary>0091A730: the write-back 0091A220(this, 0); then, while the table (0091B970's order) has a live entry, its
    /// thumbnail dropped (its own pixels freed when +0x24, 0091B190 on its manager +0x28, the thumbnail freed); the pixel block,
    /// buckets and entries freed; then the manager unlinked from its list (+8): the head popped, the tail popped, or the
    /// links of its neighbours joined; +8 = 0.</summary>
    public void Free()
    {
        Write(false);
        while (true)
        {
            int bucket = 0;
            int e = Buckets is null ? -1 : FirstLive(ref bucket);
            if (e == -1) break;
            if (Entries![e].Record is { } record) DropRecord(record);
        }
        PixelBlock = null;
        Buckets = null;
        Entries = null;
        if (Owner is not { } list) return;
        Owner = null;
        if (list.Head == this)
        {
            list.Head = Next;
            if (Next is null) list.Tail = null;
            else Next.Prev = null;
        }
        else if (list.Tail == this)
        {
            list.Tail = Prev;
            if (Prev is null) list.Head = null;
            else Prev.Next = null;
        }
        else
        {
            if (Next is not null) Next.Prev = Prev;
            if (Prev is not null) Prev.Next = Next;
        }
    }
}
