using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A place on a person's way: the address of its twelve numbers (0x30 bytes, a block of its own), in the order of a 3x4 matrix.</summary>
public unsafe struct EnbAvatarPlace
{
    public float* At;
}

/// <summary>What the rooms of a station tell a person who walks (avatar.cpp 00784F60 and 00786B60..00788730). The orders are bits of +0x2F8, which the person's frame (<see cref="AnimateFrame"/>)
/// follows: 1 forward, 2 back, 4 and 8 a turn by the part +0x2FC, 0x10 and 0x20 the look down and up by +0x300, 0x40 and 0x80 the look aside by +0x304.</summary>
public unsafe partial class EnbClientAvatarObject
{
    /// <summary>+0x318..+0x323: the places it goes to, one after the other (std::list).</summary>
    internal EnbHeapList<EnbAvatarPlace> Way318;
    /// <summary>+0x324..+0x32F: a second way; <see cref="TakeSecondWay"/> makes it the first.</summary>
    internal EnbHeapList<EnbAvatarPlace> Way324;

    /// <summary>00784F60(runs) (RET 4): it runs or walks. One that goes forward begins to move anew.</summary>
    public void SetRuns(bool runs)
    {
        byte value = runs ? (byte)1 : (byte)0;
        if (F2F4 == value) return;
        F2F4 = value;
        if ((F2F8 & 1) == 0) return;
        RequestStand();
        if (F210 != 0) return;
        F20C = 0;
        F214 = 1;
        F208 = 2;
    }

    /// <summary>00786B60(beside) (RET 4): forward; not beside what it does already, but in its place, from standing on.</summary>
    public void WalkForward(bool beside) => Walk(1, beside);

    /// <summary>00786BF0(beside) (RET 4): the same back.</summary>
    public void WalkBack(bool beside) => Walk(2, beside);

    private void Walk(int bit, bool beside)
    {
        if (!beside)
        {
            RequestStand();
            F2F8 &= 0xFFFC;
        }

        F2F8 |= bit;
    }

    /// <summary>00786C70: neither forward nor back.</summary>
    public void StopWalking()
    {
        RequestStand();
        F2F8 &= 0xFFFC;
    }

    /// <summary>00786CF0(part) (RET 4): it turns to the left.</summary>
    public void TurnLeft(float part) => (F2FC, F2F8) = (part, F2F8 & 0xFFF3 | 4);

    /// <summary>00786CC0(part) (RET 4): it turns to the right.</summary>
    public void TurnRight(float part) => (F2FC, F2F8) = (part, F2F8 & 0xFFF3 | 8);

    /// <summary>00786D20</summary>
    public void StopTurning() => F2F8 &= 0xFFF3;

    /// <summary>00786D40(part) (RET 4): +0x30C goes down.</summary>
    public void LookDown(float part) => (F300, F2F8) = (part, F2F8 & 0xFFCF | 0x10);

    /// <summary>00786D70(part) (RET 4): +0x30C goes up.</summary>
    public void LookUp(float part) => (F300, F2F8) = (part, F2F8 & 0xFFCF | 0x20);

    /// <summary>00786DA0</summary>
    public void StopLooking() => F2F8 &= 0xFFCF;

    /// <summary>00786DC0(part) (RET 4): +0x310 goes down, if it may (+0x2F5).</summary>
    public void LookAsideDown(float part)
    {
        if (F2F5 != 0) (F304, F2F8) = (part, F2F8 & 0xFF3F | 0x40);
    }

    /// <summary>00786E00(part) (RET 4): +0x310 goes up, if it may.</summary>
    public void LookAsideUp(float part)
    {
        if (F2F5 != 0) (F304, F2F8) = (part, F2F8 & 0xFF3F | 0x80);
    }

    /// <summary>00786E40</summary>
    public void StopLookingAside() => F2F8 &= 0xFF3F;

    /// <summary>00786E60: it stands at once, whatever it was told.</summary>
    public void StopAll()
    {
        F2F8 = 0;
        F308 = 0f;
        RequestStand();
    }

