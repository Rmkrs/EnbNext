namespace EnbNext.App;

/// <summary>Not in the original client: several clients of one player show themselves on Discord as one, when he wants that (<see cref="EnbNext.Presentation.EnbMultiboxOptions.CombinePresence"/>), with a lease and what the clients tell each other: the one
/// that has the lease shows all of them, the others show nothing. Once a second (<see cref="EnbHostPresence.Together"/>); nothing is made while nothing is another.</summary> <param name="box">The player's other clients; null: no session.</param> <param
/// name="place">Where this one was last.</param> <param name="directory">Where the clients find each other, and the lease.</param> <param name="part">This client's way to Discord ends.</param> <param name="milliseconds">A clock that only goes on.</param>
internal sealed class NextSharedPresence(Func<NextMultibox?> box, Func<string?> place, string directory, Func<Task> part, Func<long> milliseconds)
{
    /// <summary>A lease that another client has is asked for again only then.</summary>
    internal const long Again = 5000;

    private readonly List<(string Sector, DiscordPresenceActivity Presence)> _others = [];
    private FileStream? _lease;
    private long _next = long.MinValue;
    private Task _gone = Task.CompletedTask;
    private (DiscordPresenceActivity? Single, string Sector, MultiboxState[]? Peers) _of;
    private DiscordPresenceActivity? _all;

    internal bool Shows => _lease is not null;

    /// <summary>What this client shows, of what it would show alone.</summary>
    public DiscordPresenceActivity? Show(DiscordPresenceActivity? single)
    {
        var now = box();
        if (now is not null) now.Presence = single; // the others hear it
        if (!_gone.IsCompleted) return null;
        if (single is null || now is not { Bus: { } bus, Options.CombinePresence: true })
        {
            LetGo();
            return _gone.IsCompleted ? single : null;
        }

        if (_lease is null)
        {
            if (milliseconds() < _next) return null;
            _lease = MultiboxPeer.TryAcquirePresenceLease(directory);
            if (_lease is null)
            {
                _next = milliseconds() + Again;
                return null;
            }
        }

        string sector = place() ?? "";
        var peers = bus.Peers;
        if (ReferenceEquals(_of.Single, single) && ReferenceEquals(_of.Peers, peers) && _of.Sector == sector) return _all;
        _of = (single, sector, peers);
        _others.Clear();
        foreach (var peer in peers) if (peer is { CombinePresence: true, Presence: { } shown }) _others.Add((peer.Sector, shown));
        return _all = DiscordPresenceActivity.Combine(single, sector, _others);
    }

    // First its own goes from Discord, then another client may have the lease.
    private void LetGo()
    {
        _next = long.MinValue;
        if (_lease is not { } lease) return;
        _lease = null;
        (_of, _all) = (default, null);
        _gone = Free(part(), lease);
    }

    private static async Task Free(Task gone, FileStream lease)
    {
        try { await gone.ConfigureAwait(false); }
        catch (Exception fault) when (fault is IOException or OperationCanceledException or ObjectDisposedException) { } // Discord went first
        finally { lease.Dispose(); }
    }

    /// <summary>The client ends, and with it its way to Discord.</summary>
    public Task End()
    {
        LetGo();
        return _gone;
    }
}
