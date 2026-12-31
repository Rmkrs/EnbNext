using System.Numerics;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What an object is to the player (+0x12C of a game object).</summary>
public enum EnbReaction : uint
{
    /// <summary>"KOS": an enemy.</summary>
    KillOnSight = 0,
    /// <summary>"Shun"; what an object is until the server says otherwise (00848C80).</summary>
    Shun = 1,
    Friendly = 2,
    Adore = 3,
}

/// <summary>The 8 bytes at +0x12C of a game object and at +0x10 of packet 0x89.</summary>
public struct EnbObjectRelationship
{
    /// <summary>+0</summary>
    public EnbReaction Reaction;
    /// <summary>+4: it attacks the player.</summary>
    public byte IsAttacking;

    /// <summary>00848C80</summary>
    public static EnbObjectRelationship Default => new() { Reaction = EnbReaction.Shun };
}

/// <summary>PlayerObjectRelationshipChangeEvent (00B88C00): the object and what it was and is to the player. It is sent for every update, also for one that
/// changes nothing.</summary>
public struct EnbRelationshipChangeEvent
{
    /// <summary>+0</summary>
    public EnbClientGameObject Object;
    /// <summary>+4</summary>
    public EnbObjectRelationship Before;
    /// <summary>+0xC</summary>
    public EnbObjectRelationship Now;
}

/// <summary>Two colours (0x18 bytes), each as gutter_color.ini has them: hue, saturation, value.</summary>
public struct EnbGutterColourPair
{
    /// <summary>+0</summary>
    public Vector3 First;
    /// <summary>+0xC: the first once more when the file has no second.</summary>
    public Vector3 Second;

    /// <summary>0.66 in all six.</summary>
    internal static EnbGutterColourPair Grey => new() { First = new Vector3(0.66f), Second = new Vector3(0.66f) };
}

/// <summary>The colours of a kind of object in the radar and the lists (0x60 bytes), a section of gutter_color.ini.</summary>
public struct EnbGutterColours
{
    /// <summary>+0x00: of the target.</summary>
    public EnbGutterColourPair Target;
    /// <summary>+0x18: under the mouse.</summary>
    public EnbGutterColourPair Mouse;
    /// <summary>+0x30: of any other.</summary>
    public EnbGutterColourPair NotTarget;
    /// <summary>+0x48</summary>
    public EnbGutterColourPair JumpStart;
}

/// <summary>What the objects are to the player, and the colours that show it (co_player_relationship.cpp).</summary>
public static unsafe class EnbPlayerRelationship
{
    private const uint File = 0x00B944F4, NoObject = 0x00B76A24, NoAuxData = 0x00B78154, NoGroupData = 0x00B945B0, ZeroText = 0x00B6E944;
    private const uint Channel = 0x00BDA908, Tag = 0x00B94534;

    // 00BE70E8: the sections by their names.
    private static readonly EnbHeapStringMap<EnbGutterColours>* s_table = EnbHeapStringMap<EnbGutterColours>.NewStatic(typeof(EnbPlayerRelationship));

    // A section that a function took out of the table at its first use, a static of that function in retail. It stays for the life of the program, whatever
    // becomes of the table.
    private struct Kept
    {
        public EnbGutterColours Colours;
        public bool IsTaken;
    }

    private static Kept s_neutral;      // 00BE6E30
    private static Kept s_attacking;    // 00BE6FB8
    private static Kept s_group;        // 00BE6F58
    private static Kept s_pvp;          // 00BE6EF8
    private static Kept s_player;       // 00BE7080
    private static Kept s_kos;          // 00BE7018
    private static Kept s_shun;         // 00BE6DD0
    private static Kept s_friendly;     // 00BE6D70
    private static Kept s_adore;        // 00BE6E90

    /// <summary>For the tests: as at the start of the program.</summary>
    internal static void Forget()
    {
        ReleaseGutterColours();
        s_neutral = s_attacking = s_group = s_pvp = s_player = s_kos = s_shun = s_friendly = s_adore = default;
    }

    /// <summary>The sections in the table.</summary>
    public static int GutterColourCount => s_table->Count;

