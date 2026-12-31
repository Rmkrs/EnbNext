using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Retail;

// The value types of the AuxData properties that have a class of their own in retail (one vtable and one type tag each). Their numbers get names with
// the code that reads them.

/// <summary>GuildRank (vtable 00B00A58).</summary>
public enum EnbGuildRank : int;
/// <summary>InterruptState (00B009A8).</summary>
public enum EnbInterruptState : int;
/// <summary>ItemState of a mounted item (00B017EC).</summary>
public enum EnbItemState : uint;
/// <summary>Usage of an item or an ability (00B01844).</summary>
public enum EnbAbilityUsage : uint;
/// <summary>Targets of an item or an ability (00B0189C).</summary>
public enum EnbAbilityTargets : uint;
/// <summary>Validity of an item or an ability (00B018F4).</summary>
public enum EnbAbilityValidity : uint;
/// <summary>Attenuation of a light (00B0100C).</summary>
public enum EnbLightAttenuation : int;
/// <summary>Mode of a lab (00B013EC).</summary>
public enum EnbManufactureMode : int;
/// <summary>Validity of a lab (00B01394).</summary>
public enum EnbManufactureValidity : int;
/// <summary>Difficulty of a lab (00B0133C).</summary>
public enum EnbManufactureDifficulty : int;
/// <summary>An item category (00B0122C).</summary>
public enum EnbItemCategory : int;
/// <summary>Race of the player (00B035E0).</summary>
public enum EnbPlayerRace : int;
/// <summary>Profession of the player (00B03588).</summary>
public enum EnbPlayerProfession : int;
/// <summary>Formation of a group (00B03970).</summary>
public enum EnbGroupFormation : int;
/// <summary>Status of a player variable (00B03A24).</summary>
public enum EnbPlayerVarStatus : int;

/// <summary>Three floats (00B00A00). Retail's constructors copy a stack slot that nothing set (ship: ESP+0x24 of 006F66E0, light: ESP+0x14 of
/// 006F9870); 0 here. The state is 0 until a packet gives a value.</summary>
public struct EnbAuxColour
{
    /// <summary>+0 / +4 / +8</summary>
    public float X, Y, Z;
}

/// <summary>An entry of Mounts (00B016DC).</summary>
public struct EnbShipMount
{
    /// <summary>+0 / +4 / +8</summary>
    public int Value0, Value4, Value8;

    /// <summary>What it starts with: three times -1.</summary>
    public static EnbShipMount None => new() { Value0 = -1, Value4 = -1, Value8 = -1 };
}

/// <summary>An entry of DamageSpot, DamageLine and DamageBlotch (00B01A40).</summary>
public struct EnbDamageVisual
{
    /// <summary>+0</summary>
    public Vector3 Direction;
    /// <summary>+0xC</summary>
    public int AssetId;
    /// <summary>+0x10</summary>
    public float Scale;

    /// <summary>ConstructDefaultDamageVisualValue: (1, 0, 0), no asset, 0.</summary>
    public static EnbDamageVisual None => new() { Direction = new Vector3(1f, 0f, 0f), AssetId = -1 };
}

/// <summary>Availability of a skill (00B03694).</summary>
public struct EnbSkillAvailability
{
    /// <summary>+0 / +4 / +8 / +0xC</summary>
    public uint Value0, Value4, Value8, ValueC;
}

/// <summary>Making and reading the trees.</summary>
public static unsafe class EnbAuxDataTrees
{
    private const uint TypeText = 0x00B767D8, File = 0x00B767DC;

    private static EnbAuxDataObject* New<T>(uint objectId, delegate*<T*, uint, void> construct) where T : unmanaged
    {
        var tree = EnbRetailHeap.AllocateMemory<T>();
        construct(tree, objectId);
        return (EnbAuxDataObject*)tree;
    }

    /// <summary>CreateObjectAuxDataByType 006F6000(type, id): the tree of a game object (+0x88), null for a type without one.</summary>
    public static EnbAuxDataObject* CreateByType(uint type, uint objectId) => type switch
    {
        0 or 1 => New<EnbShipAuxData>(objectId, &EnbShipAuxData.Construct),
        3 => New<EnbPlanetAuxData>(objectId, &EnbPlanetAuxData.Construct),
        4 => New<EnbComponentAuxData>(objectId, &EnbComponentAuxData.Construct),
        8 => New<EnbLightAuxData>(objectId, &EnbLightAuxData.Construct),
        0xB => New<EnbStargateAuxData>(objectId, &EnbStargateAuxData.Construct),
        0xC => New<EnbStarbaseAuxData>(objectId, &EnbStarbaseAuxData.Construct),
        0x19 => New<EnbHulkAuxData>(objectId, &EnbHulkAuxData.Construct),
        0x22 or 0x25 or 0x29 => New<EnbDecorationAuxData>(objectId, &EnbDecorationAuxData.Construct),
        0x26 => New<EnbHarvestableAuxData>(objectId, &EnbHarvestableAuxData.Construct),
        0x27 => New<EnbManufacturingLabAuxData>(objectId, &EnbManufacturingLabAuxData.Construct),
        _ => null,
    };

    /// <summary>vt+4(1) of a tree; nothing for null.</summary>
    public static void Delete(EnbAuxDataObject* tree)
    {
        if (tree != null) tree->Property.Vt->Delete(&tree->Property, 1);
    }

    // shared/auxdata/auxdata.h, one function per class (00514B60, 007079B0 ...): null without a tree or a property of the name; one of another class
    // is reported (line 0x9B) and null.
    private static EnbAuxDataProperty* Find(EnbAuxDataObject* root, EnbAuxDataName* name, void* tag)
    {
        if (root == null) return null;
        var property = EnbAuxDataLookup.Of(root)->Find(name);
        if (property == null) return null;
        if (property->TypeTag == tag) return property;
        EnbRetailReport.ReportAssertionFailure(TypeText, File, 0x9B);
        return null;
    }

