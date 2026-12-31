using System.Collections;
using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using EnbNext.Assets;
using Xunit.Sdk;

namespace EnbNext.Net7.Tests;

/// <summary>What Next's own windows and rules show and answer, against what was recorded (Fixed/&lt;class&gt;.txt): recorded while the client before the ported one still stood beside them and agreed. After a change that was meant, the record is made anew with
/// a run with ENB_FIXED_RECORD set and its difference is looked at like any other. A class whose tests call this has the attribute <see cref="NextFixedAttribute"/>.</summary> <remarks>A record is plain text: names, places, sizes, colours. A text that stands
/// nowhere in our own files (it is the game's) and pixels are there only as their size and a hash.</remarks>
internal static partial class NextFixed
{
    private const char Begin = '\u0001', End = '\u0002';
    /// <summary>So many lists and so many values of a test are written out; of a list behind them stands its hash alone, and the values behind them have one together: a mistake shows in the first ones too, and the files stay small.</summary>
    private const int WrittenLists = 4, WrittenLines = 500, WrittenValues = 80;
    private static readonly AsyncLocal<Run?> s_run = new();
    private static readonly ConcurrentDictionary<string, Record> s_records = new();
    private static readonly bool s_anew = Environment.GetEnvironmentVariable("ENB_FIXED_RECORD") == "1";

    /// <summary>What one test has said so far.</summary>
    private sealed class Run
    {
        public required MethodInfo Method { get; init; }
        public readonly List<string> Lines = [];
        public string[] Last = [];
        public int Lists, Elements, Values;
        public IncrementalHash? More;
    }

    /// <summary>These are as recorded.</summary>
    public static void Is(params object?[] values)
    {
        var run = Now();
        lock (run.Lines)
            foreach (var value in values)
            {
                string line = "- " + Say(value, 0);
                if (run.Values++ < WrittenValues) run.Lines.Add(line);
                else (run.More ??= IncrementalHash.CreateHash(HashAlgorithmName.SHA256)).AppendData(Encoding.UTF8.GetBytes(line + '\n'));
            }
    }

    /// <summary>It is as recorded, and goes on.</summary>
    public static T And<T>(T value)
    {
        Is(value);
        return value;
    }

    /// <summary>A list, such as the elements of a window, is as recorded; <paramref name="what"/> names it when it is not.</summary>
    public static void Shown(string what, IEnumerable<object?> lines)
    {
        var run = Now();
        string[] now = [.. lines.Select(static l => Say(l, 0))];
        lock (run.Lines)
        {
            // Most of a window is what it was a step ago: "=5" is five lines as they were in the last list.
            if (run.Lists++ >= WrittenLists || run.Elements >= WrittenLines)
            {
                run.Lines.Add($"* {Plain(what)} {now.Length} #{Hash(Encoding.UTF8.GetBytes(string.Join('\n', now)))}");
                return;
            }

            run.Lines.Add("> " + Plain(what));
            int same = 0, before = run.Lines.Count;
            for (int i = 0; i <= now.Length; i++)
            {
                if (i < now.Length && i < run.Last.Length && now[i] == run.Last[i]) { same++; continue; }
                if (same > 0) run.Lines.Add("  =" + same);
                same = 0;
                if (i < now.Length) run.Lines.Add("  " + now[i]);
            }

            run.Last = now;
            run.Elements += run.Lines.Count - before;
        }
    }

    private static Run Now() => s_run.Value ?? throw new XunitException("NextFixed: the class of this test has no [NextFixed]");

    internal static void Start(MethodInfo method) => s_run.Value = new Run { Method = method };

    internal static void Finish()
    {
        if (s_run.Value is not { } run) return;
        s_run.Value = null;
        if (run.Lines.Count == 0) return;
        if (run.More is { } more) run.Lines.Add($"- {run.Values - WrittenValues} more #{Convert.ToHexStringLower(more.GetHashAndReset().AsSpan(0, 6))}");
        string of = (run.Method.ReflectedType ?? run.Method.DeclaringType!).Name;
        s_records.GetOrAdd(of, static name => new Record(name)).Take(run.Method.Name, run.Lines, s_anew);
    }

    // ---- a value as a line

