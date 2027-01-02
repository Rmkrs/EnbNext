using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>Together through a gate. The leader's press, by the player or by the autopilot, is held back: first those of his own that fly in his formation take the gate as their target and use it, each by its own button and one after the other, and he goes
/// last, when the gate has all of them or after a short time. Whom the gate never had and who is still there when he has gone uses it once more. The server may take somebody along by itself at any time: a ship that the gate has locked, or that has gone, is in the gate,
/// whoever did it, and nothing is sent for it any more. No option is asked: the formation is what counts, as for the server.</summary>
internal sealed unsafe partial class NextMultibox
{
    private const string GatePressed = "gatePressed", GateAnswer = "gateAnswer", GateOff = "gateOff", GateMissed = "gateMissed";

    /// <summary>A ship that the gate takes is locked 0.1 to 0.2 seconds after the press and is gone 5 to 8.4 seconds after it. So long the leader waits for the answers after the turn of the last one; so long a follower waits for the button, and for the
    /// lock after its own press (milliseconds).</summary>
    public const uint GateAnswerTime = 2000, GateReadyTime = 4000, GateLockTime = 2000;
    /// <summary>Those who travel together arrive within half a second. So long the leader has to be gone before one whom the gate never had counts as left behind; and an order that is older than that other time is none any more (milliseconds).</summary>
    public const uint GateWait = 3000, GateOrderAge = 5000;
    /// <summary>So long a press of the leader that leads nowhere is remembered, so long the leader waits while his ship is locked and not by the gate (the server scans some who have come into a sector, for 5.5 seconds),
    /// so long the server may take to show the gate's button, and so long the gate may take after the own press (milliseconds).</summary>
    public const uint GateForgotten = 20000, GateScanTime = 6000, GateButtonTime = 3000, GateOwnTime = 15000;
    // Why not: the lower half of the verb (2: too far), or one of these.
    private const uint Taken = 0, TooFar = 2, NoButton = 0x10000, NoLock = 0x10001, OtherPlans = 0x10002, Scanned = 0x10003;

    // ---- the leader

    private sealed class GateLead(uint gate, EnbMultiboxContext context, uint pressed, bool byPilot, bool warps)
    {
        public readonly uint Gate = gate, Pressed = pressed;
        public readonly EnbMultiboxContext Context = context;
        public readonly bool ByPilot = byPilot;
        /// <summary>The warp that brought him here has not ended yet.</summary>
        public bool Warps = warps;
        public readonly List<(Guid Who, string Name, uint? Answer)> Others = [];
    }

    private GateLead? _gateLead;
    // Whom it told of the gate, and who stayed behind, until he has loaded and can read it.
    private readonly List<Guid> _toldOfGate = [];
    private readonly List<string> _missed = [];
    // After a press that was called off: who has not answered yet and may be in the gate all the same.
    private readonly List<Guid> _calledOff = [];
    // By hand, with a formation: it is made once more behind the gate when it has gone.
    private (Guid[] Who, uint Sector, int Formation)? _behindGate;

    /// <summary>The leader has pressed "Gate", and his own go first.</summary>
    public bool IsLeadingThroughGate => _gateLead != null;

    private bool HoldsGate(uint gate)
    {
        if (Bus is not { } bus || !Options.Enabled || Context is not { } context || !client.IsGroupLeader() || (client.GetMainViewTarget()?.ObjectId ?? 0) != gate || IsInGate()) return false;
        if (_gateLead is { } already && already.Gate == gate && already.Context == context) return true;
        var lead = new GateLead(gate, context, client.FrameTime, _play?.Autopilot.IsOn == true, WarpsItself);
        _toldOfGate.Clear();
        _calledOff.Clear();
        string clock = LeaveClock().ToString(System.Globalization.CultureInfo.InvariantCulture);
        foreach (var peer in bus.Peers)
        {
            if (!peer.InFormation || !IsWithUs(peer, context) || !CanLead(context, peer.Avatar)) continue;
            SendOfGate(bus, peer.Instance, new(Guid.NewGuid(), GatePressed, gate, context) { Slot = lead.Others.Count, Text = clock });
            lead.Others.Add((peer.Instance, peer.Name, null));
            _toldOfGate.Add(peer.Instance);
        }
        Log?.Invoke($"Gate: +0 ms pressed here {(lead.ByPilot ? "by the autopilot" : "by hand")}; {lead.Others.Count} of the own fly along and go first");
        int formation = (int)client.FindGroup()->Formation.Value;
        _behindGate = !lead.ByPilot && lead.Others.Count > 0 && formation is EnbNextFormation.Slot or EnbNextFormation.Block or EnbNextFormation.Pipe ? ([.. _toldOfGate], context.Sector, formation) : null;
        if (lead.Others.Count == 0) return false;
        _gateLead = lead;
        return true;
    }

