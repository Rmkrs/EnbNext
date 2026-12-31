using System.Buffers.Binary;

namespace EnbNext.Engine;

// client_avatar.cpp 0077E830..00780790: what a screen tells a person when the player picks something (the window of a new character, the
// station's screen for a new look). The parts themselves are put on by the functions of the beginning (0077E9D0 BuildBody, 0077F000 BuildHead,
// 0077F960, 0077FFA0, 007802F0); here only the choice is kept in the data and they are called.
public partial class EnbClientAvatarObject
{
    /// <summary>0077E830(weights) (thiscall RET 4): +0x29C = 1, so the body goes towards them step by step; each below 0.0f or above 1.0f is
    /// reported (00B9CE34, 00B9CE74, line 0x2D5) and taken; with a sum above 0.0f each divided by it is kept at +0x1A4. Those of the first moment
    /// stand in the data already (<see cref="NormaliseWeights"/>).</summary>
    public void SetBodyWeights(ReadOnlySpan<float> weights)
    {
        F29C = 1;
        KeepWeights(weights, 0x1A4 - 0xF8, 0x2D5);
    }

    /// <summary>0077E900(weights): the same for the head: +0x29D, +0x1B8, line 0x2EC.</summary>
    public void SetHeadWeights(ReadOnlySpan<float> weights)
    {
        F29D = 1;
        KeepWeights(weights, 0x1B8 - 0xF8, 0x2EC);
    }

    private void KeepWeights(ReadOnlySpan<float> weights, int dataOffset, int line)
    {
        float sum = 0f;
        for (int i = 0; i < 5; i++)
        {
            float w = weights[i];
            if (!(w >= 0f) || w > 1f) EnbNext.RetailRender.EnbRetailReport.ReportAssertionFailure(0x00B9CE34, 0x00B9CE74, line);
            sum = sum + w;
        }
        if (!(sum > 0f)) return;
        for (int i = 0; i < 5; i++) BinaryPrimitives.WriteSingleLittleEndian(AvatarData.Bytes.AsSpan(dataOffset + i * 4), weights[i] / sum);
    }

    /// <summary>0077FC20(number, refresh) (thiscall RET 8): +0x11D = its low byte; the hair (0077F960 with the whole number); it gets the colour of
    /// +0x134, the beard too (0077FFA0); refresh: the head is made anew (0077F750).</summary>
    public void SetHair(int number, bool refresh)
    {
        AvatarData.Bytes[0x11D - 0xF8] = (byte)number;
        AttachPart("HAIR", number, ref F2C8);
        SetHairColour(AvatarData.Bytes.AsSpan(0x134 - 0xF8, 12), 0);
        if (refresh) RebuildHeadAppearanceResources();
    }

    /// <summary>0077FC90(number, refresh): the ears, +0x11E.</summary>
    public void SetEars(int number, bool refresh)
    {
        AvatarData.Bytes[0x11E - 0xF8] = (byte)number;
        AttachPart("EAR", number, ref F2CC);
        if (refresh) RebuildHeadAppearanceResources();
    }

    /// <summary>0077FCE0(number, refresh): the goggles, +0x11F.</summary>
    public void SetGoggles(int number, bool refresh)
    {
        AvatarData.Bytes[0x11F - 0xF8] = (byte)number;
        AttachPart("GOGGLE", number, ref F2D0);
        if (refresh) RebuildHeadAppearanceResources();
    }

    /// <summary>0077FD30(number, refresh): the beard, +0x120, in the colour of +0x140 (007802F0).</summary>
    public void SetBeard(int number, bool refresh)
    {
        AvatarData.Bytes[0x120 - 0xF8] = (byte)number;
        AttachPart("BEARD", number, ref F2D4);
        SetBeardColour(AvatarData.Bytes.AsSpan(0x140 - 0xF8, 12), 0);
        if (refresh) RebuildHeadAppearanceResources();
    }

    /// <summary>00780680(which, r, g, b) (thiscall RET 0x10): the three words of a colour: 0 the skin (+0x158), 1 and 2 the shirt (+0x164, +0x170), 3 and 4 the
    /// trousers (+0x17C, +0x188); any other: nothing. It is only kept: who shows it builds the textures anew.</summary>
    public void SetColour(int which, System.Numerics.Vector3 colour)
    {
        if ((uint)which > 4) return;
        var to = AvatarData.Bytes.AsSpan(0x158 - 0xF8 + which * 12);
        BinaryPrimitives.WriteSingleLittleEndian(to, colour.X);
        BinaryPrimitives.WriteSingleLittleEndian(to[4..], colour.Y);
        BinaryPrimitives.WriteSingleLittleEndian(to[8..], colour.Z);
    }

    /// <summary>00780790(which, metal) (thiscall RET 8): the metal of the colours 1 to 4 (+0x194..+0x1A0); any other: nothing.</summary>
    public void SetMetal(int which, int metal)
    {
        if (which is < 1 or > 4) return;
        BinaryPrimitives.WriteInt32LittleEndian(AvatarData.Bytes.AsSpan(0x194 - 0xF8 + (which - 1) * 4), metal);
    }

    /// <summary>005860B0(weights, x, y) (cdecl; single precision): the five weights of a place in a field of 1 by 1: the middle first, then its corners (right
    /// below, left below, left above, right above as x and y grow); each corner less what the middle has, none below 0.</summary>
    public static void WeightsOf(Span<float> weights, float x, float y)
    {
        float middle = 0.5f - MathF.Abs(y - 0.5f);
        float across = 0.5f - MathF.Abs(x - 0.5f);
        if (across < middle) middle = across;
        float right = 1f - x, below = 1f - y;
        weights[0] = middle;
        weights[1] = Above0((right < below ? right : below) - middle);
        weights[2] = Above0((x < below ? x : below) - middle);
        weights[3] = Above0((x < y ? x : y) - middle);
        weights[4] = Above0((right < y ? right : y) - middle);
        for (int i = 0; i < 5; i++)
            if (weights[i] < 0f) weights[i] = 0f;

        static float Above0(float w) => w <= 0f ? 0f : w;
    }
}
