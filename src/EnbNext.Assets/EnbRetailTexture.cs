using System.Buffers.Binary;

namespace EnbNext.Assets;

public enum EnbTextureFormat
{
    DdsDxt1,
    DdsDxt5,
    TgaTrueColor,
    TgaRleTrueColor,
    CurrentRetailRuntimeRgb8,
    CurrentRetailRuntimeArgb4444,
    CurrentRetailMissingArgb8,
    DdsDxt3,
    TgaGrayscale,
    CurrentRetailPackedSurface,
    CurrentRetailRuntimeArgb8,
    DdsDxt2,
    DdsDxt4,
}

/// <summary>One decoded authored texture mip in top-left pixel order.</summary>
public sealed class EnbTextureMipLevel
{
    // The kept pixels, packed words and compressed blocks: native when the image's owner decoded it into its store
    // (EnbAssetStorage.Buffer), otherwise arrays. A compressed or packed mip keeps only its blocks or words, which
    // the upload reads as they are, and expands its pixels only when a CPU consumer asks.
    private ReadOnlyMemory<EnbColor32> _kept;
    // The pixels a CPU consumer asked a compressed or packed mip for: native, in a store of their own that is freed
    // once the mip is unreachable.
    private EnbNativeBuffer<EnbColor32>? _decoded;
    private readonly ReadOnlyMemory<byte> _packedPixels;
    private readonly ReadOnlyMemory<byte> _compressedBlocks;
    private readonly bool _compressed;
    private readonly uint _packedFormat;
    private bool Expands => _compressed || _packedFormat != 0;

    internal EnbTextureMipLevel(int width, int height, ReadOnlyMemory<EnbColor32> pixels)
    {
        Width = width;
        Height = height;
        _kept = pixels;
    }

    public int Width { get; private set; }
    public int Height { get; private set; }
    public ReadOnlyMemory<EnbColor32> Pixels => Expands ? GetDecoded().Memory : _kept;

    // A surface's level framed over its storage again for a new picture size (the storage is the surface's own).
    internal void Reframe(int width, int height, ReadOnlyMemory<EnbColor32> pixels)
    {
        Width = width; Height = height; _kept = pixels;
    }
    public ReadOnlyMemory<byte> CompressedBlocks => _compressedBlocks;
    public uint CompressedFourCc { get; }

    internal EnbTextureMipLevel(int width, int height, uint fourCc, ReadOnlyMemory<byte> blocks)
    { Width=width; Height=height; CompressedFourCc=fourCc; _compressedBlocks=blocks; _compressed=true; }

    private EnbNativeBuffer<EnbColor32> GetDecoded()
    {
        if (Volatile.Read(ref _decoded) is {} existing) return existing;
        // Compressed blocks and packed words are the immutable source of truth. CPU consumers
        // materialize their decoded view only when they actually need pixels.
        var decoded=new EnbNativeStore().Allocate<EnbColor32>(checked(Width*Height));
        if(_compressed)EnbDdsTexture.DecodeCompressedMipInto(_compressedBlocks.Span,Width,Height,CompressedFourCc,decoded.Span);
        else ExpandPacked(decoded.Span);
        return Interlocked.CompareExchange(ref _decoded,decoded,null) ?? decoded;
    }

    /// <summary>A packed mip (current-retail format 4, 6 or 7) that keeps only its words in upload order.</summary>
    internal static EnbTextureMipLevel Packed(int width, int height, uint packedFormat, ReadOnlyMemory<byte> packedUploadPixels)
        => new(width,height,packedUploadPixels,packedFormat);

    private EnbTextureMipLevel(int width, int height, ReadOnlyMemory<byte> packedUploadPixels, uint packedFormat)
    {
        if(packedFormat is not (4 or 6 or 7))throw new ArgumentOutOfRangeException(nameof(packedFormat));
        if(packedUploadPixels.Length!=checked(width*height*2))throw new ArgumentException("The packed words are not the size of the mip.",nameof(packedUploadPixels));
        Width=width;Height=height;_packedFormat=packedFormat;_packedPixels=packedUploadPixels;
    }

