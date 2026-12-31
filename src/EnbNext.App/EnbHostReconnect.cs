using System.Text;
using EnbNext.Engine;
using EnbNext.Net7;

namespace EnbNext.App;

/// <summary>"/reconnect" leaves the session and logs the same account and the same character in again, so that the player lands wherever the server has him now; and when the server is 20 seconds late with a dock, a landing, a gate or a launch, one line of the chat says so and
/// offers it. <para>A new sector that says nothing more: retail's loading map stays up then; its proxy gives up after four times 250 seconds (00414860), and nobody can read or type meanwhile. See <see cref="SilentLoadMilliseconds"/>.</para> <para>The name and the password are
/// those of the game task, which gives them to the new login itself (<see cref="EnbGameTask.LogInAgain"/>); they are kept nowhere here. The character is found by its name, as in <see cref="EnbHostLaunch"/>.</para> <para>The new way to the server is looked for first and the old
/// one goes when it is there: the ported login cannot stand without a server (it ends the client, as retail's), so a server that does not answer is told in the chat, and the player stays where he is.</para></summary>
internal sealed unsafe class EnbHostReconnect(EnbHostNetwork network, Action<string>? log = null, Func<long>? clock = null) : IEnbOwnCommands
{
    internal const long StuckTransferMilliseconds = 20000;
    /// <summary>The client loads, and has been given nothing for so long: all repetitions of the proxy part are over long since (0x002C five times in 7.5 s, 0x004E ten times in 10 s, a missing number six times in 3 s, the login at a sector 20 times in 20 s). The way leads to the login then, as with a lost connection.</summary>
    internal const long SilentLoadMilliseconds = 60000;
    // The most one turn counts: while the client itself is busy nobody has waited for the server.
    private const long MostOfATurn = 1000;
    private const int Notice = 0x13;
    private static readonly Encoding s_letters = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;

    private readonly Func<long> _clock = clock ?? (static () => Environment.TickCount64);
    private EnbLoginTask? _seen;
    private string? _character;
    private bool _asked, _logsIn;
    private long _stuckNoticeStart = long.MinValue, _stuckCheck = long.MinValue, _silence, _frames = -1, _turnAt;

    /// <summary>From the command to the character, or to what went wrong.</summary>
    public bool Active => _asked || _logsIn;

    public bool Run(ReadOnlySpan<byte> line)
    {
        if (!Ascii.EqualsIgnoreCase(line.Trim(" \t\r\n"u8), "/reconnect"u8)) return false;
        _asked = true;
        return true;
    }

    /// <summary>Behind each turn of the kernel, on its thread. A turn in which nothing is asked and nothing is late makes nothing.</summary>
    public void Turn(EnbKernel kernel)
    {
        if (kernel.Front04 is EnbLoginTask login) Turn(login);
        else if (kernel.Front04 is EnbGameTask { Client78: { } client } game)
        {
            _seen = null;
            if (_asked) Leave(game, client);
            else if (!Silent(client)) Late(client);
        }
    }

    private void Turn(EnbLoginTask login)
    {
        if (_asked)
        {
            // The session was over before the server was found: the player is at the login already.
            _asked = false;
            network.ForgetRenewed();
        }
        if (_logsIn) Step(login);
        if (login.Mode24 != EnbLoginTask.ModeEnters || ReferenceEquals(login, _seen)) return;
        _seen = login;
        _character = EnbHostLaunch.NameOf(login, login.Slot1080);
    }

    private void Leave(EnbGameTask game, EnbSClient client)
    {
        switch (network.Renewed)
        {
            case EnbHostNetwork.Renewal.None when _character is null:
                _asked = false;
                Say(client, "Reconnect is not available for this session.");
                break;
            case EnbHostNetwork.Renewal.None:
                Say(client, $"Reconnecting {_character}...");
                network.Renew();
                break;
            case EnbHostNetwork.Renewal.Found:
                log?.Invoke("RECONNECT: the session goes, and the same character logs in again");
                _asked = false;
                _logsIn = true;
                network.Change();
                game.LogInAgain();
                break;
            case EnbHostNetwork.Renewal.NotFound:
                _asked = false;
                log?.Invoke("RECONNECT FAILED: " + network.WhyNot);
                Say(client, network.WhyNot.TrimEnd('.') + ". Type /reconnect to try again.");
                network.ForgetRenewed();
                break;
        }
    }

