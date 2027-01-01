using System.Text.Json;
using System.Text.Json.Serialization;
using EnbNext.Client.Models;

namespace EnbNext.App;

internal sealed class SavedAccountStore(string path)
{
    public static string DefaultPath=>EnbNext.Installation.EnbOwnPlaces.Of("accounts.json");
    public SavedGameAccount[] Accounts {get;private set;}=[];
    public void Load()
    {
        if(!File.Exists(path)){Accounts=[];return;}
        var value=JsonSerializer.Deserialize(File.ReadAllText(path),SavedAccountJson.Default.SavedGameAccountArray);
        if(value is null || !Valid(value))throw new InvalidDataException("Saved accounts could not be read. The existing file has been left unchanged.");
        Accounts=value;
    }
    /// <summary>All of them: whoever changes some reads the file and writes it behind EnbWholeFile.Alone.</summary>
    public void Save(SavedGameAccount[] value)
    {
        EnbNext.Installation.EnbWholeFile.Write(path,JsonSerializer.Serialize(value,SavedAccountJson.Default.SavedGameAccountArray));
        Accounts=value;
    }
    // Every account named, with its server and roster, and no identity twice.
    private static bool Valid(SavedGameAccount[] value)
    {
        for(int i=0;i<value.Length;i++)
        {
            var a=value[i];
            if(a is null || string.IsNullOrWhiteSpace(a.Login)||string.IsNullOrWhiteSpace(a.Server)||a.Characters is null)return false;
            for(int j=0;j<i;j++)if(value[j].Id==a.Id)return false;
        }
        return true;
    }
    public SavedGameAccount? Find(string server,string login){foreach(var a in Accounts)if(Same(a.Server,server)&&Same(a.Login,login))return a;return null;}
    internal static bool Same(string a,string b)=>a.AsSpan().Trim().Equals(b.AsSpan().Trim(),StringComparison.OrdinalIgnoreCase);
    private static SavedGameCharacter? Named(SavedGameCharacter[]? characters,string name)
    {if(characters is not null)foreach(var c in characters)if(Same(c.Name,name))return c;return null;}
    public static (SavedGameAccount[] Accounts,string[] Changes) Preview(SavedGameAccount[] current,string server,SavedGameAccount[] incoming,
        bool describeChanges=true)
    {
        // The change list is a description only; a caller that shows none skips it.
        var result=current.ToList();var changes=describeChanges?new List<string>():null;
        foreach(var source in incoming)
        {
            int index=-1;
            for(int i=0;i<result.Count;i++)if(Same(result[i].Server,server)&&Same(result[i].Login,source.Login)){index=i;break;}
            var prior=index<0?null:result[index];
            if(prior is null)changes?.Add("Add account: "+source.Login);
            var characters=new SavedGameCharacter[source.Characters.Length];
            for(int i=0;i<characters.Length;i++)
            {
                var c=source.Characters[i];var old=Named(prior?.Characters,c.Name);
                characters[i]=c with {Race=c.Race??old?.Race,Profession=c.Profession??old?.Profession,Level=c.Level??old?.Level};
            }
            if(changes is not null)
            foreach(var character in characters)
            {
                SavedGameCharacter? old=null;
                if(prior is not null)foreach(var p in prior.Characters)if(p.Slot==character.Slot){old=p;break;}
                if(old!=character)changes.Add($"{source.Login}, slot {character.Slot+1}: {character.Name} ({character.Profession??"class unknown"})");
            }
            if(changes is not null && prior is not null)
            foreach(var old in prior.Characters)
                if(Named(characters,old.Name) is null)changes.Add($"{source.Login}: remove character {old.Name}");
            var next=new SavedGameAccount(prior?.Id??Guid.NewGuid(),server,source.Login,characters);
            if(index<0)result.Add(next);else result[index]=next;
        }
        if(changes is null)return(result.ToArray(),[]);
        int untouched=0;
        foreach(var a in current)
        {
            bool replaced=false;
            if(Same(a.Server,server))foreach(var i in incoming)if(Same(a.Login,i.Login)){replaced=true;break;}
            if(!replaced)untouched++;
        }
        changes.Add($"Other saved accounts left unchanged: {untouched}");
        return(result.ToArray(),changes.ToArray());
    }
}

[JsonSourceGenerationOptions(WriteIndented=true)]
[JsonSerializable(typeof(SavedGameAccount[]))]
internal sealed partial class SavedAccountJson : JsonSerializerContext;