    private void ExpandPacked(Span<EnbColor32> destination)
    {
        var words=_packedPixels.Span;
        for(int index=0;index<destination.Length;index++)
        {
            ushort upload=BinaryPrimitives.ReadUInt16LittleEndian(words.Slice(index*2,2));
            // Undo the upload-order alpha rotation to recover the authored word.
            ushort word=_packedFormat switch
            {
                6 => (ushort)(upload>>1 | (upload&1)<<15),
                7 => (ushort)(upload>>4 | (upload&0xf)<<12),
                _ => upload,
            };
            uint color=EnbCurrentRetailPackedSurfaceRuntime.ExpandWord(word,_packedFormat);
            destination[index]=new((byte)(color>>16),(byte)(color>>8),(byte)color,(byte)(color>>24));
        }
    }

    public EnbColor32 GetPixel(int x, int y)
    {
        if ((uint)x >= (uint)Width)
            throw new ArgumentOutOfRangeException(nameof(x));
        if ((uint)y >= (uint)Height)
            throw new ArgumentOutOfRangeException(nameof(y));
        return Pixels.Span[(y * Width) + x];
    }

    /// <summary>The decoded pixels for a consumer that only reads them once (an upload): the kept decode when there
    /// is one, otherwise a decode that this mip does not keep.</summary>
    public ReadOnlyMemory<EnbColor32> PixelsWithoutKeeping()
        => !Expands ? _kept : Volatile.Read(ref _decoded) is {} existing ? existing.Memory
            : _compressed ? EnbDdsTexture.DecodeCompressedMip(_compressedBlocks.Span,Width,Height,CompressedFourCc)
            : ExpandedWithoutKeeping();

    private EnbColor32[] ExpandedWithoutKeeping()
    {
        var expanded=new EnbColor32[checked(Width*Height)];
        ExpandPacked(expanded);
        return expanded;
    }

    /// <summary>Writes the decoded pixels into <paramref name="destination"/> (exactly Width*Height long): a copy of the
    /// kept decode when there is one, otherwise a decode straight into it that this mip does not keep.</summary>
    public void CopyPixelsTo(Span<EnbColor32> destination)
    {
        if (destination.Length != checked(Width * Height)) throw new ArgumentException("The destination is not the size of the mip.", nameof(destination));
        if (!Expands) _kept.Span.CopyTo(destination);
        else if (Volatile.Read(ref _decoded) is {} existing) existing.ReadOnlySpan.CopyTo(destination);
        else if (_compressed) EnbDdsTexture.DecodeCompressedMipInto(_compressedBlocks.Span,Width,Height,CompressedFourCc,destination);
        else ExpandPacked(destination);
    }
}

/// <summary>
/// Platform-neutral decoded texture image used by the presentation and
/// rendering asset layers. DDS images retain their authored mip chain; TGA
/// images currently contain the decoded top level only. The top-level Pixels
/// and GetPixel members remain compatibility conveniences for existing callers.
/// </summary>
public sealed class EnbTextureImage
{
    private IReadOnlyList<EnbTextureMipLevel> _mipLevels;
    /// <summary>The interface renderer's device texture of this image (a texture surface, made on first use); it goes
    /// with the image.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public object? DeviceTexture { get; set; }
    /// <summary>Moves each time a surface is written again in place, so a device copy of it uploads again.</summary>
    public int Revision { get; private set; }
    // A surface's own storage, grown only (006D8DC0 keeps one texture per text element and writes each new text into
    // it): its picture is the first Width by Height pixels.
    private EnbColor32[]? _surface;
    /// <summary>Whether this is a surface the client writes in place (a text element's texture).</summary>
    public bool IsSurface => _surface is not null;

    internal EnbTextureImage(int width, int height, EnbTextureFormat format, ReadOnlyMemory<EnbColor32> pixels)
        : this(format, [new EnbTextureMipLevel(width, height, pixels)])
    {
    }

    internal EnbTextureImage(EnbTextureFormat format, IReadOnlyList<EnbTextureMipLevel> mipLevels)
    {
        if (mipLevels.Count == 0)
            throw new ArgumentException("A decoded texture requires at least one mip level.", nameof(mipLevels));

        Format = format;
        _mipLevels = mipLevels;
        Width = mipLevels[0].Width;
        Height = mipLevels[0].Height;
    }

    public int Width { get; private set; }

    public int Height { get; private set; }

    public EnbTextureFormat Format { get; }

    /// <summary>One opaque white texel: an interface element of a flat colour shows it in its own colour and opacity, as
    /// retail draws an untextured coloured quad.</summary>
    public static EnbTextureImage WhiteTexel { get; } = CreateRuntimeArgb8(1, 1, [new EnbColor32(255, 255, 255, 255)]);

