using EnbNext.Presentation;
namespace EnbNext.App;
internal sealed partial class MultiboxPeer
{
    public Func<Guid,long,long,EnbCombatBatch>? CombatRead;
    public Func<uint,EnbCombatTarget>? CombatTargetLife;
    public async Task<MultiboxMessage?> ReadCombatAsync(MultiboxState peer,Guid journal,long after,uint target,uint sector,long since=long.MinValue)
    {
        if(PeerOf(peer.Instance) is null||peer.Server!=current.Server||!current.GroupMembers.Contains(peer.Avatar))return null;
        try
        {
            var reply=await ExchangeAsync(peer.Instance,new(Version,"combat",Instance,Guid.Empty,"",null){CombatJournal=journal,CombatCursor=after,CombatTarget=target,CombatSector=sector,CombatSince=since},true,TimeSpan.FromMilliseconds(500));
            return reply is {Version:Version,Kind:"combat"}&&reply.Origin==peer.Instance&&reply.Combat is {Hits:{Length:<=128}}?reply:null;
        }
        catch(Exception e) when(e is IOException or System.Text.Json.JsonException or OperationCanceledException or InvalidDataException or TimeoutException or ObjectDisposedException){return null;}
    }
}
