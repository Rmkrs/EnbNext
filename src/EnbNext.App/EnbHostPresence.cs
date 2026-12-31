using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>What Discord is told about, asked of the ported client on the thread of its turns. A text that has not changed is the same object again, so that nothing is made for the question.</summary>
internal interface IEnbPresentClient
{
    /// <summary>A character is on its way into its first sector or plays, also between two sectors. False: the login, the characters, or the session is over.</summary>
    bool IsPlaying { get; }
    /// <summary>A sector or a station is there, and nothing is loaded.</summary>
    bool IsThere { get; }
    /// <summary>The name of the sector or station.</summary>
    string? Place { get; }
    bool IsDocked { get; }
    /// <summary>The three levels together.</summary>
    int Level { get; }
    /// <summary>"Terran Trader".</summary>
    string? Class { get; }
    string? Name { get; }
}

/// <summary>What a player shows his friends on Discord while the ported client plays, as the client before it did. Off unless the player
/// chose it, and the name of the character is a choice of its own; when it is off, nothing of Discord is made or looked for. The time counts from the first sector of the session on, and a change of sector shows the last place until the
/// next one is there. Nothing is made while nothing changes.</summary>
/// <param name="options">What the player chose, as it is now.</param>
/// <param name="connect">Makes the way to Discord, when there is something to show for the first time.</param>
/// <param name="milliseconds">A clock that only goes on.</param>
/// <param name="seconds">Since 1970, for Discord.</param>
internal sealed class EnbHostPresence(IEnbPresentClient client, Func<EnbDiscordPresenceOptions?> options, Func<DiscordPresenceClient> connect, Func<long> milliseconds, Func<long> seconds)
{
    private const int Each = 1000;

    private DiscordPresenceClient? _discord;
    private DiscordPresenceActivity? _own;
    private long _next = long.MinValue;
    private long? _since;
    private string? _place, _class, _name;
    private bool _docked, _ended;
    private int _level;

    /// <summary>Several clients of one player show themselves as one. It gets this one's (null: nothing to show) and says what is shown. Null: this one alone.</summary>
    public Func<DiscordPresenceActivity?, DiscordPresenceActivity?>? Together { get; set; }

    /// <summary>Where the player was last, also between two sectors; null before the first.</summary>
    public string? Place => string.IsNullOrWhiteSpace(_place) ? null : _place;

    /// <summary>Behind each turn of the kernel; it looks once a second.</summary>
    public void Turn()
    {
        long now = milliseconds();
        if (now < _next) return;
        _next = now + Each;
        Update();
    }

    /// <summary>At once: the player changed the options.</summary>
    public void Update()
    {
        if (_ended) return;
        var shown = Own();
        if (Together is { } together) shown = together(shown);
        if (shown is null && _discord is null) return;
        (_discord ??= connect()).SetActivity(shown);        // the same again is nothing
    }

    private DiscordPresenceActivity? Own()
    {
        if (!client.IsPlaying)
        {
            _since = null;
            _place = null;
            return null;
        }
        if (client.IsThere)
        {
            _since ??= seconds();
            if (client.Place != _place || client.Class != _class || client.IsDocked != _docked || client.Level != _level)
            {
                (_place, _class, _docked, _level) = (client.Place, client.Class, client.IsDocked, client.Level);
                _own = null;
            }
        }
        if (_since is not { } since || Place is not { } place || options() is not { Enabled: true } chosen) return null;
        string? name = chosen.IncludeCharacterName ? client.Name : null;
        if (name != _name) (_name, _own) = (name, null);
        return _own ??= DiscordPresenceActivity.Create(place, _docked, _class ?? "", (ulong)Math.Max(0, _level), _name, since);
    }

    /// <summary>The way to Discord ends now, and what is shown goes; when there is something to show again another one is made.</summary>
    public Task Part()
    {
        var old = _discord;
        _discord = null;
        return old?.DisposeAsync().AsTask() ?? Task.CompletedTask;
    }

    /// <summary>The client ends: Discord shows nothing any more. The task is over when Discord has heard it, after two seconds at most; nobody has to wait for it.</summary>
    public Task End()
    {
        _ended = true;
        return Part();
    }
}
