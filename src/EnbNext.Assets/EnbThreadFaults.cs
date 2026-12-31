namespace EnbNext.Assets;

/// <summary>Where a thread of ours says what went wrong in one of its jobs. It then goes on with the next: an exception that leaves a
/// thread ends the process.</summary>
public static class EnbThreadFaults
{
    /// <summary>What was done, and the exception. Called on the thread it happened on; the client writes it to its log.</summary>
    public static Action<string, Exception>? Report;

    /// <summary>Tells it; whoever listens cannot end the thread either.</summary>
    public static void Tell(string what, Exception fault)
    {
        try { Report?.Invoke(what, fault); }
        catch (Exception) { }
    }
}
