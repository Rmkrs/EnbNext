using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using EnbNext.Client.Models;
using EnbNext.Engine;

namespace EnbNext.App;

/// <summary>A group of characters that play together, as SdlApplication.Groups.cs has it: the client in which the group was started starts one more for each of the others (--group, --member, --server, --launch-pipe) and logs in with the first itself; each of the others tells
/// it over its pipe (<see cref="GroupLaunchReporter"/>) when it is in the game, has left, or could not get there.</summary>
internal sealed class EnbHostGroupLaunch : IEnbHostFeature, INextGroupLaunch
{
    /// <summary>What it has of the program.</summary>
    internal sealed record Places
    {
        public required string Groups { get; init; }
        public required string Accounts { get; init; }
        public required Func<string, string?> Secret { get; init; }
        /// <summary>One more client, with these arguments; null: it has no process (tests).</summary>
        public required Func<string[], Process?> Start { get; init; }
        /// <summary>--logs: the others have it too.</summary>
        public bool Logs { get; init; }
        public required Action<string> Log { get; init; }
        /// <summary>No update of the game's files is in the way; from then on this client plays, and the others, which it starts, look for none.</summary>
        public Func<bool> MayLogIn { get; init; } = static () => true;
    }

    private readonly Places _places;
    private SavedGameAccount[] _accounts = [];
    private bool _waits;
    private (SavedLoginGroup Group, SavedGameAccount[] Accounts)? _next;
    private GroupLaunchReporter? _reporter;
    private Task _told = Task.CompletedTask;
    private EnbSClient? _client;
    private bool _online;

    public EnbHostGroupLaunch(Places places) => _places = places;

    /// <summary>The login of this client, with the password that is cleared behind it.</summary>
    public Action<EnbHostLaunch, char[]>? LogIn { get; set; }

    /// <summary>Who of the group is where, in the client that has started it; null: it has started none. The thread of the client alone.</summary>
    public GroupLaunchSession? Launch { get; private set; }

    /// <summary>The group and the member that this client is; null: it logged in by itself.</summary>
    public (Guid Group, Guid Member)? Launched { get; private set; }

    public bool Runs => Launch?.Members.Any(static m => m.State is "Online" or "Starting") == true;

    // ---- by the arguments

