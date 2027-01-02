using System.Text.Json;
using EnbNext.Assets;

namespace EnbNext.Engine;

internal sealed class EnbUiLayoutProfile
{
    public Guid Id {get;set;}=Guid.NewGuid();
    public string Name {get;set;}="New profile";
    public Dictionary<EnbUiGroup,EnbUiPlacement> Docked {get;set;}=[];
    public Dictionary<EnbUiGroup,EnbUiPlacement> Space {get;set;}=[];
    internal EnbUiLayoutProfile Copy(bool newIdentity=false)=>new(){Id=newIdentity?Guid.NewGuid():Id,Name=Name,Docked=new(Docked),Space=new(Space)};
}
internal sealed class EnbUiLayoutDocument
{
    public int Version {get;set;}=1;
    public Guid Selected {get;set;}
    public List<EnbUiLayoutProfile> Profiles {get;set;}=[];
    /// <summary>Next panel layout options chosen in edit mode (EnbUiLayoutEditor.PanelOptions keys). They hold for every
    /// profile, Default included, so a display choice needs no profile of its own.</summary>
    public List<string> Options {get;set;}=[];
    internal EnbUiLayoutDocument Copy()
    {
        var profiles=new List<EnbUiLayoutProfile>(Profiles.Count);
        foreach(var p in Profiles)profiles.Add(p.Copy());
        return new(){Selected=Selected,Profiles=profiles,Options=new(Options)};
    }
}

/// <summary>The file of the layouts, for the ported client: read as it is now, and written value by value, a profile by its Id, so that what another client or a newer one has put there stays.</summary>
internal interface IEnbLayoutStore
{
    /// <summary>What is there, and from now on what a change is counted from; null: somebody holds it.</summary>
    EnbUiLayoutDocument? Read();
    /// <summary>What is there now, which changes nothing.</summary>
    EnbUiLayoutDocument? Look();
    /// <summary>False: it could not be written now, and the file is as it was.</summary>
    bool Write(EnbUiLayoutDocument now);
}

