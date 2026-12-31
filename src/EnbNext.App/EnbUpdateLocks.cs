namespace EnbNext.App;

/// <summary>Who may bring the files of one installation up to date, and who plays with them: three files in Next's own folder of the installation, which are only held open, so a client that ends or crashes gives them back. All clients of Next's on this computer use the same ones.
/// <para>"update" has one at a time, and it is taken before anything is looked at. "playing" is held by each client that is past the login or has decided to skip, by as many as there are; whoever puts files in place has it alone meanwhile. So nobody begins to
/// play while files are exchanged, and nothing is exchanged while somebody plays, with nothing between the question and the deed. It is asked for alone only by the one who has "update", so a client that wants to play never takes him for a player.</para>
/// <para>"reading" is held by each client from before it reads the first file of the game until its login screen is there; whoever exchanges files waits for all of them, his own client too, and has it alone meanwhile. So no client reads a file that is not in its place
/// for a moment, or old ones and new ones.</para></summary>
internal sealed class EnbUpdateLocks(string folder)
{
    private readonly string _update = Path.Combine(folder, "update.lock"), _playing = Path.Combine(folder, "playing.lock"), _reading = Path.Combine(folder, "reading.lock");

    /// <summary>Null: another client checks, or updates.</summary>
    internal FileStream? TryUpdate() => Open(_update, FileAccess.ReadWrite, FileShare.None);

    /// <summary>Null: a client plays. Only for the one who has "update".</summary>
    internal FileStream? TryAlone() => Open(_playing, FileAccess.ReadWrite, FileShare.None);

    /// <summary>Null: files are being exchanged, or somebody just asks whether there are.</summary>
    internal FileStream? TryPlay() => Open(_playing, FileAccess.Read, FileShare.Read);

    /// <summary>Null: files are being exchanged.</summary>
    internal FileStream? TryRead() => Open(_reading, FileAccess.Read, FileShare.Read);

    /// <summary>Null: a client reads the files of the game at its start.</summary>
    internal FileStream? TryExchange() => Open(_reading, FileAccess.ReadWrite, FileShare.None);

    // Not to be had is no fault; a folder that cannot be made or written is one, and goes to the caller.
    private FileStream? Open(string path, FileAccess access, FileShare share)
    {
        Directory.CreateDirectory(folder);
        try { return new FileStream(path, FileMode.OpenOrCreate, access, share); }
        catch (IOException ex) when (IsHeld(ex)) { return null; }
    }

    /// <summary>ERROR_SHARING_VIOLATION, ERROR_LOCK_VIOLATION, and EWOULDBLOCK on Linux.</summary>
    internal static bool IsHeld(IOException ex) => (ex.HResult & 0xFFFF) is 32 or 33 or 11;
}
