using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What an object is to who chooses a target (007C4940); several hold at once.</summary>
[Flags]
public enum EnbTargetKinds
{
    None = 0,
    Player = 2,
    /// <summary>A ship of the game, or whatever else can be friend or foe.</summary>
    Mob = 4,
    Navigation = 8,
    Object = 0x10,
    /// <summary>The player.</summary>
    Self = 0x20,
    Group = 0x40,
    Attacking = 0x80,
    Enemy = 0x100,
    FriendlyMob = 0x200,
}

/// <summary>The choice of a target (0x14 bytes, vtable 00B07134 over 00B07008; target_find.cpp 00B9F7D4): the next or the one before of all that can be a target, by how far they are from the player, or the
/// nearest of a kind. The server is asked for the target; what the scanner shows is what it answers. The sclient has one, at its +0x12A4. Its +0xC is 0 and nothing reads it. 007C4A80 and 007C61D0 are
/// reached by nothing.</summary>
public sealed unsafe partial class EnbTargeting
{
    private const uint File = 0x00B9F7D4;

    /// <summary>One that can be the target (8 bytes): its <see cref="EnbClientGameObject.Address"/> and the square of its distance.</summary>
    internal struct Candidate
    {
        public uint Object;
        public float Distance;
    }

    /// <summary>+4: the client.</summary>
    private readonly EnbSClient _client04;

    /// <summary>+8: only what has all of these is taken; none: anything.</summary>
    public EnbTargetKinds Filter08 { get; private set; }

    /// <summary>+0x10: the server was asked and has not answered yet. The main view clears it when "TargetGameID" comes (00512400); until then the warp has no way (007BD980).</summary>
    public bool IsPending10 { get; set; }

    /// <summary>TargetingContextCtor 007C6120 (client) over 007C3F10.</summary>
    public EnbTargeting(EnbSClient client) => _client04 = client;

    /// <summary>TargetingClearTarget 007C61B0.</summary>
    public void Clear() => Submit(null);

    /// <summary>ExecuteNextTarget 007C61F0 over 007C3FB0: of all.</summary>
    public void SelectNext()
    {
        Filter08 = EnbTargetKinds.None;
        SubmitChosen(FindNext(_client04.GetMainViewTarget()));
    }

    /// <summary>ExecutePreviousTarget 007C6220 over 007C40E0.</summary>
    public void SelectPrevious()
    {
        Filter08 = EnbTargetKinds.None;
        SubmitChosen(FindPrevious(_client04.GetMainViewTarget()));
    }

    /// <summary>ExecuteNextContextTarget 007C6250 over 007C4210: of the kind that was chosen last.</summary>
    public void SelectNextOfKind() => SubmitOfKind(true);

    /// <summary>ExecutePreviousContextTarget 007C6280 over 007C4240.</summary>
    public void SelectPreviousOfKind() => SubmitOfKind(false);

    /// <summary>ExecuteTargetNearestPlayer 007C4270: the second of the players, for the nearest is the player's own ship.</summary>
    public void SelectNearestPlayer()
    {
        Want(Filter08 = EnbTargetKinds.Player);
        SubmitChosen(FindNext(FindNext(null)));
    }

    /// <summary>ExecuteTargetNearestHostileAttacking 007C42B0 (<see cref="EnbTargetKinds.Attacking"/>), ExecuteTargetNearestEnemyMob 007C42E0 (<see cref="EnbTargetKinds.Enemy"/>),
    /// ExecuteTargetNearestFriendlyMob 007C4310 (<see cref="EnbTargetKinds.FriendlyMob"/>), ExecuteTargetNearestNavigation 007C4340 (<see cref="EnbTargetKinds.Navigation"/>) and
    /// ExecuteTargetNearestObject 007C4370 (<see cref="EnbTargetKinds.Object"/>).</summary>
    public void SelectNearest(EnbTargetKinds kind)
    {
        Want(Filter08 = kind);
        SubmitChosen(FindNext(null));
    }