    // What goes wrong here ends at the login or at the characters, with the reason on the screen.
    private void Step(EnbLoginTask login)
    {
        switch (login.Mode24)
        {
            case EnbLoginTask.ModeLogsIn or EnbLoginTask.ModeWaits:
                return;
            case EnbLoginTask.ModeCharacters:
                int slot = EnbHostLaunch.Find(login, _character!);
                if (slot < 0) Tell(login, $"{_character} was not found on the account; choose a character.");
                else
                {
                    login.Slot1080 = slot;
                    login.Enter();          // without its galaxy he is told that, and stays with the characters
                }
                break;
            case EnbLoginTask.ModeLogin when login.Question34 is not { Open7C: true }:
                Tell(login, "The login was refused.");
                break;
        }
        _logsIn = false;
    }

    private static void Tell(EnbLoginTask login, string why)
    {
        if (login.Question34 is not { } question) return;
        question.Close();
        question.Ask("OK\0"u8, s_letters.GetBytes(why + "\0"), 0x140);
    }

    private static void Say(EnbSClient client, string text) => client.AddChatMessage(Notice, s_letters.GetBytes(text), false);

    // The time of the turns in which the client loads, since the last frame it was given. True: it goes to the login.
    private bool Silent(EnbSClient client)
    {
        long now = _clock(), frames = network.Frames, turn = Math.Clamp(now - _turnAt, 0, MostOfATurn);
        _turnAt = now;
        if (!client.IsLoading || client.IsConnectionLost || frames != _frames)
        {
            (_silence, _frames) = (0, frames);
            return false;
        }

        _silence += turn;
        if (_silence < SilentLoadMilliseconds) return false;
        _silence = 0;
        log?.Invoke("STUCK LOADING: the server has said nothing for a minute; back to the login");
        network.GiveUp(); // a lost connection from here on: the client leads to the login, and EnbHostWayBack tells him there
        return true;
    }

    // Once a second. One line for each transfer.
    private void Late(EnbSClient client)
    {
        if (network.ShouldAskTime()) client.SendRequestTime();
        long now = _clock();
        if (_stuckCheck != long.MinValue && now - _stuckCheck < 1000) return;
        _stuckCheck = now;
        if (network.Connection is not { } s || s.Awaited is Net7AwaitedAnswer.None or Net7AwaitedAnswer.Conversation || s.AwaitedMilliseconds < StuckTransferMilliseconds) return;
        long start = now - s.AwaitedMilliseconds;
        if (_stuckNoticeStart != long.MinValue && Math.Abs(start - _stuckNoticeStart) < 2000) return;
        _stuckNoticeStart = start;
        TellLate(client, s);
    }

    private void TellLate(EnbSClient client, Net7ConnectionSample s)
    {
        string what = s.Awaited switch
        {
            Net7AwaitedAnswer.Dock => "docked you",
            Net7AwaitedAnswer.Landing => "landed you",
            Net7AwaitedAnswer.Gate => "taken you through the gate",
            _ => "launched you from the station",
        };
        string cause = s.ServerAnswersWhileAwaiting switch
        {
            true => " It still answers otherwise, so the problem is on the server's side.",
            false => " It does not answer at all: your internet connection or the server may be down.",
            _ => "",
        };
        log?.Invoke($"STUCK TRANSFER: {s.Awaited} unanswered for {s.AwaitedMilliseconds} ms; server answers: {s.ServerAnswersWhileAwaiting?.ToString() ?? "unknown"}");
        // The client puts the loading map up when it asks (007992F0, 007993E0, 0074BA30), and under it nobody reads a line or types one. It comes again with the handoff, should that still come.
        if (!client.IsLoading) client.ResetLoadedMap();
        Say(client, $"The server has not {what} after {s.AwaitedMilliseconds / 1000} seconds.{cause} Type /reconnect to log in again.");
    }
}
