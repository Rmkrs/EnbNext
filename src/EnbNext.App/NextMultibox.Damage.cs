using System.Collections.Concurrent;
using EnbNext.Engine;
using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>The damage meter over several clients: each tells the others in its group what it hit when they ask, and hears of what they hit; nothing is asked while nobody looks at the meter.</summary>
internal sealed partial class NextMultibox : IEnbNextFighters
{
    private readonly ConcurrentQueue<(EnbCombatMeter Meter, Guid Id, string Name, EnbCombatBatch Batch, EnbCombatTarget Life, uint Target, uint Sector)> _hits = [];
    private readonly Dictionary<string, Guid> _fighters = [];
    private Func<Guid, long, long, EnbCombatBatch>? _readHits;
    private Func<uint, EnbCombatTarget>? _lifeOf;
    private Task _asking = Task.CompletedTask;
    private EnbMultiboxOptions? _metered;

    int IEnbNextFighters.Count => Options.Enabled && Bus is not null ? _own.Count : 0;

    Guid IEnbNextFighters.IdOf(int place) => FighterOf(_own[place]);

    private Guid FighterOf(MultiboxState pilot)
    {
        if (!_fighters.TryGetValue(pilot.Name, out var id)) _fighters.Add(pilot.Name, id = Guid.NewGuid());
        return id;
    }

    void IEnbNextFighters.Answer(Func<Guid, long, long, EnbCombatBatch>? read, Func<uint, EnbCombatTarget>? target) => (_readHits, _lifeOf) = (read, target);

    void IEnbNextFighters.Ask(EnbCombatMeter meter, uint target, uint sector)
    {
        while (_hits.TryDequeue(out var hit))
        {
            if (hit.Meter != meter) continue;
            meter.Accept(hit.Id, hit.Name, hit.Batch);
            if (hit.Target == target && hit.Sector == sector) meter.SetTarget(hit.Id, hit.Life.Life, hit.Life.Epoch);
        }

        if (!_asking.IsCompleted || Bus is not { } bus) return;
        var asked = new (MultiboxState Pilot, Guid Id, Guid Journal, long From)[_own.Count];
        for (int i = 0; i < asked.Length; i++)
        {
            var id = FighterOf(_own[i]);
            var journal = meter.Journal(id);
            asked[i] = (_own[i], id, journal, meter.Cursor(id, journal));
        }

        _asking = Ask(bus, asked, meter, meter.Since, target, sector);
    }

    // One after the other; what they say is taken on the frame's thread.
    private async Task Ask(MultiboxPeer bus, (MultiboxState Pilot, Guid Id, Guid Journal, long From)[] asked, EnbCombatMeter meter, long since, uint target, uint sector)
    {
        foreach (var (pilot, id, journal, from) in asked)
            if (await bus.ReadCombatAsync(pilot, journal, from, target, sector, since).ConfigureAwait(false) is { Combat: { } batch } reply) _hits.Enqueue((meter, id, pilot.Name, batch, reply.CombatTargetLife, target, sector));
    }

    // The meter of this client has the options of this character and hears of the others. What its button changes goes to who keeps the options, and comes back with them.
    private void StepDamage()
    {
        if (Play?.Damage is { } damage)
        {
            damage.Fighters = this;
            if (!ReferenceEquals(_metered, Options)) damage.Options = _metered = Options;
        }

        if (Bus is { } bus) (bus.CombatRead, bus.CombatTargetLife) = Options.Enabled ? (_readHits, _lifeOf) : (null, null);
    }
}