    /// <summary>The value of the name (an int 00514B60, a boolean 007079B0).</summary>
    public static EnbAuxDataValue<T>* FindValue<T>(EnbAuxDataObject* root, EnbAuxDataName* name) where T : unmanaged
        => (EnbAuxDataValue<T>*)Find(root, name, EnbAuxDataValue<T>.Tag);

    /// <summary>00705450 (a boolean): as <see cref="FindValue{T}"/>, but null too while it is not valid.</summary>
    public static EnbAuxDataValue<T>* FindValidValue<T>(EnbAuxDataObject* root, EnbAuxDataName* name) where T : unmanaged
    {
        var value = FindValue<T>(root, name);
        return value != null && value->Property.State != 0 ? value : null;
    }

    /// <summary>The array of the name whose elements are of the type T (floats 0059C670).</summary>
    public static EnbAuxDataObject* FindArray<T>(EnbAuxDataObject* root, EnbAuxDataName* name) where T : unmanaged
        => (EnbAuxDataObject*)Find(root, name, EnbAuxDataArrayTag<T>.Tag);

    /// <summary>The number of the name that changes by itself (005BF350; its tag is that of every object).</summary>
    public static EnbAuxDataInterpolatedFloat* FindInterpolated(EnbAuxDataObject* root, EnbAuxDataName* name)
        => (EnbAuxDataInterpolatedFloat*)Find(root, name, EnbAuxDataObject.Tag);

    /// <summary>The object of the name (00403FB2 in 0070BAC0).</summary>
    public static EnbAuxDataObject* FindObject(EnbAuxDataObject* root, EnbAuxDataName* name) => (EnbAuxDataObject*)Find(root, name, EnbAuxDataObject.Tag);

    /// <summary>The text of the name.</summary>
    public static EnbAuxDataString* FindString(EnbAuxDataObject* root, EnbAuxDataName* name) => (EnbAuxDataString*)Find(root, name, EnbAuxDataString.Tag);

    /// <summary>The time of the name.</summary>
    public static EnbAuxDataTime* FindTime(EnbAuxDataObject* root, EnbAuxDataName* name) => (EnbAuxDataTime*)Find(root, name, EnbAuxDataTime.Tag);

    /// <summary>The 64 bits of the name.</summary>
    public static EnbAuxDataUInt64* FindUInt64(EnbAuxDataObject* root, EnbAuxDataName* name) => (EnbAuxDataUInt64*)Find(root, name, EnbAuxDataUInt64.Tag);
}

/// <summary>The two trees of the sclient: +0x12C0 the local player's, +0x12C8 the player variables, an array of one. Packet 1B without an object id
/// goes to the first, packet 1C to the second.</summary>
public unsafe struct EnbLocalPlayerTrees
{
    private const uint File = 0x00B98684, PlayerText = 0x00B95284, PlayerVarText = 0x00B9A84C;

    /// <summary>+0x12C0</summary>
    public EnbAuxDataObject* Player;
    /// <summary>+0x12C8 [0]</summary>
    public EnbAuxDataObject* PlayerVar;

    private static EnbAuxDataObject* NewPlayer()
    {
        var tree = EnbRetailHeap.AllocateMemory<EnbLocalPlayerAuxData>();
        EnbLocalPlayerAuxData.Construct(tree, 0);
        return &tree->Object;
    }

    private static EnbAuxDataObject* NewPlayerVar(uint playerObjectId)
    {
        var tree = EnbRetailHeap.AllocateMemory<EnbPlayerVarAuxData>();
        EnbPlayerVarAuxData.Construct(tree, playerObjectId);
        return &tree->Object;
    }

    /// <summary>InitializeLocalPlayerAuxData 007518A0, called by 00741180; <paramref name="playerObjectId"/> is client +0x112C. A tree that is there
    /// already is reported (0x1553, 0x155A) and left behind.</summary>
    public void Initialize(uint playerObjectId)
    {
        if (Player != null) EnbRetailReport.ReportAssertionFailure(PlayerText, File, 0x1553);
        Player = NewPlayer();
        if (PlayerVar != null) EnbRetailReport.ReportAssertionFailure(PlayerVarText, File, 0x155A);
        PlayerVar = NewPlayerVar(playerObjectId);
    }

    /// <summary>RebuildLocalPlayerAuxDataDefaults 00755600: both trees get the values of a new one, by way of a buffer, and are then not valid. The
    /// trees stay where they are, because the windows hold on to them.</summary>
    public readonly void Rebuild(uint playerObjectId)
    {
        SetToDefaults(Player, NewPlayer());
        SetToDefaults(PlayerVar, NewPlayerVar(playerObjectId));
    }

    private static void SetToDefaults(EnbAuxDataObject* tree, EnbAuxDataObject* fresh)
    {
        EnbByteBuffer buffer = default;
        buffer.Construct(0x400, 0x400);
        long now = 0;
        fresh->Property.Vt->Encode(&fresh->Property, &buffer);
        buffer.SetPosition(0);
        tree->Property.Vt->Decode(&tree->Property, &buffer, &now);
        tree->Property.Vt->MarkInvalid(&tree->Property);
        buffer.Destruct();
        EnbAuxDataTrees.Delete(fresh);
    }

    /// <summary>007555B0, called by 00741BB0.</summary>
    public void Destroy()
    {
        EnbAuxDataTrees.Delete(Player);
        Player = null;
        EnbAuxDataTrees.Delete(PlayerVar);
        PlayerVar = null;
    }
}
