using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EnbNext.Client.Models;
using EnbNext.Engine;
using EnbNext.Net7;
using EnbNext.Net7.Gameplay;

namespace EnbNext.App;

/// <summary>What stands behind Next's own things on the ported login: the servers and how the chosen one is, "Remember login" and the accounts that are saved, over the files and the secrets of Next. <para>The client's thread asks and is told; the disk, the store of
/// the secrets and the server answer on another one, a step after the other, and what came of it is taken in a turn of the client. A password goes from the store into the box and from the login into the store, and nowhere else: into no text that is told, no log and
/// no file.</para></summary>
internal sealed class EnbHostLogin : IEnbNextLogin, IEnbNextAccounts, IEnbHostFeature
{
    /// <summary>What it has of the program.</summary>
    internal sealed record Places
    {
        /// <summary>accounts.json.</summary>
        public required string Accounts { get; init; }
        /// <summary>login-selection.json: with whom, and where, the player logged in last.</summary>
        public required string Selection { get; init; }
        public required Func<string, string?> Secret { get; init; }
        /// <summary>Null: it is forgotten.</summary>
        public required Action<string, string?> KeepSecret { get; init; }
        public required Func<string, CancellationToken, Task<Net7ServerStatus>> Ask { get; init; }
        /// <summary>The address behind the name of a server.</summary>
        public required Func<string, Net7ServerOptions> Server { get; init; }
        /// <summary>The choice of the server is kept.</summary>
        public required Action<string> KeepServer { get; init; }
        public required Action<string> Log { get; init; }
        /// <summary>The site of Net-7, for the import.</summary>
        public required Func<Net7SiteAccounts> Site { get; init; }
        /// <summary>groups.json.</summary>
        public required string Groups { get; init; }
        /// <summary>A group whose accounts are all there logs in.</summary>
        public required Action<SavedLoginGroup, SavedGameAccount[]> Launch { get; init; }
        /// <summary>One that this client has started is still on its way or in the game.</summary>
        public required Func<bool> Runs { get; init; }
        /// <summary>The player has pressed the login for one account; said again as long as it waits.</summary>
        public Action Pressed { get; init; } = static () => { };
        /// <summary>The player has logged in himself, with one account.</summary>
        public required Action ByHand { get; init; }
        /// <summary>Somebody is logged in by an argument: nothing is chosen for him, and nothing of that is kept.</summary>
        public bool ByArguments { get; init; }
        /// <summary>The update of the game's files; null: there is none.</summary>
        public Func<EnbHostUpdate?> Update { get; init; } = static () => null;
    }

    // The names are those of the file.
    private sealed record Chosen(string Server, bool GroupMode, Guid? Group, string Login);

    private static readonly Encoding s_letters = CodePagesEncodingProvider.Instance.GetEncoding(1252)!; // as the boxes have them
    private static readonly string s_online = "ONLINE", s_starting = "STARTING", s_offline = "OFFLINE", s_checking = "CHECKING...";

    private readonly EnbHostNetwork _network;
    private readonly string[] _servers;
    private readonly Places _places;
    private readonly SavedAccountStore _store;
    private readonly EnbHostImport _import;
    private readonly EnbHostGroups _groups;
    private readonly System.Collections.Concurrent.ConcurrentQueue<Action> _answers = new();
    private Task _last = Task.CompletedTask;
    private int _at, _busy, _choice;
    private SavedGameAccount[] _all = [], _here = [];
    private Chosen? _chosen;
    private bool _read;
    private CancellationTokenSource? _asks;
    private (string Login, char[] Password)? _offer;
    private EnbLoginTask? _task;
    private int _mode;

    public EnbHostLogin(EnbHostNetwork network, string[] servers, string server, Places places)
    {
        (_network, _servers, _places) = (network, servers, places);
        _at = Math.Max(0, Array.IndexOf(servers, server));
        _store = new SavedAccountStore(places.Accounts);
        _import = new(new() { Secret = places.Secret, KeepSecret = places.KeepSecret, Site = places.Site, Server = () => Server, Answer = _answers.Enqueue, Save = Take, Log = places.Log });
        _groups = new(new()
        {
            File = places.Groups, Accounts = places.Accounts, Secret = places.Secret, Server = () => Server, Here = () => _here, Take = TakeAccounts, Kept = () => (_chosen?.GroupMode == true, _chosen?.Group), Do = Do, Say = Say, Launch = places.Launch, Runs = places.Runs,
            Keep = (mode, group) => Choose((_chosen ?? new(Server, false, null, "")) with { GroupMode = mode, Group = group }),
        });
    }

    // ---- the server

    public string Server => _servers[_at];
    public EnbNextServerStatus Status { get; private set; }
    public string StatusText { get; private set; } = "";

