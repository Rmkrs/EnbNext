using EnbNext.Client.Models;
using EnbNext.Engine;

namespace EnbNext.App;

/// <summary>The groups of accounts on the ported login screen, over Next's files: groups.json (<see cref="SavedGroupStore"/>), the accounts and the store of the secrets. The disk and the store answer on the thread of <see cref="EnbHostLogin"/>, one step after the other. Of
/// a password only this is asked: whether there is one.</summary>
internal sealed class EnbHostGroups : IEnbNextGroups
{
    /// <summary>What it has of the login it belongs to.</summary>
    internal sealed record Places
    {
        /// <summary>groups.json.</summary>
        public required string File { get; init; }
        /// <summary>accounts.json.</summary>
        public required string Accounts { get; init; }
        public required Func<string, string?> Secret { get; init; }
        public required Func<string> Server { get; init; }
        /// <summary>The accounts of that server, as they were read last.</summary>
        public required Func<SavedGameAccount[]> Here { get; init; }
        /// <summary>What was read just now of all accounts.</summary>
        public required Action<SavedGameAccount[]> Take { get; init; }
        /// <summary>login-selection.json: whether he logs in with a group, and with which one.</summary>
        public required Func<(bool Mode, Guid? Group)> Kept { get; init; }
        public required Action<bool, Guid?> Keep { get; init; }
        /// <summary><see cref="EnbHostLogin"/>'s line of work: what it does, the work with what follows on the client's thread, and who hears that it went wrong (null: the player, with that beginning).</summary>
        public required Action<string, Func<Action?>, Action<string>?> Do { get; init; }
        public required Action<string> Say { get; init; }
        /// <summary>The group logs in: everything it needs is there.</summary>
        public required Action<SavedLoginGroup, SavedGameAccount[]> Launch { get; init; }
        /// <summary>A group of this client is on its way or in the game.</summary>
        public required Func<bool> Runs { get; init; }
    }

    private readonly Places _places;
    private readonly SavedGroupStore _store;
    private SavedLoginGroup[] _all = [], _here = [];
    private HashSet<Guid> _ready = [];
    private (SavedLoginGroup? Group, SavedGameAccount[]? Accounts) _of;
    private string[] _members = [];
    private bool _starts;

    public EnbHostGroups(Places places) => (_places, _store) = (places, new SavedGroupStore(places.File));

    public bool GroupMode
    {
        get => _places.Kept().Mode;
        set => _places.Keep(value, _places.Kept().Group);
    }

    public int Count => _here.Length;
    public string GetName(int index) => _here[index].Name;
    public Guid GetId(int index) => _here[index].Id;
    public Guid Selected => _places.Kept().Group ?? Guid.Empty;
    private SavedLoginGroup? Chosen => Find(Selected);
    private SavedLoginGroup? Find(Guid id) => Array.Find(_here, g => g.Id == id);

    public IReadOnlyList<string> Members
    {
        get
        {
            var (group, accounts) = (Chosen, _places.Here());
            if (ReferenceEquals(group, _of.Group) && ReferenceEquals(accounts, _of.Accounts)) return _members;
            _of = (group, accounts);
            return _members = group is null ? [] : [.. group.Members.Select(m => (Array.Find(accounts, a => a.Id == m.AccountId)?.Login ?? "Missing account") + ": " + m.Character)];
        }
    }

    /// <summary>Another server is chosen: its groups are another client's thing no less than the ones before.</summary>
    public void ServerChanged() => Take(_all);

    private void Take(SavedLoginGroup[] all) => (_all, _here) = (all, [.. all.Where(g => SavedAccountStore.Same(g.Server, _places.Server())).OrderBy(static g => g.Name, StringComparer.OrdinalIgnoreCase)]);

    /// <summary>The groups, the accounts and for whom a password is kept, all as they are now: another client of the player can have written them.</summary>
    public void Refresh() => Read(null);

    private void Read(Action? then) => _places.Do("The saved groups could not be read.", () =>
    {
        _store.Load();
        var accounts = new SavedAccountStore(_places.Accounts);
        accounts.Load();
        var (all, roster) = (_store.Groups, accounts.Accounts);
        var ready = roster.Where(HasSecret).Select(static a => a.Id).ToHashSet();
        return () =>
        {
            _ready = ready;
            _places.Take(roster);
            Take(all);
            then?.Invoke();
        };
    }, null);

    private bool HasSecret(SavedGameAccount account) => !string.IsNullOrEmpty(_places.Secret(AccountSecretStore.GameKey(account.Server, account.Login)));

    public void Select(Guid id)
    {
        if (Find(id) is not null) _places.Keep(GroupMode, id);
    }

