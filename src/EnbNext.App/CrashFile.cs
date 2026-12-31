using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace EnbNext.App;

/// <summary>The one small file a crash leaves, also without --logs: the process ends by an exception nobody caught, or the message box of a
/// fatal error comes. It tells when, which version, Windows, the graphics card and driver, the thread, and the exception with its inner ones
/// and their stacks. It never holds anything of a session: a message stays only for the kinds whose text the runtime makes itself; of every
/// other the type and the number stay, because the text may come from a packet, a login or a file of the player. Of a path only the file's
/// name stays, for a folder can be named after a person; the user's and the computer's name are replaced. Writing it never throws and never
/// holds the end up.</summary>
internal static partial class CrashFile
{
    private const int Newest = 10, MostExceptions = 20, MostCharacters = 64 * 1024, MostMilliseconds = 2000;

    /// <summary>In place of an exception: what is known of an end that had none, a line each, with nothing of a session.</summary>
    internal sealed record Facts(string[] Lines);

    private static int _written;

    /// <summary>The graphics card and its driver, once the window is there.</summary>
    internal static volatile string? Card;

    /// <summary>A folder of Next itself, or null for a user without one.</summary>
    internal static string? DefaultFolder
        => EnbNext.Installation.EnbOwnPlaces.Local.Length > 0 ? EnbNext.Installation.EnbOwnPlaces.Of("Crashes") : null;

    /// <summary>From here on an exception nobody catches leaves its file before the process ends.</summary>
    internal static void Install(string? folder)
        => AppDomain.CurrentDomain.UnhandledException += (_, e) => Write("an exception nobody caught", e.ExceptionObject, folder);

    /// <summary>The file's path when it is on the disk; null when it could not be written in time.</summary>
    internal static string? Write(string how, object fault, string? folder, Action<string, string>? store = null, int limit = MostMilliseconds)
    {
        try
        {
            if (string.IsNullOrEmpty(folder)) return null;
            var now = DateTime.UtcNow;
            string path = Path.Combine(folder, $"crash-{now:yyyyMMdd-HHmmss-fff}-{Environment.ProcessId}-{Interlocked.Increment(ref _written)}.txt"), text = Describe(how, fault, now);
            bool done = false;
            // On a thread of its own: a disk that does not answer does not keep the process.
            var writer = new Thread(() =>
            {
                try { (store ?? Store)(path, text); Volatile.Write(ref done, true); }
                catch (Exception) { }
            }) { IsBackground = true, Name = "crash file" };
            writer.Start();
            return writer.Join(limit) && Volatile.Read(ref done) ? path : null;
        }
        catch (Exception) { return null; }
    }

