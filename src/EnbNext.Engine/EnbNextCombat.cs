using System.Runtime.CompilerServices;
using System.Text;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the hits that this client's ship lands and takes, as the server tells them, for the damage meters of all clients of the player. The last ones only: a reader that is further behind goes on with the oldest there is.</summary>
internal sealed unsafe class EnbNextCombat(EnbSClient client, Func<uint> sector) : IEnbHitListener
{
    private const int Most = 4096, AtOnce = 128;

    private sealed class Life(ulong number)
    {
        public readonly ulong Number = number;
    }

    private readonly Lock _gate = new();
    private readonly EnbCombatHit[] _hits = new EnbCombatHit[Most];
    private readonly ConditionalWeakTable<EnbClientGameObject, Life> _lives = [];
    private readonly Dictionary<uint, ulong> _met = [];     // whom a hit was between, as they are now
    private readonly List<uint> _gone = [];
    private long _total;
    private ulong _life;
    private bool _collects, _attacked;
    private long _fought = long.MinValue;

    /// <summary>The clock all clients of this PC share.</summary>
    internal Func<long> Clock = () => Environment.TickCount64;

    /// <summary>A number of the journal: another one begins with each collecting.</summary>
    public Guid Journal { get; private set; } = Guid.NewGuid();

    public bool Collects
    {
        get => _collects;
        set
        {
            if (value == _collects) return;
            _collects = value;
            lock (_gate)
            {
                (_total, Journal, _attacked) = (0, Guid.NewGuid(), false);
                _met.Clear();
            }

            if (value) client.HitListener = this;
            else if (ReferenceEquals(client.HitListener, this)) client.HitListener = null;
        }
    }

    // Two objects with one number, one after the other, are two.
    private ulong LifeOf(uint id)
    {
        if (id == 0 || client.FindClientObjectByObjectId(id) is not { } there) return 0;
        if (!_lives.TryGetValue(there, out var life)) _lives.Add(there, life = new(++_life));
        return life.Number;
    }

    /// <summary>The player is attacked, or he or one of his group has hit something or was hit within that time (milliseconds).</summary>
    public bool IsFighting(long within) => client.IsPlayerAttacked() || _fought != long.MinValue && Clock() - _fought <= within;

    void IEnbHitListener.Hit(uint source, uint victim, float damage, float modifier, int type, int inflicted, uint time)
    {
        if (client.IsOwnOrInGroup(source) || client.IsOwnOrInGroup(victim)) _fought = Clock();
        if (client.GetShipObject() is not { } ship || source != ship.ObjectId && victim != ship.ObjectId || sector() is not (not 0 and var here)) return;
        ulong from = LifeOf(source), to = LifeOf(victim);
        lock (_gate)
        {
            _hits[(int)(_total % Most)] = new(_total + 1, Clock(), here, source, victim, from, to, ship.ObjectId, damage, (uint)type);
            _total++;
            (_met[source], _met[victim]) = (from, to);
        }
    }

    /// <summary>A few times a second on the frame's thread: who attacks, and who is another by now.</summary>
    public void Look()
    {
        bool attacked = false;
        for (var node = client.GameObjects.First; node is not null && !attacked; node = EnbClientRegistry<EnbClientGameObject>.Next(node)) attacked = node.NodeObject!.Relationship.IsAttacking != 0;
        lock (_gate)
        {
            _attacked = attacked;
            foreach (var (id, life) in _met) if (LifeOf(id) != life) _gone.Add(id);
            foreach (uint id in _gone) _met.Remove(id);
        }

        _gone.Clear();
    }

    /// <summary>Which object it is that has that number now; 0 for one that no hit was between. From any thread.</summary>
    public EnbCombatTarget TargetLife(uint target)
    {
        lock (_gate) return new(0, _met.GetValueOrDefault(target));
    }

