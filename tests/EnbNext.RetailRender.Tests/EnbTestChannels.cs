using EnbNext.RetailMath;

namespace EnbNext.RetailRender.Tests;

/// <summary>Channels of an animation as a load leaves them on retail's heap, made from numbers.</summary>
internal static unsafe class EnbTestChannels
{
    private static T* Copy<T>(ReadOnlySpan<T> from) where T : unmanaged
    {
        var made = (T*)EnbRetailHeap.AllocateMemory((uint)(from.Length * sizeof(T)));
        from.CopyTo(new Span<T>(made, from.Length));
        return made;
    }

    /// <summary>A motion channel with these numbers from this frame on.</summary>
    public static EnbMotionChannelClass* Motion(int type, int length, int first, params ReadOnlySpan<float> data)
    {
        var made = EnbMotionChannelClass.Make();
        *made = new EnbMotionChannelClass { Type = type, VectorLength = length, FirstFrame = first, LastFrame = first + data.Length / length - 1, Data = Copy(data) };
        return made;
    }

    /// <summary>The visibility from one frame to another, false outside.</summary>
    public static EnbBitChannelClass* Visible(int first, int last, params ReadOnlySpan<byte> bits)
    {
        var made = EnbBitChannelClass.Make();
        *made = new EnbBitChannelClass { FirstFrame = first, LastFrame = last, Bits = Copy(bits) };
        return made;
    }

    /// <summary>A time-coded channel of these packets.</summary>
    public static EnbCompressedMotionChannel* TimeCoded(int length, params ReadOnlySpan<uint> data)
    {
        var made = EnbRetailHeap.AllocateMemory<EnbCompressedMotionChannel>();
        *made = new EnbCompressedMotionChannel
        {
            TimeCoded = new()
            {
                VectorLength = length, PacketSize = length + 1, NumTimeCodes = data.Length / (length + 1),
                LastPacket = (data.Length / (length + 1) - 1) * (length + 1), Data = Copy(data), DataLength = data.Length,
            },
        };
        return made;
    }

    /// <summary>An adaptive delta channel of one number with scale 1.</summary>
    public static EnbCompressedMotionChannel* Adaptive(int frames, params ReadOnlySpan<uint> words)
    {
        var made = EnbRetailHeap.AllocateMemory<EnbCompressedMotionChannel>();
        *made = new EnbCompressedMotionChannel
        {
            Adaptive = new()
            {
                VectorLength = 1, NumFrames = frames, Scale = 1f, Data = Copy(words), DataLength = words.Length, LastFrame = 0x7FFFFFFF, Cache = Copy<float>([0f, 0f]),
            },
            Flavor = 1,
        };
        return made;
    }

    /// <summary>The time codes of a visibility.</summary>
    public static EnbTimeCodedBitChannelClass* Codes(params ReadOnlySpan<uint> bits)
    {
        var made = EnbRetailHeap.AllocateMemory<EnbTimeCodedBitChannelClass>();
        *made = new EnbTimeCodedBitChannelClass { NumTimeCodes = bits.Length, Bits = Copy(bits) };
        return made;
    }

    /// <summary>The animation with these sets, one for each pivot.</summary>
    public static EnbHRawAnimClass With(this EnbHRawAnimClass anim, params ReadOnlySpan<EnbNodeMotionStruct> sets)
    {
        anim.MakeSets(sets.Length);
        sets.CopyTo(new Span<EnbNodeMotionStruct>(anim.PivotChannels, sets.Length));
        return anim;
    }

    /// <summary>The same for a compressed one.</summary>
    public static EnbHCompressedAnimClass With(this EnbHCompressedAnimClass anim, params ReadOnlySpan<EnbCompressedNodeMotionStruct> sets)
    {
        anim.MakeSets(sets.Length);
        sets.CopyTo(new Span<EnbCompressedNodeMotionStruct>(anim.PivotChannels, sets.Length));
        return anim;
    }
}
