using System.Security.Cryptography;
using System.Text;

namespace EnbNext.Installation;

/// <summary>A file that other programs have too: read whole or not at all, and waited for.</summary>
public static class EnbDisk
{
    public enum Found { Nothing, Whole, Held }
    // Bytes only of a whole one. Open for no longer than the reading takes: retail cannot write while anybody has the file open.
    public static Found Look(string path, TimeSpan patience, out byte[]? bytes, out Exception? why, Action<string>? opened = null)
    {
        bytes = null;
        why = null;
        var since = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            try
            {
                byte[] all;
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    opened?.Invoke(path);
                    all = new byte[file.Length];
                    file.ReadExactly(all);
                }
                if (all.AsSpan().IndexOfAnyExcept((byte)0) < 0) return Found.Nothing;
                bytes = all;
                return Found.Whole;
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { return Found.Nothing; }
            catch (Exception ex) when (IsOfTheDisk(ex)) { why = ex; }
            if (since.Elapsed >= patience) return Found.Held;
            Thread.Sleep(5);
        }
    }

    /// <summary>A scanner opens each new file as soon as it is closed. It would have it open behind the move too, and retail, which lets nobody else open a file it writes, would be refused as long (measured: up to 17 ms; behind this wait one).</summary>
    public static void UntilFree(string path, TimeSpan patience)
    {
        var since = System.Diagnostics.Stopwatch.StartNew();
        while (true)
            try
            {
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return;
            }
            catch (Exception ex) when (IsOfTheDisk(ex))
            {
                if (since.Elapsed >= patience) return; // the move goes all the same
                Thread.Sleep(1);
            }
    }

    public static bool IsOfTheDisk(Exception ex) => ex is IOException or UnauthorizedAccessException or System.Security.SecurityException;

    public static (DateTime, long) Stamp(string path)
    {
        var file = new FileInfo(path);
        return file.Exists ? (file.LastWriteTimeUtc, file.Length) : default;
    }

    public static string Hash(string path)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path)), 0, 4);
}
