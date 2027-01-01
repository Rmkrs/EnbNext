using EnbNext.Net7.Retail;
using EnbNext.Presentation;

namespace EnbNext.Engine;

// Not in the original client: "Strict targeting". The next and the one before "of the kind" are then of the narrower kind of what was chosen last, and Filter08 stays what the original client makes of it.
public sealed unsafe partial class EnbTargeting
{
    /// <summary>What a thing is when it is no ship: with navigation data one of the kinds of the sector map (<see cref="EnbOwnSectorView.KindOf"/>), without it one of these.</summary>
    private const int Anything = -2, Ship = -1, Harvestable = 0x10, Loot = 0x11, OtherObject = 0x12;
    /// <summary>A name is compared up to here.</summary>
    private const int LongestName = 128;

    private EnbQualityOfLifeOptions? _options;
    private bool _isStrictStep;

    // What was chosen last: the kinds without the attacking, what it is, and its name; they stay when the thing is gone.
    private EnbTargetKinds _lastKinds;
    private int _lastThing = Ship;
    private readonly byte[] _lastName = new byte[LongestName];
    private int _lastLength; // -1: any name

    /// <summary>The player's options; before the first time it is as in the original client.</summary>
    public void Take(EnbQualityOfLifeOptions options) => _options = options;

    // A key for one kind was pressed. What it finds makes the kind narrower; when it finds nothing, the whole kind is what the next one is looked for in. One that attacks is an enemy.
    private void Want(EnbTargetKinds kind) => (_lastKinds, _lastThing, _lastLength) = (kind == EnbTargetKinds.Attacking ? EnbTargetKinds.Enemy : kind, Anything, -1);

    private void SubmitChosen(EnbClientGameObject? obj)
    {
        if (obj != null)
        {
            // A key for one kind has said already what is wanted. Of all, and of those that attack, it is what the thing is; the player's own ship then stands for the players.
            var kinds = Filter08 is EnbTargetKinds.None or EnbTargetKinds.Attacking ? GetKinds(obj) : Filter08;
            if (Filter08 == EnbTargetKinds.None && (kinds & EnbTargetKinds.Self) != 0) kinds = _client04.IsInGroup() ? EnbTargetKinds.Group : EnbTargetKinds.Player;
            _lastKinds = kinds & ~EnbTargetKinds.Attacking;
            Remember(obj);
        }

        Submit(obj);
    }

    private void SubmitOfKind(bool next)
    {
        _isStrictStep = _options is { StrictTargeting: true } && _lastKinds != EnbTargetKinds.None;
        var target = _client04.GetMainViewTarget();
        var found = next ? FindNext(target) : FindPrevious(target);
        if (_isStrictStep && found != null && IsAlike(found)) Remember(found);
        _isStrictStep = false;
        Submit(found);
    }

    private void Remember(EnbClientGameObject obj)
    {
        _lastThing = ThingOf(obj);
        var name = NameOf(obj);
        name.CopyTo(_lastName);
        _lastLength = name.Length;
    }

    private bool IsAlike(EnbClientGameObject obj)
    {
        int thing = ThingOf(obj);
        if (_lastThing != Anything && thing != _lastThing) return false;
        if (thing == Harvestable && (IsEmptied(obj) || _options is { StrictHarvestTypes: true } && !HasLastName(obj))) return false;
        if (thing != Ship && _lastThing != Anything) return true;
        var kinds = GetKinds(obj);
        return (kinds & _lastKinds) == _lastKinds && (_options is not { StrictEnemyNames: true } || (_lastKinds & EnbTargetKinds.Enemy) == 0 || (kinds & EnbTargetKinds.Player) != 0 || HasLastName(obj));
    }

    private int ThingOf(EnbClientGameObject obj)
    {
        var kinds = GetKinds(obj);
        if ((kinds & EnbTargetKinds.Navigation) != 0) return EnbOwnSectorView.KindOf(obj.ObjectType);
        return (kinds & EnbTargetKinds.Object) == 0 ? Ship : obj.ObjectType switch { 0x26 => Harvestable, 4 or EnbOwnContact.Corpse => Loot, _ => OtherObject };
    }

    private bool HasLastName(EnbClientGameObject obj) => _lastLength < 0 || NameOf(obj).SequenceEqual(_lastName.AsSpan(0, _lastLength));

    /// <summary>The name the server gives it, whole. Harvestables have their type as their name ("Asteroid", "Hydrocarbon Deposit").</summary>
    private static ReadOnlySpan<byte> NameOf(EnbClientGameObject obj)
    {
        var name = obj.FindAuxDataText("Name"u8);
        if (name == null || name->Value == null) return default;
        var text = System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(name->Value);
        return text.Length > LongestName ? text[..LongestName] : text;
    }

    /// <summary>The server tells it with the last thing that is taken out, some seconds before the object goes. The limit is that of the look of an empty one (<see cref="EnbClientGameObject"/>, 006FF1D0).</summary>
    private static bool IsEmptied(EnbClientGameObject obj) => obj.AuxDataTree != null && ((EnbHarvestableAuxData*)obj.AuxDataTree)->PercentFull.Value < 1e-4f;
}