    public void ChooseNextServer()
    {
        _at = (_at + 1) % _servers.Length;
        _network.GoTo(_places.Server(Server));
        _task?.Disconnect(); // the next one it makes is to the other server
        DropOffer();
        _places.KeepServer(Server);
        Choose((_chosen ?? new("", false, null, "")) with { Server = Server, Group = null });
        TakeAccounts(_all);
        _groups.ServerChanged();
        AskStatus();
    }

    public void AskStatus()
    {
        _asks?.Cancel();
        var asks = _asks = new CancellationTokenSource();
        (Status, StatusText) = (EnbNextServerStatus.Checking, s_checking);
        string server = Server;
        // Not in the line of the disk: a server that is gone takes seconds.
        Task.Run(async () =>
        {
            Net7ServerStatus found = default;
            try { found = await _places.Ask(server, asks.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (asks.IsCancellationRequested) { return; }
            catch (Exception fault) { _places.Log("The status of the server: " + fault.GetType().Name); }
            _answers.Enqueue(() =>
            {
                if (_asks != asks) return; // another question is on its way
                _asks = null;
                asks.Dispose();
                (Status, StatusText) = found switch
                {
                    { Starting: true } => (EnbNextServerStatus.Starting, s_starting),
                    { Online: false } => (EnbNextServerStatus.Offline, s_offline),
                    { Players: { } players } => (EnbNextServerStatus.Online, FormattableString.Invariant($"ONLINE - {players} PLAYERS")),
                    _ => (EnbNextServerStatus.Online, s_online),
                };
            });
        });
    }

    // ---- the accounts

    public bool RemembersLogin { get; set; }
    public IEnbNextImport? Import => _import;
    public IEnbNextAccounts? Accounts => this;
    public IEnbNextGroups? Groups => _groups;

    public bool IsBusy => _busy != 0;
    public int Count => _here.Length;
    public string GetName(int index) => _here[index].Login;
    public Guid GetId(int index) => _here[index].Id;

    private void TakeAccounts(SavedGameAccount[] all) => (_all, _here) = (all, [.. all.Where(a => SavedAccountStore.Same(a.Server, Server))]);

    // One after the other, on a thread of its own; what the work gives back is done by the client's thread.
    private void Do(string what, Func<Action?> work, Action<string>? told = null)
    {
        _busy++;
        _last = _last.ContinueWith(_ =>
        {
            Action? then = null;
            string? wrong = null;
            try { then = work(); }
            // InvalidDataException: the file is not one of accounts, and is left as it is.
            catch (Exception fault) when (fault is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or OperationCanceledException) { wrong = fault is JsonException ? "The saved account list could not be read." : fault.Message; }
            catch (Exception fault)
            {
                _places.Log($"CONTAINED FAULT ({what}): {fault.GetType().Name}");
                wrong = fault.GetType().Name;
            }

            _answers.Enqueue(() =>
            {
                _busy--;
                if (wrong is null) then?.Invoke();
                else if (told is not null) told(wrong);
                else Say(what + " " + wrong);
            });
        }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
    }

    // What the site has, into the file as it is at this moment: another client of the player can have written it.
    private void Take(SavedGameAccount[] roster, Action<string?> then) => Do("The accounts could not be saved.", () =>
    {
        using var alone = EnbNext.Installation.EnbWholeFile.Alone(_places.Accounts);
        _store.Load();
        _store.Save(SavedAccountStore.Preview(_store.Accounts, EnbHostImport.Sunrise, roster, describeChanges: false).Accounts);
        var now = _store.Accounts;
        return () =>
        {
            TakeAccounts(now);
            then(null);
        };
    }, then);

    public void Choose(Guid id)
    {
        if (Array.Find(_here, a => a.Id == id) is { } account) Offer(account);
    }

    // Its password comes, and both go into the boxes; only the last one that was asked for.
    private void Offer(SavedGameAccount account)
    {
        int choice = ++_choice;
        Do("The saved password could not be read.", () =>
        {
            char[] password = [];
            try { password = _places.Secret(AccountSecretStore.GameKey(account.Server, account.Login))?.ToCharArray() ?? []; }
            catch (Exception fault) when (fault is IOException or OperationCanceledException) { _places.Log("The saved password could not be read: " + fault.GetType().Name); } // he can write it himself
            return () =>
            {
                DropOffer();
                if (choice == _choice) _offer = (account.Login, password);
                else Array.Clear(password);
            };
        });
    }

    private void DropOffer()
    {
        if (_offer is { } offer) Array.Clear(offer.Password);
        _offer = null;
    }

    public bool TakeLogin(Span<byte> name, Span<byte> password)
    {
        if (_offer is not { } offer || _task?.Question34 is { Open7C: true }) return false; // he reads first what he is told
        name.Clear();
        password.Clear();
        // One that has no room in the box is none: half of it would be sent.
        if (offer.Login.Length < name.Length) s_letters.GetBytes(offer.Login, name);
        if (offer.Password.Length < password.Length) s_letters.GetBytes(offer.Password, password);
        DropOffer();
        return true;
    }

    public void Forget(Guid id)
    {
        if (Array.Find(_here, a => a.Id == id) is not { } account) return;
        _choice++;
        DropOffer();
        Do("Could not fully forget this saved login.", () =>
        {
            _places.KeepSecret(AccountSecretStore.GameKey(account.Server, account.Login), null);
            using var alone = EnbNext.Installation.EnbWholeFile.Alone(_places.Accounts);
            _store.Load(); // another client of the player can have written it
            if (_store.Accounts.Any(a => a.Id == id)) _store.Save([.. _store.Accounts.Where(a => a.Id != id)]);
            var now = _store.Accounts;
            return () => TakeAccounts(now);
        });
    }

    // ---- the login

    /// <summary>A login begins, before its first turn: the name of the last one stands in the box, and its password comes when it is saved.</summary>
    public unsafe void Begin(EnbLoginTask task, bool again)
    {
        (_task, _mode) = (task, task.Mode24);
        if (_places.ByArguments && !again) return;
        AskStatus();
        _import.Prepare();
        if (_chosen is null && !again && ReadSelection() is { } kept)
        {
            _chosen = kept;
            if (kept.Login.Length != 0 && SavedAccountStore.Same(kept.Server, Server)) SetName(task, kept.Login);
        }

        if (_chosen?.GroupMode == true) _groups.Refresh(); // the chosen one stands there at once
        string login = EnbHostLaunch.TextOf(task.UserName1084);
        // The window has been made with the name of the last login that succeeded.
        if (again && login.Length != 0 && task.View10?.Screen1B4 is EnbNextLoginInterface window) window.ShowName(login);
        Do("Saved accounts could not be read.", () =>
        {
            _store.Load();
            var now = _store.Accounts;
            return () =>
            {
                _read = true;
                TakeAccounts(now);
                if (_task == task && task.Mode24 == EnbLoginTask.ModeLogin) OfferTo(login);
            };
        });
    }

    private void OfferTo(string login)
    {
        if (Array.Find(_here, a => SavedAccountStore.Same(a.Login, login)) is { } account) Offer(account);
    }

    private static unsafe void SetName(EnbLoginTask task, string login)
    {
        byte[] name = s_letters.GetBytes(login + "\0");
        fixed (byte* p = name) task.SetUserName(p);
        if (task.View10?.Screen1B4 is EnbNextLoginInterface window) window.ShowName(login); // it is made with the task
    }

    public void Before(EnbKernel kernel)
    {
        while (_answers.TryDequeue(out var answer)) answer();
    }

    public unsafe void Behind(EnbKernel kernel)
    {
        if (kernel.Front04 is not EnbLoginTask task || task != _task)
        {
            // The first login is made while the film of the start plays, and stands behind it (EnbMenuTask): it is his until it has gone.
            if (_task is { Kernel04: null }) _task = null;
            return;
        }

        int before = _mode;
        _mode = task.Mode24;
        // It asked for the characters by itself, and he is at its window now.
        if (_mode == EnbLoginTask.ModeLogin && before == EnbLoginTask.ModeLogsIn) OfferTo(EnbHostLaunch.TextOf(task.UserName1084));
        if (_mode != EnbLoginTask.ModeCharacters || before == _mode) return;
        // From the login: he is in. From the making of a character: there is one more.
        LoggedIn(task, before is EnbLoginTask.ModeLogin or EnbLoginTask.ModeLogsIn or EnbLoginTask.ModeWaits);
    }

    private unsafe void LoggedIn(EnbLoginTask task, bool now)
    {
        if (now) _places.ByHand();
        string login = EnbHostLaunch.TextOf(task.UserName1084), server = Server;
        if (!_places.ByArguments) Choose((_chosen ?? new(server, false, null, "")) with { Server = server, Login = login });
        bool remembers = RemembersLogin;
        char[] password = now ? EnbHostLaunch.TextOf(task.Password1088).ToCharArray() : [];
        var characters = RosterOf(task);
        Do("Login succeeded, but it could not be remembered.", () =>
        {
            try
            {
                using var alone = EnbNext.Installation.EnbWholeFile.Alone(_places.Accounts);
                _store.Load();
                var old = _store.Find(server, login);
                if (old is null && (!remembers || !now)) return null;
                if (password.Length != 0) _places.KeepSecret(AccountSecretStore.GameKey(server, login), new string(password));
                var value = new SavedGameAccount(old?.Id ?? Guid.NewGuid(), server, login, characters);
                if (old is null || old.Login != value.Login || !old.Characters.SequenceEqual(value.Characters)) _store.Save([.. _store.Accounts.Where(a => a.Id != value.Id), value]);
                var all = _store.Accounts;
                return () => TakeAccounts(all);
            }
            finally { CryptographicOperations.ZeroMemory(System.Runtime.InteropServices.MemoryMarshal.AsBytes(password.AsSpan())); }
        });
    }

    private static unsafe SavedGameCharacter[] RosterOf(EnbLoginTask task)
    {
        var all = new List<SavedGameCharacter>();
        for (int slot = 0; slot < EnbLoginTask.Slots; slot++)
        {
            if (!task.HasCharacter(slot)) continue;
            var looks = task.LooksOf(slot);
            uint race = (uint)looks.ReadInt32(0x10), profession = (uint)looks.ReadInt32(0x14);
            all.Add(new(slot, EnbHostLaunch.NameOf(task, slot), CharacterClass.RaceName(race), CharacterClass.ClassName(race, profession), (ulong)(uint)task.LevelOf(slot)));
        }

        return [.. all];
    }

    // What the player has to know, on the screen of the login; when that is gone, or asks something else, in the log.
    private void Say(string text)
    {
        _places.Log("LOGIN: " + text);
        if (_task?.Question34 is { Open7C: false } question) question.Ask("OK\0"u8, Encoding.Latin1.GetBytes(text + "\0"), 0x140);
    }

    // ---- the update of the game's files

    public bool MayLogIn()
    {
        _places.Pressed();
        return _places.Update()?.MayLogIn() ?? true;
    }

    bool IEnbNextLogin.CanRepair => _places.Update()?.CanRepair == true;
    void IEnbNextLogin.Repair() => _places.Update()?.Repair();
    IEnbNextUpdate? IEnbNextLogin.Update => _places.Update()?.Shown;

    /// <summary>cdata.dat and GalaxyMap.dat are new: read on this thread, and in a turn of the client the network begins anew with them. When they cannot be read, those from before stay.</summary>
    internal void ReadAgain(Func<(Net7CDataCatalog Data, byte[] GalaxyMap)> read, Action done)
    {
        (Net7CDataCatalog Data, byte[] GalaxyMap)? all = null;
        try { all = read(); }
        catch (Exception fault) { _places.Log("Updates: the new files of the launcher could not be read: " + fault.Message); }
        _answers.Enqueue(() =>
        {
            if (all is { } now)
            {
                (_network.Data, _network.GalaxyMap) = now;
                _network.Again();
                _task?.Disconnect();
            }

            done();
        });
    }

    /// <summary>The program starts anew: the name in the box is kept for that; never the password.</summary>
    internal unsafe void KeepTyped()
    {
        if (_places.ByArguments || _task?.View10?.Screen1B4 is not EnbNextLoginInterface { NameA4: { } box }) return;
        byte* text = box.CopyText();
        string login = EnbHostLaunch.TextOf(text);
        EnbNext.RetailMath.EnbRetailHeap.FreeMemory(text);
        if (login.Length != 0) Choose((_chosen ?? new(Server, false, null, "")) with { Server = Server, Login = login });
    }

    // ---- the last choice

    private Chosen? ReadSelection()
    {
        try { return File.Exists(_places.Selection) ? JsonSerializer.Deserialize<Chosen>(File.ReadAllText(_places.Selection)) : null; }
        catch (Exception fault) when (fault is IOException or UnauthorizedAccessException or JsonException)
        {
            _places.Log("The last login could not be read: " + fault.GetType().Name);
            return null;
        }
    }

    private void Choose(Chosen now)
    {
        if (now == _chosen) return;
        _chosen = now;
        Do("The last login could not be kept.", () =>
        {
            EnbNext.Installation.EnbWholeFile.Write(_places.Selection, JsonSerializer.Serialize(now));
            return null;
        });
    }

    /// <summary>What is still to be written is the player's.</summary>
    public void Keep(TimeSpan limit) => _last.Wait(limit);

    public void End(TimeSpan limit)
    {
        _asks?.Cancel();
        DropOffer();
        var since = System.Diagnostics.Stopwatch.StartNew();
        if (!_last.Wait(limit)) _places.Log("SHUTDOWN: what is saved of the login is left behind.");
        if (!_import.Finish(limit > since.Elapsed ? limit - since.Elapsed : TimeSpan.Zero)) _places.Log("SHUTDOWN: a question to the site is left behind.");
    }

    /// <summary>For tests: the accounts have been read.</summary>
    internal bool IsRead => _read;
}