    internal static void Store(string path, string text)
    {
        string folder = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(folder);
        bool own = false;
        try
        {
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            own = true;
            file.Write(Encoding.UTF8.GetBytes(text));
            file.Flush(flushToDisk: true);
        }
        catch (Exception)
        {
            if (own) try { File.Delete(path); } catch (Exception) { } // half a file on a full disk, never the file of another
            throw;
        }
        // The names sort by time. The new one stays whatever the clock did.
        try
        {
            foreach (string old in Directory.GetFiles(folder, "crash-*.txt").Where(f => !f.Equals(path, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(Path.GetFileName, StringComparer.Ordinal).Skip(Newest - 1))
                try { File.Delete(old); } catch (Exception) { }
        }
        catch (Exception) { }
    }

    internal static string Describe(string how, object fault, DateTime now)
    {
        var text = new StringBuilder("EnbNext ended by ").AppendLine(how);
        // Each part for itself: one that cannot be read leaves the others.
        Part(text, fault is Facts ? "Written: " : "Time: ", () => now.ToString("yyyy-MM-dd HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture) + " UTC");
        if (fault is Facts known)
        {
            foreach (string line in known.Lines) text.AppendLine(line);
            Part(text, "System: ", () => RuntimeInformation.OSDescription + ", " + RuntimeInformation.FrameworkDescription + ", " + RuntimeInformation.ProcessArchitecture);
            return Cleared(text);
        }

        Part(text, "Version: ", () => typeof(CrashFile).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown");
        Part(text, "System: ", () => RuntimeInformation.OSDescription + ", " + RuntimeInformation.FrameworkDescription + ", " + RuntimeInformation.ProcessArchitecture);
        Part(text, "Graphics: ", () => Card ?? "no window yet");
        Part(text, "Thread: ", () => Thread.CurrentThread is var t ? t.ManagedThreadId + " " + (t.Name ?? "without a name") + (t.IsThreadPoolThread ? ", of the pool" : "") : "");
        int left = MostExceptions;
        if (fault is Exception e) Add(text, e, "Exception", ref left);
        else text.AppendLine().Append("Thrown: ").AppendLine(fault.GetType().FullName);
        return Cleared(text);
    }

    private static string Cleared(StringBuilder text)
    {
        string all = WithoutNames(WithoutFolders(text.ToString()), (Read(() => Environment.UserName), "<user>"),
            (Read(() => Path.GetFileName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\', '/'))), "<user>"), (Read(() => Environment.MachineName), "<computer>"));
        return all.Length <= MostCharacters ? all : all[..MostCharacters] + Environment.NewLine + "(cut here)" + Environment.NewLine;
    }

    private static string? Read(Func<string?> part) { try { return part(); } catch (Exception) { return null; } }
    private static void Part(StringBuilder text, string name, Func<string?> part) => text.Append(name).AppendLine(Read(part) ?? "(could not be read)");

    private static void Add(StringBuilder text, Exception e, string place, ref int left)
    {
        if (left-- <= 0 || text.Length > MostCharacters) return;
        text.AppendLine().Append(place).Append(": ").Append(e.GetType().FullName).Append(" (0x").Append(e.HResult.ToString("X8")).AppendLine(")");
        Part(text, "", () => OfTheRuntime.Contains(e.GetType()) ? e.Message : "(its message is left out: it may hold data of the session)");
        Part(text, "", () => e.StackTrace ?? "(no stack)");
        if (e is AggregateException many) foreach (var inner in many.InnerExceptions) Add(text, inner, "Inner exception", ref left);
        else if (e.InnerException is { } inner) Add(text, inner, "Inner exception", ref left);
    }

    /// <summary>Kinds whose text the runtime alone makes, from its own words and the names of types, members and libraries. Exactly these: a
    /// class derived from one can say anything. Nothing in our source gives one of them a text (a test holds that). Not among them for what
    /// their text can hold: ArgumentException and its kinds (the value), KeyNotFoundException (the key), FormatException (the text),
    /// IOException (a path), InvalidOperationException and IndexOutOfRangeException (whatever our own code says).</summary>
    internal static readonly HashSet<Type> OfTheRuntime =
    [
        typeof(NullReferenceException), typeof(DivideByZeroException), typeof(OverflowException), typeof(OutOfMemoryException), typeof(InvalidCastException),
        typeof(AccessViolationException), typeof(ArrayTypeMismatchException), typeof(TypeInitializationException), typeof(TypeLoadException),
        typeof(MissingMethodException), typeof(MissingFieldException), typeof(DllNotFoundException), typeof(EntryPointNotFoundException),
        typeof(BadImageFormatException), typeof(SEHException), typeof(SynchronizationLockException), typeof(InvalidProgramException),
    ];

    /// <summary>Of a path only the file's name stays. A folder may have spaces and quotes in it, so nobody can tell where a path ends: in each
    /// line everything goes from where the first path begins to the last slash. The last name of a path into the folder of all users is a
    /// user's.</summary>
    internal static string WithoutFolders(string text)
    {
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (PathBegins().Match(line) is not { Success: true } begin) continue;
            int from = begin.Index, end = line.LastIndexOfAny(['\\', '/']);
            // A path that begins with a folder's name: from the quote before it, or the space.
            if (line[from] == '\\' && from > 0 && (line.LastIndexOfAny(['\'', '"'], from - 1) is >= 0 and var quote ? quote : line.LastIndexOf(' ', from - 1)) is var before) from = before + 1;
            string name = line[(end + 1)..];
            if (FolderOfUsers().IsMatch(line.AsSpan(from, end + 1 - from)))
                name = "<user>" + (from > 0 && line[from - 1] is '\'' or '"' && name.LastIndexOf(line[from - 1]) is >= 0 and var close ? name[close..] : name.EndsWith('\r') ? "\r" : "");
            lines[i] = line[..from] + name;
        }
        return string.Join('\n', lines);
    }

    /// <summary>Each name where it stands as a word of its own, in whatever case; the longest first.</summary>
    internal static string WithoutNames(string text, params (string? Name, string Instead)[] names)
    {
        foreach (var (name, instead) in names.Where(n => !string.IsNullOrWhiteSpace(n.Name)).OrderByDescending(n => n.Name!.Length))
            text = Regex.Replace(text, @"(?<!\w)" + Regex.Escape(name!) + @"(?!\w)", instead, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return text;
    }

    // A drive, a backslash anywhere, or a slash that begins a word.
    [GeneratedRegex(@"(?<![\p{L}\p{N}])[A-Za-z]:[\\/]|\\|(?<![^\s'""(\[<=,;:])/(?=\S)")]
    private static partial Regex PathBegins();

    [GeneratedRegex(@"[\\/](Users|homes?|Documents and Settings)[\\/]+$", RegexOptions.IgnoreCase)]
    private static partial Regex FolderOfUsers();
}
