using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using EnbNext.Assets;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>What stands in client.exe or in a chunk of a model and is read once: only its own bytes, and nothing of it stays on the GC heap.</summary>
[Collection("RetailRenderStatics")]
public sealed unsafe class EnbClientImageTests
{
    private static readonly string Client = EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath;

    private static uint Blocks => EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();

    // One section at 0x1000 with 0x200 bytes at 0x400 of the file.
    private static string Small(Action<byte[]>? change = null, int length = 0x600)
    {
        byte[] image = new byte[0x600];
        void Word(int at, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(at), value);
        Word(0x3C, 0x80);
        Word(0x80, 0x4550);
        image[0x86] = 1;
        image[0x94] = 0xE0;
        Word(0x98 + 28, 0x400000);
        int entry = 0x98 + 0xE0;
        Word(entry + 12, 0x1000);
        Word(entry + 16, 0x200);
        Word(entry + 20, 0x400);
        for (int i = 0x400; i < 0x600; i++) image[i] = (byte)(i * 7);
        change?.Invoke(image);
        string path = Path.GetTempFileName();
        File.WriteAllBytes(path, image[..length]);
        return path;
    }

    private static string Sha(int from, int length)
    {
        byte[] all = new byte[length];
        for (int i = 0; i < length; i++) all[i] = (byte)((from + i) * 7);
        return Convert.ToHexString(SHA256.HashData(all)).ToLowerInvariant();
    }

