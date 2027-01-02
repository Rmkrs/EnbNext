using System.Diagnostics;
using System.Runtime.InteropServices;

namespace EnbNext.App;

/// <summary>What has to happen before the browser starts and can take long: a scanner looks at its files when they are opened for the first time, a slow disk reads them, and another program of Chromium's can be starting. It is done on a thread of its own, and nobody waits for that thread.</summary>
internal sealed class CefBrowserFiles
{
    private readonly CancellationTokenSource _end = new();
    private volatile bool _done;
    private TimeSpan _took;
    private Exception? _fault;

    /// <summary>It is over, one way or the other.</summary>
    internal bool Done => _done;
    /// <summary>How long it took, once it is over.</summary>
    internal TimeSpan Took => _took;
    /// <summary>Why the browser cannot start, once it is over; null: it can.</summary>
    internal Exception? Fault => _fault;

    internal CefBrowserFiles(Action<CancellationToken> load)
    {
        long since = Stopwatch.GetTimestamp();
        new Thread(() =>
        {
            try { load(_end.Token); }
            catch (Exception fault) { _fault = fault; }
            _took = Stopwatch.GetElapsedTime(since);
            _done = true;
        }) { IsBackground = true, Name = "the browser's files" }.Start();
    }

    /// <summary>Nobody wants it any more: it stops at the next place where it can.</summary>
    internal void Leave() => _end.Cancel();

    /// <summary>The two libraries of the browser, and its other files once, so that they are at hand when it starts.</summary>
    internal static void Load(string root, CancellationToken end)
    {
        // Loading a library holds up every other library and thread that starts meanwhile, also on the thread of the picture. Therefore all of it is read before: then the loading itself is short.
        foreach (string file in Files(root)) Read(file, end);
        end.ThrowIfCancellationRequested();
        if (OperatingSystem.IsWindows())
        {
            if (LoadLibraryExW(Path.Combine(root, "libcef.dll"), 0, 0x1100) == 0) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            NativeLibrary.Load(Path.Combine(root, "EnbNext.Cef.dll"));
            AwaitOthers(StartLock, MostWait, end);
        }
        else
        {
            NativeLibrary.Load(Path.Combine(root, "libcef.so"));
            NativeLibrary.Load(Path.Combine(root, "libEnbNext.Cef.so"));
        }
    }

    // Those the browser opens: not the texts beside them, and of the languages only its own.
    internal static IEnumerable<string> Files(string root)
    {
        if (!Directory.Exists(root)) yield break; // the library that is not there says so
        foreach (string file in Directory.EnumerateFiles(root))
            if (Path.GetExtension(file) is not (".html" or ".txt" or ".json")) yield return file;
        string language = Path.Combine(root, "locales", "en-US.pak");
        if (File.Exists(language)) yield return language;
    }

    private static void Read(string file, CancellationToken end)
    {
        byte[] part = new byte[1 << 20];
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
            do end.ThrowIfCancellationRequested();
            while (stream.Read(part) > 0);
        }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException) { } // whoever needs it says what is wrong with it
    }

    // All programs of Chromium's start one after the other, and each waits for this without a limit.
    private const string StartLock = @"Local\ChromeProcessSingletonStartup!";
    private static readonly TimeSpan MostWait = TimeSpan.FromSeconds(30);

    /// <summary>Waits until no other program holds that lock.</summary>
    internal static void AwaitOthers(string name, TimeSpan limit, CancellationToken end)
    {
        if (!OperatingSystem.IsWindows() || !Mutex.TryOpenExisting(name, out var others)) return;
        using (others)
        {
            int which;
            try { which = WaitHandle.WaitAny([others, end.WaitHandle], limit); }
            catch (AbandonedMutexException) { which = 0; } // it ended without letting go, and now it is ours
            if (which == 0) others.ReleaseMutex();
            end.ThrowIfCancellationRequested();
            if (which != 0) throw new InvalidOperationException("Another program's browser is starting and does not come to an end.");
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern nint LoadLibraryExW(string path, nint file, uint flags);
}