    public void Delete(Guid id)
    {
        if (Find(id) is null) return;
        _places.Do("The group could not be deleted.", () =>
        {
            _store.Load();
            if (_store.Groups.Any(g => g.Id == id)) _store.Delete(id);
            var all = _store.Groups;
            return () =>
            {
                Take(all);
                if (_places.Kept() is var kept && kept.Group == id) _places.Keep(kept.Mode, null);
            };
        }, null);
    }

    public IEnbNextComposer? Compose(Guid id)
    {
        if (id != Guid.Empty && Find(id) is null) return null;
        return new Composer(this, Find(id));
    }

    /// <summary>Everything is looked at anew before anybody logs in; what is missing is said, and nobody does.</summary>
    public void Start()
    {
        if (_starts || Chosen is not { } group) return;
        if (_places.Runs())
        {
            _places.Say("This client already manages a running group.");
            return;
        }

        _starts = true;
        _places.Do("The group could not be started.", () =>
        {
            var accounts = Validate(group, _places.Accounts, _places.Secret);
            return () =>
            {
                _starts = false;
                _places.Launch(group, accounts);
            };
        }, why =>
        {
            _starts = false;
            _places.Say(why);
        });
    }

    /// <summary>Its accounts, when each is there with its character and its password; else why not (IOException).</summary>
    internal static SavedGameAccount[] Validate(SavedLoginGroup group, string accounts, Func<string, string?> secret)
    {
        if (LoginGroupRules.Validate(group) is { } error) throw new IOException(error);
        var store = new SavedAccountStore(accounts);
        store.Load();
        foreach (var member in group.Members)
        {
            var account = store.Accounts.FirstOrDefault(a => a.Id == member.AccountId && SavedAccountStore.Same(a.Server, group.Server)) ?? throw new IOException("A group account was forgotten. Edit the group before launching.");
            if (!account.Characters.Any(c => SavedAccountStore.Same(c.Name, member.Character))) throw new IOException(member.Character + " is no longer in the saved roster. Import accounts or edit the group.");
            if (string.IsNullOrEmpty(secret(AccountSecretStore.GameKey(account.Server, account.Login)))) throw new IOException("Save the game password for " + account.Login + " before launching this group.");
        }

        return store.Accounts;
    }

    // "Compose group": the accounts stay as they were when the window opened.
    private sealed class Composer(EnbHostGroups owner, SavedLoginGroup? group) : IEnbNextComposer
    {
        private readonly SavedGameAccount[] _accounts = owner._places.Here();
        private readonly HashSet<Guid> _ready = owner._ready;
        private readonly EnbNextMember[] _members = group is null ? [] : [.. group.Members.Select(static m => new EnbNextMember(m.AccountId, m.Character))];
        private Guid _id = group?.Id ?? Guid.Empty;
        private bool _gone;

        public int AccountCount => _accounts.Length;
        public Guid GetId(int account) => _accounts[account].Id;
        public string GetLogin(int account) => _accounts[account].Login;
        public bool HasPassword(int account) => _ready.Contains(_accounts[account].Id);
        public int GetCharacterCount(int account) => _accounts[account].Characters.Length;
        public string GetCharacter(int account, int index) => _accounts[account].Characters[index].Name;
        public string Name => group?.Name ?? "";
        public IReadOnlyList<EnbNextMember> Members => _members;
        public bool IsBusy { get; private set; }
        public string Status { get; private set; } = "";
        public bool IsOver { get; private set; }
        public bool IsTaken(string name) => Array.Find(owner._here, g => SavedAccountStore.Same(g.Name, name)) is not null;
        public void BeginAnew() => _id = Guid.Empty;

        // One of that name is written over and keeps its number, and so does each member whose account was in it, for the places of their windows hang on these.
        public void Save(string name, ReadOnlySpan<EnbNextMember> members)
        {
            if (IsBusy || IsOver) return;
            (IsBusy, Status) = (true, "");
            var (edited, chosen, server) = (_id, members.ToArray(), owner._places.Server());
            owner._places.Do("The group could not be saved.", () =>
            {
                owner._store.Load();
                var old = owner._store.Find(server, name) ?? owner._store.Groups.FirstOrDefault(g => g.Id == edited);
                var made = new SavedLoginGroup(old?.Id ?? Guid.NewGuid(), name, server, [.. chosen.Select(m => new SavedGroupMember(old?.Members.FirstOrDefault(o => o.AccountId == m.Account)?.Id ?? Guid.NewGuid(), m.Account, m.Character))]);
                Validate(made, owner._places.Accounts, owner._places.Secret);
                owner._store.Save(made);
                var all = owner._store.Groups;
                return () =>
                {
                    owner.Take(all);
                    owner._places.Keep(owner.GroupMode, made.Id);
                    (IsBusy, IsOver) = (false, true);
                };
            }, why =>
            {
                (IsBusy, Status) = (false, why);
                if (_gone) owner._places.Say(why);
            });
        }

        public void End() => _gone = true;
    }
}