    internal static string Say(object? value, int depth)
    {
        switch (value)
        {
            case null: return "null";
            case Line line: return line.Text;
            case string s: return Begin + s + End;
            case bool or char or sbyte or byte or short or ushort or int or uint or long or ulong or nint or nuint: return string.Format(CultureInfo.InvariantCulture, "{0}", value);
            case float f: return Number(f);
            case double d: return Number(d);
            case Enum e: return e.ToString();
            case Type t: return t.Name;
            case EnbTextureImage picture: return $"picture {picture.Width}x{picture.Height} #{Hash(System.Runtime.InteropServices.MemoryMarshal.AsBytes(picture.Pixels.Span))}";
            case byte[] bytes: return $"{bytes.Length} bytes #{Hash(bytes)}";
            case ITuple tuple: return "(" + string.Join(", ", Enumerable.Range(0, tuple.Length).Select(i => Say(tuple[i], depth + 1))) + ")";
            case IDictionary map: return "{" + string.Join(", ", map.Keys.Cast<object>().Select(k => Say(k, depth + 1) + ": " + Say(map[k], depth + 1)).Order(StringComparer.Ordinal)) + "}";
            case IEnumerable many: return Many([.. many.Cast<object?>().Select(v => Say(v, depth + 1))]);
        }

        var type = value.GetType();
        bool holds = type.IsValueType || type.GetMethod("<Clone>$") is not null; // a struct or a record: all it has; anything else has a life of its own
        if (!holds || depth > 3) return type.Name;
        var parts = type.GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(static p => p.GetIndexParameters().Length == 0 && p.CanRead && p.GetMethod!.IsDefined(typeof(CompilerGeneratedAttribute)) && !Points(p.PropertyType)).Select(p => p.Name + " " + Say(p.GetValue(value), depth + 1))
            .Concat(type.GetFields(BindingFlags.Instance | BindingFlags.Public).Where(static f => !Points(f.FieldType)).Select(f => f.Name + " " + Say(f.GetValue(value), depth + 1)));
        return type.Name + "(" + string.Join(", ", parts) + ")";
    }

