namespace EnbNext.RetailRender;

/// <summary>RawFileClass's file pointer (vtable 00B154C0): Seek 006846C0 over SetFilePointer, with the bias Bias 00684BE0
/// sets (+8 the bias start, +0xC the bias length, -1 = no bias). Size 006848F0 also sets the bias length (to the file's
/// size less the start), so a file whose size was asked seeks inside 0 .. size from then on.</summary>
internal static class EnbRawFilePointer
{
    /// <summary>SetFilePointer(handle, distance, NULL, method) on a file of <paramref name="length"/> bytes: method 0 from
    /// the start, 1 from the pointer, 2 from the end; the new pointer may lie past the end. A closed handle, any other
    /// method or a target before the start fails: 0xFFFFFFFF, the pointer unchanged (the Error slot vt+0x44 retail calls
    /// then, 00683E60, does nothing).</summary>
    public static int SetFilePointer(bool open, ref int pointer, long length, int distance, int method)
    {
        if (!open) return -1;
        long target;
        if (method == 0) target = distance;
        else if (method == 1) target = (long)pointer + distance;
        else if (method == 2) target = length + distance;
        else return -1;
        if (target < 0) return -1;
        pointer = (int)target;
        return pointer;
    }

    /// <summary>006846C0: without a bias the pointer moves as SetFilePointer moves it and its result is returned. With
    /// one, origin 0 takes at most the bias length and adds the start, origin 2 becomes origin 0 at start + length +
    /// offset, origin 1 stays; the result less the start is the position, and a position before 0 or past the bias
    /// length moves the pointer back to the start or the end of the biased range.</summary>
    public static int Seek(bool open, ref int pointer, long length, int biasStart, int biasLength, int offset, int origin)
    {
        if (biasLength == -1) return SetFilePointer(open, ref pointer, length, offset, origin);
        if (origin == 0)
        {
            if (biasLength < offset) offset = biasLength;
            offset += biasStart;
        }
        else if (origin == 2)
        {
            origin = 0;
            offset = offset + biasStart + biasLength;
        }
        int position = SetFilePointer(open, ref pointer, length, offset, origin) - biasStart;
        if (position < 0) position = SetFilePointer(open, ref pointer, length, biasStart, 0) - biasStart;
        if (biasLength < position) position = SetFilePointer(open, ref pointer, length, biasStart + biasLength, 0) - biasStart;
        return position;
    }
}