// Owns one committed document and, only while editing, one transactional draft.
// Guid.Empty is the built-in Default, which is never stored as an editable row.
internal sealed class EnbUiLayoutProfiles
{
    private static readonly System.Text.Json.JsonSerializerOptions Indented=new(){WriteIndented=true};
    // The groups an opened editor shows.
    private static readonly EnbUiGroup[] EditedGroups=[EnbUiGroup.Cockpit,EnbUiGroup.Buffs,EnbUiGroup.Scanner,EnbUiGroup.Chat,EnbUiGroup.Group,EnbUiGroup.Target,EnbUiGroup.Utility,EnbUiGroup.Multibox,EnbUiGroup.DamageMeter,EnbUiGroup.PlayerFrame,EnbUiGroup.TargetFrame,EnbUiGroup.ActionBar,EnbUiGroup.Engine,EnbUiGroup.CombatXp,EnbUiGroup.ExploreXp,EnbUiGroup.TradeXp,EnbUiGroup.TargetButtons,EnbUiGroup.Tooltip,EnbUiGroup.ModernChat,EnbUiGroup.ModernGroup];
    private static EnbUiLayoutProfile? Find(List<EnbUiLayoutProfile> profiles,Guid id)
    {foreach(var p in profiles)if(p.Id==id)return p;return null;}
    private static int IndexOf(List<EnbUiLayoutProfile> profiles,Guid id)
    {for(int i=0;i<profiles.Count;i++)if(profiles[i].Id==id)return i;return -1;}
    private string? path;
    private EnbCharacterInterfaceSettings? character;
    private Action<Guid>? keepSelected;
    private IEnbLayoutStore? store;
    private EnbUiLayoutDocument committed=new();
    private EnbUiLayoutDocument? draft;
    private readonly EnbUiPlacement[] placements=new EnbUiPlacement[Enum.GetValues<EnbUiGroup>().Length];
    private ulong visibleGroups;
    internal bool Visible(EnbUiGroup group)=>!Editing||group==EnbUiGroup.None||(visibleGroups&(1ul<<(int)group))!=0;
    internal void Toggle(EnbUiGroup group){RequireEdit();visibleGroups^=1ul<<(int)group;}
    internal bool Preview(EnbUiGroup group)=>Editing&&Visible(group);
    /// <summary>Whether the editor's current element list holds a group (classic or Modern, docked or in space).</summary>
    internal bool Editing=>draft is not null;
    internal bool Docked {get;private set;}
    internal EnbUiSize Size {get;private set;}
    /// <summary>How wide the screen is in the units of the parts of the Modern UI that always stand on it.</summary>
    internal double Wide {get;private set;}
    internal string? Error {get;private set;}
    internal EnbUiLayoutDocument Document=>draft??committed;
    internal EnbUiLayoutProfile? Selected {get{var d=Document;return Find(d.Profiles,d.Selected);}}
    internal bool Locked=>Selected is null;
    internal EnbUiLayoutProfiles(string? path)
    {
        this.path=path;
        try
        {
            if(EnbNext.Installation.EnbPathCase.FileExists(path))
            {
                var loaded=JsonSerializer.Deserialize<EnbUiLayoutDocument>(File.ReadAllText(EnbNext.Installation.EnbPathCase.Resolve(path)))??throw new InvalidDataException("Empty layout file.");
                Validate(loaded);committed=loaded;
            }
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {Error="Could not load UI profiles: "+e.Message;}
        Refresh();
    }
    internal void OpenStore(string source, EnbCharacterInterfaceSettings? settings = null)
    {
        if(Editing)throw new InvalidOperationException("Cannot change profile storage during editing.");
        var loaded=new EnbUiLayoutProfiles(source);path=source;committed=loaded.committed;Error=loaded.Error;character=settings;keepSelected=null;store=null;
        if(character is not null) committed.Selected=character.LayoutProfile;
        NormalizeSelection(committed);if(character is not null)character.LayoutProfile=committed.Selected;Refresh();
    }
    /// <summary>The same for the ported client: which profile the character has is in a file that somebody else writes, <paramref name="keep"/>. One that is not there is Default, and that is not written: the profile may only be unreadable now.</summary>
    internal void OpenStore(IEnbLayoutStore source, Guid selected, Action<Guid> keep)
    {
        if(Editing)throw new InvalidOperationException("Cannot change profile storage during editing.");
        (store,keepSelected,character,path)=(source,keep,null,null);
        var (was,options)=(Selected,committed.Options);
        committed=ReadStore(selected);
        // It is read again whenever a file beside it was written: with the same in it each part stays where it is, also until the next picture.
        if(was is null||Selected is not {} now||!Same(was,now)||!options.SequenceEqual(committed.Options))Loosen();
        Refresh();
    }
    // What is there and holds; a profile that is none is left out here, and stays in the file.
    private EnbUiLayoutDocument ReadStore(Guid selected)
    {
        Error=null;
        if(store!.Read() is not {} there){there=committed.Copy();there.Selected=selected;NormalizeSelection(there);return there;} // held: as it was, until it can be read
        inFile=there.Selected;
        try{Validate(there);}
        catch(InvalidDataException e){Error="Could not load UI profiles: "+e.Message;there=new();}
        there.Selected=selected;NormalizeSelection(there);return there;
    }
    // The choice is the character's and stands in his file; what stands in this one is not touched.
    private Guid inFile;
    private bool SaveToStore()
    {
        try{Validate(draft!);}catch(InvalidDataException e){Error="Could not save UI profiles: "+e.Message;return false;}
        // Two profiles of one name would make the whole file unreadable for every client.
        if(store!.Look() is {} now)
            foreach(var other in now.Profiles??[])
                if(Find(draft!.Profiles,other.Id) is null&&Find(committed.Profiles,other.Id) is null)
                    foreach(var own in draft.Profiles)
                        if(own.Name.Equals(other.Name,StringComparison.OrdinalIgnoreCase)){Error="Another client has made a profile \""+own.Name+"\" meanwhile. Give this one another name.";return false;}
        var saving=draft!.Copy();saving.Selected=inFile;
        if(!store!.Write(saving)){Error="Could not save UI profiles: the file is held by another program. Try again.";return false;}
        var chosen=draft.Selected;keepSelected!(chosen);
        committed=ReadStore(chosen);draft=null;Loosen();Refresh();return true;
    }
    internal void SetContext(bool docked,EnbUiSize size,double factor=1)
    {
        if(Size!=size||this.factor!=factor)Array.Clear(anchors);
        this.factor=factor;(Size,Wide)=(size,size.Width/EnbOwnDesk.ZoomOf(size,factor,this));if(Docked==docked)return;Docked=docked;Loosen();Refresh();
    }
    private double factor=1;
    /// <summary>Where a part is at first without the player's scale of the interface and with nothing in its way, and where it is now. The place it was given is the one without.</summary>
    private readonly record struct Anchored(EnbUiRect Before,EnbUiRect Now,EnbUiRect Seen);
    private readonly Anchored?[] anchors=new Anchored?[Enum.GetValues<EnbUiGroup>().Length];
    internal bool NeedsAnchor(EnbUiGroup group)=>group!=EnbUiGroup.ModernChat&&(Editing||!placements[(int)group].IsIdentity);
    internal bool IsAnchored(EnbUiGroup group,EnbUiRect now,EnbUiRect seen)=>anchors[(int)group] is {} a&&a.Now==now&&a.Seen==seen;
    private void Loosen()=>Array.Clear(anchors);
    /// <summary><paramref name="seen"/>: what there is of it now, when it is reckoned with more that can be in it.</summary>
    internal void Anchor(EnbUiGroup group,EnbUiRect before,EnbUiRect now,EnbUiRect seen)=>anchors[(int)group]=factor==1&&before==now?null:new(before,now,seen);
    // As far between the edges of the screen as it is without the scale, so that it is never beyond one.
    private EnbUiPlacement Larger(EnbUiPlacement p,in Anchored a)
    {
        double scale=Math.Min(p.Scale,Most(a.Now));
        return new(Along(a.Before.X,a.Before.Width,a.Now.X,a.Now.Width,a.Seen.Width,Size.Width,p.X,p.Scale,scale),Along(a.Before.Y,a.Before.Height,a.Now.Y,a.Now.Height,a.Seen.Height,Size.Height,p.Y,p.Scale,scale),scale);
        static double Along(double before,double length,double now,double larger,double seen,double screen,double moved,double was,double scale)
        {
            double at=before*was+moved*screen,room=screen-length*was,left=Math.Max(0,screen-larger*scale);
            return (Math.Clamp(room<=.5?at:at/room*left,0,Math.Max(0,screen-seen*scale))-now*scale)/screen;
        }
    }
    private EnbUiPlacement AsWithout(EnbUiPlacement p,in Anchored a,double kept)
    {
        double scale=p.Scale==Math.Min(kept,Most(a.Now))?kept:p.Scale;
        return new(Along(a.Before.X,a.Before.Width,a.Now.X,a.Now.Width,Size.Width,p.X,p.Scale,scale),Along(a.Before.Y,a.Before.Height,a.Now.Y,a.Now.Height,Size.Height,p.Y,p.Scale,scale),scale);
        static double Along(double before,double length,double now,double larger,double screen,double moved,double scale,double was)
        {
            double at=now*scale+moved*screen,room=Math.Max(0,screen-length*was),left=screen-larger*scale;
            return ((left<=.5?at:at/left*room)-before*was)/screen;
        }
    }
    /// <summary>Where a part has to stand by itself so that its upper left corner lies there on the screen: the way back through <see cref="Placement"/>.</summary>
    internal EnbUiPoint FirstAt(EnbUiGroup group,EnbUiPoint onScreen)
    {
        if(group==EnbUiGroup.ModernChat)return onScreen;
        var p=placements[(int)group];
        if(p.IsIdentity||anchors[(int)group] is not {} a)return p.Inverse(onScreen,Size);
        double scale=Math.Min(p.Scale,Most(a.Now));
        return new(Back(a.Before.Width,a.Now.Width,Size.Width,onScreen.X,p.X),Back(a.Before.Height,a.Now.Height,Size.Height,onScreen.Y,p.Y));
        double Back(double length,double larger,double screen,double to,double moved)
        {
            double room=screen-length*p.Scale,left=screen-larger*scale;
            return ((room<=.5||left<=.5?to:to/left*room)-moved*screen)/p.Scale;
        }
    }
    /// <summary>The player has put it elsewhere, also when that is where it stands now by itself.</summary>
    internal bool IsPut(EnbUiGroup group)=>group!=EnbUiGroup.ModernChat&&!placements[(int)group].IsIdentity;
    internal double ScaleOf(EnbUiGroup group)=>group is EnbUiGroup.None or EnbUiGroup.ModernChat?1:placements[(int)group].Scale;
    private double Most(EnbUiRect r)=>Math.Max(.5,Math.Min(Size.Width/Math.Max(1,r.Width),Size.Height/Math.Max(1,r.Height)));
    // The Modern UI chat windows place themselves (moved and sized where they stand), so the layout moves none of them.
    internal EnbUiPlacement Placement(EnbUiGroup group)
    {
        if(group==EnbUiGroup.ModernChat)return EnbUiPlacement.Identity;
        var p=placements[(int)group];
        return p.IsIdentity||anchors[(int)group] is not {} a?p:Larger(p,a);
    }
    /// <summary>A place the layout editor gave an element it no longer places (the Modern UI chat panel), applied to its
    /// built-in place until the element has a place of its own.</summary>
    internal EnbUiRect ApplyStored(EnbUiGroup group,EnbUiRect rect)=>HasStored(group)?placements[(int)group].Apply(rect,Size):rect;
    internal bool HasStored(EnbUiGroup group)=>placements[(int)group] is {IsValid:true,IsIdentity:false};
    /// <summary>A panel layout option (for every profile).</summary>
    internal bool Option(string key)=>Document.Options.Contains(key);
    /// <summary>Sets a panel layout option. Keys of the form "Panel/Choice=value" are one choice among their siblings:
    /// turning one on turns the others off; turning it off leaves the panel's own default.</summary>
    internal void SetOption(string key,bool on)
    {
        RequireEdit();draft!.Options.Remove(key);Revision++;
        int split=key.IndexOf('=');
        if(on&&split>0)
            for(int i=draft.Options.Count-1;i>=0;i--)
                if(draft.Options[i].AsSpan().StartsWith(key.AsSpan(0,split+1),StringComparison.Ordinal))draft.Options.RemoveAt(i);
        if(on)draft.Options.Add(key);
    }
    /// <summary>A panel layout option with a number, 0 to 1, kept in whole per cent behind its "="; 1 with none chosen.</summary>
    internal double Level(string key)
    {
        foreach(var option in Document.Options)
            if(option.StartsWith(key,StringComparison.Ordinal)&&int.TryParse(option.AsSpan(key.Length),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out int percent))return Math.Min(percent,100)/100d;
        return 1;
    }
    internal void SetLevel(string key,double level)
    {
        int percent=(int)Math.Round(100*Math.Clamp(level,0,1));if(percent==(int)Math.Round(100*Level(key)))return;
        string chosen=key+percent.ToString(System.Globalization.CultureInfo.InvariantCulture);SetOption(chosen,true);
        if(percent==100)SetOption(chosen,false);
    }
    internal EnbUiRect Apply(EnbUiGroup group,EnbUiRect rect)=>Placement(group).Apply(rect,Size);
    internal void Begin()
    {
        if(Editing)return;
        if(store is not null)committed=ReadStore(committed.Selected);
        else try{if(EnbNext.Installation.EnbPathCase.FileExists(path)){var latest=JsonSerializer.Deserialize<EnbUiLayoutDocument>(File.ReadAllText(EnbNext.Installation.EnbPathCase.Resolve(path)))??throw new InvalidDataException("Empty layout file.");Validate(latest);latest.Selected=committed.Selected;NormalizeSelection(latest);committed=latest;Error=null;}}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException or InvalidDataException){Error="Could not load UI profiles: "+e.Message;}
        Loosen();draft=committed.Copy();visibleGroups=0;foreach(var group in EditedGroups)visibleGroups|=1ul<<(int)group;Refresh();
    }
    internal void Cancel(){Loosen();draft=null;Error=null;Refresh();}
    internal void Select(Guid id)
    {RequireEdit();if(id!=Guid.Empty&&Find(draft!.Profiles,id) is null)throw new ArgumentException("Unknown profile.");draft!.Selected=id;Loosen();Refresh();}
    internal void Create(string name,bool duplicate)
    {
        RequireEdit();name=ValidateName(name);
        foreach(var used in Document.Profiles)if(used.Name.Equals(name,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("That profile name is already used.");
        var p=duplicate&&Selected is {} source?source.Copy(true):new EnbUiLayoutProfile();p.Name=name;
        draft!.Profiles.Add(p);draft.Selected=p.Id;Refresh();
    }
    internal void Rename(string name){RequireEdit();if(Selected is not {} p)throw new InvalidOperationException("Default is locked.");p.Name=ValidateName(name);}
    internal void Delete()
    {
        RequireEdit();if(Selected is not {} selected)throw new InvalidOperationException("Default cannot be deleted.");
        draft!.Profiles.Remove(selected);draft.Selected=Guid.Empty;Refresh();
    }
    internal void Set(EnbUiGroup group,EnbUiPlacement placement)
    {
        RequireEdit();if(group==EnbUiGroup.None||!Enum.IsDefined(group)||!placement.IsValid)throw new ArgumentException("Invalid placement.");
        if(Selected is not {} p)throw new InvalidOperationException("Duplicate Default to edit it.");
        if(!placement.IsIdentity&&anchors[(int)group] is {} a)placement=AsWithout(placement,a,placements[(int)group].Scale);
        (Docked?p.Docked:p.Space)[group]=placement;Refresh();
    }
    internal bool Save()
    {
        RequireEdit();if(store is not null)return SaveToStore();if(path is null){Error="No UI profile store is configured.";return false;}
        try
        {
            Validate(draft!);Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            using var writeLock=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
            var latest=EnbNext.Installation.EnbPathCase.FileExists(path)?JsonSerializer.Deserialize<EnbUiLayoutDocument>(File.ReadAllText(EnbNext.Installation.EnbPathCase.Resolve(path)))??throw new InvalidDataException("Empty layout file."):new EnbUiLayoutDocument();
            Validate(latest);var saving=Merge(latest);
            // A character-scoped selection is not persisted; the merged document is written with it cleared, not copied.
            var selected=saving.Selected; if(character is not null)saving.Selected=Guid.Empty;
            try{EnbNext.Installation.EnbWholeFile.Write(path,JsonSerializer.Serialize(saving,Indented));}finally{saving.Selected=selected;}
            character?.Save(character.RoutePlanner,character.AutoPilot,saving.Selected);
            committed=saving;draft=null;Error=null;Refresh();return true;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {Error="Could not save UI profiles: "+e.Message;return false;}
    }
    private EnbUiLayoutDocument Merge(EnbUiLayoutDocument latest)
    {
        var result=latest.Copy();result.Selected=draft!.Selected;result.Options=new(draft.Options);
        foreach(var removed in committed.Profiles)
        {
            if(Find(draft.Profiles,removed.Id) is not null)continue;
            int index=IndexOf(result.Profiles,removed.Id);
            if(index<0)continue;
            if(!Same(result.Profiles[index],removed))throw new InvalidDataException("Profile '"+removed.Name+"' changed in another client. Cancel and reopen before deleting it.");
            result.Profiles.RemoveAt(index);
        }
        foreach(var edited in draft.Profiles)
        {
            var before=Find(committed.Profiles,edited.Id);
            if(before is not null&&Same(before,edited))continue;
            int index=IndexOf(result.Profiles,edited.Id);
            if(index>=0&&before is not null&&!Same(result.Profiles[index],before)&&!Same(result.Profiles[index],edited))
                throw new InvalidDataException("Profile '"+edited.Name+"' changed in another client. Cancel and reopen Edit UI before changing that profile.");
            if(index<0&&before is not null)throw new InvalidDataException("Profile '"+edited.Name+"' was deleted in another client. Cancel and reopen before changing it.");
            if(index<0)result.Profiles.Add(edited.Copy());else result.Profiles[index]=edited.Copy();
        }
        Validate(result);return result;
    }
    private static bool Same(EnbUiLayoutProfile a,EnbUiLayoutProfile b)=>a.Name==b.Name&&Same(a.Docked,b.Docked)&&Same(a.Space,b.Space);
    private static bool Same(Dictionary<EnbUiGroup,EnbUiPlacement> a,Dictionary<EnbUiGroup,EnbUiPlacement> b)
    {
        if(a.Count!=b.Count)return false;
        foreach(var p in a)if(!b.TryGetValue(p.Key,out var value)||value!=p.Value)return false;
        return true;
    }
    /// <summary>Another number with everything that may stand elsewhere now, or otherwise.</summary>
    internal int Revision {get;private set;}
    private void Refresh()
    {
        Revision++;
        Array.Fill(placements,EnbUiPlacement.Identity);
        if(Selected is {} p)foreach(var pair in Docked?p.Docked:p.Space)placements[(int)pair.Key]=pair.Value;
    }
    private void RequireEdit(){if(!Editing)throw new InvalidOperationException("Edit mode is closed.");}
    private string ValidateName(string name)
    {
        name=name.Trim();if(name.Length==0||name.Length>80||HasControl(name)||name.Equals("Default",StringComparison.OrdinalIgnoreCase))throw new ArgumentException("Use a name of 1–80 characters other than Default.");
        foreach(var p in Document.Profiles)if(p.Id!=Document.Selected&&p.Name.Equals(name,StringComparison.OrdinalIgnoreCase))throw new ArgumentException("That profile name is already used.");
        return name;
    }
    private static void NormalizeSelection(EnbUiLayoutDocument d)
    { if(d.Selected!=Guid.Empty&&Find(d.Profiles,d.Selected) is null)d.Selected=Guid.Empty; }
    private static bool HasControl(string text){foreach(char c in text)if(char.IsControl(c))return true;return false;}
    private static void Validate(EnbUiLayoutDocument d)
    {
        if(d.Version!=1||d.Profiles is null)throw new InvalidDataException("Unsupported layout file.");
        // Blank and repeated options go, in place.
        d.Options??=[];
        for(int i=d.Options.Count-1;i>=0;i--)
            if(string.IsNullOrWhiteSpace(d.Options[i])||d.Options.IndexOf(d.Options[i])<i)d.Options.RemoveAt(i);
        var ids=new HashSet<Guid>();var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"Default"};
        foreach(var p in d.Profiles)
        {
            if(p is null||p.Id==Guid.Empty||!ids.Add(p.Id)||string.IsNullOrWhiteSpace(p.Name)||p.Name.Length>80||HasControl(p.Name)||!names.Add(p.Name)||p.Docked is null||p.Space is null)throw new InvalidDataException("Invalid layout profile.");
            foreach(var pair in p.Docked)if(pair.Key==EnbUiGroup.None||!Enum.IsDefined(pair.Key)||!pair.Value.IsValid)throw new InvalidDataException("Invalid group placement.");
            foreach(var pair in p.Space)if(pair.Key==EnbUiGroup.None||!Enum.IsDefined(pair.Key)||!pair.Value.IsValid)throw new InvalidDataException("Invalid group placement.");
        }
        NormalizeSelection(d);
    }
}
