namespace EnbNext.Assets;

/// <summary>009D3520's RLE byte consumer. Incoming pixel storage is explicit;
/// short reads retain every byte the file read and decoder did not overwrite.</summary>
public static class EnbCurrentRetailTgaPixelReadRuntime
{

    public static int DecodeRle(ReadOnlySpan<byte> input,int pixelBytes,int pixelCount,Span<byte> pixels,out int consumed)
    {
        if(pixelBytes is <1 or >4 || pixelCount<0 || pixels.Length<checked(pixelBytes*pixelCount))
            throw new ArgumentException("Invalid bounded TGA RLE storage.");
        consumed=0;
        int remaining=pixelCount,offset=0;
        while(remaining!=0)
        {
            if(consumed==input.Length)return -2; //009D363F.
            byte packet=input[consumed++];int count=(packet&127)+1;
            if(count>remaining)throw new InvalidDataException("TGA RLE packet exceeds its pixel allocation.");
            bool repeat=(packet&128)!=0;
            int requested=repeat?pixelBytes:count*pixelBytes;
            int read=Math.Min(requested,input.Length-consumed);
            input.Slice(consumed,read).CopyTo(pixels[offset..]);consumed+=read;
            //009D3626 does not replicate a partially read run pixel.
            if(read!=requested)return -2;
            if(repeat)
                for(int index=1;index<count;index++)pixels.Slice(offset,pixelBytes).CopyTo(pixels.Slice(offset+index*pixelBytes,pixelBytes));
            offset+=count*pixelBytes;remaining-=count;
        }
        return 0;
    }
}
