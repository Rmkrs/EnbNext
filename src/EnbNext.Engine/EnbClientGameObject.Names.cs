using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;

namespace EnbNext.Engine;

/// <summary>What the interface asks a game object: its name, level and guild, and what kind it is (co.cpp). A text goes into the caller's
/// std::string; nothing here allocates on the GC heap.</summary>
public unsafe partial class EnbClientGameObject
{
    private const uint NoAuxData = 0x00B78154;     // "!aux_data"

    /// <summary>CanClientObjectBeTargeted 006F5980: ships, planets, components, gates, bases, hulks and what can be mined, by the type; a type 0x25 when its
    /// "AppearsInRadar" is set, read without a look-up and without a test whether it is valid.</summary>
    public bool CanBeTargeted() => _objectType switch
    {
        0 or 1 or 2 or 3 or 4 or 0xB or 0xC or 0x18 or 0x19 or 0x22 or 0x23 or 0x26 => true,
        0x25 => AuxDataTree != null && ((EnbDecorationAuxData*)AuxDataTree)->AppearsInRadar.Value != 0,
        _ => false,
    };

    /// <summary>006F5A10: a ship of a player or of the game (type 0 or 1). The byte has a sign in retail: 0x80 and above are below 0.</summary>
    public bool IsShip() => _objectType < 2;
    /// <summary>006F5B70: a stargate.</summary>
    public bool IsStargate() => _objectType == 0xB;
    /// <summary>006F5DC0: what points at a target (packet 0x19 asks it).</summary>
    public bool IsTurret() => _objectType == 0x1C;
    /// <summary>006F5E20: what can be mined.</summary>
    public bool IsHarvestable() => _objectType == 0x26;

