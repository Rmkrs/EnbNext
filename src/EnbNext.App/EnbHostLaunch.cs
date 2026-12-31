using System.Security.Cryptography;
using System.Text;
using EnbNext.Engine;

namespace EnbNext.App;

/// <summary>What the launch arguments of Next (<see cref="StartupLogin"/>: a saved account and a character, or a member of a group) make of the ported login: it logs in by itself and goes into the game with that character. When it cannot,
/// the player is told, and the answer ends the client. Retail's arguments are not offered: -PASSWORD would show the password to every program (EnbCommandLineIterator.Arguments stays without it).</summary> <param name="login">An account by
/// its name and a character.</param> <param name="endsClient">False: the player started it at the login, and is there again when it fails.</param> <param name="failed">Hears why it ended, for the log and the client that started this one;
/// no name in it but the server's own words.</param>
internal sealed unsafe class EnbHostLaunch(StartupLogin login, Action<string>? failed = null, bool endsClient = true)
{
    /// <summary>Its end is the client's.</summary>
    public bool EndsClient => endsClient;

    private static readonly Encoding s_letters = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;   // what the boxes of the ported client hold

    /// <summary>The first mode of the login task: straight to the server, without the login window.</summary>
    public static int FirstMode(EnbHostLaunch? launch) => launch is null ? EnbLoginTask.ModeLogin : EnbLoginTask.ModeLogsIn;

    /// <summary>It is not in the game yet, and nothing went wrong.</summary>
    public bool Active { get; private set; }
    /// <summary>One login is by the arguments; those behind it are the player's.</summary>
    public bool Begun { get; private set; }

    /// <summary>Behind the making of the task, before its first turn. The password of the account as it is saved, or empty; the copy made of it here is cleared.</summary>
    public void Begin(EnbLoginTask task, ReadOnlySpan<char> password)
    {
        Active = Begun = true;
        if (login.Error is { } error)
        {
            End(task, error);
            return;
        }
        if (password.IsEmpty)
        {
            End(task, "No saved game password for this account. Log in with Remember login first.");
            return;
        }
        Set(login.Username, task.SetUserName);
        Set(password, task.SetPassword);
    }

    private delegate void Setter(byte* text);

    private static void Set(ReadOnlySpan<char> text, Setter set)
    {
        Span<byte> bytes = stackalloc byte[text.Length + 1];
        try
        {
            s_letters.GetBytes(text, bytes);
            bytes[^1] = 0;
            fixed (byte* p = bytes) set(p);
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    /// <summary>Behind each turn of the task.</summary>
    public void Step(EnbLoginTask task)
    {
        if (!Active) return;
        switch (task.Mode24)
        {
            case EnbLoginTask.ModeLogsIn or EnbLoginTask.ModeWaits:
                return;
            case EnbLoginTask.ModeCharacters:
                Enter(task);
                return;
            case EnbLoginTask.ModeEnters:
                Active = false;
                return;
            case EnbLoginTask.ModeLogin:
                End(task, task.Question34 is { Open7C: true } ? null : "The login was refused.");       // else the server's words are on the screen
                return;
            default:
                (Active, Ended) = (false, true); // the server is gone, or the player: that is told already
                failed?.Invoke("The login ended.");
                return;
        }
    }

    private void Enter(EnbLoginTask task)
    {
        int slot = Find(task, login.Character);
        if (slot < 0)
        {
            End(task, "Character not found on this account.");
            return;
        }
        task.Slot1080 = slot;
        task.TutorialCompleted = true;      // as the screen of the characters does (0055D2DE)
        task.Enter();
        if (task.Mode24 == EnbLoginTask.ModeEnters) Active = false;
        else End(task, null);           // its galaxy is not there: said
    }

    /// <summary>The name and the second name of the character in that place, as the screen of the characters shows them; empty without one.</summary>
    internal static string NameOf(EnbLoginTask task, int slot)
    {
        if (!task.HasCharacter(slot)) return "";
        Span<byte> name = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
        name.Clear();
        fixed (byte* p = name) EnbClientAvatarData.FullName(task.LooksOf(slot), p);
        int length = name.IndexOf((byte)0);
        return s_letters.GetString(name[..(length < 0 ? name.Length : length)]);
    }

    /// <summary>The number of an account, a character or a session as the server means it and as it stands in Next's files: retail's client keeps the bytes of each half as they came (0086EDB0). And back.</summary>
    internal static ulong NumberOf(ulong kept) => (ulong)System.Buffers.Binary.BinaryPrimitives.ReverseEndianness((uint)(kept >> 32)) << 32 | System.Buffers.Binary.BinaryPrimitives.ReverseEndianness((uint)kept);

    /// <summary>A C text as the boxes hold it; empty without one.</summary>
    internal static string TextOf(byte* text) => text == null ? "" : s_letters.GetString(System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text));

    /// <summary>The place of the character with that name, whatever the case; -1 without one, and when two have it (StartupLogin.Resolve).</summary>
    internal static int Find(EnbLoginTask task, string character)
    {
        int found = -1;
        for (int slot = 0; slot < EnbLoginTask.Slots; slot++)
        {
            if (!task.HasCharacter(slot) || !NameOf(task, slot).Equals(character, StringComparison.OrdinalIgnoreCase)) continue;
            if (found >= 0) return -1;
            found = slot;
        }
        return found;
    }

    /// <summary>The login by the arguments has ended and has said why: its answer ends the client.</summary>
    public bool Ended { get; private set; }

    /// <summary>The client had a fault and is back at the login: that login is the player's, and its end not the client's.</summary>
    public void Leave() => (Active, Begun, Ended) = (false, true, false);

    // The player reads why, and the client ends with the answer.
    private void End(EnbLoginTask task, string? why)
    {
        (Active, Ended) = (false, true);
        if (why is not null && task.Question34 is { } question)
        {
            question.Close();
            question.Ask("OK\0"u8, Encoding.ASCII.GetBytes(why + "\0"), 0x140);
        }
        task.Mode24 = EnbLoginTask.ModeError;
        failed?.Invoke(why ?? "The server refused it.");
    }
}