    /// <summary>A runtime ARGB8 texture of <paramref name="pixels"/>: a picture the client draws itself rather than
    /// loads from a file.</summary>
    public static EnbTextureImage CreateRuntimeArgb8(int width, int height, ReadOnlySpan<EnbColor32> pixels)
    {
        if (width <= 0 || height <= 0 || pixels.Length != checked(width * height))
            throw new ArgumentException("The pixels must fill the texture.", nameof(pixels));
        var copy = EnbAssetStorage.Array<EnbColor32>(pixels.Length);
        pixels.CopyTo(copy);
        return new(EnbTextureFormat.CurrentRetailRuntimeArgb8, [new EnbTextureMipLevel(width, height, copy)]);
    }

    /// <summary>A runtime ARGB8 texture of the rectangle [x0,x1)x[y0,y1) of a larger picture.</summary>
    public static EnbTextureImage CreateRuntimeArgb8(ReadOnlySpan<EnbColor32> source, int sourceWidth, int x0, int y0, int x1, int y1)
    {
        int width = x1 - x0, height = y1 - y0;
        if (width <= 0 || height <= 0 || x0 < 0 || y0 < 0 || x1 > sourceWidth || (long)y1 * sourceWidth > source.Length)
            throw new ArgumentException("The region must lie inside the source picture.", nameof(source));
        var copy = EnbAssetStorage.Array<EnbColor32>(checked(width * height));
        for (int y = 0; y < height; y++) source.Slice((y0 + y) * sourceWidth + x0, width).CopyTo(copy.AsSpan(y * width, width));
        return new(EnbTextureFormat.CurrentRetailRuntimeArgb8, [new EnbTextureMipLevel(width, height, copy)]);
    }

