namespace EnbNext.RetailRender;

/// <summary>The counters 00C40498 and 00C404B4 (both 0 at the start) of a pair of allocator functions beside the readers: 009EDEB0(size)
/// counts one allocation, 009EDED0(address) one free, and each goes on to the main allocator (009DAC10). Nothing in client.exe
/// calls either (no call, no jump, no pointer); AllocateMemory 0041066D and FreeMemory 00412B7A do not
/// touch the counters. So in retail both stay 0, and the port has no writer beside the reset.</summary>
public static class EnbMemoryStatistics
{
    /// <summary>00C40498: the allocations counted since the last reset.</summary>
    public static uint AllocationCount;
    /// <summary>00C404B4: the frees counted since the last reset.</summary>
    public static uint FreeCount;

    /// <summary>009EDF00: 00C40498.</summary>
    public static uint GetAllocationCount() => AllocationCount;

    /// <summary>009EDF10: 00C404B4.</summary>
    public static uint GetFreeCount() => FreeCount;

    /// <summary>009EDEF0: both 0.</summary>
    public static void ResetFrameCounters()
    {
        AllocationCount = 0;
        FreeCount = 0;
    }
}