    /// <summary>What came behind that place, 128 at most. From any thread. A reader that is done with one before the next gives its own arrays, by their length.</summary>
    public EnbCombatBatch Read(Guid journal, long after, long since, EnbCombatHit[]?[]? kept = null)
    {
        lock (_gate)
        {
            long oldest = Math.Max(0, _total - Most), start = journal == Journal ? Math.Clamp(after, oldest, _total) : oldest;
            while (start < _total && _hits[(int)(start % Most)].Time < since) start++;
            int count = (int)Math.Min(AtOnce, _total - start);
            EnbCombatHit[] hits = count == 0 ? [] : kept is null ? new EnbCombatHit[count] : kept[count] ??= new EnbCombatHit[count];
            for (int i = 0; i < count; i++) hits[i] = _hits[(int)((start + i) % Most)];
            return new(Journal, hits, start + count < _total ? hits[^1].Time : Clock(), _attacked, start + count);
        }
    }
}

/// <summary>The player's own other clients in his group, for the damage meter; the multibox has them.</summary>
public interface IEnbNextFighters
{
    int Count { get; }

    /// <summary>Always the same number for one character.</summary>
    Guid IdOf(int place);

    /// <summary>Asks them for what they hit since; the answers go to <see cref="EnbCombatMeter.Accept"/> on the frame's thread, while <paramref name="meter"/> is still the one of this client. One that is still being asked is not asked again.</summary>
    void Ask(EnbCombatMeter meter, uint target, uint sector);

    /// <summary>What this client answers them; null: it says nothing.</summary>
    void Answer(Func<Guid, long, long, EnbCombatBatch>? read, Func<uint, EnbCombatTarget>? target);
}

/// <summary>Not in the original client: the damage meter on the ported client, with what each of the player's own clients in the group deals and takes, and the numbers of the window "Local"; what is counted and when a fight is over is in (<see cref="EnbCombatMeter"/>, <see
/// cref="EnbLocalCombatLedger"/>).</summary>
public sealed unsafe class EnbNextDamage : IEnbOwnMeter
{
    /// <summary>So often it looks (milliseconds).</summary>
    internal const long Pace = 250;

    /// <summary>"Local" keeps a fight for at least so many seconds without a hit.</summary>
    internal const int LocalPause = 30;

    private readonly EnbSClient _client;
    private readonly EnbNextRoutes _routes;
    private readonly EnbCombatHit[]?[] _kept = new EnbCombatHit[]?[129];
    private Guid[] _fighters = [Guid.NewGuid()];        // this one first
    private readonly EnbNextReactor _reactor;
    private EnbOwnDamageMeter? _window;
    private (uint Id, string Name) _name;
    private uint _target, _sector;
    private long _next, _nextLocal, _nextLook;
    private bool _watched, _answers;

    internal EnbNextCombat Combat { get; }

    internal EnbNextDamage(EnbSClient client, EnbNextRoutes routes)
    {
        (_client, _routes) = (client, routes);
        Combat = new(client, () => _routes.CurrentSector() ?? 0);
        _reactor = new(client, Combat);
    }

    /// <summary>What the player has switched on for this character.</summary>
    public EnbMultiboxOptions Options { get; set; } = new();

    /// <summary>He switched the meter on or off with the button of the head-up display.</summary>
    public Action<EnbMultiboxOptions>? Changed { get; set; }

    /// <summary>In the Modern UI it looks as that does.</summary>
    public bool IsModern { get; set; }

    public IEnbNextFighters? Fighters { get; set; }

    /// <summary>Somebody shows what each object and this ship have done to each other ("Local" with its columns of damage).</summary>
    public bool WantsLedger { get; set; }
    public EnbLocalCombatLedger Ledger { get; } = new();

    public EnbCombatMeter Meter { get; private set; } = new();

    /// <summary>The head-up display has the button.</summary>
    public bool HasButton => Options.EnableDamageMeter;

    public bool IsShown => Options.DamageMeterVisible;

    public void Toggle()
    {
        Options = Options with { ShowDamageMeter = !Options.ShowDamageMeter };
        Changed?.Invoke(Options);
    }
    internal uint Sector => _sector;
    internal long Now => Combat.Clock();

    internal EnbOwnDamageMeter Show(EnbOwnDesk desk) => _window ??= new(desk, this);

