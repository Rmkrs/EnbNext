namespace EnbNext.Presentation;

public sealed record EnbMultiboxContext(uint Character,uint Avatar,uint Ship,ulong Owner,uint Sector,Guid Session=default);
public sealed record EnbMultiboxInput(Guid Id,string Action,uint Target,EnbMultiboxContext Context)
{
    /// <summary>The leader's arrival spawn draw (0..1) carried by a dock press; 0 when none.</summary>
    public double SpawnDraw {get;init;}
    /// <summary>Next shared harvesting: the harvest window slot a "harvestItem" command takes.</summary>
    public int Slot {get;init;}
    /// <summary>Next shared harvesting: a follower's game message passed to the leader ("harvestNote").</summary>
    public string? Text {get;init;}
}
