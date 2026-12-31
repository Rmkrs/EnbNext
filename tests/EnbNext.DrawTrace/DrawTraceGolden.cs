namespace EnbNext.DrawTrace;

/// <summary>Compares a recorded trace with tests/golden/draw-trace/&lt;scene&gt;.trace. With ENB_DRAWTRACE_UPDATE=1 the
/// golden is written instead. Every call reads or writes the file; nothing is kept.</summary>
public static class DrawTraceGolden
{
    public static string GoldenPath(string scene)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "EnbNext.slnx")))
                return Path.Combine(dir.FullName, "tests", "golden", "draw-trace", scene + ".trace");
        throw new InvalidOperationException("No folder holding EnbNext.slnx above the test assembly.");
    }

    public static void AssertMatches(DrawTraceFile actual)
    {
        string path = GoldenPath(actual.Scene);
        if (Environment.GetEnvironmentVariable("ENB_DRAWTRACE_UPDATE") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, actual.Write(), new System.Text.UTF8Encoding(false));
            return;
        }
        if (!File.Exists(path))
            throw new DrawTraceMismatchException($"No golden draw trace at {path} (record it with ENB_DRAWTRACE_UPDATE=1).");
        var expected = DrawTraceFile.Parse(File.ReadAllText(path));
        if (DrawTraceComparer.FirstDifference(expected, actual) is { } difference)
            throw new DrawTraceMismatchException($"{actual.Scene}: {difference} ({path})");
    }
}

/// <summary>A recorded trace that does not match its golden.</summary>
public sealed class DrawTraceMismatchException(string message) : Exception(message);
