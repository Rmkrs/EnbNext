using EnbNext.Engine;
using EnbNext.Presentation;

namespace EnbNext.App;

/// <summary>Leading and following in space. What the leader does himself, his client tells those of his own clients that follow it; each does it with its own buttons, when its own client allows it. No key is sent to anybody. All of it in steps of the
/// frame: only the sending over the pipe goes on beside it.</summary>
internal sealed partial class NextMultibox : IEnbOwnDeeds
{
    /// <summary>The time between two who dock or land: the server loses some that come at once, the leader's too.</summary>
    public const uint DockStagger = 400;
    private const int MostWaiting = 128;

    private sealed class Lead(EnbMultiboxInput input, uint verb, MultiboxState[] followers)
    {
        public readonly EnbMultiboxInput Input = input;
        public readonly uint Verb = verb;
        public readonly MultiboxState[] Followers = followers;
        public int Next;
        public uint Sent;
        public bool Waits;
    }

    private readonly Queue<(EnbMultiboxInput Input, MultiboxState To)> _telling = [];
    private Task<bool> _sending = Task.FromResult(true);
    private Lead? _lead;
    private uint _asked;

    /// <summary>The pipe to the others; null while the player has this switched off.</summary>
    public MultiboxPeer? Bus { get; set; }

    /// <summary>He has pressed dock or land, and the others go first.</summary>
    public bool IsLeadingIn => _lead != null;

    void IEnbOwnDeeds.Targeted(uint target)
    {
        if (target != 0 && target != _passage?.Gate) LeaveGateAlone("the player has chosen another target");
        Tell("target", target);
    }

    void IEnbOwnDeeds.FiredAll()
    {
        LeaveGateAlone("the player fires");
        Tell("fire", client.GetMainViewTarget()?.ObjectId ?? 0);
    }

    bool IEnbOwnDeeds.Holds(uint target, uint verb)
    {
        LeaveGateAlone("the player has pressed a button of the target");
        if (verb == EnbVerbs.Gate) return HoldsGate(target);
        string? action = verb switch { EnbVerbs.Dock => "dock", EnbVerbs.Land => "land", _ => null };
        if (action is null || Context is not { } context || (client.GetMainViewTarget()?.ObjectId ?? 0) != target) return false;
        if (_lead != null) return true;
        var followers = Followers(action, context);
        if (followers.Length == 0) return false;
        var input = new EnbMultiboxInput(Guid.NewGuid(), action, target, context);
        _lead = new(action == "dock" ? WithDraw(input) : input, verb, followers);
        return true;
    }

    // Those that do this after the leader, in the order of the pipe.
    private MultiboxState[] Followers(string action, EnbMultiboxContext context)
        => Bus is not { } bus || !Options.Enabled ? [] : [.. bus.Peers.Where(p => p.Follows(action) && p.Server == Pilot.Server && p.ContextFor(action)?.Sector == context.Sector && p.GroupMembers.Contains(context.Avatar) && CanLead(context, p.Avatar))];

    private void Tell(string action, uint target)
    {
        if (Bus == null || Context is not { } context) return;
        EnbMultiboxInput? input = null;
        foreach (var follower in Followers(action, context))
        {
            if (_telling.Count >= MostWaiting) return;
            _telling.Enqueue((input ??= new(Guid.NewGuid(), action, target, context), follower));
        }
    }

    /// <summary>Once a frame, behind the client's own.</summary>
    public void Step()
    {
        StepDamage();
        NoteOffer();
        LookAtPress();
        LookAtLeaving();
        if (Bus is not { } bus || !Options.Enabled)
        {
            _telling.Clear();
            StopTravel();
            StopSharing();
            StopStation();
            StopGate();
            if (_lead is { } alone) EndLead(alone);
            return;
        }
        Look(bus);
        StepShared(bus);
        StepShortcuts(bus);
        if (bus.TryReceive(out var message) && message is not null) Receive(bus, message);
        StepTogether(bus);
        StepGate(bus);
        // One after the other, so that they come in the order the player did them.
        while (_sending.IsCompleted)
        {
            HearOfOpener();
            if (!_telling.TryDequeue(out var next))
            {
                if (!_words.TryDequeue(out var note) && !_notes.TryDequeue(out note)) break;
                _sending = SendNote(bus, note.To, note.Note);
                continue;
            }
            bool opens = next.Input.Id == _opener;
            // Who launches is on his way out of the station by now; that he leads was looked at when he went.
            if ((next.Input.Action == "launch" || CanLead(next.Input.Context, next.To.Avatar, !IsHarvest(next.Input.Action) && next.Input.Action is not ("shortcut" or "wormhole" or "form"))) && StillFollows(bus, next.To, next.Input)) (_sending, _asksOpener) = (Send(bus, next.To, next.Input), opens);
            else if (opens) LoseOpener();
        }
        if (_lead is { } lead && _sending.IsCompleted) StepLead(bus, lead);
    }