    // To each by itself and in order: one that hangs holds up nobody else.
    private readonly Dictionary<Guid, Task> _gateSends = [];

    private void SendOfGate(MultiboxPeer bus, Guid to, EnbMultiboxInput note) => _gateSends[to] = SendBehind(_gateSends.GetValueOrDefault(to) ?? Task.CompletedTask, bus, to, note);

    private void StepGateLead(MultiboxPeer bus)
    {
        if (_gateLead is not { } lead) return;
        uint since = client.FrameTime - lead.Pressed;
        lead.Warps &= WarpsItself;
        if (Context != lead.Context || IsInGate())
        {
            // The server has taken him along with one of the others: he is in the gate, and his press falls away.
            _gateLead = null;
            Log?.Invoke($"Gate: +{since} ms the leader {(Context == lead.Context ? "is in the gate" : "has left")} before his own press, which falls away");
        }
        else if (!client.IsGroupLeader()) CallOff(lead, "he does not lead any more");
        else if (Target != lead.Gate) CallOff(lead, "another target");
        else if (WarpsItself && !lead.Warps) CallOff(lead, "a warp");
        else if (lead.ByPilot && _play?.Autopilot.IsOn != true) CallOff(lead, "the autopilot was stopped");
        else
        {
            bool all = true;
            for (int i = 0; i < lead.Others.Count; i++)
            {
                if (lead.Others[i].Answer is null && !IsHereStill(bus, lead, lead.Others[i].Who)) Note(lead, i, Taken);
                all &= lead.Others[i].Answer is not null;
            }

            if (!all && since < (uint)(lead.Others.Count - 1) * DockStagger + GateAnswerTime || IsLocked() && since < GateScanTime) return;
            _gateLead = null;
            bool can = client.CanUseVerb(lead.Gate, EnbVerbs.Gate), went = can && client.UseVerbQuietly(EnbVerbs.Gate);
            NoteLead(lead, since, all, can, went);
            if (!went && lead.ByPilot) _play?.Autopilot.Stop("Command refused");
        }
    }

    private void NoteLead(GateLead lead, uint since, bool all, bool can, bool went)
        => Log?.Invoke($"Gate: +{since} ms the leader {(went ? "uses it" : can ? "pressed, and the button did nothing" : "cannot use it")}; {lead.Others.Count(static o => o.Answer == Taken)} of {lead.Others.Count} are in the gate{(all ? "" : ", not all have answered")}");

    // Who loads, or is in another sector, has gone; who has quit is not waited for either.
    private static bool IsHereStill(MultiboxPeer bus, GateLead lead, Guid who)
    {
        foreach (var peer in bus.Peers) if (peer.Instance == who) return peer.Context?.Sector == lead.Context.Sector;
        return false;
    }

    private void Note(GateLead lead, int at, uint answer)
    {
        lead.Others[at] = lead.Others[at] with { Answer = answer };
        Log?.Invoke($"Gate: +{client.FrameTime - lead.Pressed} ms number {at + 1} {(answer == Taken ? "is in the gate, or gone" : "does not go: " + WhyNot(answer))}");
    }