    /// <summary>A texture surface the client writes in place, as retail keeps one per text element (006D8DC0 +0xC).</summary>
    public static EnbTextureImage CreateSurface(int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width), "A surface has a positive size.");
        var storage = EnbAssetStorage.Array<EnbColor32>((int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)checked(width * height)));
        return new(EnbTextureFormat.CurrentRetailRuntimeArgb8, [new EnbTextureMipLevel(width, height, storage.AsMemory(0, width * height))]) { _surface = storage };
    }

    /// <summary>The surface sized for its next picture, cleared: its storage grows (to the next power of two) only when
    /// the picture needs more. Write the returned pixels, then call <see cref="Written"/>.</summary>
    public Span<EnbColor32> Resize(int width, int height)
    {
        if (_surface is not { } storage) throw new InvalidOperationException("Only a surface is written in place.");
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width), "A surface has a positive size.");
        int area = checked(width * height);
        if (storage.Length < area) _surface = storage = EnbAssetStorage.Array<EnbColor32>((int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)area));
        _mipLevels[0].Reframe(width, height, storage.AsMemory(0, area));
        Width = width; Height = height;
        var pixels = storage.AsSpan(0, area);
        pixels.Clear();
        return pixels;
    }

    /// <summary>The surface's pixels as last written.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Span<EnbColor32> SurfacePixels => _surface is { } storage ? storage.AsSpan(0, Width * Height) : throw new InvalidOperationException("Only a surface is written in place.");

    /// <summary>The surface was written again: its device copy uploads again.</summary>
    public void Written()
    {
        if (_surface is null) throw new InvalidOperationException("Only a surface is written in place.");
        Revision++;
    }

    // Retained for format-dependent retail consumers (009687F0 maps 24/32
    // bits to RGB8/ARGB8). Opaque pixels do not remove an authored alpha channel.
    public int TgaPixelDepth { get; init; }
    /// <summary>Native packed storage retained separately from the CPU converter's shifted channel bytes.</summary>
    public uint CurrentRetailSurfaceFormat { get; internal init; }

    public IReadOnlyList<EnbTextureMipLevel> MipLevels => _mipLevels;

    public ReadOnlyMemory<EnbColor32> Pixels => _mipLevels[0].Pixels;

    public EnbColor32 GetPixel(int x, int y) => _mipLevels[0].GetPixel(x, y);

    /// <summary>Retains allocated native RGB8/ARGB8/XRGB8 levels for GPU
    /// publication. Pitch padding is excluded; XRGB's unused byte is not alpha.</summary>
    public static EnbTextureImage CreateCurrentRetailColorSurface(uint pixelFormat,
        IReadOnlyList<(int Width,int Height,ReadOnlyMemory<byte> Pixels,int Pitch)> levels)
    {
        ArgumentNullException.ThrowIfNull(levels);
        if(pixelFormat is not (1 or 2 or 3) || levels.Count==0)
            throw new ArgumentException("Invalid color texture format or levels.");
        int bytes=pixelFormat==1?3:4,width=levels[0].Width,height=levels[0].Height;
        var frozen=new EnbTextureMipLevel[levels.Count];
        for(int index=0;index<levels.Count;index++)
        {
            var level=levels[index];
            if(width<=0 || height<=0 || level.Width!=width || level.Height!=height ||
                level.Pitch<checked(width*bytes) || level.Pixels.Length<checked((height-1)*level.Pitch+width*bytes))
                throw new ArgumentException("Invalid color texture level dimensions or pitch.");
            var pixels=EnbAssetStorage.Buffer<EnbColor32>(checked(width*height));var target=pixels.Span;
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
            {
                var value=level.Pixels.Span.Slice(y*level.Pitch+x*bytes,bytes);
                target[y*width+x]=new(value[2],value[1],value[0],pixelFormat==2?value[3]:(byte)255);
            }
            frozen[index]=new(width,height,pixels);
            width=Math.Max(1,width>>1);height=Math.Max(1,height>>1);
        }
        // Like the packed/alpha surface factories, these are already allocated
        // levels. The upload planner must not apply source reduction again.
        return new(EnbTextureFormat.CurrentRetailPackedSurface,frozen)
            {CurrentRetailSurfaceFormat=pixelFormat};
    }

    public static EnbTextureImage CreateCurrentRetailPackedSurface(uint pixelFormat,
        IReadOnlyList<(int Width, int Height, ReadOnlyMemory<byte> Pixels, int Pitch)> levels,
        EnbTextureFormat format=EnbTextureFormat.CurrentRetailPackedSurface, int tgaPixelDepth=0)
    {
        ArgumentNullException.ThrowIfNull(levels);
        if(pixelFormat is not (4 or 6 or 7) || levels.Count==0)throw new ArgumentException("Invalid packed texture format or levels.");
        var frozen=new EnbTextureMipLevel[levels.Count];
        int expectedWidth=levels[0].Width,expectedHeight=levels[0].Height;
        for(int index=0;index<levels.Count;index++)
        {
            var level=levels[index];
            if(level.Width<=0 || level.Height<=0 || level.Width!=expectedWidth || level.Height!=expectedHeight ||
                level.Pitch<checked(level.Width*2) || level.Pixels.Length<checked((level.Height-1)*level.Pitch+level.Width*2))
                throw new ArgumentException("Invalid packed texture level dimensions or pitch.");
            // Only the words are kept: the upload reads them as they are, and a CPU consumer expands them on demand.
            var packedBuffer=EnbAssetStorage.Buffer<byte>(checked(level.Width*level.Height*2));
            var packed=packedBuffer.Span;
            for(int y=0;y<level.Height;y++)for(int x=0;x<level.Width;x++)
            {
                int offset=y*level.Pitch+x*2,target=y*level.Width+x;
                ushort word=BinaryPrimitives.ReadUInt16LittleEndian(level.Pixels.Span.Slice(offset,2));
                BinaryPrimitives.WriteUInt16LittleEndian(packed.Slice(target*2,2),pixelFormat switch
                {
                    6 => (ushort)((word&0x7fff)<<1 | word>>15),
                    7 => (ushort)((word&0x0fff)<<4 | word>>12),
                    _ => word,
                });
            }
            frozen[index]=EnbTextureMipLevel.Packed(level.Width,level.Height,pixelFormat,packedBuffer);
            expectedWidth=Math.Max(1,expectedWidth>>1);expectedHeight=Math.Max(1,expectedHeight>>1);
        }
        return new(format,frozen){CurrentRetailSurfaceFormat=pixelFormat,TgaPixelDepth=tgaPixelDepth};
    }
}

/// <summary>
/// Deterministic retail texture decoder. The currently evidenced Earth &amp;
/// Beyond DDS path now includes the live R6Z7-observed DXT1 and DXT5 families.
/// Other DDS FourCC values fail explicitly rather than being interpreted approximately. TGA support
/// covers true-color type 2 and RLE true-color type 10, 24/32 bpp, while
/// normalizing all origin combinations to top-left pixel order.
/// </summary>
public static class EnbRetailTextureDecoder
{

