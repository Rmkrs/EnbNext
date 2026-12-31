using EnbNext.Installation;

namespace EnbNext.Net7.Tests;

/// <summary>No test writes into the player's own folder of Next (%LOCALAPPDATA%\EnbNext, and EnbNext in his documents and his music), whatever it forgets: in a test process there is none, and whoever asks for one of the defaults
/// (<see cref="EnbOwnPlaces"/>) gets a fault that says so. A test gives what it runs a folder of its own; one that wants to see the defaults themselves, or runs what has no other way in, says for how long they lie elsewhere
/// (<see cref="At"/>). Who asked is counted too, for much of the client goes on behind a fault: when the last test has ended the run is red with all who asked (<see cref="EnbTestRun"/>).</summary>
public static class EnbTestOwnPlaces
{
    private static readonly object s_turn = new();
    private static readonly HashSet<string> s_asked = [];
    [ThreadStatic] private static bool t_expected;

    /// <summary>Who has asked, from the inside to the outside.</summary>
    public static string[] Asked { get { lock (s_asked) return [.. s_asked]; } }

    internal static void Refuse() => EnbOwnPlaces.Elsewhere = Refused;

    private static string Refused(Environment.SpecialFolder folder)
    {
        if (!t_expected)
        {
            var way = new System.Diagnostics.StackTrace(1).GetFrames().Select(static f => f.GetMethod()).Where(static m => m?.DeclaringType?.FullName is { } type && type.StartsWith("EnbNext.", StringComparison.Ordinal) && !type.Contains("OwnPlaces", StringComparison.Ordinal));
            lock (s_asked) s_asked.Add(folder + ": " + string.Join(" < ", way.Take(12).Select(static m => m!.DeclaringType!.Name + "." + m.Name)));
        }

        throw new EnbOwnPlaceRefusedException("This test asks for the player's own folder (" + folder + "). Give what it runs a folder of the test, or use EnbTestOwnPlaces.At.");
    }

    /// <summary>For the tests of the refusal itself: what asks on this thread meanwhile is meant, and not counted.</summary>
    public static void Expected(Action asks)
    {
        t_expected = true;
        try { asks(); }
        finally { t_expected = false; }
    }

    /// <summary>Until the end of it the three folders of the player are Local, Documents and Music below this one. On one thread, one test after the other.</summary>
    public static IDisposable At(string folder)
    {
        Monitor.Enter(s_turn);
        var before = EnbOwnPlaces.Elsewhere;
        EnbOwnPlaces.Elsewhere = kind => Path.Combine(folder, kind switch { Environment.SpecialFolder.LocalApplicationData => "Local", Environment.SpecialFolder.MyDocuments => "Documents", Environment.SpecialFolder.MyMusic => "Music", _ => Refused(kind) });
        return new Until(before);
    }

    private sealed class Until(Func<Environment.SpecialFolder, string>? before) : IDisposable
    {
        public void Dispose()
        {
            EnbOwnPlaces.Elsewhere = before;
            Monitor.Exit(s_turn);
        }
    }
}

/// <summary>A test asked for a folder of the player. It is a kind of its own, so that nothing takes it for a disk that is full.</summary>
public sealed class EnbOwnPlaceRefusedException(string message) : Exception(message);