    /// <summary>LoadGutterColorIni 0070A7E0 (from 00740F60 with "gutter_color.ini"): every section into the table; one that is there gets the new colours. No
    /// file: reported and logged.</summary>
    public static void LoadGutterColours(IEnbFileFactory files, string name)
    {
        using var ini = new EnbIniClass();
        if (!ini.LoadFile(files, name))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B754E4, File, 0x60);
            EnbRetailReport.LogErrorMessage(Channel, Tag, File, 0x61, 0x00B94544, System.Text.Encoding.Latin1.GetBytes(name + "\0"));
            return;
        }
        for (var node = ini.FirstSection; node is { } section; node = section.Next)
        {
            // ParseGutterColorSection 0070A010
            EnbGutterColours colours;
            colours.Target = ParsePair(section, "Target1"u8, "Target2"u8);
            colours.Mouse = ParsePair(section, "Mouse1"u8, "Mouse2"u8);
            colours.NotTarget = ParsePair(section, "NotTarget1"u8, "NotTarget2"u8);
            colours.JumpStart = ParsePair(section, "JumpStart1"u8, "JumpStart2"u8);
            *s_table->FindOrAdd(section.Name) = colours;
        }
    }

    // 0070A2E0(section, name): name + "1" and name + "2". Without the first: reported, grey. What does not convert is reported and stays 0 (in retail what
    // the stack held).
    private static EnbGutterColourPair ParsePair(EnbIniSection section, ReadOnlySpan<byte> firstName, ReadOnlySpan<byte> secondName)
    {
        if (EnbIniClass.FindEntry(section, firstName) is not { } first)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B944E0, File, 0x3F);
            return EnbGutterColourPair.Grey;
        }
        var second = EnbIniClass.FindEntry(section, secondName) ?? first;
        EnbGutterColourPair pair = default;
        bool firstRead = EnbEffectFactory.ScanHsv(first.Value, ref pair.First.X, ref pair.First.Y, ref pair.First.Z);
        bool secondRead = EnbEffectFactory.ScanHsv(second.Value, ref pair.Second.X, ref pair.Second.Y, ref pair.Second.Z);
        if (!firstRead || !secondRead) EnbRetailReport.ReportAssertionFailure(0x00B944B8, File, 0x4A);
        return pair;
    }

    /// <summary>0070AD70 (from 00741B70): the table is empty again. The sections that were asked for stay with the functions that took them.</summary>
    public static void ReleaseGutterColours() => s_table->Clear();

    // The section at its first use; a name that is missing is logged and gives 0070A790: grey, with a JumpStart that nothing sets.
    private static ref readonly EnbGutterColours Take(ref Kept kept, ReadOnlySpan<byte> name)
    {
        if (!kept.IsTaken)
        {
            kept.IsTaken = true;
            var found = s_table->Find(name);
            if (found != null) kept.Colours = *found;
            else
            {
                EnbRetailReport.LogErrorMessage(Channel, Tag, File, 0x75, 0x00B94570, name.ToArray());
                kept.Colours = new() { Target = EnbGutterColourPair.Grey, Mouse = EnbGutterColourPair.Grey, NotTarget = EnbGutterColourPair.Grey };
            }
        }
        return ref kept.Colours;
    }

    /// <summary>IsObjectTargetCategory 0070B3D0: what cannot be friend or foe: all but ships (0, 1), the types 2, 0xB, 0xC and 0x1C, and 0x21.</summary>
    public static bool IsNeutral(EnbClientGameObject obj) => obj.ObjectType is not (0 or 1 or 2 or 0xB or 0xC or 0x1C or 0x21);

    /// <summary>BuildGutterColorConfigForObject 0070B0A0: the colours of an object, by the first that holds: it is neutral (0070B450), it attacks the player
    /// (0070B790), it is a player of the group (0070BC30), one that the player may attack (0070BF90), a player (0070C2A0); else by its reaction
    /// (0070C5D0).</summary>
    public static ref readonly EnbGutterColours GetGutterColours(EnbClientBase client, EnbClientGameObject obj)
    {
        if (IsNeutral(obj)) return ref Take(ref s_neutral, "Neutral"u8);
        if (obj.Relationship.IsAttacking != 0) return ref Take(ref s_attacking, "Attacking"u8);
        return ref GetPeacefulColours(client, obj, true);
    }

    /// <summary>The same for one that does not attack, and Next's own: what they would be if one that does did not. <paramref name="knowsGroup"/>: the player's tree says who is in the group; without that retail reports each question.</summary>
    internal static ref readonly EnbGutterColours GetPeacefulColours(EnbClientBase client, EnbClientGameObject obj, bool knowsGroup)
    {
        if (IsNeutral(obj)) return ref Take(ref s_neutral, "Neutral"u8);
        if (obj.ObjectType == 1)
        {
            if (knowsGroup && IsInLocalGroup(client, obj)) return ref Take(ref s_group, "Group"u8);
            if (knowsGroup ? client.IsAttackableInPvp(obj) : obj.IsInPvp() && client.GetPlayerObject()?.IsInPvp() == true) return ref Take(ref s_pvp, "PVPAttackable"u8);
            return ref Take(ref s_player, "Player"u8);
        }
        // 0070C5D0 takes all four at its first use.
        ref readonly var kos = ref Take(ref s_kos, "KOS"u8);
        ref readonly var shun = ref Take(ref s_shun, "Shun"u8);
        ref readonly var friendly = ref Take(ref s_friendly, "Friendly"u8);
        ref readonly var adore = ref Take(ref s_adore, "Adore"u8);
        switch (obj.Relationship.Reaction)
        {
            case EnbReaction.KillOnSight: return ref kos;
            case EnbReaction.Friendly: return ref friendly;
            case EnbReaction.Adore: return ref adore;
            case EnbReaction.Shun: return ref shun;
            default:
                EnbRetailReport.ReportAssertionFailure(ZeroText, File, 0x12D);
                return ref shun;
        }
    }

    /// <summary>IsPlayerObjectInLocalGroup 0070BAC0: a player's ship (type 1) whose id a member of the player's "GroupInfo" has; whether that member is valid
    /// is not asked. Reported: no tree of the player (line 0xCF), no valid "GroupInfo" (0xD2).</summary>
    public static bool IsInLocalGroup(EnbClientBase client, EnbClientGameObject obj)
    {
        if (obj.ObjectType != 1) return false;
        var tree = client.LocalPlayer.Player;
        if (tree == null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoAuxData, File, 0xCF);
            return false;
        }
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.GroupInfo);
        var group = (EnbGroupInfoAuxData*)EnbAuxDataTrees.FindObject(tree, &name);
        if (group == null || group->Object.Property.State == 0)
        {
            EnbRetailReport.ReportFailIfTriggered(NoGroupData, File, 0xD2);
            return false;
        }
        for (var member = group->Members.Begin; member < group->Members.End; member++)
            if ((uint)((EnbGroupMemberAuxData*)*member)->GameID.Value == obj.ObjectId) return true;
        return false;
    }

    /// <summary>0070CC40, of packet 0x89 (007398E0): one object. One that is not there is reported.</summary>
    public static void Update(EnbClientBase client, EnbRelationshipPacket* packet)
    {
        if (client.FindClientObjectByObjectId(packet->GameId) is not { } obj)
        {
            EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0x136);
            return;
        }
        obj.SetRelationship(new() { Reaction = (EnbReaction)packet->Reaction, IsAttacking = packet->IsAttacking });
    }

    /// <summary>0070CC90, of packet 0x8A (007399D0): the reactions of a list of objects; whether they attack stays. It ends at the first object that is not
    /// there, without a word. (Retail walks with an iterator of 0xC bytes from its heap, 008749E0, and does not free it then.)</summary>
    public static void Update(EnbClientBase client, EnbReactionUpdatePacket* packet)
    {
        for (var update = packet->Updates.First; update < packet->Updates.Last; update++)
        {
            if (client.FindClientObjectByObjectId(update->GameId) is not { } obj) return;
            obj.SetRelationship(obj.Relationship with { Reaction = (EnbReaction)update->Reaction });
        }
    }

    /// <summary>0070CD50, of packet 0x8B (00739AC0): whether the objects of a list attack; the reactions stay. It ends as the one before.</summary>
    public static void Update(EnbClientBase client, EnbAttackingUpdatePacket* packet)
    {
        for (var id = packet->GameIds.First; id < packet->GameIds.Last; id++)
        {
            if (client.FindClientObjectByObjectId(*id) is not { } obj) return;
            obj.SetRelationship(obj.Relationship with { IsAttacking = packet->IsAttacking });
        }
    }
}