    private const uint DdsMagic = 0x20534444; // "DDS "
    private const int TgaHeaderLength = 18;
    private const int MaximumDimension = 16_384;
    private const int MaximumPixelCount = 16_777_216;

    public static bool TryDecode(
        ReadOnlySpan<byte> bytes,
        string? resolvedResourceName,
        out EnbTextureImage image)
    {
        image = default!;

        if (bytes.Length >= sizeof(uint) &&
            BinaryPrimitives.ReadUInt32LittleEndian(bytes[..4]) == DdsMagic)
        {
            uint fourCc = bytes.Length >= 88
                ? BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(84, 4))
                : 0u;
            if (fourCc == 0x31545844u && EnbDdsTexture.TryDecodeDxt1(bytes, out EnbDdsTexture dxt1))
            {
                image = new EnbTextureImage(
                    EnbTextureFormat.DdsDxt1,
                    dxt1.MipLevels);
                return true;
            }

            if (fourCc == 0x33545844u && EnbDdsTexture.TryDecodeDxt3(bytes, out EnbDdsTexture dxt3))
            {
                image = new EnbTextureImage(EnbTextureFormat.DdsDxt3, dxt3.MipLevels);
                return true;
            }

            if (fourCc == 0x32545844u && EnbDdsTexture.TryDecodeDxt2(bytes, out var dxt2))
            {
                image = new(EnbTextureFormat.DdsDxt2,dxt2.MipLevels){CurrentRetailSurfaceFormat=21};
                return true;
            }
            if (fourCc == 0x34545844u && EnbDdsTexture.TryDecodeDxt4(bytes, out var dxt4))
            {
                image = new(EnbTextureFormat.DdsDxt4,dxt4.MipLevels){CurrentRetailSurfaceFormat=23};
                return true;
            }

            if (fourCc == 0x35545844u && EnbDdsTexture.TryDecodeDxt5(bytes, out EnbDdsTexture dxt5))
            {
                image = new EnbTextureImage(
                    EnbTextureFormat.DdsDxt5,
                    dxt5.MipLevels);
                return true;
            }

            return false;
        }

        if (!string.Equals(
                Path.GetExtension(resolvedResourceName ?? string.Empty),
                ".tga",
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return TryDecodeTga(bytes, out image);
    }

    private static bool TryDecodeTga(ReadOnlySpan<byte> bytes, out EnbTextureImage image)
    {
        image = default!;
        if (bytes.Length < TgaHeaderLength)
            return false;

        int idLength = bytes[0];
        int colorMapType = bytes[1];
        int imageType = bytes[2];
        int width = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(12, 2));
        int height = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(14, 2));
        int pixelDepth = bytes[16];
        byte descriptor = bytes[17];

        bool grayscale=imageType==3 && pixelDepth==8;
        if (colorMapType != 0 ||
            (!grayscale && imageType is not 2 and not 10) ||
            width <= 0 || height <= 0 ||
            width > MaximumDimension || height > MaximumDimension ||
            (!grayscale && pixelDepth is not 8 and not 16 and not 24 and not 32))
        {
            return false;
        }

        int pixelCount;
        int bytesPerPixel = pixelDepth / 8;
        int dataOffset;
        try
        {
            pixelCount = checked(width * height);
            if (pixelCount > MaximumPixelCount)
                return false;
            dataOffset = checked(TgaHeaderLength + idLength);
        }
        catch (OverflowException)
        {
            return false;
        }

        if (dataOffset > bytes.Length)
            return false;

        // A 16-bit image is kept as its packed surface, which copies what it keeps: its decode is staged in a rented array.
        EnbColor32[]? staged = pixelDepth == 16 ? System.Buffers.ArrayPool<EnbColor32>.Shared.Rent(pixelCount) : null;
        var pixelBuffer = staged is null ? EnbAssetStorage.Buffer<EnbColor32>(pixelCount) : Memory<EnbColor32>.Empty;
        var pixels = staged is null ? pixelBuffer.Span : staged.AsSpan(0, pixelCount);
        int sourceOffset = dataOffset;
        int emitted = 0;
        bool topOrigin = (descriptor & 0x20) != 0;
        bool rightOrigin = (descriptor & 0x10) != 0;