    /// <summary>Once a frame.</summary>
    internal void Step()
    {
        bool shown = Options.DamageMeterVisible;
        Combat.Collects = Options.Enabled || shown || _watched || WantsLedger || Options.ReactorMessage;
        _reactor.Step(Options);
        if (_window is { } window && window.IsOpen != (shown && !_client.IsLoading || window.Desk.Samples(EnbUiGroup.DamageMeter)))
        {
            if (window.IsOpen) window.Close();
            else window.Open();
        }

        if (Fighters is { } fighters && _answers != Combat.Collects)
        {
            _answers = Combat.Collects;
            if (_answers) fighters.Answer((journal, after, since) => Combat.Read(journal, after, since), Combat.TargetLife);
            else fighters.Answer(null, null);
        }

        if (!Combat.Collects) return;
        long now = Now;
        if (WantsLedger && now >= _nextLocal)
        {
            _nextLocal = now + Pace;
            Ledger.PauseSeconds = Math.Max(LocalPause, Options.EncounterPauseSeconds);
            for (int read = 0; read < EnbNextCombatReads; read++)
            {
                var batch = Combat.Read(Combat.Journal, Ledger.Cursor(Combat.Journal), long.MinValue, _kept);
                Ledger.Accept(batch);
                if (batch.Hits.Length < 128) break;
            }
        }

        uint target = _client.IsLoading ? 0 : _client.GetMainViewTarget()?.ObjectId ?? 0, sector = _routes.CurrentSector() ?? 0;
        if (target != _target || sector != _sector)
        {
            (_target, _sector, _next, _nextLook) = (target, sector, 0, 0);
            Meter.ClearTargets();
        }

        // Also where nobody looks at a meter: the player's other clients ask who attacks this one, and what the number of an object means now.
        if (now >= _nextLook)
        {
            _nextLook = now + Pace;
            Combat.Look();
        }

        // It counts from the moment on in which the player first has it on the screen.
        if (shown && !_watched)
        {
            _watched = true;
            Meter.Reset(now);
        }

        if (!_watched || now < _next) return;
        _next = now + Pace;
        Count(now);
    }

    private const int EnbNextCombatReads = 16;

    private void Count(long now)
    {
        if (OwnName() is not { Length: > 0 } name) return;        // the server has not said yet who he is
        Meter.PauseSeconds = Options.EncounterPauseSeconds;
        Guid self = _fighters[0];
        Meter.Accept(self, name, Combat.Read(Combat.Journal, Meter.Cursor(self, Combat.Journal), Meter.Since, _kept));
        var target = Combat.TargetLife(_target);
        Meter.SetTarget(self, target.Life, target.Epoch);
        int count = Fighters?.Count ?? 0;
        bool same = _fighters.Length == count + 1;
        for (int i = 0; same && i < count; i++) same = _fighters[i + 1] == Fighters!.IdOf(i);
        if (!same)
        {
            _fighters = new Guid[count + 1];
            _fighters[0] = self;
            for (int i = 0; i < count; i++) _fighters[i + 1] = Fighters!.IdOf(i);
        }

        if (count > 0) Fighters!.Ask(Meter, _target, _sector);
        Meter.Advance(now, _fighters);
    }

    private string OwnName()
    {
        uint id = _client.PlayerObjectId;
        if (_name.Id == id && _name.Name is { Length: > 0 } known) return known;
        EnbHeapString name = default;
        string text = ((IEnbInterfaceClient)_client).GetAvatarName(id, ref name) ? Encoding.Latin1.GetString(name.Span) : "";
        if (text.Length == 0 && _client.GetPlayerObject() is { } ship)
        {
            ship.GetDisplayName(ref name);
            text = Encoding.Latin1.GetString(name.Span);
        }

        name.Destruct();
        _name = (id, text);
        return text;
    }

    internal void Leave()
    {
        Combat.Collects = false;
        Fighters?.Answer(null, null);
        _window?.Close();
        _window?.Dispose();
        _window = null;
    }
}