    // He has turned to something else before his own press: who has not pressed yet stays. Who is in the gate goes through it, for nobody can call a ship back from there.
    private void CallOff(GateLead lead, string why)
    {
        (_gateLead, _behindGate) = (null, null);
        foreach (var (who, name, answer) in lead.Others)
        {
            if (answer == Taken) SayGone(name);
            else if (answer is null) _calledOff.Add(who);
            if (answer != Taken && Bus is { } bus) SendOfGate(bus, who, new(Guid.NewGuid(), GateOff, lead.Gate, lead.Context));
        }
        _toldOfGate.Clear();
        Log?.Invoke($"Gate: +{client.FrameTime - lead.Pressed} ms called off: {why}; {lead.Others.Count(static o => o.Answer == Taken)} of {lead.Others.Count} are in the gate");
        if (lead.ByPilot && _play?.Autopilot.IsOn == true) _play.Autopilot.Stop("Command refused", "you turned away from the gate.");
    }

    private void SayGone(string name) => client.SayPlain(0x13, name + " is already going through the gate.");

    private void HearAnswer(MultiboxState from, uint answer)
    {
        if (_gateLead is { } lead)
        {
            int at = lead.Others.FindIndex(o => o.Who == from.Instance);
            if (at < 0) return;
            Note(lead, at, answer);
        }
        else if (_calledOff.Remove(from.Instance) && answer == Taken) SayGone(from.Name);
        else Log?.Invoke("Gate: an answer after the leader's own press: " + (answer == Taken ? "in the gate" : WhyNot(answer)));
    }

    private static string WhyNot(uint answer) => answer switch
    {
        TooFar => "too far", NoButton => "no button", NoLock => "the gate did not take it", OtherPlans => "its player does something else", Scanned => "locked, and not by the gate", _ => $"its button is off ({answer})"
    };

    // Behind the gate, without the autopilot: the formation once more, if it has gone, as at the end of a route.
    private void LookBehindGate()
    {
        if (_behindGate is not { } gate || _gateLead != null || Context is not { } context || context.Sector == gate.Sector) return;
        _behindGate = null;
        if (_play?.Autopilot.IsOn != true) (_last, _lastSector, _lastSince, _stood, _formation) = (gate.Who, context.Sector, client.FrameTime, true, gate.Formation);
    }

    // ---- those who follow

    private sealed class Passage(Guid leader, uint gate, uint? to, EnbMultiboxContext own, uint pressed, int place, long clock)
    {
        public readonly Guid Leader = leader;
        public readonly uint Gate = gate, Pressed = pressed;
        public readonly EnbMultiboxContext Own = own;
        /// <summary>The sector it leads to; null: not known here.</summary>
        public readonly uint? To = to;
        /// <summary>Among those told: the server loses some of what comes at once, so each waits a little longer than the one before.</summary>
        public readonly int Place = place;
        /// <summary>The leader's press, by the clock that all clients share.</summary>
        public readonly long Clock = clock;
        /// <summary>It goes before the leader, who waits for its answer.</summary>
        public bool First = true;
        public uint? Gone, Came, Asked, Used;
        /// <summary>Since when the gate has the ship, by the own press or because the server took it along: nothing is sent for it any more.</summary>
        public uint? InGate;
    }

    private Passage? _passage;

    private long SincePress(Passage way) => LeaveClock() - way.Clock;

    private void HearOfGate(MultiboxState? from, string action, EnbMultiboxInput? input)
    {
        if (!Options.Enabled || from is null || from.Server != Pilot.Server || input is null) return;
        switch (action)
        {
            case GateMissed:
                if (_toldOfGate.Remove(from.Instance)) _missed.Add(from.Name + (input.Target == TooFar ? " stayed behind at the gate: too far away." : " stayed behind: the gate cannot be used now."));
                return;
            case GateAnswer:
                HearAnswer(from, input.Target);
                return;
            case GateOff:
                if (_passage is { } last && last.Leader == from.Instance && last.Gate == input.Target) LeaveGateAlone("the leader has called it off");
                return;
        }
        if (!from.Leader || !IsOwn(from.Instance) || client.IsGroupLeader() || input.Target == 0 || Context is not { } context || input.Context.Sector != context.Sector) return;
        if (!long.TryParse(input.Text, System.Globalization.CultureInfo.InvariantCulture, out long clock) || LeaveClock() - clock is < 0 or > GateOrderAge) return;
        _passage = new(from.Instance, input.Target, _play?.Routes.GateLeadsTo(input.Target), context, client.FrameTime, Math.Clamp(input.Slot, 0, 16), clock);
        Log?.Invoke($"Gate: +{SincePress(_passage)} ms the leader has pressed; this ship goes before him as number {input.Slot + 1}");
    }

