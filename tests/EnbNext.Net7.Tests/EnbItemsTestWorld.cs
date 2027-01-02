using System.Text;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>For the tests of the windows of items: a client with kinds of items and a ship whose slots hold them.</summary>
internal sealed unsafe class EnbItemsTestWorld : IEnbInterfaceClient, IEnbBridgeClient
{
    EnbEnvironmentMap? IEnbBridgeClient.EnvironmentMap1338 => null;
    uint IEnbBridgeClient.Time10BC => Now;
    public readonly EnbClientBase World = new();
    public EnbClientGameObject? Ship, Target, Player;
    public EnbClientGameObject? Partner { get; set; }
    public EnbClientGameObject? Lab { get; set; }
    public EnbAuxDataObject* Tree { get; set; }
    public uint Now;

    IEnbInterfaceClient? IEnbInterfaceClient.GetSClient() => this;
    public EnbClientGameObject? GetPlayerObject() => Player;
    public bool IsStateCurrent() => true;
    public uint FrameTime10BC => Now;
    public bool IsOutside117C => true;
    internal sealed class Pointer : IEnbInterfaceMouse
    {
        public bool Hidden;
        public void Restore00515400() => Hidden = false;
        public void Hide005153B0() => Hidden = true;
        public int SetPicture00515120(int picture) => 0;
        public System.Numerics.Vector2 Place14 { get; set; }
        public System.Numerics.Vector2 Size1C => default;
        public EnbMouseDrag? Drag2C { get; private set; }
        public bool StartDrag(EnbMouseDrag? drag)
        {
            Drag2C = drag;
            return true;
        }
        public bool EndDrag(EnbMouseDrag? drag)
        {
            Drag2C = null;
            return true;
        }
    }
    public IEnbInterfaceMouse? Mouse { get; set; }
    public IEnbInterfaceMouse Mouse1274 => Mouse!;
    public EnbView? View1350 { get; set; }
    public EnbUiView? MainView { get; set; }
    public bool IsMainView1354(EnbUiView view) => view == MainView;
    public EnbInterfaceWindow? Bar { get; set; }
    public EnbInterfaceWindow? ShortcutBar00514400 => Bar;
    public Func<string, IEnbSlotShortcuts>? MakeShortcuts;
    public IEnbSlotShortcuts? MakeSlotShortcuts(EnbSlotWindow window, ReadOnlySpan<byte> section) => MakeShortcuts?.Invoke(Encoding.ASCII.GetString(section));
    public readonly List<int> Triggers = [];
    public void SendUiTrigger(int what) => Triggers.Add(what);
    public readonly List<string> LabCalls = [];
    /// <summary>What the windows send goes out through that sclient too, until what comes back is disposed: before the sclient, for the windows close later.</summary>
    public IDisposable SendTo(IEnbInterfaceClient client)
    {
        Sends = client;
        return new Sending(this);
    }
    private IEnbInterfaceClient? Sends;
    private sealed class Sending(EnbItemsTestWorld world) : IDisposable
    {
        public void Dispose() => world.Sends = null;
    }
    public void SendManufacturingMode(int mode)
    {
        LabCalls.Add("mode " + mode);
        Sends?.SendManufacturingMode(mode);
    }
    public void SendManufactureAction(int action)
    {
        LabCalls.Add("action " + action);
        Sends?.SendManufactureAction(action);
    }
    public void SendRefineryItem(int item)
    {
        LabCalls.Add("item " + item);
        Sends?.SendRefineryItem(item);
    }
    public void SendManufactureItem(int item)
    {
        LabCalls.Add("make " + item);
        Sends?.SendManufactureItem(item);
    }
    public void SendManufacturingCategory(int subcategory)
    {
        LabCalls.Add("category " + subcategory);
        Sends?.SendManufacturingCategory(subcategory);
    }
    public readonly List<int> TalkActions = [];
    public bool IsTalkOpen1298 { get; set; }
    public readonly List<(int Mission, bool GivenUp)> MissionsLeft = [];
    public void SendMissionForfeit(int mission)
    {
        MissionsLeft.Add((mission, true));
        Sends?.SendMissionForfeit(mission);
    }
    public void SendMissionDismissal(int mission)
    {
        MissionsLeft.Add((mission, false));
        Sends?.SendMissionDismissal(mission);
    }
    public readonly List<int> AbilitiesUsed = [];
    public void SendAbility(int ability)
    {
        AbilitiesUsed.Add(ability);
        Sends?.SendAbility(ability);
    }
    public readonly List<int> SkillsTrained = [];
    public void SendTrainSkill(int skill)
    {
        SkillsTrained.Add(skill);
        Sends?.SendTrainSkill(skill);
    }
    public void SendTalkAction(byte answer)
    {
        TalkActions.Add((sbyte)answer);
        Sends?.SendTalkAction(answer);
    }
    public void SendTechLevelFilter(bool on, uint levels)
    {
        LabCalls.Add("levels " + (on ? "on " : "off ") + levels.ToString("X"));
        Sends?.SendTechLevelFilter(on, levels);
    }
    public EnbOptionsManager? OptionsManager { get; set; }
    public IEnbPlayerWindows? PlayerWindows1284 { get; set; }
    public EnbNextLocks? OwnLocks { get; set; }
    public EnbUiView? StationView { get; set; }
    public bool IsStationView135C(EnbUiView? view) => view == StationView;
    public readonly List<(int Inventory, int First, int Second, int Third, bool Reverse)> Sorts = [];
    public void SendInventorySort(int inventory, int first, int second, int third, bool reverse) => Sorts.Add((inventory, first, second, third, reverse));
    public Func<IEnbShipEquipPip>? MakeShip;
    public readonly List<uint> AskedPeople = new(64);
    public readonly Dictionary<uint, EnbClientAvatarObject> People = [];
    public EnbClientAvatarObject? TakeAvatar(uint id)
    {
        if (AskedPeople.Count < 64) AskedPeople.Add(id);
        if (!People.TryGetValue(id, out var person)) return null;
        person.AddRef();
        return person;
    }
    public uint PlayerId112C { get; set; }
    public uint PartnerId1134 { get; set; }
    public readonly Dictionary<uint, string> Names = [];
    public bool GetAvatarName(uint id, ref EnbHeapString name)
    {
        if (!Names.TryGetValue(id, out string? text)) return false;
        name.AssignManaged(text);
        return true;
    }
    public int LinesEnded;
    public void EndLines1280() => LinesEnded++;
    public readonly List<(int Action, uint Target, int Value)> Actions = [];
    public void SendPlayerAction(int action, uint target, int value) => Actions.Add((action, target, value));
    public IEnbShipEquipPip? MakeShipEquipPip() => MakeShip?.Invoke();
    public Func<EnbRenderObjClass, IEnbShipStatsDisplay>? MakeStats;
    public IEnbShipStatsDisplay? MakeShipStats(EnbRenderObjClass model) => MakeStats?.Invoke(model);
    public IEnbChatPanel? ChatPanel127C { get; set; }
    public EnbClientBridge? Bridge128C { get; set; }
    public Func<EnbInterfaceWindow>? MakeCharacter, MakeLight;
    public Func<IEnbExperienceBars>? MakeBars;
    public EnbInterfaceWindow? MakeCharacterWindow() => MakeCharacter?.Invoke();
    public EnbInterfaceWindow? MakeConnectionLight() => MakeLight?.Invoke();
    public IEnbExperienceBars? MakeExperienceBars(EnbRenderObjClass model, EnbInterfaceWindow window) => MakeBars is not null ? MakeBars() : HasBars ? new EnbExperienceBars(model, window) : null;
    /// <summary>The real bars, as the sclient makes them.</summary>
    public bool HasBars;
    public IEnbInterfaceCamera Camera12A8 => null!;
    public void SetCameraTurned(uint time12B0, int field12B4) { }
    public long AvatarId12E8 => 0;
    public EnbClientGameObject? GetMainViewTarget() => null;
    public bool IsHeld1368 => false;
    public readonly List<string> Chat = [];
    public void AddChatMessage(int kind, byte* text, bool plain) => Chat.Add(kind + " " + Encoding.Latin1.GetString(EnbGadget.TextOf(text)) + (plain ? " plain" : ""));
    public bool Incapacitated;
    public bool IsPlayerIncapacitated() => Incapacitated;
    public bool IsStationShown { get; set; }
    public bool IsVendorOpen1298 { get; set; }
    public EnbPlayerTradeWindow? ShownTrade { get; set; }
    public EnbGadgetListManager? Gadgets1278 { get; set; }
    public readonly List<(int Inventory, int Slot)> Uses = [];
    public void SendUseItem(byte inventory, byte slot) => Uses.Add((inventory, slot));
    public EnbAuxDataString* FindAuxDataText(EnbClientGameObject obj, ReadOnlySpan<byte> name) => null;
    public EnbClientGameObject? GetObject1130() => Ship;
    public EnbClientGameObject? GetObject1134() => Partner;
    public EnbClientGameObject? GetCurrentTarget00744FE0() => Target;
    public EnbClientGameObject? GetManufacturingLab0074BF80() => Lab;
    public EnbAuxDataObject* PlayerTree12C0 => Tree;
    public EnbItemDefinition? FindItem(uint id) => World.FindItem(id);
    public readonly List<(byte Kind, byte Slot, uint Mask, bool On)> SentStates = [];
    public void SendItemState(byte kind, byte slot, uint mask, bool on) => SentStates.Add((kind, slot, mask, on));

