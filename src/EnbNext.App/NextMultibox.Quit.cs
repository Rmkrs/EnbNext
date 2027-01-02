using EnbNext.Engine;
using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>Another of the player's own clients leaves the game: it is asked to, and presses its own "Quit to Desktop"; the server lets it go as ever. No program is ended from outside: of one that does not answer the player is told.</summary>
internal sealed partial class NextMultibox
{
    private const string LeaveGame = "leaveGame", LeaveAnswer = "leaveAnswer";

    /// <summary>So long the other client may take to answer, and so long the server may take to let it go (milliseconds).</summary>
    public const uint LeaveAnswerTime = 5000, LeaveTime = 15000;

    private sealed record Leaver(Guid Instance, string Name, long Since, Task<bool> Order, bool IsLeaving = false);
    private readonly List<Leaver> _leavers = [];

    /// <summary>A line of the chat for the player.</summary>
    public Action<string>? TellPlayer { get; set; }

    /// <summary>The clock that all clients of this PC share.</summary>
    internal Func<long> LeaveClock = static () => Environment.TickCount64;

    public bool IsLeaving(Guid instance) => _leavers.Exists(l => l.Instance == instance);

    /// <summary>False: that character is not there any more, or is on his way out already.</summary>
    public bool AskToLeave(MultiboxState who)
    {
        if (Bus is not { } bus || !Options.Enabled || who.Instance == Instance || IsLeaving(who.Instance) || (Context ?? StationContext) is not { } here) return false;
        foreach (var peer in bus.Peers)
        {
            if (peer.Instance != who.Instance || peer.Avatar != who.Avatar || peer.Server != Pilot.Server) continue;
            var order = new EnbMultiboxInput(Guid.NewGuid(), LeaveGame, who.Avatar, here) { Text = LeaveClock().ToString(System.Globalization.CultureInfo.InvariantCulture) };
            _leavers.Add(new(peer.Instance, peer.Name, LeaveClock(), SendNote(bus, peer.Instance, order)));
            return true;
        }
        return false;
    }

    private void HearOfLeaving(MultiboxState? from, string action, EnbMultiboxInput? input)
    {
        if (from is null || from.Server != Pilot.Server || input is null) return;
        if (action == LeaveGame)
        {
            // One that stood still reads it late: the player has been told by then that it runs on.
            if (!long.TryParse(input.Text, System.Globalization.CultureInfo.InvariantCulture, out long asked) || LeaveClock() - asked is < 0 or >= LeaveAnswerTime) return;
            bool leaves = IsThere && input.Target == client.PlayerObjectId;
            _words.Enqueue((new(Guid.NewGuid(), LeaveAnswer, leaves ? 1u : 0u, input.Context), from.Instance));
            if (leaves) ((IEnbInterfaceClient)client).LogOff0074BB50(1); // as the button of its own
            return;
        }
        int at = _leavers.FindIndex(l => l.Instance == from.Instance);
        if (at < 0) return;
        if (input.Target != 0)
        {
            _leavers[at] = _leavers[at] with { IsLeaving = true, Since = LeaveClock() };
            return;
        }
        _leavers.RemoveAt(at);
        TellPlayer?.Invoke(from.Name + " cannot quit right now. Try again in a moment.");
    }

    private void LookAtLeaving()
    {
        for (int i = _leavers.Count - 1; i >= 0; i--)
        {
            var one = _leavers[i];
            bool isGone = true;
            if (Bus is { } bus)
                foreach (var peer in bus.Peers) isGone &= peer.Instance != one.Instance;
            long waited = LeaveClock() - one.Since;
            bool failed = !one.IsLeaving && one.Order.IsCompleted && !(one.Order.IsCompletedSuccessfully && one.Order.Result);
            if (!isGone && !failed && waited < (one.IsLeaving ? LeaveTime : LeaveAnswerTime)) continue;
            _leavers.RemoveAt(i);
            if (isGone) continue;
            TellPlayer?.Invoke(one.IsLeaving ? "The server has not let " + one.Name + " go yet. That client is still running." : one.Name + "'s client does not answer. It is still running; nothing was closed.");
        }
    }
}
