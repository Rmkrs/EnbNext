using EnbNext.Presentation;
namespace EnbNext.App;
internal sealed partial class MultiboxPeer
{
    private readonly object peerFeedbackGate=new();
    private long sentShortcutRevision=-1;
    internal MultiboxState Current=>Volatile.Read(ref current);
    internal static MultiboxState MergeShortcutFeedback(MultiboxState known,MultiboxState? update)
        =>update is not null && update.Instance==known.Instance && update.Account==known.Account &&
          update.Character==known.Character && update.Avatar==known.Avatar && update.Server==known.Server &&
          update.Context==known.Context && update.ShortcutRevision>known.ShortcutRevision &&
          update.Shortcuts is {Length:<=12} slots && slots.All(s=>s is not null && s.Slot is >=0 and <12)
          ?known with {Shortcuts=slots,ShortcutRevision=update.ShortcutRevision}:known;
    /// <summary>A discovery round's states merged with the known ones: a peer whose state is unchanged keeps its known
    /// instance, and an unchanged set keeps its array, so readers that compare by reference see no change.</summary>
    internal static MultiboxState[] MergeDiscovered(MultiboxState[] known,List<MultiboxState> found)
    {
        bool same=known.Length==found.Count;
        for(int i=0;i<found.Count;i++)
        {
            MultiboxState? previous=null;
            foreach(var p in known)if(p.Instance==found[i].Instance){previous=p;break;}
            var merged=MergeShortcutFeedback(found[i],previous);
            if(previous is not null&&SameState(previous,merged))merged=previous;
            found[i]=merged;
            if(same&&!ReferenceEquals(known[i],merged))same=false;
        }
        return same?known:found.ToArray();
    }
    /// <summary>Whether two states of a peer say the same (arrays and the harvest by their contents).</summary>
    internal static bool SameState(MultiboxState a,MultiboxState b)
        =>ReferenceEquals(a,b)||a.GroupMembers.AsSpan().SequenceEqual(b.GroupMembers)&&a.Shortcuts.AsSpan().SequenceEqual(b.Shortcuts)&&
          (a.Harvest is null?b.Harvest is null:a.Harvest.Same(b.Harvest))&&
          a with {GroupMembers=b.GroupMembers,Shortcuts=b.Shortcuts,Harvest=b.Harvest}==b;
    private void AcceptShortcutFeedback(MultiboxState update)
    {
        lock(peerFeedbackGate)
        {
            var old=peers;int index=Array.FindIndex(old,p=>p.Instance==update.Instance);
            if(index<0)return;
            var merged=MergeShortcutFeedback(old[index],update);
            if(ReferenceEquals(merged,old[index]))return;
            var next=(MultiboxState[])old.Clone();next[index]=merged;Volatile.Write(ref peers,next);
        }
    }
    public async Task PublishShortcutsAsync(EnbRemoteShortcut[] slots)
    {
        var state=Current;
        if(!state.Shortcuts.SequenceEqual(slots)){Publish(state with {Shortcuts=slots});state=Current;}
        if(state.ShortcutRevision==sentShortcutRevision)return;
        sentShortcutRevision=state.ShortcutRevision;
        foreach(var peer in Peers)
        {
            if(!peer.Leader || peer.Server!=state.Server || !peer.GroupMembers.Contains(state.Avatar) ||
                peer.Context is not {} context || state.Context?.Sector!=context.Sector)continue;
            try{await ExchangeAsync(peer.Instance,new(Version,"feedback",Instance,Guid.Empty,"",state),false,TimeSpan.FromSeconds(2));}
            catch(Exception ex) when(ex is IOException or OperationCanceledException or ObjectDisposedException or TimeoutException or System.Text.Json.JsonException or InvalidDataException){}
        }
    }
}