    private void Answer(Passage way, uint answer)
    {
        if (Bus is { } bus) SendOfGate(bus, way.Leader, new(Guid.NewGuid(), GateAnswer, answer, way.Own));
    }

    // The player has other plans with this ship: it stays.
    private void LeaveGateAlone(string why)
    {
        if (_passage is not { Used: null, InGate: null } way) return;
        _passage = null;
        if (way.First) Answer(way, OtherPlans);
        Log?.Invoke($"Gate: +{SincePress(way)} ms the leader is not followed: " + why);
    }

    void IEnbOwnDeeds.Steered() => LeaveGateAlone("the player flies");

    private void StepGate(MultiboxPeer bus)
    {
        StepGateLead(bus);
        LookBehindGate();
        if (_missed.Count > 0 && Context is not null)
        {
            foreach (string line in _missed) client.SayPlain(0x13, line);
            _missed.Clear();
        }
        if (_passage is not { } way) return;
        uint now = client.FrameTime;
        if (Context != way.Own)
        {
            _passage = null;
            if (way.First) Answer(way, Taken); // gone, whoever did it
            NoteLeft(way, now);
            return;
        }
        if (way.InGate is null && (IsInGate() || way.Used is not null && IsLocked()))
        {
            way.InGate = now;
            if (way.First) NoteAnswer(way, Taken);
            way.First = false;
        }
        if (way.InGate is { } since)
        {
            if (now - since >= GateOwnTime) Miss(way, NoLock);
            return;
        }
        if (way.First)
        {
            GoFirst(way, now);
            return;
        }
        if (way.Used is { } used)
        {
            if (now - used >= GateOwnTime) Miss(way, NoLock);
            return;
        }
        MultiboxState? leader = null;
        foreach (var peer in bus.Peers) if (peer.Instance == way.Leader) leader = peer;
        if (leader is null || !client.IsInGroup() || client.IsGroupLeader() || Array.IndexOf(Members(), leader.Avatar) < 0)
        {
            LeaveGateAlone("the leader is not there any more");
            return;
        }
        if (leader.StationContext is not null)
        {
            LeaveGateAlone("the leader is in a station");
            return;
        }
        if (leader.Context?.Sector == way.Own.Sector)
        {
            way.Gone = null;
            if (now - way.Pressed >= GateForgotten) LeaveGateAlone("the leader has not gone");
            return;
        }
        if (WarpsItself || _play?.Autopilot.IsOn == true)
        {
            LeaveGateAlone("this ship has its own way");
            return;
        }
        uint gone = way.Gone ??= now;
        if (now - gone < GateWait + (uint)way.Place * DockStagger) return;
        if (way.To is { } to)
        {
            if (leader.Context is not { } there) return; // he loads
            if (there.Sector != to)
            {
                LeaveGateAlone("the leader went another way");
                return;
            }
            if (now - (way.Came ??= now) < (uint)way.Place * DockStagger) return;
        }

        if (way.Asked is not { } asked)
        {
            SayLeftBehind(bus, way, now - gone);
            way.Asked = now;
            if (!Aim(way)) Miss(way, NoButton);
            return;
        }
        if (IsLocked()) way.Asked = now; // a scan: until it is over
        else if (!Press(way, now) && now - asked >= GateButtonTime) Miss(way, FindReason(way));
    }

