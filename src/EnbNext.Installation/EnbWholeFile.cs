using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EnbNext.Installation;

/// <summary>THE ONE PLACE that writes a small file of the player's of Next's own: beside it, on the disk, and then moved into its place. Whoever reads it at any moment, and whenever this process ends, it is the one before or the new one, never
/// empty and never a part. One that is there and cannot be read is not written over without a copy beside it, and the player hears of that. (EnbOwnFile and EnbPlayerFolder of the client do the same for files whose single values several clients change.)</summary>
public static class EnbWholeFile
{
    /// <summary>Behind the name of the copy.</summary>
    public const string Damaged = ".damaged";
    // Somebody who reads it does not let it be replaced, unless he says so; nobody reads for long.
    private const long Patience = 500;
    private static readonly ConcurrentQueue<string> s_words = new();

    /// <summary>What the player is to be told, once.</summary>
    public static bool TakeWord(out string? word) => s_words.TryDequeue(out word);

    /// <summary>That file could not be read, and there is another one now.</summary>
    public static void TellDamaged(string path) => s_words.Enqueue(Path.GetFileName(path) + " could not be read and was begun anew. The old one is beside it as " + Path.GetFileName(path) + Damaged + ".");

    /// <summary>What JSON there is to be, with its folder. An exception (IOException, UnauthorizedAccessException): the one before is there, as it was.</summary>
    public static void Write(string path, string json)
    {
        using var alone = Alone(path);
        bool damaged = Read(path) is { } there && KindOf(there) != KindOf(json);
        if (damaged) File.Copy(EnbPathCase.Resolve(path), EnbPathCase.Resolve(path) + Damaged, true); // perhaps something can still be made of it
        Replace(path, Encoding.UTF8.GetBytes(json));
        if (damaged) TellDamaged(path);
    }

    // Zeros, a part, or something else altogether is not of the kind that is written.
    private static JsonValueKind KindOf(string text)
    {
        try
        {
            using var all = JsonDocument.Parse(text);
            return all.RootElement.ValueKind;
        }
        catch (JsonException) { return JsonValueKind.Undefined; }
    }

    /// <summary>The whole of it, whoever writes it at this moment; null: it is not there.</summary>
    public static string? Read(string path)
    {
        long until = Environment.TickCount64 + Patience;
        while (true)
            try
            {
                using var text = new StreamReader(new FileStream(EnbPathCase.Resolve(path), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
                return text.ReadToEnd();
            }
            catch (Exception fault) when (fault is FileNotFoundException or DirectoryNotFoundException) { return null; }
            catch (Exception fault) when (fault is IOException or UnauthorizedAccessException && Environment.TickCount64 < until) { Thread.Sleep(2); }
    }

    /// <summary>Until that is disposed of, on the same thread, no other client of the player writes that file: whoever changes a part of it reads it behind this, and then writes.</summary>
    public static IDisposable Alone(string path)
    {
        string name = Path.GetFullPath(path);
        var one = new Mutex(false, "EnbNext-whole-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(OperatingSystem.IsWindows() ? name.ToUpperInvariant() : name)), 0, 8));
        try
        {
            if (!one.WaitOne(TimeSpan.FromSeconds(2)))
            {
                one.Dispose();
                throw new IOException("Another client writes " + Path.GetFileName(path) + " and does not come to an end.");
            }
        }
        catch (AbandonedMutexException) { } // one ended in the middle: the file is the old one, whole

        return new Held(one);
    }

    private sealed class Held(Mutex one) : IDisposable
    {
        public void Dispose()
        {
            one.ReleaseMutex();
            one.Dispose();
        }
    }

    /// <summary>These bytes, whatever is there.</summary>
    public static void Replace(string path, ReadOnlySpan<byte> bytes)
    {
        path = Path.GetFullPath(EnbPathCase.Resolve(path));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string beside = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(beside, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes);
                file.Flush(true); // else a PC that goes off can leave the name with zeros behind it
            }

            long until = Environment.TickCount64 + Patience;
            while (true)
                try
                {
                    File.Move(beside, path, true);
                    return;
                }
                catch (Exception fault) when (fault is IOException or UnauthorizedAccessException && Environment.TickCount64 < until) { Thread.Sleep(2); }
        }
        catch
        {
            try { File.Delete(beside); }
            catch (Exception fault) when (fault is IOException or UnauthorizedAccessException) { }
            throw;
        }
    }
}