    /// <summary>TargetGroupMemberByIndex 007C43A0(index) (RET 4; raw): one of the group. A number of 5 and above is reported (00B9F7AC, line 0xB5). Without a group, and for a place in it that
    /// is empty, nothing; one who is not in the sector: no target.</summary>
    public void SelectGroupMember(uint index)
    {
        Want(Filter08 = EnbTargetKinds.Group);
        if (index >= 5)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9F7AC, File, 0xB5);
            return;
        }
        var group = _client04.FindGroup();
        if (group == null || index >= group->Members.End - group->Members.Begin) return;
        uint id = (uint)((EnbGroupMemberAuxData*)group->Members.Begin[index])->GameID.Value;
        if (id != 0) SubmitChosen(_client04.FindClientObjectByObjectId(id));
    }

    /// <summary>ExecuteTargetSelf 007C44B0 (raw): the player's object, with its group as the kind when there is one.</summary>
    public void SelectSelf()
    {
        Filter08 = _client04.IsInGroup() ? EnbTargetKinds.Group : EnbTargetKinds.Player;
        SubmitChosen(_client04.GetPlayerObject());
    }

    /// <summary>TargetingSelectObject 007C44F0(object) (RET 4): that object, and its kinds from now on; null: none, and the kind stays.</summary>
    public void Select(EnbClientGameObject? obj)
    {
        if (obj != null) Filter08 = GetKinds(obj);
        SubmitChosen(obj);
    }

    /// <summary>vt+4, SubmitTargetSelection 007C62B0(object) (RET 4; raw): the server is asked for it, with the ids of the player and of the object, 0 for none. What is the target already is not
    /// asked for.</summary>
    private void Submit(EnbClientGameObject? obj)
    {
        if (obj == _client04.GetMainViewTarget()) return;
        EnbRequestTargetPacket packet;
        EnbRequestTargetPacket.Construct(&packet, _client04.PlayerObjectId, obj?.ObjectId ?? 0);
        _client04.SendPacket(&packet.Base);
        IsPending10 = true;
        (_client04 as EnbSClient)?.PlayersDeeds?.Targeted(obj?.ObjectId ?? 0); // Next's own
    }

    /// <summary>FindNextTargetCandidate 007C3FF0(after) (RET 4; raw): the one behind it; behind the last, and for one that is not among them, the first. Without any: the one that was given.</summary>
    internal EnbClientGameObject? FindNext(EnbClientGameObject? after)
    {
        EnbHeapVector<Candidate> found = default;
        found.Construct();
        FindCandidates(ref found);
        if (found.Count == 0)
        {
            found.Destruct();
            return after;
        }
        var at = found.First;
        if (after != null)
        {
            while (at != found.Last && at->Object != after.Address) at++;
            if (at != found.Last) at++;
            if (at == found.Last) at = found.First;
        }
        uint address = at->Object;
        found.Destruct();
        return FindByAddress(address);
    }

    /// <summary>FindPreviousTargetCandidate 007C4120(before) (RET 4; raw): the one in front of it; for the first, for none and for one that is not among them the last.</summary>
    internal EnbClientGameObject? FindPrevious(EnbClientGameObject? before)
    {
        EnbHeapVector<Candidate> found = default;
        found.Construct();
        FindCandidates(ref found);
        if (found.Count == 0)
        {
            found.Destruct();
            return before;
        }
        var at = found.Last;
        if (before != null)
        {
            at = found.First;
            while (at != found.Last && at->Object != before.Address) at++;
        }
        if (at == found.First) at = found.Last;
        uint address = at[-1].Object;
        found.Destruct();
        return FindByAddress(address);
    }

    // Retail's list has the object itself.
    private EnbClientGameObject? FindByAddress(uint address)
    {
        for (var node = _client04.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
            if (node.NodeObject is { } obj && obj.Address == address) return obj;
        return null;
    }

    /// <summary>BuildSortedTargetCandidateList 007C4530(list) (RET 4; raw): what can be a target and has the kinds asked for, the nearest to the player first. No player: reported (00B9F808, line
    /// 0xD8). An entry without an object is asserted (00B9E6AC, line 0xED).</summary>
    private void FindCandidates(ref EnbHeapVector<Candidate> found)
    {
        if (_client04.GetPlayerObject() is not { } player)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9F808, File, 0xD8);
            return;
        }
        for (var node = _client04.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            if (node.NodeObject is not { } obj)
            {
                EnbRetailReport.ReportAssertionFailure(0x00B9E6AC, File, 0xED);
                continue;
            }
            if (!obj.CanBeTargeted() || !(_isStrictStep ? IsAlike(obj) : Filter08 == EnbTargetKinds.None || (GetKinds(obj) & Filter08) == Filter08)) continue;
            if ((_client04 as EnbSClient)?.OwnLabels?.HidesEverywhere(obj) == true) continue; // Not in the original client
            found.Append(new Candidate { Object = obj.Address, Distance = EnbClientDistance.BetweenSurfacesSquared(player, obj) });
        }
        Sort(found.First, found.Last);
    }

    /// <summary>GetTargetClassificationFlags 007C4940(object) (RET 4; raw). None: reported (00B7EAFC, line 0xF9).</summary>
    internal EnbTargetKinds GetKinds(EnbClientGameObject? obj)
    {
        if (obj == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7EAFC, File, 0xF9);
            return EnbTargetKinds.None;
        }
        var kinds = obj.Relationship.IsAttacking != 0 ? EnbTargetKinds.Attacking : EnbTargetKinds.None;
        if (obj.ObjectType == 1)
        {
            kinds |= EnbTargetKinds.Player;
            if (obj.ObjectId == _client04.PlayerObjectId)
            {
                kinds |= EnbTargetKinds.Self;
                if (_client04.IsInGroup()) kinds |= EnbTargetKinds.Group;
            }
            if (EnbRadarData.FindOrCreate(obj, true) is { IsInGroup: true }) kinds |= EnbTargetKinds.Group;
            return _client04.IsAttackableInPvp(obj) ? kinds | EnbTargetKinds.Enemy : kinds;
        }
        if (EnbNavigationData.FindOrCreate(obj.Address, false) != null) return kinds | EnbTargetKinds.Navigation;
        if (EnbPlayerRelationship.IsNeutral(obj)) return kinds | EnbTargetKinds.Object;
        kinds |= EnbTargetKinds.Mob;
        return (int)obj.Relationship.Reaction is 0 or 1 ? kinds | EnbTargetKinds.Enemy : kinds | EnbTargetKinds.FriendlyMob;
    }

    /// <summary>The library's std::sort, in 007C4530 and in 007C4E30, 007C4FF0, 007C5040 (raw): parts of more than 16 are divided, then the whole is put in order by insertion. What is as far keeps no
    /// order of its own, so the steps are retail's.</summary>
    internal static void Sort(Candidate* first, Candidate* last)
    {
        if (last - first <= 16)
        {
            Insert(first, first, last);
            return;
        }
        Divide(first, last);
        Insert(first, first, first + 16);
        Insert(null, first + 16, last);
    }

    // 007C4E30 (its third argument is not read), and the loop of 007C4530.
    private static void Divide(Candidate* first, Candidate* last)
    {
        while (last - first > 16)
        {
            var at = Partition(first, last, Median(first->Distance, first[(last - first) / 2].Distance, last[-1].Distance));
            if (last - at > at - first)
            {
                Divide(first, at);
                first = at;
            }
            else
            {
                Divide(at, last);
                last = at;
            }
        }
    }

    private static float Median(float a, float b, float c)
    {
        if (a < b) return b < c ? b : a < c ? c : a;
        return a < c ? a : b < c ? c : b;
    }

    // 007C5040
    private static Candidate* Partition(Candidate* first, Candidate* last, float middle)
    {
        for (; ; first++)
        {
            while (first->Distance < middle) first++;
            do last--;
            while (middle < last->Distance);
            if (last <= first) return first;
            (*first, *last) = (*last, *first);
        }
    }

    // Each from "from" on goes down to its place. With "first" what is less than that one goes in front of it at once; without it something in front of "from" is not greater (007C4FF0).
    private static void Insert(Candidate* first, Candidate* from, Candidate* last)
    {
        for (var at = from; at < last; at++)
        {
            var one = *at;
            var to = at;
            if (first != null && one.Distance < first->Distance)
            {
                for (; to != first; to--) *to = to[-1];
            }
            else
            {
                for (; to != first && one.Distance < to[-1].Distance; to--) *to = to[-1];
            }
            *to = one;
        }
    }
}