    // Before the leader: the gate as the target, in its turn the button, and the answer when the gate has the ship.
    private void GoFirst(Passage way, uint now)
    {
        if (way.Used is { } used)
        {
            if (now - used < GateLockTime) return;
            (way.First, way.Used) = (false, null); // once more when the leader has gone, if the gate does not take it by then
            NoteAnswer(way, NoLock);
            return;
        }
        if (way.Asked is null)
        {
            way.Asked = now;
            Aim(way);
        }
        uint waited = now - way.Pressed, turn = (uint)way.Place * DockStagger;
        // The warp that brought the formation here can end a little later than the leader's.
        if (waited < turn || !WarpsItself && Press(way, now) || waited < turn + GateReadyTime) return;
        (way.First, way.Asked) = (false, null);
        NoteAnswer(way, IsLocked() ? Scanned : FindReason(way));
    }

    private void NoteAnswer(Passage way, uint answer)
    {
        Answer(way, answer);
        Log?.Invoke($"Gate: +{SincePress(way)} ms " + (answer == Taken ? "the gate has this ship" : "not before the leader: " + WhyNot(answer)));
    }

    // False: the gate is not known here.
    private bool Aim(Passage way)
    {
        if (Target == way.Gate) return true;
        if (client.FindClientObjectByObjectId(way.Gate) is not { } gate) return false;
        client.SelectQuietly(gate);
        _asked = way.Gate;
        return true;
    }

    private bool Press(Passage way, uint now)
    {
        if (Target != way.Gate || !client.CanUseVerb(way.Gate, EnbVerbs.Gate) || IsLocked()) return false;
        way.Used = now;
        way.Asked = null;
        bool went = client.UseVerbQuietly(EnbVerbs.Gate);
        NotePress(way, went);
        return true;
    }

    private void NotePress(Passage way, bool went) => Log?.Invoke($"Gate: +{SincePress(way)} ms this ship uses it by itself" + (went ? "" : ", and the button did nothing"));

    private uint FindReason(Passage way) => client.FindVerb(way.Gate, EnbVerbs.Gate) is { } verb && (verb & ~EnbVerbs.KindMask) is not 0 and var why ? why : NoButton;

    private void NoteLeft(Passage way, uint now)
        => Log?.Invoke($"Gate: +{SincePress(way)} ms this ship has left, " + (client.IsConnectionLost ? "the connection is lost" : way.Used is { } own ? $"{now - own} ms after its own press" : "with the leader"));

    private void SayLeftBehind(MultiboxPeer bus, Passage way, uint gone)
        => Log?.Invoke($"Gate: +{SincePress(way)} ms LEFT BEHIND; the leader is gone for {gone} ms; place {way.Place + 1}, the gate never had this ship, " +
            $"{bus.Peers.Count(p => p.Instance != way.Leader && IsWithUs(p, way.Own))} more of the own are still here");

    private void Miss(Passage way, uint reason)
    {
        _passage = null;
        if (Bus is { } bus) SendOfGate(bus, way.Leader, new(Guid.NewGuid(), GateMissed, reason, way.Own));
        Log?.Invoke($"Gate: +{SincePress(way)} ms this ship stays: " + WhyNot(reason));
    }

    // Locked by the gate: the state 4 of the warp comes with it. (16 of the 17 recorded jumps; one had the lock alone, as a scan has it, and while that lasts nothing is sent either.)
    private bool IsInGate() => IsLocked() && ((EnbShipAuxData*)client.GetPlayerObject()!.AuxDataTree)->PrivateWarpState is { Property.State: not 0, Value: 4 };

    // Nobody can steer the ship. In a warp it is the same, and the own warp is over when this is asked.
    private bool IsLocked()
    {
        if (WarpsItself || client.GetPlayerObject() is not { } ship || !ship.IsShip() || ship.AuxDataTree == null) return false;
        var data = (EnbShipAuxData*)ship.AuxDataTree;
        return data->LockSpeed.Property.State != 0 && data->LockSpeed.Value != 0;
    }

    private void StopGate()
    {
        if (_gateLead is { } lead)
        {
            _gateLead = null;
            if (Context == lead.Context && client.CanUseVerb(lead.Gate, EnbVerbs.Gate)) client.UseVerbQuietly(EnbVerbs.Gate);
        }
        (_passage, _behindGate) = (null, null);
        _toldOfGate.Clear();
        _calledOff.Clear();
        _missed.Clear();
    }
}