    public readonly List<(int Action, int Station)> StationActions = [];
    public void SendStationAction(int action, int station) => StationActions.Add((action, station));
    public readonly List<EnbShipData> SentShips = [];
    public void SendShipLooks(EnbShipData* ship) => SentShips.Add(*ship);
    public readonly List<byte[]> SentLooks = [];
    public void SendAvatarLooks(EnbClientAvatarData looks) => SentLooks.Add((byte[])looks.Bytes.Clone());

    public IEnbQuestion? Question34 { get; set; }
    public readonly List<(int From, int FromSlot, int To, int ToSlot, int Count)> SentMoves = [];
    public void SendInventoryTransaction(int from, int fromSlot, int to, int toSlot, int count) => SentMoves.Add((from, fromSlot, to, toSlot, count));
    public Func<int, (int Items, int Slots)>? Owned;
    public void CountOwned(int kind, out int items, out int slots) => (items, slots) = Owned?.Invoke(kind) ?? (0, 0);

    /// <summary>What the player is and can.</summary>
    public EnbRpgInfoAuxData* Rpg => &((EnbLocalPlayerAuxData*)Tree)->RPGInfo;

    /// <summary>The player's own tree, all of it there.</summary>
    public void AddPlayer()
    {
        if (Tree != null) Tree->Property.Vt->Delete(&Tree->Property, 1);
        var player = EnbRetailHeap.AllocateMemory<EnbLocalPlayerAuxData>();
        EnbLocalPlayerAuxData.Construct(player, 0);
        Tree = &player->Object;
        Set(&Rpg->Race, default);
        Set(&Rpg->Profession, default);
        Set(&Rpg->CombatLevel, 0);
        Set(&Rpg->ExploreLevel, 0);
        Set(&Rpg->TradeLevel, 0);
        for (int i = 0; i < 64; i++) Set(&((EnbSkillAuxData*)Rpg->Skills.Begin[i])->Level, 0);
    }

