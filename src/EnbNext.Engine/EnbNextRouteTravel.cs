using System.Collections.Immutable;
using System.Text;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>What the player can travel with beyond plain gates (Next's own), from his own data: the gates of The Red Dragon into Smuggler's Run, with a standing of 2000 and more, and, only when he has switched that on, the wormholes his
/// skills open.</summary>
public static unsafe class EnbNextRouteTravel
{
    /// <summary>The standing with The Red Dragon that opens his gates.</summary>
    public const int Standing = 2000;
    /// <summary>"Prospect" in the list of the skills.</summary>
    public const int Prospect = 41;

    /// <summary>The player's standing with The Red Dragon; null while the server has not told it.</summary>
    public static float? FindRedDragon(EnbSClient client)
    {
        var tree = (EnbLocalPlayerAuxData*)client.LocalPlayer.Player;
        if (tree == null || tree->Reputation.Object.Property.State == 0) return null;
        var factions = &tree->Reputation.Faction;
        for (int i = 0; i < factions->Count; i++)
        {
            var faction = (EnbFactionAuxData*)factions->Begin[i];
            if (faction == null || faction->Name.Value == null || *faction->Name.Value == 0) continue;
            EnbHeapString key = default;
            key.Construct();
            key.Assign(faction->Name.Value);
            bool his = Ascii.EqualsIgnoreCase(EnbGadget.TextOf(EnbFactionNames.FindName(&key)->CStr()), "The Red Dragon"u8);
            key.Destruct();
            if (his) return faction->Reaction.Value;
        }
        return null;
    }

    /// <summary>The player's levels of "Create Wormhole" and "Extended Wormhole"; 0 for one he does not have.</summary>
    public static (int Create, int Extended) FindRanks(EnbSClient client)
    {
        var tree = (EnbLocalPlayerAuxData*)client.LocalPlayer.Player;
        if (tree == null || tree->RPGInfo.Object.Property.State == 0) return (0, 0);
        return (Level(&tree->RPGInfo.Skills, Create), Level(&tree->RPGInfo.Skills, Extended));
    }

    /// <summary>How far that ability reaches, by the table of the skills ("Range" in cskill_t.ini, one for each level); null: it is not told.</summary>
    public static float? RangeOf(int ability)
    {
        if ((uint)ability >= (uint)EnbSkillAbilities.Count) return null;
        var it = EnbSkillAbilities.Get(ability);
        return it.Skill14 >= 0 && EnbSkillNames.GetRange(it.Skill14, it.MinLevel18) is > 0 and var range ? range : null;
    }

    /// <summary>The player's level of that skill; 0 while the server has not told it.</summary>
    public static int FindLevel(EnbSClient client, int skill)
    {
        var tree = (EnbLocalPlayerAuxData*)client.LocalPlayer.Player;
        return tree == null || tree->RPGInfo.Object.Property.State == 0 ? 0 : Level(&tree->RPGInfo.Skills, skill);
    }

    /// <summary>The player has the skill to mine; null while the server has not told his skills.</summary>
    public static bool? Mines(EnbSClient client)
    {
        var tree = (EnbLocalPlayerAuxData*)client.LocalPlayer.Player;
        if (tree == null || tree->RPGInfo.Object.Property.State == 0) return null;
        var skills = &tree->RPGInfo.Skills;
        if (Level(skills, Prospect) > 0) return true;
        for (int i = 0; i < skills->Count; i++) if (Level(skills, i) > 0) return false;
        return null; // nobody is without any skill
    }

    private static int Create => Find("Create Wormhole\0"u8);
    private static int Extended => Find("Extended Wormhole\0"u8);
    private static int Find(ReadOnlySpan<byte> skill)
    {
        fixed (byte* name = skill) return EnbSkillNames.Find(name);
    }

    private static int Level(EnbAuxDataObject* skills, int skill)
        => (uint)skill < (uint)skills->Count && skills->Begin[skill] != null ? Math.Max(0, ((EnbSkillAuxData*)skills->Begin[skill])->Level.Value) : 0;

    /// <summary>The wormholes that somebody with these levels opens: each ability "X Gate" leads to X. <paramref name="caster"/>: his name, empty for the player.</summary>
    public static void AddWormholes(ImmutableArray<EnbRouteWormhole>.Builder to, (int Create, int Extended) ranks, string caster)
    {
        if (ranks.Create <= 0 && ranks.Extended <= 0) return;
        int create = Create, extended = Extended;
        for (int i = 0; i < EnbSkillAbilities.Count; i++)
        {
            var ability = EnbSkillAbilities.Get(i);
            int rank = ability.Skill14 < 0 ? 0 : ability.Skill14 == create ? ranks.Create : ability.Skill14 == extended ? ranks.Extended : 0;
            if (rank <= 0 || !ability.IsActivated1C || ability.MinLevel18 > (uint)rank) continue;
            var name = EnbGadget.TextOf(ability.Name00.CStr());
            if (name.EndsWith(" Gate"u8)) to.Add(new(Encoding.Latin1.GetString(name[..^5]), ability.Id10, caster));
        }
    }
}
