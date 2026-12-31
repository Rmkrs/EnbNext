using System.Buffers.Binary;
using System.Runtime.InteropServices;
using EnbNext.Assets;
using EnbNext.Rendering;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Net7.Tests;

[Collection(LoadSensitiveCollection.Name)]
public sealed class LazyDdsStorageTests
{

    [Fact]
    public void ConcurrentCpuReadersPublishOneImmutablePixelArray()
    {
        Assert.True(EnbRetailTextureDecoder.TryDecode(RedDds(64),"fixture.dds",out var image));
        var views=new ReadOnlyMemory<EnbColor32>[8];
        Parallel.For(0,views.Length,i=>views[i]=image.Pixels);
        // One kept decode: every reader sees the same pixels, which are not on the managed heap.
        Assert.False(MemoryMarshal.TryGetArray(views[0],out _));
        foreach(var view in views)
            Assert.True(System.Runtime.CompilerServices.Unsafe.AreSame(ref MemoryMarshal.GetReference(views[0].Span),ref MemoryMarshal.GetReference(view.Span)));
        foreach(var pixel in views[0].Span)Assert.Equal(new EnbColor32(255,0,0,255),pixel);
    }

    private static byte[] RedDds(int size)
    {
        var file=new byte[128+size*size/2];
        void Set(int offset,uint value)=>BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(offset),value);
        Set(0,0x20534444);Set(4,124);Set(8,0x81007);Set(12,(uint)size);Set(16,(uint)size);
        Set(20,(uint)(file.Length-128));Set(28,1);Set(76,32);Set(80,4);Set(84,0x31545844);Set(108,0x1000);
        for(int i=128;i<file.Length;i+=8)BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(i),0xf800);
        return file;
    }
}
