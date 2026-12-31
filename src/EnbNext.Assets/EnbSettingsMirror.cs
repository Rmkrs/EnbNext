using System.Text;

namespace EnbNext.Assets;

/// <summary>
/// One settings section kept as one set for all characters: a character's own settings file mirrors a shared file.
/// A change made in the own file (this client saved it) goes to the shared file; a change in the shared file (another
/// client) is merged into the own file. What was last synchronised is remembered, so a merge that leaves the own file
/// as it is, or the file this client wrote itself, never goes back and forth between clients.
/// </summary>
/// <param name="held">A file that somebody else reads and writes for this one.</param>
/// <param name="join">When both were changed since they were the same: what they were then, the own one and the shared one as they are now, and out of it
/// comes the shared one with what was changed in the own one. Without it the own one wins as a whole, and what another client changed is lost.</param>
/// <param name="alone">Until what it gives is disposed of, no other client writes that file: from reading the shared one to writing it.</param>
public sealed class EnbSettingsMirror(Encoding encoding, Func<string, string?, string> merge, (string Path, Func<string?> Read, Action<string> Write)? held = null, Func<string, string, string, string>? join = null, Func<string, IDisposable>? alone = null)
{
    private (string? Own, string? Shared)? last;
    // The two files' write times when a step last read them and found nothing to do. While both stand, and both
    // are older than the coarsest file-system time step, the files are as that step read them and the step
    // answers None again without reading either file.
    private (string Own, string Shared, DateTime OwnWritten, DateTime SharedWritten)? quiet;
    private static readonly TimeSpan SettledAge = TimeSpan.FromSeconds(2);

    public enum Change { None, Shared, Taken }

    /// <summary>Forgets what was synchronised (the section is each character's own again, or another character is selected).</summary>
    public void Forget() { last = null; quiet = null; }

    /// <summary>Makes the own file the shared settings (the section was just set to all characters from here).</summary>
    public void Seed(string ownPath, string sharedPath)
    {
        string? mine = Read(ownPath);
        if (mine is not null) Write(sharedPath, mine);
        last = (mine, mine); quiet = null;
    }

    /// <summary>Takes the shared settings into the own file before a character's settings are read; true when it changed.</summary>
    public bool Take(string ownPath, string sharedPath)
    {
        quiet = null;
        if (Read(sharedPath) is not { } shared) { last = null; return false; }
        string? mine = Read(ownPath);
        string merged = merge(shared, mine);
        last = (merged, shared);
        if (merged == mine) return false;
        Write(ownPath, merged);
        return true;
    }

    /// <summary>Another client has changed the shared settings since they were last synchronised.</summary>
    public bool HasNews(string sharedPath) => last is { } known && Read(sharedPath) is { } shared && shared != known.Shared;

    /// <summary>One synchronisation: a change here is shared, or a shared change is taken (the caller then applies it).</summary>
    public Change Step(string ownPath, string sharedPath)
    {
        DateTime ownWritten = Written(ownPath), sharedWritten = Written(sharedPath);
        var settled = DateTime.UtcNow - SettledAge;
        if (quiet is { } q && q.OwnWritten == ownWritten && q.SharedWritten == sharedWritten &&
            ownWritten < settled && sharedWritten < settled && q.Own == ownPath && q.Shared == sharedPath)
            return Change.None;
        var change = Change.None;
        // Only for a change is anybody waited for: a look comes each second.
        if (last is not { } known || Read(ownPath) != known.Own || Read(sharedPath) != known.Shared)
            using (alone?.Invoke(sharedPath)) change = StepFiles(ownPath, sharedPath);
        quiet = change == Change.None ? (ownPath, sharedPath, ownWritten, sharedWritten) : null;
        return change;
    }

    // A file's write time; one that cannot be read never counts as settled, so the files are read.
    private static DateTime Written(string path)
    {
        try { return File.GetLastWriteTimeUtc(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return DateTime.MaxValue; }
    }

    private Change StepFiles(string ownPath, string sharedPath)
    {
        string? mine = Read(ownPath), shared = Read(sharedPath);
        if (last is null && shared is null)
        {
            // Nothing shared yet: these settings start it.
            if (mine is not null) Write(sharedPath, mine);
            last = (mine, mine);
            return mine is null ? Change.None : Change.Shared;
        }
        if (last is { } known && mine is not null && mine != known.Own)
        {
            if (join is not null && shared is not null && shared != known.Shared)
            {
                string all = join(known.Own ?? "", mine, shared), his = merge(all, mine);
                if (all != shared) Write(sharedPath, all);
                last = (mine, all);
                if (his == mine) return Change.Shared;
                Write(ownPath, his);
                last = (his, all);
                return Change.Taken;
            }
            if (mine != shared) Write(sharedPath, mine);
            last = (mine, mine);
            return Change.Shared;
        }
        if (shared is not null && (last is null || shared != last.Value.Shared))
        {
            string merged = merge(shared, mine);
            last = (merged, shared);
            if (merged == mine) return Change.None;
            Write(ownPath, merged);
            return Change.Taken;
        }
        return Change.None;
    }

    public string? Read(string path) => held is { } his && path == his.Path ? his.Read() : File.Exists(path) ? File.ReadAllText(path, encoding) : null;

    public void Write(string path, string text)
    {
        if (held is { } his && path == his.Path)
        {
            his.Write(text);
            return;
        }
        EnbNext.Installation.EnbWholeFile.Replace(path, encoding.GetBytes(text));
    }
}