    /// <summary>IsObjectInPvp 006F5ED0: "IsInPVP", false while it is not valid.</summary>
    public bool IsInPvp()
    {
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.IsInPVP);
        var value = EnbAuxDataTrees.FindValidValue<byte>(AuxDataTree, &name);
        return value != null && value->Value != 0;
    }

    /// <summary>ClientGameObjectIsInPvp 006F5F60: not whether it is, but whether the last update changed it.</summary>
    public bool HasPvpChanged() => FindChanged<byte>(EnbAuxDataNames.IsInPVP) != null;

    // The text of the name while it is valid, else null.
    private byte* TextOf(byte* name)
    {
        var text = FindText(name);
        return text != null && text->Property.State != 0 ? text->Value : null;
    }

    private EnbAuxDataString* FindText(byte* text)
    {
        EnbAuxDataName name = default;
        name.Construct(text);
        return EnbAuxDataTrees.FindString(AuxDataTree, &name);
    }

    private bool HasTextChanged(byte* name)
    {
        var text = FindText(name);
        return text != null && text->Property.State > 1;
    }

    /// <summary>A text of the tree by its name, for the interface (IEnbInterfaceClient.FindAuxDataText); null while it is not valid.</summary>
    public EnbAuxDataString* FindAuxDataText(ReadOnlySpan<byte> name)
    {
        var text = FindText(EnbInternedText.Intern(name));
        return text != null && text->Property.State != 0 ? text : null;
    }

    // A player's ship: "Owner", then "Name". Any other: "Name", then "Owner". Never null.
    private byte* NameOrOwner()
    {
        bool player = _objectType == 1;
        byte* text = TextOf(player ? EnbAuxDataNames.Owner : EnbAuxDataNames.Name);
        if (text == null) text = TextOf(player ? EnbAuxDataNames.Name : EnbAuxDataNames.Owner);
        return text;
    }

    /// <summary>Not in the original client: the server has told a name, and not an empty one.</summary>
    internal bool IsNamed
    {
        get
        {
            byte* text = NameOrOwner();
            if (text == null) return false;
            while (*text == (byte)' ') text++;
            return *text != 0;
        }
    }

    /// <summary>006FF4B0: who it is, without a title: a player's name, else the object's; "Unknown" when the tree has neither.</summary>
    public void GetPlainName(ref EnbHeapString result)
    {
        byte* text = NameOrOwner();
        if (text != null) result.Assign(text);
        else fixed (byte* unknown = "Unknown"u8) result.Assign(unknown);
    }

    /// <summary>ClientGameObjectBuildMapDisplayName 006FF7A0: the name of 006FF4B0, and before it the "Title" or, when that is empty, the "Rank", with a space. A
    /// type 0 has neither.</summary>
    public void GetDisplayName(ref EnbHeapString result)
    {
        if (_objectType != 0)
        {
            byte* before = TextOf(EnbAuxDataNames.Title);
            if (before == null || *before == 0) before = TextOf(EnbAuxDataNames.Rank);
            if (before != null && *before != 0)
            {
                // Retail puts it together in strings of its own and gives the whole one over.
                EnbHeapString whole = default;
                whole.Construct();
                whole.Assign(before);
                fixed (byte* space = " "u8) whole.Append(space);
                byte* text = NameOrOwner();
                if (text != null) whole.Append(text);
                else fixed (byte* unknown = "Unknown"u8) whole.Append(unknown);
                result.Assign(in whole);
                whole.Destruct();
                return;
            }
        }
        GetPlainName(ref result);
    }

    /// <summary>006FFC80: when the last update changed the "Owner", the "Name", the "Rank" or the "Title": the display name, and true. Else the text stays.</summary>
    public bool TakeChangedDisplayName(ref EnbHeapString result)
    {
        if (!HasTextChanged(EnbAuxDataNames.Owner) && !HasTextChanged(EnbAuxDataNames.Name) && !HasTextChanged(EnbAuxDataNames.Rank) && !HasTextChanged(EnbAuxDataNames.Title))
            return false;
        GetDisplayName(ref result);
        return true;
    }

    /// <summary>006FF330: " (12)", the "CombatLevel", 0 while it is not valid.</summary>
    public void GetLevelText(ref EnbHeapString result)
    {
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.CombatLevel);
        var level = EnbAuxDataTrees.FindValidValue<int>(AuxDataTree, &name);
        byte* text = stackalloc byte[0x40];
        " ("u8.CopyTo(new Span<byte>(text, 0x40));
        (level != null ? level->Value : 0).TryFormat(new Span<byte>(text + 2, 0x30), out int length, default, System.Globalization.CultureInfo.InvariantCulture);
        text[2 + length] = (byte)')';
        text[3 + length] = 0;
        result.Assign(text);
    }

    // The tree of a ship; without one the line is reported. Null for any other object.
    private EnbShipAuxData* ShipTree(int line)
    {
        if (!IsShip()) return null;
        if (AuxDataTree == null) ReportFailIfTriggered?.Invoke(NoAuxData, CoFile, line);
        return (EnbShipAuxData*)AuxDataTree;
    }

    /// <summary>PlayerContextHasGuildMembership 006FFE90: a ship whose "GuildRank" is not -1. Read without a look-up, as all of the guild.</summary>
    public bool HasGuild()
    {
        var tree = ShipTree(0x97F);
        return tree != null && tree->GuildRank.Value != (EnbGuildRank)(-1);
    }

    /// <summary>006FFF00: "GuildName"; null for what is no ship.</summary>
    public byte* GetGuildName()
    {
        var tree = ShipTree(0x989);
        return tree != null ? tree->GuildName.Value : null;
    }

    /// <summary>PlayerContextGetGuildRank 006FFF50: -1 without a guild.</summary>
    public int GetGuildRank()
    {
        var tree = ShipTree(0x993);
        return tree != null ? (int)tree->GuildRank.Value : -1;
    }

    // Whether the guild has the name of the player's own; the capitals count. 00728330 reports a client without the player's ship.
    private bool IsOwnGuild(byte* guild)
    {
        byte* own = (Client as EnbClientBase)?.GetOwnGuildName();
        if (guild == null || own == null) return false;
        while (*guild == *own)
        {
            if (*guild == 0) return true;
            guild++;
            own++;
        }
        return false;
    }

    /// <summary>006FFFF0: "[guild]", for one of the player's own guild "[guild rank]" with the "GuildRankName". Without a guild the text stays as it is.</summary>
    public void GetGuildTag(ref EnbHeapString result)
    {
        if (!HasGuild()) return;
        byte* guild = GetGuildName();
        bool own = IsOwnGuild(guild);
        fixed (byte* open = "["u8, space = " "u8, close = "]"u8)
        {
            result.Assign(open);
            result.Append(guild);
            if (own)
            {
                result.Append(space);
                result.Append(ShipTree(0x99D)->GuildRankName.Value);
            }
            result.Append(close);
        }
    }

    /// <summary>00700670: the colour of the tag, "SameGuildTagColor" for the player's own guild, else "OtherGuildTagColor", valid or not. False without a guild; the
    /// colour stays then.</summary>
    public bool GetGuildTagColour(ref Vector3 colour)
    {
        if (!HasGuild()) return false;
        bool own = IsOwnGuild(GetGuildName());
        var tree = ShipTree(0x9D7);
        var value = own ? tree->SameGuildTagColor.Value : tree->OtherGuildTagColor.Value;
        colour = new Vector3(value.X, value.Y, value.Z);
        return true;
    }

    /// <summary>00700400: whether the last update changed anything of the guild: its name, the rank, the rank's name or one of the two colours. Asked of every
    /// object, not only of ships.</summary>
    public bool HasGuildChanged()
        => HasTextChanged(EnbAuxDataNames.GuildName) || FindChanged<EnbGuildRank>(EnbAuxDataNames.GuildRank) != null || HasTextChanged(EnbAuxDataNames.GuildRankName)
            || FindChanged<EnbAuxColour>(EnbAuxDataNames.SameGuildTagColor) != null || FindChanged<EnbAuxColour>(EnbAuxDataNames.OtherGuildTagColor) != null;

    /// <summary>ClientGameObjectIsSpecialMapPlayerCategory 00700860: a ship that calls for help ("IsRescueBeaconActive"), valid or not.</summary>
    public bool IsRescueBeaconActive()
    {
        var tree = ShipTree(0xA1E);
        return tree != null && tree->IsRescueBeaconActive.Value != 0;
    }
}