    private void StepLead(MultiboxPeer bus, Lead lead)
    {
        if (lead.Waits)
        {
            // One that could not be reached costs no time.
            if (_sending is { IsCompletedSuccessfully: true, Result: true })
            {
                if (lead.Sent == 0) lead.Sent = Math.Max(1, client.FrameTime);
                if (client.FrameTime - lead.Sent < DockStagger) return;
            }
            (lead.Waits, lead.Sent) = (false, 0);
        }
        if (lead.Next == lead.Followers.Length || !CanLead(lead.Input.Context, lead.Followers[lead.Next].Avatar))
        {
            EndLead(lead);
            return;
        }
        lead.Waits = true;
        _sending = Send(bus, lead.Followers[lead.Next++], lead.Input);
    }

    // The leader's own press goes last, if it can still be made.
    private void EndLead(Lead lead)
    {
        _lead = null;
        if (Context == lead.Input.Context && client.CanUseVerb(lead.Input.Target, lead.Verb)) client.UseVerbQuietly(lead.Verb);
    }

    // The same client in the same place, and the leader is still in its group.
    private static bool StillFollows(MultiboxPeer bus, MultiboxState follower, EnbMultiboxInput input)
    {
        foreach (var peer in bus.Peers)
            if (peer.Instance == follower.Instance) return peer.ContextFor(input.Action) == follower.ContextFor(input.Action) && peer.GroupMembers.Contains(input.Context.Avatar);
        return false;
    }

    private static async Task<bool> Send(MultiboxPeer bus, MultiboxState to, EnbMultiboxInput input)
    {
        try
        {
            await bus.SendAsync(to.Instance, "command", input.Id, input.Action, command: input, recipient: to.ContextFor(input.Action)).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException) { return false; } // it has gone
    }

    private static async Task<bool> SendNote(MultiboxPeer bus, Guid leader, EnbMultiboxInput note)
    {
        try
        {
            await bus.SendAsync(leader, "event", note.Id, note.Action, command: note).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException) { return false; } // it has gone
    }

    private static async Task SendBehind(Task before, MultiboxPeer bus, Guid to, EnbMultiboxInput note)
    {
        await before.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await SendNote(bus, to, note).ConfigureAwait(false);
    }

    // The target that is shown, or the one the server was asked for and has not named yet.
    private uint Target => client.Targeting12A4 is { IsPending10: true } ? _asked : client.GetMainViewTarget()?.ObjectId ?? 0;

    private void Receive(MultiboxPeer bus, MultiboxMessage message)
    {
        MultiboxState? leader = null;
        foreach (var peer in bus.Peers) if (peer.Instance == message.Origin) leader = peer;
        if (message is { Kind: "event", Action: "harvestNote" })
        {
            ShowNote(leader, message.Command);
            return;
        }
        if (message is { Kind: "event", Action: WarpStop or RouteEnd })
        {
            HearOfWarp(leader, message.Action, message.Command);
            return;
        }
        if (message is { Kind: "event", Action: LeaveGame or LeaveAnswer })
        {
            HearOfLeaving(leader, message.Action, message.Command);
            return;
        }
        if (message is { Kind: "event", Action: GatePressed or GateAnswer or GateOff or GateMissed })
        {
            HearOfGate(leader, message.Action, message.Command);
            return;
        }
        if (!message.Allows(leader, message.Action == "launch" ? StationContext : Context, Pilot.Server, Options)) return;
        var input = message.Command!;
        if (input.Action is "wormhole" or "form")
        {
            if (input.Action == "wormhole") LeaveGateAlone("the leader goes through a wormhole");
            Travel(input);                              // behind a wormhole nobody flies in a formation yet
            return;
        }
        if (IsHarvest(input.Action))
        {
            Harvest(input, message.Origin);             // nor need he for this
            return;
        }
        if (input.Action == "shortcut")
        {
            if (!client.IsGroupLeader() && client.Mode is 0 or 1 or 5) client.PressShortcut((int)input.Target);
            return;
        }
        if (!CanFollow(input, message.Recipient!)) return;
        switch (input.Action)
        {
            case "target":
                var obj = input.Target == 0 ? null : client.FindClientObjectByObjectId(input.Target);
                if (obj == null && input.Target != 0) return;
                client.SelectQuietly(obj);
                _asked = input.Target;
                break;
            case "fire":
                if (!Options.FollowLeaderTarget || Target == input.Target) client.FireAllQuietly();
                break;
            case "launch": client.LaunchQuietly(); break;
            case "dock" or "land":
                uint verb = input.Action == "dock" ? EnbVerbs.Dock : EnbVerbs.Land;
                if (input.Action == "dock") TakeDraw(input);
                if (input.Target != 0 && Target == input.Target && client.CanUseVerb(input.Target, verb)) client.UseVerbQuietly(verb);
                break;
        }
    }
}