    private static byte[] Read(string path, uint va, int length, string sha)
    {
        try { return EnbClientImage.Read(path, va, length, sha, "a table"); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ATableIsFoundByItsSectionUpToItsLastByte()
    {
        Assert.Equal([.. Enumerable.Range(0x410, 0x20).Select(i => (byte)(i * 7))], Read(Small(), 0x401010, 0x20, Sha(0x410, 0x20)));
        Assert.Equal(0x200, Read(Small(), 0x401000, 0x200, Sha(0x400, 0x200)).Length);
    }

    [Fact]
    public void WhatIsNotThereOrNotTheTracedOneIsToldWithTheFile()
    {
        void Told(string path, uint va, int length, string sha, string why)
        {
            string text = Assert.Throws<InvalidDataException>(() => Read(path, va, length, sha)).Message;
            Assert.Contains(path, text);
            Assert.Contains("a table at 0x" + va.ToString("X8"), text);
            Assert.Contains(why, text);
        }
        const string none = "no PE section holds";
        Told(Small(), 0x401010, 0x20, Sha(0x411, 0x20), "sha256");
        Told(Small(), 0x401001, 0x200, Sha(0x401, 0x200), none);                 // one byte past the section
        Told(Small(), 0x400FFF, 0x10, Sha(0x3FF, 0x10), none);                   // before it
        Told(Small(length: 0x5FF), 0x401000, 0x10, Sha(0x400, 0x10), none);      // the file is cut off in the section
        Told(Small(i => i[0x80] = 0), 0x401000, 0x10, Sha(0x400, 0x10), none);   // no PE
        Told(Small(i => i[0x3F] = 0x7F), 0x401000, 0x10, Sha(0x400, 0x10), none);
        Told(Small(length: 0x20), 0x401000, 0x10, Sha(0x400, 0x10), none);
        Told(Small(i => i[0x87] = 0xFF), 0x409000, 0x10, Sha(0x400, 0x10), none); // more sections than the header has
    }

    [Fact]
    public void AFirstReadCostsTheGcHeapNoMoreThanTheTable()
    {
        long At(Action read)
        {
            read();
            long a = GC.GetAllocatedBytesForCurrentThread();
            read();
            return GC.GetAllocatedBytesForCurrentThread() - a;
        }
        // Each reader of client.exe in this project; before, each read 8.6 MB.
        Assert.InRange(At(() => EnbStlHashPrimes.Load(Client)), 1, 4000);
        Assert.InRange(At(() => EnbCrtFloatScan.Load(Client, EnbCrtCType.Installed)), 1, 4000);
        Assert.InRange(At(() => EnbCrtCType.Load(Client)), 1, 4000);
        Assert.InRange(At(() => EnbD3DXDxtTables.Load(Client)), 1, 4000);
        Assert.InRange(At(() => EnbD3DXDitherTables.Load(Client)), 1, 4000);
        Assert.InRange(At(() => EnbD3DXFormatTable.Load(Client)), 1, 20_000);
        Assert.InRange(At(() => EnbD3DXGrammar.Load(Client)), 1, 6000);
        Assert.InRange(At(() => EnbLandClass.LoadNormalTable(Client)), 1, 10_000);
        Assert.InRange(At(() => EnbMissingTexture.Load(Client)), 1, 80_000);     // 7,332 runs and their colours, twice
    }

    [Theory]
    [InlineData("A=1.5", 1.5f)]
    [InlineData("A=-2e2x", -200f)]
    [InlineData("A=2e+", 2f)]
    [InlineData("A=.5", 0.5f)]
    [InlineData("A=+5.", 5f)]
    [InlineData("A=.", 9f)]
    [InlineData("A=", 9f)]
    [InlineData("A", 9f)]
    [InlineData("A=x%", 9f * 0.01f)]
    [InlineData("A=50 %", 50f * 0.01f)]
    [InlineData("A=1\nA=2", 1f)]
    [InlineData("A=\nA=2", 2f)]
    [InlineData("a=1", 9f)]
    [InlineData("#=1\n A\t= 3 \r\n", 3f)]
    [InlineData("[b]\nA=2\n[Args]\nA=3", 3f)]
    [InlineData("B=1\n[Args]\nA=3", 9f)]
    [InlineData(" [b] x", 9f)]
    [InlineData("A=\u00A05", 9f)]
    [InlineData("A=1;2", 1f)]
    [InlineData("A=1\n[b]\nA=2", 1f)]
    [InlineData("[b]\nA=2\n[ARGS]\nA=3", 9f)]
    public void ANumberOfAMapper(string text, float value) => Assert.Equal(value, EnbMapperArgs.FromText(text).GetFloat("A"u8, 9f));

    [Fact]
    public void TheArgumentsAndTheNameOfAMaterialLeaveNothingBehind()
    {
        byte[] info = new byte[0x20];
        info[1] = 0x07;                                                             // stage 1: a grid
        info[2] = 0x04;                                                             // stage 0: a linear offset
        byte[] chunk = ByteFile.Container(0x2B, [.. ByteFile.Chunk(0x2C, "M\0"u8.ToArray()), .. ByteFile.Chunk(0x2D, info),
            .. ByteFile.Chunk(0x2E, "UPerSec=9\0"u8.ToArray()), .. ByteFile.Chunk(0x2E, "UPerSec=1000\0"u8.ToArray()), .. ByteFile.Chunk(0x2F, "FPS=20\nLog2Width=2\0"u8.ToArray())]);
        EnbVertexMaterialClass Load(out long bytes, out int result, byte[] from)
        {
            using var loader = new EnbChunkLoadClass(new ByteFile(from));
            Assert.True(loader.OpenChunk());
            long a = GC.GetAllocatedBytesForCurrentThread();
            var made = new EnbVertexMaterialClass();
            result = made.Load(loader);
            bytes = GC.GetAllocatedBytesForCurrentThread() - a;
            return made;
        }
        Load(out _, out _, chunk).ReleaseRef();
        uint blocks = Blocks;
        var material = Load(out long bytes, out int result, chunk);
        Assert.Equal((0, "M"), (result, material.Name));
        Assert.Equal(-1f, Assert.IsType<EnbLinearOffsetMapperClass>(material.Mappers[0]).UPerMs);
        Assert.Equal((2, 50), (Assert.IsType<EnbGridMapperClass>(material.Mappers[1]).Log2Width, (int)((EnbGridMapperClass)material.Mappers[1]!).Period));
        Assert.InRange(bytes, 1, 700);
        material.ReleaseRef();
        Load(out _, out result, ByteFile.Container(0x2B, [.. ByteFile.Chunk(0x2E, "UPerSec=9\0"u8.ToArray()), .. ByteFile.Chunk(0x2D, new byte[4])])).ReleaseRef();
        Assert.Equal(2, result);
        Assert.Equal(blocks, Blocks);
    }

    /// <summary>A header without a 0 behind its names: both run on to its end, as strlen does on retail's stack.</summary>
    [Fact]
    public void ANameThatRunsOnToTheEndOfItsHeaderIsTaken()
    {
        byte[] header = [.. Enumerable.Range(0, 0x74).Select(i => (byte)('A' + i % 26))];
        BinaryPrimitives.WriteUInt32LittleEndian(header, 0x40002);
        for (int at = 0x28; at < 0x34; at += 4) BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(at), 0x01010101); // too many polygons and vertices: refused before the name
        using (var refused = new EnbChunkLoadClass(new ByteFile(ByteFile.Chunk(0x1F, header)))) Assert.Equal(2, new EnbMeshModelClass().LoadW3D(refused));
        Span<char> name = stackalloc char[0x100];
        int n = EnbMeshModelClass.FullName(header, name);
        string text = Encoding.Latin1.GetString(header);
        Assert.Equal(text[0x18..] + "." + text[8..], name[..n].ToString());
        Assert.Equal(201, n);
        header[0x18] = 0;
        Assert.Equal(text[8..0x18], name[..EnbMeshModelClass.FullName(header, name)].ToString());
    }

    [Fact]
    public void ALoadContextGivesBackItsHandlesWithItsVectors()
    {
        var weak = Filled();
        for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
        Assert.False(weak.IsAlive);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static WeakReference Filled()
    {
        uint blocks = Blocks;
        var context = new EnbMeshLoadContext();
        var materials = Enumerable.Range(0, 25).Select(_ => new EnbVertexMaterialClass()).ToArray();
        long a = GC.GetAllocatedBytesForCurrentThread();
        foreach (var m in materials) { m.AddRef(); context.VertexMaterials.Add(m); }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - a;
        Assert.Equal(materials, context.VertexMaterials.Items());
        try { _ = context.VertexMaterials[25]; Assert.Fail("read on"); } catch (IndexOutOfRangeException) { }
        context.Destroy();
        Assert.All(materials, m => Assert.Equal(1, m.RefCount));
        Assert.Equal((0, 0), (context.VertexMaterials.Count, context.VertexMaterials.VectorMax));
        foreach (var m in materials) m.ReleaseRef();
        Assert.Equal(blocks, Blocks);
        Assert.True(bytes < 6000, $"{bytes} bytes for 25 entries"); // the test project's check of the handles has a list of its own
        return new WeakReference(materials[7]);
    }
}
