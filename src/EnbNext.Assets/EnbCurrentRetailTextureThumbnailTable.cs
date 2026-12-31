namespace EnbNext.Assets;

/// <summary>00919DD0's THU6 entries. SourceStamp is the source file's packed
/// DOS date/time (00684A60). Names retain their authored suffix.</summary>
public sealed record EnbCurrentRetailTextureThumbnail(
    string Name,uint SourceStamp,uint PixelOffset,uint ThumbnailWidth,uint ThumbnailHeight,
    uint Width,uint Height,uint MipLevels,uint Format);