        if (imageType is 2 or 3)
        {
            int required;
            try
            {
                required = checked(pixelCount * bytesPerPixel);
            }
            catch (OverflowException)
            {
                return false;
            }

            if (required > bytes.Length - sourceOffset)
                return false;

            while (emitted < pixelCount)
            {
                EnbColor32 color = ReadTgaPixel(bytes, ref sourceOffset, bytesPerPixel);
                WriteNormalizedTgaPixel(pixels, width, height, emitted++, topOrigin, rightOrigin, color);
            }
        }
        else
        {
            var unpacked=new byte[checked(pixelCount*bytesPerPixel)];
            try
            {
                if(EnbCurrentRetailTgaPixelReadRuntime.DecodeRle(bytes[sourceOffset..],bytesPerPixel,pixelCount,unpacked,out _)!=0)return false;
            }
            catch(InvalidDataException){return false;}
            //This public decoder publishes complete images only. The native
            //byte consumer separately exposes short-read retained storage.
            int offset=0;
            while(emitted<pixelCount)
                WriteNormalizedTgaPixel(pixels,width,height,emitted++,topOrigin,rightOrigin,
                    ReadTgaPixel(unpacked,ref offset,bytesPerPixel));
        }

        if(pixelDepth==16)
        {
            int packedBytes=checked(pixelCount*2);
            var packed=System.Buffers.ArrayPool<byte>.Shared.Rent(packedBytes);
            for(int index=0;index<pixels.Length;index++)
            {
                var pixel=pixels[index];
                ushort word=(ushort)((pixel.A==0?0:0x8000) | (pixel.R>>3)<<10 | (pixel.G>>3)<<5 | pixel.B>>3);
                BinaryPrimitives.WriteUInt16LittleEndian(packed.AsSpan(index*2,2),word);
            }
            // The packed surface keeps its own copies; the staged arrays are only its input.
            image=EnbTextureImage.CreateCurrentRetailPackedSurface(6,
                [(width,height,packed.AsMemory(0,packedBytes),width*2)],
                imageType==2?EnbTextureFormat.TgaTrueColor:EnbTextureFormat.TgaRleTrueColor,16);
            System.Buffers.ArrayPool<byte>.Shared.Return(packed);
            System.Buffers.ArrayPool<EnbColor32>.Shared.Return(staged!);
            return true;
        }
        if(pixelDepth==8 && !grayscale)
        {
            //009687F0 selects format9 for non-indexed, non-grayscale
            //eight-bit input. The byte is alpha, with zero color channels.
            for(int index=0;index<pixels.Length;index++)
                pixels[index]=new(0,0,0,pixels[index].R);
        }
        image = new EnbTextureImage(
            width,
            height,
            grayscale ? EnbTextureFormat.TgaGrayscale : imageType == 2 ? EnbTextureFormat.TgaTrueColor : EnbTextureFormat.TgaRleTrueColor,
            pixelBuffer) { TgaPixelDepth = pixelDepth, CurrentRetailSurfaceFormat = pixelDepth==8 && !grayscale ? 9u : 0u };
        return true;
    }

    private static EnbColor32 ReadTgaPixel(
        ReadOnlySpan<byte> bytes,
        ref int offset,
        int bytesPerPixel)
    {
        if(bytesPerPixel==1)
        {
            byte luminance=bytes[offset++];
            return new(luminance,luminance,luminance,255);
        }
        if(bytesPerPixel==2)
        {
            //009687F0 maps16-bit TGA to format6;0099C510 expands ARGB1555
            //by shifting authored bits, without low-bit replication.
            uint word=EnbCurrentRetailPackedSurfaceRuntime.ExpandWord(
                BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(offset,2)),6);
            offset+=2;
            return new((byte)(word>>16),(byte)(word>>8),(byte)word,(byte)(word>>24));
        }
        byte b = bytes[offset++];
        byte g = bytes[offset++];
        byte r = bytes[offset++];
        byte a = bytesPerPixel == 4 ? bytes[offset++] : byte.MaxValue;
        return new EnbColor32(r, g, b, a);
    }

    private static void WriteNormalizedTgaPixel(
        Span<EnbColor32> pixels,
        int width,
        int height,
        int emittedIndex,
        bool topOrigin,
        bool rightOrigin,
        EnbColor32 color)
    {
        int fileX = emittedIndex % width;
        int fileY = emittedIndex / width;
        int x = rightOrigin ? (width - 1) - fileX : fileX;
        int y = topOrigin ? fileY : (height - 1) - fileY;
        pixels[(y * width) + x] = color;
    }
}
