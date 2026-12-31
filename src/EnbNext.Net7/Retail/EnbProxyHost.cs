namespace EnbNext.Net7.Retail;

// What the host of the proxy part (EnbHostNetwork) needs besides its frames and datagrams: the client's connections come and go while other threads use them, so both happen under the lock.
internal sealed unsafe partial class EnbProxy
{
    /// <summary>0040BB6C: the client's newest connection to the sector is the one the frames go to (0044E620 +0xB10).</summary>
    internal bool TakeLine(EnbClientLine* line)
    {
        using (Hold())
        {
            if (_ended) return false;
            Line = line;
            return true;
        }
    }

    /// <summary>The line is not used any more when this is back, so its host can let go of it. A newer line stays.</summary>
    internal void LetGo(EnbClientLine* line)
    {
        using (Hold())
            if (Line == line) Line = null;
    }

    /// <summary>The other side of the link has gone, and nothing is sent on it when this is back.</summary>
    internal void LetGo(EnbProxyLink link)
    {
        using (Hold()) link.Gone = true;
    }
}
