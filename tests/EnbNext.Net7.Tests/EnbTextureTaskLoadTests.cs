using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Assets;
using EnbNext.Rendering;

namespace EnbNext.Net7.Tests;

public sealed class EnbTextureTaskLoadTests
{

    [Theory]
    [InlineData(1,255)]
    [InlineData(2,17)]
    [InlineData(3,255)]
    public void ColorSurfacePublicationRetainsMipPixelsWithoutPaddingOrMutableAliases(uint format,byte alpha)
    {
        int stride=format==1?3:4;
        var top=Enumerable.Repeat((byte)0xa5,24).ToArray();
        var tail=Enumerable.Repeat((byte)0x7b,8).ToArray();
        for(int y=0;y<2;y++)for(int x=0;x<2;x++)
        {
            int p=y*12+x*stride;top[p]=30;top[p+1]=20;top[p+2]=10;
            if(stride==4)top[p+3]=17;
        }
        tail[0]=60;tail[1]=50;tail[2]=40;if(stride==4)tail[3]=17;
        var image=EnbTextureImage.CreateCurrentRetailColorSurface(format,[(2,2,top,12),(1,1,tail,8)]);
        Array.Fill(top,(byte)0);Array.Fill(tail,(byte)0);
        Assert.Equal(format,image.CurrentRetailSurfaceFormat);
        Assert.Equal(2,image.MipLevels.Count);
        Assert.All(image.MipLevels[0].Pixels.ToArray(),pixel=>Assert.Equal(new EnbColor32(10,20,30,alpha),pixel));
        Assert.Equal(new EnbColor32(40,50,60,alpha),image.MipLevels[1].GetPixel(0,0));
    }

    private static byte[] Dds(int payload)
    {
        var file=new byte[128+payload];
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(4),124);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(12),4);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(16),4);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(28),3);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(84),0x32545844); //DXT2 generic noWrite.
        return file;
    }

    private static byte[] Tga()
    {
        var file=new byte[66];file[2]=2;file[12]=4;file[14]=4;file[16]=24;file[17]=32;
        for(int pixel=0;pixel<16;pixel++)file[18+pixel*3+2]=255;
        return file;
    }
}