    private int _icon1, _icon2;
    /// <summary>Two of the installed basset.ini that have a picture.</summary>
    public int Icon1 => FindIcons().First;
    public int Icon2 => FindIcons().Second;

    private (int First, int Second) FindIcons()
    {
        if (_icon2 != 0) return (_icon1, _icon2);
        using var ini = new EnbIniClass();
        ini.LoadFile(EnbClientGameObject.Files!, "basset.ini");
        for (int i = 1; _icon2 == 0; i++)
        {
            if (ini.FindEntry(Encoding.ASCII.GetBytes("BASE-" + i), "Icon"u8) is null) continue;
            if (_icon1 == 0) _icon1 = i;
            else _icon2 = i;
        }
        return (_icon1, _icon2);
    }

    private static EnbHeapString Text(string value)
    {
        EnbHeapString text = default;
        fixed (byte* p = Encoding.Latin1.GetBytes(value + "\0")) text.Construct(p);
        return text;
    }

    public EnbItemDefinition AddItem(uint id, int type, int icon = -1, string name = "", int level = 0, int maxStack = 1, int flags = 0, int category = 1, int subcategory = 2)
    {
        EnbHeapString a = Text(name), b = Text(""), c = Text("");
        var item = new EnbItemDefinition(id, category, subcategory, null, 3, icon, type, level, 5, maxStack, 7, flags, in a, in b, in c);
        a.Destruct();
        b.Destruct();
        c.Destruct();
        World.Items.Insert(item, id);
        return item;
    }

    public EnbClientGameObject NewShip() => new(World, 0, 1);

    public static EnbInventoryAuxData* InventoryOf(EnbClientGameObject ship) => &((EnbShipAuxData*)ship.AuxDataTree)->Inventory;
    public EnbItemAuxData* Cargo(int slot) => (EnbItemAuxData*)InventoryOf(Ship!)->Cargo.Begin[slot];
    public EnbItemAuxData* Ammo(int slot) => (EnbItemAuxData*)InventoryOf(Ship!)->Ammo.Begin[slot];
    public EnbEquippedItemAuxData* Equipped(int slot) => (EnbEquippedItemAuxData*)InventoryOf(Ship!)->Equipped.Begin[slot];

    /// <summary>The value came with an update: it and all above it are new.</summary>
    public static void Set<T>(EnbAuxDataValue<T>* value, T to) where T : unmanaged
    {
        value->Value = to;
        value->Property.Vt->FinalizeIncomingUpdate(&value->Property, &value->Property);
    }

    /// <summary>All of the ship was there before.</summary>
    public void Known() => Ship!.NormalizeAuxData();

    public void Dispose()
    {
        Ship?.Destroy();
        Partner?.Destroy();
        Target?.Destroy();
        Lab?.Destroy();
        if (Player != Ship) Player?.Destroy();
        if (Tree != null) Tree->Property.Vt->Delete(&Tree->Property, 1);
        Tree = null;
        World.Destroy();
        ForgetBasset();
    }

    /// <summary>basset.ini, which the client reads once and keeps, is let go: 3 MB of the retail heap.</summary>
    public static void ForgetBasset()
    {
        EnbItemDefinition.Basset.Dispose();
        EnbItemDefinition.Basset = default;
    }
}
