using System.Buffers.Binary;
using System.Text;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>The channels and keys of an animation lie on retail's heap, go with its last release, and a load makes the same few objects whatever
/// the length of the movement. The tests run alone, so the heap's counts are theirs.</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbAnimationBytesTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbW3DAssetManager _assets = new();

    public EnbAnimationBytesTests()
    {
        // The free blocks are full of 0xEE: nothing is 0 that nobody made 0.
        byte** dirty = stackalloc byte*[128];
        for (int i = 0; i < 128; i++)
        {
            uint bytes = (uint)(i % 32) * 16 + 11;
            dirty[i] = (byte*)EnbRetailHeap.AllocateMemory(bytes);
            new Span<byte>(dirty[i], (int)bytes).Fill(0xEE);
        }
        for (int i = 0; i < 128; i++) EnbRetailHeap.FreeMemory(dirty[i]);
        EnbW3DAssetManager.Instance = _assets;
        _assets.Load3DAssetsFromFile(new ByteFile(EnbHTreeLoadTests.TreeChunk(0x30000, "TREE",
            EnbHTreeLoadTests.Pivot("ROOT", -1, 0, 0, 0, 0, 0, 0, 1),
            EnbHTreeLoadTests.Pivot("ARM", 0, 0, 0, 0, 0, 0, 0, 1))));
    }

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    private static (uint Used, uint Blocks) Held()
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        return (heap->UsedTotal, heap->GetUsedBlocks());
    }

    private static byte[] Bytes(params int[] shorts)
    {
        var bytes = new byte[shorts.Length * 2];
        for (int i = 0; i < shorts.Length; i++) BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i * 2), (ushort)shorts[i]);
        return bytes;
    }

    private static byte[] Header(int flavor) => [.. EnbHAnimLoadTests.AnimHeader(0x30000, "WALK", "TREE", 10, 0)[..0x28], .. Bytes(30, flavor)];

    // 0x202: first, last, length, type, pivot, a word that nothing reads, the numbers.
    private static byte[] Motion(int frames, int length, int type, int pivot, int missing = 0)
        => ByteFile.Chunk(0x202, [.. Bytes(0, frames - 1, length, type, pivot, 0), .. new byte[(frames * length - missing) * 4]]);

    // 0x203: first, last, type, pivot, the default, the bits.
    private static byte[] Seen(int frames, int pivot, int type = 0) => ByteFile.Chunk(0x203, [.. Bytes(0, frames - 1, type, pivot), 1, .. new byte[(frames + 7) / 8]]);

    private static byte[] Raw(params byte[][] channels) => ByteFile.Container(0x200, [.. ByteFile.Chunk(0x201, Header(0)), .. channels.SelectMany(c => c)]);

    // 0x282 time coded: the count, pivot, length and type, then a time code and its numbers each time.
    private static byte[] Coded(int count, int length, int type, int pivot, int step = 1)
    {
        var words = new byte[count * (length + 1) * 4];
        for (int i = 0; i < count; i++) BinaryPrimitives.WriteInt32LittleEndian(words.AsSpan(i * (length + 1) * 4), i == 0 ? 0 : 1 + i * step + count);
        return ByteFile.Chunk(0x282, [.. BitConverter.GetBytes(count), .. Bytes(pivot), (byte)length, (byte)type, .. words]);
    }

    // 0x282 adaptive: the count, pivot, length and type, the scale, the first numbers and nine bytes for each sixteen frames, filled up to whole words.
    private static byte[] Delta(int frames, int length, int type, int pivot)
        => ByteFile.Chunk(0x282, [.. BitConverter.GetBytes(frames), .. Bytes(pivot), (byte)length, (byte)type, .. BitConverter.GetBytes(1f), .. new byte[length * 4 + ((frames + 14) / 16 * length * 9 + 3 & ~3)]]);

    // 0x283: the count, pivot, type and default, the time codes.
    private static byte[] Codes(int count, int pivot, int type = 0) => ByteFile.Chunk(0x283, [.. BitConverter.GetBytes(count), .. Bytes(pivot), (byte)type, 1, .. new byte[count * 4]]);

    private static byte[] Compressed(int flavor, params byte[][] channels) => ByteFile.Container(0x280, [.. ByteFile.Chunk(0x281, Header(flavor)), .. channels.SelectMany(c => c)]);

    private static byte[] Morph(int keys, int channel)
    {
        var header = new byte[0x30];
        EnbHAnimLoadTests.AnimHeader(0x30000, "FACE", "TREE", 12, 30).CopyTo(header, 0);
        header[0x2C] = 1;
        return ByteFile.Container(0x2C0, [.. ByteFile.Chunk(0x2C1, header),
            .. ByteFile.Container(0x2C2, [.. ByteFile.Chunk(0x2C3, [.. Encoding.ASCII.GetBytes("TREE.WALK"), 0]), .. ByteFile.Chunk(0x2C4, new byte[keys * 8])]),
            .. ByteFile.Chunk(0x2C5, [(byte)channel, 0, 0, 0, 0, 0, 0, 0])]);
    }

    // The bytes this load makes on the GC heap, the file already there and the way warm.
    private long Cost(byte[] file)
    {
        long least = long.MaxValue;
        for (int i = 0; i < 5; i++)
        {
            var from = new ByteFile(file);
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            _assets.Load3DAssetsFromFile(from);
            bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
            Assert.NotNull(_assets.HAnims.Animations.Find("TREE.WALK"));
            _assets.HAnims.FreeAll();
            least = Math.Min(least, bytes);
        }
        return least;
    }

    [Fact]
    public void A_load_makes_the_same_objects_whatever_the_length_of_the_movement()
    {
        var before = Held();
        long raw = Cost(Raw(Motion(2, 4, 6, 1), Motion(2, 1, 0, 1), Seen(2, 1)));
        Assert.Equal(raw, Cost(Raw(Motion(2000, 4, 6, 1), Motion(2000, 1, 0, 1), Motion(2000, 1, 1, 1), Motion(2000, 1, 2, 0), Seen(2000, 1), Seen(2000, 0))));
        long coded = Cost(Compressed(0, Coded(2, 4, 6, 1), Codes(2, 1)));
        Assert.Equal(coded, Cost(Compressed(0, Coded(2000, 4, 6, 1), Coded(2000, 1, 0, 1), Coded(2000, 1, 2, 0), Codes(2000, 1))));
        long delta = Cost(Compressed(1, Delta(2, 4, 6, 1)));
        Assert.Equal(delta, Cost(Compressed(1, Delta(2000, 4, 6, 1), Delta(2000, 1, 0, 1), Delta(2000, 1, 1, 0))));
        // The animation, its reader and its two names.
        Assert.True(Math.Max(raw, Math.Max(coded, delta)) <= 700, $"{raw}, {coded}, {delta}");
        Assert.Equal(before, Held());
    }

    [Fact]
    public void The_last_release_leaves_nothing_on_the_heap()
    {
        var before = Held();
        foreach (var file in (byte[][])[
            Raw(Motion(20, 4, 6, 1), Motion(20, 1, 0, 0), Motion(20, 1, 1, 0), Motion(20, 1, 2, 0), Motion(20, 1, 3, 0), Motion(20, 1, 4, 0), Motion(20, 1, 5, 0), Seen(20, 0)),
            Compressed(0, Coded(20, 4, 6, 1), Coded(20, 1, 0, 0), Coded(20, 1, 1, 0), Coded(20, 1, 2, 0), Codes(20, 0)),
            Compressed(1, Delta(20, 4, 6, 1), Delta(20, 1, 0, 0), Delta(20, 1, 1, 0), Delta(20, 1, 2, 0), Codes(20, 0))])
        {
            _assets.Load3DAssetsFromFile(new ByteFile(file));
            var anim = (EnbHAnimClass)_assets.HAnims.Animations.Find("TREE.WALK")!;
            Assert.True(anim.IsNodeMotionPresent(0) && anim.IsNodeMotionPresent(1));
            Assert.NotEqual(before, Held());
            anim.AddRef();
            _assets.HAnims.FreeAll();
            Assert.True(anim.IsNodeMotionPresent(1)); // somebody has it still
            anim.ReleaseRef();
            Assert.Equal(before, Held());
            // Whoever asks it after that gets no memory of another.
            Assert.Throws<ArgumentOutOfRangeException>(() => anim.GetTransform(1, 1f));
        }
    }

    [Fact]
    public void Each_type_has_its_place_and_there_is_nothing_behind_the_last_pivot()
    {
        _assets.Load3DAssetsFromFile(new ByteFile(Raw([.. Enumerable.Range(0, 7).Select(type => Motion(2, type == 6 ? 4 : 1, type, 1))])));
        var raw = (EnbHRawAnimClass)_assets.HAnims.Animations.Find("TREE.WALK")!;
        ref var set = ref raw.PivotChannels[1];
        Assert.Equal((0, 1, 2, 3, 4, 5, 6), (set.X->Type, set.Y->Type, set.Z->Type, set.XR->Type, set.YR->Type, set.ZR->Type, set.Q->Type));
        Assert.Throws<ArgumentOutOfRangeException>(() => raw.GetTransform(2, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => raw.GetVisibility(-1, 0f));
        _assets.HAnims.FreeAll();
        _assets.Load3DAssetsFromFile(new ByteFile(Compressed(0, Coded(2, 1, 0, 1), Coded(2, 1, 1, 1), Coded(2, 1, 2, 1), Coded(2, 4, 6, 1))));
        var coded = (EnbHCompressedAnimClass)_assets.HAnims.Animations.Find("TREE.WALK")!;
        ref var other = ref coded.PivotChannels[1];
        Assert.Equal((0, 1, 2, 6), (other.X->Type, other.Y->Type, other.Z->Type, other.Q->Type));
        Assert.Throws<ArgumentOutOfRangeException>(() => coded.GetTransform(2, 0f));
        _assets.HAnims.FreeAll();
    }

    [Fact]
    public void A_morph_leaves_nothing_on_the_heap()
    {
        var before = Held();
        _assets.Load3DAssetsFromFile(new ByteFile(Raw(Motion(20, 1, 0, 1))));
        _assets.Load3DAssetsFromFile(new ByteFile(Morph(100, 0)));
        var morph = Assert.IsType<EnbHMorphAnimClass>(_assets.HAnims.Animations.Find("TREE.FACE"));
        Assert.Equal((100, 0u), (morph.Keys![0].Count, morph.PivotChannel[1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => morph.GetTransform(2, 1f));
        morph.CreateFromPoses(1, null);
        _assets.HAnims.FreeAll();
        var keys = new EnbMorphKeyVectorClass();
        for (uint i = 0; i < 9; i++) keys.Append(i, i);
        keys.Resize(0);
        Assert.Equal(before, Held());
        // The pose has a second pivot, the morph has not.
        _assets.Load3DAssetsFromFile(new ByteFile(Raw(Motion(20, 1, 0, 1))));
        var pose = _assets.GetHAnim("TREE.WALK");
        var one = new EnbHMorphAnimClass();
        one.CreateFromPoses(1, [pose]);
        one.AddKey(0, 0, 0);
        one.GetTranslation(1, 0f);
        one.MakePivotChannel(1);
        Assert.Throws<ArgumentOutOfRangeException>(() => one.GetTranslation(1, 0f));
        one.ReleaseRef();
        _assets.HAnims.FreeAll();
        Assert.Equal(before, Held());
        // One that names a channel that is not there is refused.
        _assets.Load3DAssetsFromFile(new ByteFile(Raw(Motion(20, 1, 0, 1))));
        _assets.Load3DAssetsFromFile(new ByteFile(Morph(100, 1)));
        Assert.Null(_assets.HAnims.Animations.Find("TREE.FACE"));
        Assert.Equal(1, ((EnbHAnimClass)_assets.HAnims.Animations.Find("TREE.WALK")!).RefCount);
        _assets.HAnims.FreeAll();
        Assert.Equal(before, Held());
    }

    public static TheoryData<string, bool> Odd => new()
    {
        { "raw: a pivot that is not there", true }, { "raw: a type that has no place", true }, { "raw: two for one place", true }, { "raw: two visibilities", true },
        { "raw: a visibility of another type", true }, { "raw: a turn of three numbers", false }, { "raw: numbers are missing", false }, { "raw: bits are missing", false },
        { "coded: a pivot that is not there", true }, { "coded: a type that has no place", true }, { "coded: two for one place", true }, { "coded: two visibilities", true },
        { "coded: a turn of three numbers", false }, { "coded: times that go back", false }, { "coded: the count is too high", false }, { "coded: time codes are missing", false },
        { "delta: two for one place", true }, { "delta: steps are missing", false }, { "delta: cut off", false },
    };

    [Theory, MemberData(nameof(Odd))]
    public void Odd_data_leaves_nothing_on_the_heap(string what, bool loads)
    {
        byte[] cut(byte[] chunk, int bytes) { var c = chunk[..^bytes]; BinaryPrimitives.WriteInt32LittleEndian(c.AsSpan(4), c.Length - 8); return c; }
        var before = Held();
        var file = what switch
        {
            "raw: a pivot that is not there" => Raw(Motion(20, 1, 0, 2), Seen(20, 2)),
            "raw: a type that has no place" => Raw(Motion(20, 1, 7, 0)),
            "raw: two for one place" => Raw(Motion(20, 1, 5, 1), Motion(30, 1, 5, 1)),
            "raw: two visibilities" => Raw(Seen(20, 1), Seen(200, 1)),
            "raw: a visibility of another type" => Raw(Seen(20, 1, 1)),
            "raw: a turn of three numbers" => Raw(Motion(20, 1, 0, 0), Motion(20, 3, 6, 1)),
            "raw: numbers are missing" => Raw(Motion(20, 1, 0, 0), Motion(20, 1, 1, 1, 3)),
            "raw: bits are missing" => Raw(Motion(20, 1, 0, 0), cut(Seen(200, 0), 4)),
            "coded: a pivot that is not there" => Compressed(0, Coded(20, 1, 0, 2), Codes(20, 2)),
            "coded: a type that has no place" => Compressed(0, Coded(20, 1, 3, 0), Codes(20, 0, 1)),
            "coded: two for one place" => Compressed(0, Coded(20, 4, 6, 1), Coded(30, 4, 6, 1)),
            "coded: two visibilities" => Compressed(0, Codes(20, 1), Codes(30, 1)),
            "coded: a turn of three numbers" => Compressed(0, Coded(20, 1, 0, 0), Coded(20, 3, 6, 1)),
            "coded: times that go back" => Compressed(0, Coded(20, 1, 0, 0), Coded(20, 1, 1, 0, -1)),
            "coded: the count is too high" => Compressed(0, Coded(20, 1, 0, 0), cut(Coded(20, 1, 1, 0), 8)),
            "coded: time codes are missing" => Compressed(0, Coded(20, 1, 0, 0), cut(Codes(20, 0), 4)),
            "delta: two for one place" => Compressed(1, Delta(20, 1, 0, 0), Delta(40, 1, 0, 0)),
            "delta: steps are missing" => Compressed(1, Delta(20, 1, 0, 0), cut(Delta(40, 1, 1, 0), 12)),
            "delta: cut off" => Compressed(1, Delta(20, 1, 0, 0), ByteFile.Chunk(0x282, new byte[9])),
            _ => throw new ArgumentException(what),
        };
        _assets.Load3DAssetsFromFile(new ByteFile(file));
        Assert.Equal(loads, _assets.HAnims.Animations.Find("TREE.WALK") is not null);
        _assets.HAnims.FreeAll();
        Assert.Equal(before, Held());
    }

    /// <summary>A channel of a length that is no whole number of words is read to its last byte.</summary>
    [Fact]
    public void The_bytes_behind_the_last_whole_word_have_room()
    {
        var before = Held();
        byte[] chunk = [.. Coded(20, 1, 0, 1), 1, 2, 3];
        BinaryPrimitives.WriteInt32LittleEndian(chunk.AsSpan(4), chunk.Length - 8);
        _assets.Load3DAssetsFromFile(new ByteFile(Compressed(0, chunk)));
        var anim = (EnbHCompressedAnimClass)_assets.HAnims.Animations.Find("TREE.WALK")!;
        Assert.Equal(40, anim.PivotChannels[1].X->TimeCoded.DataLength);
        Assert.Equal(1 | 2 << 8 | 3 << 16, (int)(anim.PivotChannels[1].X->TimeCoded.Data[40] & 0xFFFFFF));
        _assets.HAnims.FreeAll();
        Assert.Equal(before, Held());
    }

    [Fact]
    public void A_step_over_many_frames_makes_nothing()
    {
        _assets.Load3DAssetsFromFile(new ByteFile(Compressed(1, Delta(200, 4, 6, 1), Delta(200, 1, 0, 1))));
        var anim = (EnbHAnimClass)_assets.HAnims.Animations.Find("TREE.WALK")!;
        anim.GetTransform(1, 0f);
        long bytes = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 300; i++) anim.GetTransform(1, i * 7 % 200);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - bytes);
        _assets.HAnims.FreeAll();
    }

    /// <summary>The header of a mesh is taken apart where it lies, its two names too: nothing is made.</summary>
    [Fact]
    public void The_header_of_a_mesh_makes_nothing()
    {
        var bytes = new byte[0x74];
        for (int i = 0; i < 0x1D; i++) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * 4), i);
        "MESH\0"u8.CopyTo(bytes.AsSpan(8));
        "0123456789ABCDEF"u8.CopyTo(bytes.AsSpan(24));
        var context = new EnbMeshLoadContext();
        context.ReadHeader(bytes);
        long made = GC.GetAllocatedBytesForCurrentThread();
        context.ReadHeader(bytes);
        made = GC.GetAllocatedBytesForCurrentThread() - made;
        Assert.Equal((0u, 1u, "MESH", "0123456789ABCDEF", 10, 11), (context.Version, context.Attributes, context.MeshName, context.ContainerName, context.PolygonCount, context.VertexCount));
        Assert.Equal((12, 18u, 0x1C), (context.MaterialCount, context.FaceChannels, BitConverter.SingleToInt32Bits(context.SphereRadius)));
        Assert.Equal(0, made);
        context.Destroy();
    }

    [Fact]
    public void A_reader_gives_its_arrays_back()
    {
        var reader = new EnbChunkLoadClass(new ByteFile(Seen(20, 1)));
        Assert.True(reader.OpenChunk());
        Assert.Equal((0x203u, 257, 257, 257), (reader.ChunkIds[1], reader.PositionInChunk.Length, reader.ChunkIds.Length, reader.ChunkLengths.Length));
        reader.Dispose();
        Assert.True(reader.ChunkIds.IsEmpty);
        reader.Dispose();
    }
}