    /// <summary>00787DE0(out) (RET 4): where it was before the last step.</summary>
    public EnbMatrix3D GetPlaceBefore()
    {
        var m = F330Matrix();
        m.M14 = m.M14 + -F360;
        m.M24 = m.M24 + -F364;
        m.M34 = m.M34 + -F368;
        return m;
    }

    /// <summary>007885D0(second) (RET 4): the way +0x318 or +0x324 is empty: the numbers of all its places first, then the nodes.</summary>
    public void ClearWay(bool second)
    {
        ref var way = ref second ? ref Way324 : ref Way318;
        for (var node = way.First; node != way.Head; node = node->Next) EnbRetailHeap.FreeMemory(node->Value.At);
        way.Clear();
    }

    /// <summary>00788730(place, few) (RET 8): one place more at the end of its way. With <paramref name="few"/> only the last four stay.</summary>
    public void AddToWay(in EnbMatrix3D place, bool few)
    {
        fixed (EnbMatrix3D* p = &place) Append(ref Way318, (float*)p);
        if (!few) return;
        for (int i = Way318.Count - 4; i > 0; i--) PopWaypoint();
    }

    private static void Append(ref EnbHeapList<EnbAvatarPlace> way, float* place)
    {
        float* copy = (float*)EnbRetailHeap.AllocateMemory(0x30);
        new ReadOnlySpan<float>(place, 12).CopyTo(new Span<float>(copy, 12));
        way.Append()->At = copy;
    }

    /// <summary>00788700(place) (RET 4): it goes there and nowhere else.</summary>
    public void GoTo(in EnbMatrix3D place)
    {
        ClearWay(false);
        AddToWay(in place, true);
    }

    /// <summary>0078A080: it stands, and its way, when it has one, waits as the second one.</summary>
    public void KeepWay()
    {
        if (Way318.Count != 0)
        {
            ClearWay(true);
            for (var node = Way318.First; node != Way318.Head; node = node->Next) Append(ref Way324, node->Value.At);
            ClearWay(false);
        }

        StopWalking();
    }

    /// <summary>0078A200: the second way, when there is one, takes the place of the first; the lines that wait to be said go.</summary>
    public void TakeSecondWay()
    {
        if (Way324.Count != 0)
        {
            ClearWay(false);
            for (var node = Way324.First; node != Way324.Head; node = node->Next) Append(ref Way318, node->Value.At);
            ClearWay(true);
        }

        F2A4.Erase(0, F2A4.Count);
    }

    // The front waypoint's pop 00788900 and 00788730 do: its numbers, then its node.
    private void PopWaypoint()
    {
        EnbRetailHeap.FreeMemory(Way318.First->Value.At);
        Way318.Erase(Way318.First);
    }

    // The two ways of the copy 0077C8F0. Retail copies the addresses of the places, so that the second of the two persons who goes frees them again; here each has its own.
    private void CopyWays(EnbClientAvatarObject source)
    {
        Way318.Construct();
        for (var node = source.Way318.First; node != source.Way318.Head; node = node->Next) Append(ref Way318, node->Value.At);
        Way324.Construct();
        for (var node = source.Way324.First; node != source.Way324.Head; node = node->Next) Append(ref Way324, node->Value.At);
    }

    private bool HasNoWays => Way318.Head == null;

    // The face for a movement that nothing is said with (007826A0, 00782850 and 0078BB60 have it inline).
    private protected void BeginFace()
    {
        if (FBC is null || (FC0[0] is null && FC0[1] is null)) return;
        FBC.ClearKeys();
        BuildBlinkKeys();
        BuildSpeechKeys("\0"u8);
        ApplyHeadMorph();
    }

    private void DestructWays()
    {
        if (Way318.Head != null)
        {
            ClearWay(false);
            Way318.Destruct();
        }

        if (Way324.Head == null) return;
        ClearWay(true);
        Way324.Destruct();
    }
}