public partial class EnbClientGameObject
{
    /// <summary>+0x12C / +0x130: what it is to the player.</summary>
    public EnbObjectRelationship Relationship { get; private set; } = EnbObjectRelationship.Default;

    /// <summary>ClientObjectApplyRelationshipAndAggressionUpdate 006FEEE0 (raw): the new one, then the event on the map of the game (004F7EF0), with
    /// this object as the key.</summary>
    public void SetRelationship(EnbObjectRelationship now)
    {
        var change = new EnbRelationshipChangeEvent { Object = this, Before = Relationship, Now = now };
        Relationship = now;
        EnbSignalMap.Game.Emit(Address, this, ref change);
    }
}

public unsafe partial class EnbClientBase
{
    /// <summary>+0x12C0 / +0x12C8, of the sclient: the player's own data and variables. <see cref="EnbLocalPlayerTrees.Initialize"/> makes them
    /// (00741180); without that there are none.</summary>
    public EnbLocalPlayerTrees LocalPlayer;

    /// <summary>IsOtherPlayerAttackableInPvp 0074D780: another player's ship, not of the group, and both are in PvP. Reported: no object (line
    /// 0x11A9), no ship of the player (0x11AC).</summary>
    public bool IsAttackableInPvp(EnbClientGameObject? obj)
    {
        const uint sclientFile = 0x00B98684;
        if (obj == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7EAFC, sclientFile, 0x11A9);
            return false;
        }
        if (GetPlayerObject() is not { } player)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7FAD4, sclientFile, 0x11AC);
            return false;
        }
        return obj != player && !EnbPlayerRelationship.IsInLocalGroup(this, obj) && player.IsInPvp() && obj.IsInPvp();
    }

    /// <summary>IsPvpGutterColorRelevant 0074D8B0: the last update changed whether the player or the object is in PvP (006F5F60, not 006F5ED0). No ship of the player is reported (line 0x11C8), and no object (0x11C9).</summary>
    public bool HasPvpChangedWith(EnbClientGameObject? obj)
    {
        const uint sclientFile = 0x00B98684;
        if (GetPlayerObject() is not { } player)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9A3D4, sclientFile, 0x11C8);
            return false;
        }
        if (obj == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7EAFC, sclientFile, 0x11C9);
            return false;
        }
        return player.HasPvpChanged() || obj.HasPvpChanged();
    }
}