    /// <summary>What --group means: the login of the member, or that of the first one, whose client then starts the others with its first turn. What is missing is said by a login that is refused.</summary>
    /// <param name="whole">He is no member of a launch that runs: when his login fails the player is at the login, and the client does not end.</param>
    public StartupLogin Take(StartupLogin login, out bool whole)
    {
        whole = login.Member == Guid.Empty;
        bool found = false;
        if (login.Pipe.Length != 0)
        {
            var reporter = _reporter = new(login.Pipe, login.Member);
            _told = Task.Run(reporter.ConnectAsync);
        }

        try
        {
            var store = new SavedGroupStore(_places.Groups);
            store.Load();
            var group = store.Groups.FirstOrDefault(g => g.Id.ToString() == login.Group || SavedAccountStore.Same(g.Name, login.Group) && SavedAccountStore.Same(g.Server, login.Server)) ?? throw new IOException("Saved group not found.");
            found = true;
            var member = whole ? group.Members[0] : group.Members.FirstOrDefault(m => m.Id == login.Member) ?? throw new IOException("Saved group member not found.");
            _accounts = EnbHostGroups.Validate(group, _places.Accounts, _places.Secret);
            Launched = (group.Id, member.Id);
            if (whole)
            {
                Launch = new GroupLaunchSession(group);
                Launch.Begin(0);
                _waits = true;
            }

            return LoginOf(group, member);
        }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or OperationCanceledException)
        {
            whole &= found; // else there is nothing to go back to
            return StartupLogin.Refused(fault is JsonException ? "Saved groups could not be read." : fault.Message);
        }
    }

    private StartupLogin LoginOf(SavedLoginGroup group, SavedGroupMember member) => StartupLogin.ForMember(_accounts.Single(a => a.Id == member.AccountId).Login, member.Character, group.Server);

    // ---- from the login screen

    /// <summary>All of them: the others' clients are started first, then this one logs in. While the game's files are looked at or brought up to date it waits: a program that starts anew behind that would have started them twice.</summary>
    public void Start(SavedLoginGroup group, SavedGameAccount[] accounts)
    {
        if (Runs || LogIn is null) return;
        Leave();
        _next = (group, accounts);
        Go();
    }

    /// <summary>The player presses the login for one account while a group still waits: it is that one he wants.</summary>
    public void Forget() => _next = null;

    private void Go()
    {
        if (_next is not { } next || LogIn is not { } logIn || !_places.MayLogIn()) return;
        _next = null;
        (var group, _accounts) = next;
        Launch = new GroupLaunchSession(group);
        Launch.Begin(0);
        StartOthers();
        var login = LoginOf(group, group.Members[0]);
        Launched = (group.Id, group.Members[0].Id);
        logIn(new EnbHostLaunch(login, Failed, endsClient: false), _places.Secret(AccountSecretStore.GameKey(group.Server, login.Username))?.ToCharArray() ?? []);
    }

    /// <summary>The player logs in himself, with one account: what he started before is no longer this client's; the others play on.</summary>
    public void Leave()
    {
        Launch?.Dispose();
        Launch = null;
        Launched = null;
        _waits = false;
        if (_reporter is not null) Tell(null);
    }

    private void StartOthers()
    {
        _waits = false;
        for (int i = 1; i < Launch!.Members.Length; i++) StartOther(i);
    }

    /// <summary>One of the others, for the first time or again; one that still runs is left alone.</summary>
    public void StartOther(int index)
    {
        if (Launch is not { } launch || index <= 0 || index >= launch.Members.Length) return;
        if (!launch.Begin(index))
        {
            launch.Report(index, launch.Members[index].State, "Close this offline client before launching it again.");
            return;
        }

        try
        {
            string pipe = launch.Listen(index);
            string[] args = ["--group", launch.Group.Id.ToString(), "--member", launch.Members[index].Definition.Id.ToString(), "--server", launch.Group.Server, "--launch-pipe", pipe];
            if (_places.Start(_places.Logs ? [.. args, DiagnosticFiles.Option] : args) is { } process) launch.Attach(index, process);
        }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException or Win32Exception)
        {
            launch.Report(index, "Failed", fault.Message);
        }
    }

    /// <summary>The player logged in by himself and takes a saved group up in the game (as AdoptGroupAsync of the earlier client): this client is the first of the launch, and nobody is started yet. What it says is why it cannot; then all is as it was.</summary>
    public string? Adopt(SavedLoginGroup group, SavedGroupMember own)
    {
        SavedGameAccount[] accounts;
        try { accounts = EnbHostGroups.Validate(group, _places.Accounts, _places.Secret); }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException or JsonException or InvalidDataException) { return fault is JsonException ? "Saved accounts could not be read." : fault.Message; }
        Launch?.Dispose();
        (_accounts, _waits, _online) = (accounts, false, true);
        Launch = new GroupLaunchSession(group with { Members = [own, .. group.Members.Where(m => m.Id != own.Id)] });
        Launch.Report(0, "Online");
        Launched = (group.Id, own.Id);
        return null;
    }

    // ---- how it goes

    /// <summary>The login by <see cref="EnbHostLaunch"/> has not come into the game.</summary>
    public void Failed(string why)
    {
        Launch?.Report(0, "Failed", why);
        Tell("Failed", why);
        if (Launch is not null) Launched = null; // the player goes on at the login, by himself
    }

    public void Session(EnbSClient client) => (_client, _online) = (client, false);

    public void Leaves(EnbSClient client)
    {
        if (!ReferenceEquals(client, _client)) return;
        _client = null;
        if (!_online) return;
        _online = false;
        Launch?.Report(0, "Offline", "Client left the game.");
        Tell("Offline");
    }

    public void Behind(EnbKernel kernel)
    {
        Go();
        if (_waits && _places.MayLogIn()) StartOthers();
        Launch?.Tick();
        if (_online || _client is not { HasParts: true, IsLoading: false, PlayerObjectId: not 0 }) return;
        _online = true;
        Launch?.Report(0, "Online");
        Tell("Online");
    }

    // One after the other, on another thread; null: it is the last. The one that listens may be gone: that is nobody's fault, and the game goes on.
    private void Tell(string? state, string error = "")
    {
        if (_reporter is not { } reporter) return;
        if (state is null) _reporter = null;
        _told = Told(_told);
        async Task Told(Task before)
        {
            try
            {
                await before.ConfigureAwait(false);
                if (state is null) await reporter.DisposeAsync().ConfigureAwait(false);
                else await reporter.SendAsync(state, error).ConfigureAwait(false);
            }
            catch (Exception fault) when (fault is IOException or TimeoutException or UnauthorizedAccessException or ObjectDisposedException or InvalidOperationException) { _places.Log("The launch of the group is not told: " + fault.GetType().Name); }
        }
    }

    public void End(TimeSpan limit)
    {
        Leave(); // the others hear it by the end of the pipe
        _told.Wait(limit);
    }
}
