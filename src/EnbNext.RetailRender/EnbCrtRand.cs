namespace EnbNext.RetailRender;

/// <summary>The MSVC _rand 00A28A31 state (the CRT per-thread data +0x14). One state for the process: retail's is per
/// thread and the loader runs on one thread, so every ported rand() caller shares it. The one srand (00A28A24) of client.exe is that of the client's
/// constructor (007262F2 in 00726100), with the time.</summary>
public sealed class EnbCrtRand
{
    /// <summary>The one instance every ported rand() caller uses (a test replaces it, or sets its State, to make a build
    /// reproducible).</summary>
    public static EnbCrtRand Shared = new();

    /// <summary>CRT per-thread data +0x14: 1 at start, as the CRT starts it.</summary>
    public uint State = 1;

    /// <summary>00A28A31: State = State * 0x343FD + 0x269EC3; returns (State &gt;&gt; 16) &amp; 0x7FFF.</summary>
    public int Next()
    {
        State = unchecked(State * 0x343FDu + 0x269EC3u);
        return (int)((State >> 16) & 0x7FFF);
    }
}
