using System.Buffers.Binary;
using System.Runtime.InteropServices;
using EnbNext.Assets;
using EnbNext.Rendering;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Net7.Tests;

public sealed class EnbPackedUploadStorageTests
{

    // A packed mip keeps only its words; CPU consumers get the authored words expanded on demand, the same pixels
    // through every read.
    [Theory]
    [InlineData(4u)]
    [InlineData(6u)]
    [InlineData(7u)]
    public void PackedMipsExpandTheirAuthoredWordsOnDemand(uint format)
    {
        ushort[] words=[0x0000,0x8001,0x7FFF,0xF00F,0x1234,0xFFFF,0x8000,0x4321];
        var bytes=new byte[words.Length*2];
        for(int i=0;i<words.Length;i++)BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(i*2),words[i]);
        var mip=EnbTextureImage.CreateCurrentRetailPackedSurface(format,[(4,2,(ReadOnlyMemory<byte>)bytes,8)]).MipLevels[0];
        var copied=new EnbColor32[words.Length];
        mip.CopyPixelsTo(copied);
        var once=mip.PixelsWithoutKeeping().ToArray();
        for(int i=0;i<words.Length;i++)
        {
            uint word=words[i];
            uint color=format switch
            {
                4 => 0xff000000 | ((word>>8)&0xf8)<<16 | ((word>>3)&0xfc)<<8 | ((word<<3)&0xff),
                6 => ((word&0x8000)!=0?0xff000000u:0) | ((word>>7)&0xf8)<<16 | ((word>>2)&0xf8)<<8 | ((word<<3)&0xff),
                _ => ((word>>8)&0xf0)<<24 | ((word>>4)&0xf0)<<16 | (word&0xf0)<<8 | ((word<<4)&0xff),
            };
            var expected=new EnbColor32((byte)(color>>16),(byte)(color>>8),(byte)color,(byte)(color>>24));
            Assert.Equal(expected,copied[i]);
            Assert.Equal(expected,once[i]);
            Assert.Equal(expected,mip.GetPixel(i%4,i/4));
        }
        Assert.True(mip.Pixels.Span.SequenceEqual(copied));
    }
}
