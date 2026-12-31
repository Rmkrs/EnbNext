using System.Buffers.Binary;
using System.Text;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed unsafe class EnbHAnimLoadTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbW3DAssetManager _assets = new();

    public EnbHAnimLoadTests()
    {
        EnbW3DAssetManager.Instance = _assets;
        _assets.Load3DAssetsFromFile(new ByteFile(EnbHTreeLoadTests.TreeChunk(0x30000, "TREE",
            EnbHTreeLoadTests.Pivot("ROOT", -1, 0, 0, 0, 0, 0, 0, 1),
            EnbHTreeLoadTests.Pivot("ARM", 0, 0, 0, 0, 0, 0, 0, 1))));
    }

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    internal static byte[] AnimHeader(uint version, string name, string tree, int frames, uint rate)
    {
        var bytes = new byte[0x2C];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, version);
        Encoding.ASCII.GetBytes(name).CopyTo(bytes, 4);
        Encoding.ASCII.GetBytes(tree).CopyTo(bytes, 0x14);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x24), frames);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0x28), rate);
        return bytes;
    }

    private static byte[] MotionChannel(int first, int last, int length, int type, int pivot, params float[] data)
    {
        var bytes = new byte[0xC + data.Length * 4];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, (ushort)first);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), (ushort)last);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4), (ushort)length);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(6), (ushort)type);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(8), (ushort)pivot);
        for (int i = 0; i < data.Length; i++) BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(0xC + i * 4), data[i]);
        return bytes;
    }

    private static byte[] BitChannel(int first, int last, int type, int pivot, byte value, params byte[] bits)
    {
        var bytes = new byte[9 + bits.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes, (ushort)first);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(2), (ushort)last);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(4), (ushort)type);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(6), (ushort)pivot);
        bytes[8] = value;
        bits.CopyTo(bytes, 9);
        return bytes;
    }

    private static byte[] RawAnim(uint version = 0x30000) => ByteFile.Container(0x200, [
        .. ByteFile.Chunk(0x201, AnimHeader(version, "WALK", "TREE", 10, 30)),
        .. ByteFile.Chunk(0x202, MotionChannel(0, 2, 1, 0, 1, 1f, 2f, 3f)),
        .. ByteFile.Chunk(0x203, BitChannel(0, 9, 0, 1, 1, 0xFF, 0x03))]);

    [Fact]
    public void ARawAnimationLoadsAndIsFoundByName()
    {
        Assert.True(_assets.Load3DAssetsFromFile(new ByteFile(RawAnim())));
        var anim = Assert.IsType<EnbHRawAnimClass>(_assets.HAnims.Animations.Find("tree.walk"));
        Assert.Equal(("TREE.WALK", "TREE", 10, 2, 30f, 1), (anim.Name, anim.HierarchyName, anim.NumFrames, anim.NumPivots, anim.FrameRate, anim.RefCount));
        var x = anim.PivotChannels[1].X;
        Assert.Equal((1, 0, 1, 0, 2), (x->Pivot, x->Type, x->VectorLength, x->FirstFrame, x->LastFrame));
        Assert.Equal([1f, 2f, 3f], new Span<float>(x->Data, 3).ToArray());
        var visible = anim.PivotChannels[1].Visibility;
        Assert.Equal((1, 9), (visible->DefaultValue, visible->LastFrame));
        Assert.Equal([0xFF, 0x03], new Span<byte>(visible->Bits, 2).ToArray());
        Assert.True(anim.PivotChannels[0].X == null);
    }

    [Fact]
    public void ASecondCopyIsReleasedAndTheFirstKept()
    {
        _assets.Load3DAssetsFromFile(new ByteFile(RawAnim()));
        var first = _assets.HAnims.Animations.Find("TREE.WALK");
        _assets.Load3DAssetsFromFile(new ByteFile(RawAnim()));
        Assert.Same(first, _assets.HAnims.Animations.Find("TREE.WALK"));
        Assert.Null(first!.NextInHash);
    }

    [Fact]
    public void AnOldVersionShiftsThePivotsAndAMissingTreeFails()
    {
        _assets.Load3DAssetsFromFile(new ByteFile(RawAnim(0x20000)));
        var anim = (EnbHRawAnimClass)_assets.HAnims.Animations.Find("TREE.WALK")!;
        // Pivot 1 + 1 is outside the two pivots: the channels are not placed.
        Assert.Equal(2, anim.NumPivots);
        for (int i = 0; i < 2; i++) Assert.False(anim.IsNodeMotionPresent(i));
        var lost = ByteFile.Container(0x200, ByteFile.Chunk(0x201, AnimHeader(0x30000, "RUN", "NOTREE", 5, 15)));
        _assets.Load3DAssetsFromFile(new ByteFile(lost));
        Assert.Null(_assets.HAnims.Animations.Find("NOTREE.RUN"));
    }

    private static byte[] CompressedHeader(string name, int frames, ushort rate, ushort flavor)
    {
        var bytes = AnimHeader(0x30000, name, "TREE", frames, 0);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x28), rate);
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(0x2A), flavor);
        return bytes;
    }

    private static byte[] Words(params uint[] words)
    {
        var bytes = new byte[words.Length * 4];
        for (int i = 0; i < words.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), words[i]);
        return bytes;
    }

    [Fact]
    public void ACompressedTimeCodedAnimationLoadsAndIsFoundByName()
    {
        // Time-coded channel: 2 time codes (0 and 12), pivot 1, vector length 4, type 6 (Q): packets of a code and four words, the first word in
        // the header.
        uint[] packets = [0, 10, 11, 12, 13, 12, 14, 15, 16, 17];
        byte[] channel = [.. Words(2), 1, 0, 4, 6, .. Words(packets)];
        // Bit channel: 3 time codes, pivot 1, type 0, default 1, then 2 more words.
        byte[] bits = [.. Words(3), 1, 0, 0, 1, .. Words(5, 6, 7)];
        var file = ByteFile.Container(0x280, [.. ByteFile.Chunk(0x281, CompressedHeader("RUN", 20, 15, 0)),
            .. ByteFile.Chunk(0x282, channel), .. ByteFile.Chunk(0x283, bits)]);
        Assert.True(_assets.Load3DAssetsFromFile(new ByteFile(file)));
        var anim = Assert.IsType<EnbHCompressedAnimClass>(_assets.HAnims.Animations.Find("TREE.RUN"));
        Assert.Equal((20, 2, 0, 15f), (anim.NumFrames, anim.NumPivots, anim.Flavor, anim.FrameRate));
        ref var q = ref anim.PivotChannels[1].Q->TimeCoded;
        Assert.Equal((1, 6, 4, 2, 5, 5), (q.Pivot, q.Type, q.VectorLength, q.NumTimeCodes, q.PacketSize, q.LastPacket));
        Assert.Equal(packets, new Span<uint>(q.Data, q.DataLength).ToArray());
        var visible = anim.PivotChannels[1].Visibility;
        Assert.Equal((3, 1), (visible->NumTimeCodes, visible->DefaultValue));
        Assert.Equal([5u, 6u, 7u], new Span<uint>(visible->Bits, 3).ToArray());
    }

    [Fact]
    public void AnAdaptiveDeltaChannelLoadsAndFillsTheFilterTable()
    {
        // 4 frames of one number: the first in 4 bytes, the steps to the others in 9.
        byte[] channel = [.. Words(4), 0, 0, 1, 1, .. BitConverter.GetBytes(0.5f), .. Words(1, 2, 3, 4)];
        var file = ByteFile.Container(0x280, [.. ByteFile.Chunk(0x281, CompressedHeader("FLY", 4, 30, 1)),
            .. ByteFile.Chunk(0x282, channel)]);
        _assets.Load3DAssetsFromFile(new ByteFile(file));
        var anim = (EnbHCompressedAnimClass)_assets.HAnims.Animations.Find("TREE.FLY")!;
        Assert.Equal(1, anim.PivotChannels[0].Y->Flavor);
        ref var y = ref anim.PivotChannels[0].Y->Adaptive;
        Assert.Equal((0, 1, 1, 4, 0.5f, 0x7FFFFFFF), (y.Pivot, y.Type, y.VectorLength, y.NumFrames, y.Scale, y.LastFrame));
        Assert.Equal([1u, 2u, 3u, 4u], new Span<uint>(y.Data, y.DataLength).ToArray());
        Assert.Equal(240, EnbAdaptiveDeltaMotionChannelClass.FilterTable.Length);
        Assert.Equal(1f, EnbAdaptiveDeltaMotionChannelClass.FilterTable[0]);
        Assert.Equal(1f - MathF.Sin(MathF.PI / 4), EnbAdaptiveDeltaMotionChannelClass.FilterTable[120], 6);
    }

    private static byte[] MorphHeader(string name, string tree, int frames, uint rate, int channels)
    {
        var bytes = new byte[0x30];
        AnimHeader(0x30000, name, tree, frames, rate).CopyTo(bytes, 0);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0x2C), channels);
        return bytes;
    }

    private static byte[] MorphAnim(string pose, int keys, params byte[] pivotBytes)
    {
        var entries = new byte[keys * 8];
        for (int i = 0; i < keys * 2; i++) BinaryPrimitives.WriteUInt32LittleEndian(entries.AsSpan(i * 4), (uint)i + 1);
        return ByteFile.Container(0x2C0, [
            .. ByteFile.Chunk(0x2C1, MorphHeader("FACE", "TREE", 12, 0x41F00000, 10)),
            .. Enumerable.Repeat(ByteFile.Container(0x2C2, [.. ByteFile.Chunk(0x2C3, [.. Encoding.ASCII.GetBytes(pose), 0]), .. ByteFile.Chunk(0x2C4, entries)]), 10).SelectMany(b => b),
            .. ByteFile.Chunk(0x2C5, pivotBytes)]);
    }

    [Fact]
    public void AMorphAnimationLoadsItsPoseKeysAndPivotDwords()
    {
        _assets.Load3DAssetsFromFile(new ByteFile(RawAnim()));
        var walk = (EnbHRawAnimClass)_assets.HAnims.Animations.Find("TREE.WALK")!;
        Assert.True(_assets.Load3DAssetsFromFile(new ByteFile(MorphAnim("TREE.WALK", 5, 7, 0, 0, 0, 9))));
        var morph = Assert.IsType<EnbHMorphAnimClass>(_assets.HAnims.Animations.Find("tree.face"));
        Assert.Equal(("TREE.FACE", "FACE", "TREE", 12, 0x41F00000u, 10, 2, 1),
            (morph.Name, morph.AnimName, morph.HierarchyName, morph.FrameCount, morph.FrameRateBits, morph.ChannelCount, morph.PivotCount, morph.RefCount));
        Assert.All(morph.PoseAnims!, pose => Assert.Same(walk, pose));
        Assert.Equal(11, walk.RefCount);
        var keys = morph.Keys![0];
        // Five appends from an empty vector: capacity 4 (0 + 4), then 8 (4 + 4 over 4 + 1).
        Assert.Equal((5, 8, 0), (keys.Count, keys.Capacity, keys.Field10));
        Assert.Equal((9u, 10u), (keys.Data[4].First, keys.Data[4].Second));
        // Five bytes: the first dword and the low byte of the second.
        Assert.Equal([7u, 9u], new Span<uint>(morph.PivotChannel, 2).ToArray());
    }

    [Fact]
    public void AMorphAnimationOfAMissingTreeIsNotKept()
    {
        var file = ByteFile.Container(0x2C0, ByteFile.Chunk(0x2C1, MorphHeader("FACE", "NOTREE", 1, 0, 0)));
        Assert.True(_assets.Load3DAssetsFromFile(new ByteFile(file)));
        Assert.Null(_assets.HAnims.Animations.Find("NOTREE.FACE"));
    }

    [Fact]
    public void TheKeyVectorGrowsByAQuarterAndResetFreesFromFourEntries()
    {
        var keys = new EnbMorphKeyVectorClass();
        for (uint i = 0; i < 9; i++) keys.Append(i, i);
        // 0 -> 4 -> 8 -> 12 (8 + 2 is below 8 + 4).
        Assert.Equal((9, 12), (keys.Count, keys.Capacity));
        keys.Resize(3);
        Assert.Equal((3, 3), (keys.Count, keys.Capacity));
        keys.Reset(true);
        Assert.Equal((0, 3), (keys.Count, keys.Capacity));
        keys.Resize(4);
        keys.Reset(true);
        Assert.Equal((0, 0), (keys.Count, keys.Capacity));
        Assert.True(keys.Data == null);
    }

    [Fact]
    public void GetHAnimLoadsTheFileAfterTheDotAndRemembersMisses()
    {
        var factory = new TestFileFactory();
        factory.Files["WALK.w3d"] = new ByteFile(RawAnim());
        _assets.FileFactory = factory;
        _assets.Statistics.CountRequests = true;
        Assert.Null(_assets.GetHAnim("TREE.WALK"));
        Assert.Empty(factory.Asked);
        _assets.AutoLoad = true;
        var walk = _assets.GetHAnim("tree.walk");
        Assert.NotNull(walk);
        Assert.Equal(["walk.w3d"], factory.Asked);
        Assert.Equal(2, walk!.RefCount);
        Assert.Same(walk, _assets.GetHAnim("TREE.WALK"));
        Assert.Equal(3, walk.RefCount);

        Assert.Null(_assets.GetHAnim("TREE.GONE"));
        Assert.Equal(["walk.w3d", "GONE.w3d", "..\\GONE.w3d"], factory.Asked);
        Assert.True(_assets.HAnims.IsMissing("tree.gone"));
        Assert.Null(_assets.GetHAnim("TREE.GONE"));
        Assert.Equal(3, factory.Asked.Count);
        Assert.Equal(1, EnbHashTemplateTests.Names(in _assets.Statistics.AnimationMissingNames)["tree.gone"]);
        Assert.Equal(1, EnbHashTemplateTests.Names(in _assets.Statistics.AnimationRequestedNames)["tree.gone"]);

        Assert.Null(_assets.GetHAnim("NODOT"));
        Assert.Equal(3, factory.Asked.Count);
        Assert.False(_assets.HAnims.IsMissing("NODOT"));
        Assert.Equal(1, EnbHashTemplateTests.Names(in _assets.Statistics.AnimationRequestedNames)["nodot"]);
        Assert.False(EnbHashTemplateTests.Names(in _assets.Statistics.AnimationMissingNames).ContainsKey("nodot"));
    }
}
