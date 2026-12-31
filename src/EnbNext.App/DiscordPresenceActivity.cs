namespace EnbNext.App;

internal sealed record DiscordPresenceActivity(string Details,string State,long StartedAt)
{
    public int? PartySize {get;init;}
    public static DiscordPresenceActivity Create(string location,bool docked,string profession,ulong level,string? name,long startedAt)
        =>new(Limit(docked?"Docked at "+location:location),
            Limit(string.IsNullOrEmpty(name)?$"{profession} · Level {level}":$"{name} · {profession} · Level {level}"),startedAt);
    internal static DiscordPresenceActivity Combine(DiscordPresenceActivity self,string sector,IEnumerable<(string Sector,DiscordPresenceActivity Presence)> peers)
    {
        int count=1;long started=self.StartedAt;HashSet<string>? sectors=null;
        foreach(var peer in peers){count++;(sectors??=new(StringComparer.OrdinalIgnoreCase){sector}).Add(peer.Sector);started=Math.Min(started,peer.Presence.StartedAt);}
        return sectors is null?self:new(Limit(sectors.Count==1?sector:$"Across {sectors.Count} sectors"),$"Multiboxing \u00b7 {count} ships",started){PartySize=count};
    }
    // Discord's text fields are limited to 128 UTF-8 bytes. Keep complete runes.
    private static string Limit(string value)
    {
        int bytes=0,chars=0;
        foreach(var rune in value.EnumerateRunes())
        {if(bytes+rune.Utf8SequenceLength>128)break;bytes+=rune.Utf8SequenceLength;chars+=rune.Utf16SequenceLength;}
        return chars==value.Length?value:value[..chars];
    }
}