public unsafe partial class EnbClientBase
{
    private const uint NoShip = 0x00B91268, ClientFile = 0x00B94FC8;

    // vt+0x30: the object of packet 0x47, the player's own ship. Its 006FFF00, 006FFF50 and 00700400.
    private EnbClientGameObject? OwnShip(int line)
    {
        var ship = GetShipObject();
        if (ship == null && line != 0) EnbClientGameObject.ReportFailIfTriggered?.Invoke(NoShip, ClientFile, line);
        return ship;
    }

    /// <summary>00727130(name) (RET 4): the first object that is called so (006FF4B0), to the letter; null for none.</summary>
    public EnbClientGameObject? FindObjectByName(ReadOnlySpan<byte> name)
    {
        EnbHeapString its = default;
        its.Construct();
        EnbClientGameObject? found = null;
        for (var node = GameObjects.First; node != null && found == null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            node.NodeObject!.GetPlainName(ref its);
            if (its.Span.SequenceEqual(name)) found = node.NodeObject;
        }
        its.Destruct();
        return found;
    }

    /// <summary>00728300: whether the player is in a guild; not reported without the ship, unlike the three below.</summary>
    public bool HasOwnGuild() => OwnShip(0)?.HasGuild() ?? false;

    /// <summary>00728330</summary>
    public byte* GetOwnGuildName()
    {
        var ship = OwnShip(0x1A3);
        return ship != null ? ship.GetGuildName() : null;
    }

    /// <summary>00728370</summary>
    public int GetOwnGuildRank() => OwnShip(0x1AB)?.GetGuildRank() ?? -1;

    /// <summary>007283F0</summary>
    public bool HasOwnGuildChanged() => OwnShip(0x1BB)?.HasGuildChanged() ?? false;
}
