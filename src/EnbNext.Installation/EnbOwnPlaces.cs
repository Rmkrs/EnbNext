namespace EnbNext.Installation;

/// <summary>Where Next keeps what is its own: EnbNext below the player's local files (%LOCALAPPDATA%), his documents and his music. Every default of every class comes from here and from nowhere else, so that a process that is none of the
/// player's (the tests) can have none of it: there whoever asks is refused (<see cref="Elsewhere"/>), and what a test does not give a folder of its own fails instead of writing into the player's.</summary>
public static class EnbOwnPlaces
{
    /// <summary>In place of the folders of Windows. Only the tests set it (EnbTestInstallation).</summary>
    internal static Func<Environment.SpecialFolder, string>? Elsewhere { get; set; }

    /// <summary>The player's local files; empty for a user without such a folder.</summary>
    public static string Local => Find(Environment.SpecialFolder.LocalApplicationData);

    /// <summary>Below EnbNext in the local files.</summary>
    public static string Of(params string[] way) => Path.Combine([Local, "EnbNext", .. way]);

    /// <summary>EnbNext/Installations/(the name of the game's folder)-(a number made of its whole path). Null for a user without such a folder.</summary>
    public static string? OfGame(string game) => OfGame(Local, game);

    /// <param name="local">The player's local files.</param>
    public static string? OfGame(string local, string game)
    {
        if (local.Length == 0) return null;
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(game)), name = Path.GetFileName(root);
        return Path.Combine(local, "EnbNext", "Installations", (name.Length == 0 ? "game" : name) + "-" + EnbDisk.Hash(root));
    }

    /// <summary>Below EnbNext in his documents.</summary>
    public static string InDocuments(string name) => Path.Combine(Find(Environment.SpecialFolder.MyDocuments), "EnbNext", name);

    /// <summary>EnbNext in his music.</summary>
    public static string Music => Path.Combine(Find(Environment.SpecialFolder.MyMusic), "EnbNext");

    private static string Find(Environment.SpecialFolder folder) => Elsewhere is { } own ? own(folder) : Environment.GetFolderPath(folder);
}