    private static bool Points(Type t) => t.IsPointer || t.IsFunctionPointer || t.IsByRefLike;
    private static string Many(string[] of) => of.Length <= 64 ? "[" + string.Join(", ", of) + "]" : $"{of.Length} of them #{Hash(Encoding.UTF8.GetBytes(string.Join('\n', of)))}";
    private static string Number(double v) => double.IsFinite(v) && Math.Abs(v) < 1e9 ? (Math.Round(v, 3) + 0.0).ToString("0.###", CultureInfo.InvariantCulture) : v.ToString("G6", CultureInfo.InvariantCulture);
    private static string Hash(ReadOnlySpan<byte> of) => Convert.ToHexStringLower(SHA256.HashData(of).AsSpan(0, 6));
    private static string Hidden(string s) => $"\"a text of {s.Length} #{Hash(Encoding.UTF8.GetBytes(s))}\"";
    private static string Plain(string s) => "\"" + s.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\0", "\\0").Replace("\r", "\\r").Replace("\"", "\\\"") + "\"";

    /// <summary>The line as it is written: a text that is ours in full, one of the game's as its hash.</summary>
    internal static string Written(string line, Func<string, bool> ours) => Texts(line, s => ours(s) ? Plain(s) : Hidden(s));

    /// <summary>The recorded line is this one, whichever way its texts were written.</summary>
    internal static bool Matches(string recorded, string line)
    {
        int at = 0, i = 0;
        while (i < line.Length)
        {
            if (line[i] == Begin)
            {
                int end = line.IndexOf(End, i);
                string s = line[(i + 1)..end], plain = Plain(s), hidden = Hidden(s);
                if (string.CompareOrdinal(recorded, at, plain, 0, plain.Length) == 0) at += plain.Length;
                else if (string.CompareOrdinal(recorded, at, hidden, 0, hidden.Length) == 0) at += hidden.Length;
                else return false;
                i = end + 1;
                continue;
            }

            if (at >= recorded.Length || recorded[at++] != line[i++]) return false;
        }

        return at == recorded.Length;
    }

    private static string Texts(string line, Func<string, string> with)
    {
        if (!line.Contains(Begin)) return line;
        var o = new StringBuilder();
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] != Begin) { o.Append(line[i]); continue; }
            int end = line.IndexOf(End, i);
            o.Append(with(line[(i + 1)..end]));
            i = end;
        }

        return o.ToString();
    }

    /// <summary>The record of one class: for each test the runs it had, one for each row of a theory. In which order they come does not matter, but each is there for one run only.</summary>
    internal sealed class Record
    {
        private readonly string _name, _path;
        private readonly Dictionary<string, List<string[]>> _runs = new(StringComparer.Ordinal);
        private readonly HashSet<string> _anew = [];
        private readonly HashSet<string[]> _had = [];
        private readonly Lock _lock = new();

        public Record(string name, string? folder = null)
        {
            (_name, _path) = (name, Path.Combine(folder ?? Path.Combine(Here(), "Fixed"), name + ".txt"));
            if (!File.Exists(_path)) return;
            List<string[]>? runs = null;
            List<string>? run = null;
            void Close() { if (run is not null) runs!.Add([.. run]); run = null; }
            foreach (string line in File.ReadAllLines(_path))
            {
                if (line.StartsWith("== ", StringComparison.Ordinal)) { Close(); _runs[line[3..]] = runs = []; }
                else if (line == "--") { Close(); run = []; }
                else run?.Add(line);
            }

            Close();
        }

        private static string Here([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

        public void Take(string test, List<string> lines, bool anew)
        {
            lock (_lock)
            {
                if (anew)
                {
                    if (_anew.Add(test)) _runs[test] = [];
                    _runs[test].Add([.. lines.Select(static l => Written(l, Ours))]);
                    Write();
                    return;
                }

                string how = $" To record what it is now: run {_name} with ENB_FIXED_RECORD=1";
                if (!_runs.TryGetValue(test, out var runs)) throw new XunitException($"{_name}.{test}: nothing is recorded.{how}");
                var open = runs.Where(r => !_had.Contains(r)).ToArray();
                if (open.FirstOrDefault(r => First(r, lines) < 0) is { } its) { _had.Add(its); return; }
                if (open.Length == 0) throw new XunitException($"{_name}.{test}: more runs than the {runs.Count} that are recorded.{how}");
                throw new XunitException(Why(test, open.MaxBy(r => First(r, lines))!, lines) + how);
            }
        }

        /// <summary>The first line in which they differ; -1: none.</summary>
        private static int First(IReadOnlyList<string> recorded, IReadOnlyList<string> now)
        {
            int n = Math.Min(recorded.Count, now.Count);
            for (int i = 0; i < n; i++) if (!Matches(recorded[i], now[i])) return i;
            return recorded.Count == now.Count ? -1 : n;
        }

        /// <summary>Which element of which list it is, with the lines written out that were as before.</summary>
        private string Why(string test, string[] recorded, List<string> now)
        {
            string[] a = Full(recorded), b = Full(now);
            int i = Math.Max(0, First(a, b)), head = Math.Min(i, b.Length - 1);
            while (head > 0 && !b[head].StartsWith("> ", StringComparison.Ordinal)) head--;
            string where = i > head && b[head].StartsWith("> ", StringComparison.Ordinal) && !(i < b.Length && b[i][0] is '-' or '*') ? $", {b[head][2..]}, element {i - head - 1}" : $", value {i}";
            return $"{_name}.{test}{where}:\n  recorded {(i < a.Length ? a[i][2..] : "nothing more")}\n  now      {(i < b.Length ? Texts(b[i][2..], Plain) : "nothing more")}\n";
        }

        private static string[] Full(IEnumerable<string> run)
        {
            List<string> all = [], last = [], list = [];
            foreach (string line in run)
            {
                if (line[0] == '>') { (last, list) = (list, []); all.Add(line); }
                else if (line[0] is '-' or '*') all.Add(line);
                else if (line.StartsWith("  =", StringComparison.Ordinal) && int.TryParse(line.AsSpan(3), out int same))
                    for (int i = 0; i < same; i++) { string was = list.Count < last.Count ? last[list.Count] : "  ?"; list.Add(was); all.Add(was); }
                else { list.Add(line); all.Add(line); }
            }

            return [.. all];
        }

        private void Write()
        {
            var o = new StringBuilder();
            foreach (var (test, runs) in _runs.OrderBy(static r => r.Key, StringComparer.Ordinal))
            {
                o.Append("== ").Append(test).Append('\n');
                foreach (var run in runs.OrderBy(static r => string.Join('\n', r), StringComparer.Ordinal))
                {
                    o.Append("--\n");
                    foreach (string line in run) o.Append(line).Append('\n');
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, o.ToString());
        }

        private static readonly Lazy<string> s_ours = new(static () =>
        {
            string tests = Here(), source = Path.Combine(tests, "..", "..", "src");
            string[] of = [tests, Path.Combine(source, "EnbNext.Engine"), Path.Combine(source, "EnbNext.App"), Path.Combine(source, "EnbNext.Client")];
            return string.Join('\n', of.SelectMany(static d => Directory.EnumerateFiles(d, "*.cs", SearchOption.TopDirectoryOnly)).Select(File.ReadAllText));
        });

        /// <summary>It stands in our own files already, or has no word in it.</summary>
        private static bool Ours(string s) => s.Split('\n').All(static part => part.Length < 3 || !part.Any(char.IsLetter) || s_ours.Value.Contains(part, StringComparison.Ordinal));
    }
}

/// <summary>The tests of this class say what they saw to <see cref="NextFixed"/>.</summary>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class NextFixedAttribute : BeforeAfterTestAttribute
{
    public override void Before(MethodInfo methodUnderTest) => NextFixed.Start(methodUnderTest);
    public override void After(MethodInfo methodUnderTest) => NextFixed.Finish();
}
