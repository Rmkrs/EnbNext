using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Protocol;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>A ported client for the tests of Next's own things: the real sclient with its trees, objects, galaxy, targeting and radar, without a picture and without an installed game. What it sends is kept in <see cref="Sent"/> as "opcode body", and
/// what it says in the chat in <see cref="Lines"/>. The view, the cockpit and the station are stand-ins that only say what is shown.</summary>
internal sealed unsafe class NextOwnWorld : IDisposable
{
    [ThreadStatic] private static Dictionary<nint, List<string>>? s_sent;
    private readonly EnbInterfaceTextTestSetup? _text;
    private readonly EnbRetailReport.DiagnosticQueue? _report = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _files = EnbClientGameObject.Files;
    private readonly Func<ReadOnlySpan<byte>, int, IEnbRslSound?> _sound = EnbRslSoundSystem.LoadAudioResource;
    private readonly EnbPacketCacheConnectionVt* _vt = (EnbPacketCacheConnectionVt*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnectionVt));
    private readonly EnbPacketCacheConnection* _connection = (EnbPacketCacheConnection*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnection));

    public const uint Player = 9;
    public readonly List<string> Sent = [];
    public readonly SClient Client;
    public readonly Cockpit Shown = new();
    public readonly EnbRadarSystem Radar;
    private readonly Station _station = new();
    private int _entries;

    internal sealed class SClient : EnbSClient
    {
        public readonly List<string> Lines = [];
        /// <summary>The last of them came without the "COMPUTER: " of the chat.</summary>
        public bool WasPlain;
        public override void AddChatMessage(int kind, byte* text, bool plain)
        {
            Lines.Add(kind + " " + EnbNextGalaxy.TextOf(text));
            WasPlain = plain;
        }
        public void PutMode(int mode) => Mode = mode;
        public void Lose() => IsConnectionLost = true;

        /// <summary>The verbs of the target, which the scanner would show, and the press on one of its buttons.</summary>
        public uint[] VerbsNow = [];
        public Action<uint>? Pressed;

        /// <summary>What lies in the places of the shortcuts, how often one was described, and which were pressed.</summary>
        public readonly (int Kind, EnbNextShortcutState State)?[] Places = new (int, EnbNextShortcutState)?[EnbNextShortcuts.Count];
        public readonly List<int> PressedPlaces = [];
        public int Described;
        public override bool LookAtShortcut(int index, out int kind, out EnbNextShortcutState state)
        {
            (kind, state) = Places[index].GetValueOrDefault();
            return Places[index].HasValue;
        }
        public override EnbNextShortcutThing DescribeShortcut(int index)
        {
            Described++;
            return new("Thing " + Places[index]!.Value.Kind, "About it", "thing.tga", new Vector3(1f, 0.5f, 0f));
        }
        public override bool PressShortcut(int index)
        {
            PressedPlaces.Add(index);
            return true;
        }

        /// <summary>What is mined, and how often the window was closed by its button.</summary>
        public EnbClientGameObject? MinedNow;
        public int Ended;
        public override EnbClientGameObject? Mined => MinedNow;
        /// <summary>The server has not closed the window yet, though its button was pressed.</summary>
        public bool Holding;
        public override bool HoldsMined => MinedNow is not null || Holding;
        public override void EndMining()
        {
            MinedNow = null;
            Ended++;
        }
        public override bool CanUseVerb(uint target, uint verb) => GetMainViewTarget()?.ObjectId == target && Array.IndexOf(VerbsNow, verb) >= 0;
        public override uint? FindVerb(uint target, uint kind)
        {
            if (GetMainViewTarget()?.ObjectId != target) return null;
            foreach (uint verb in VerbsNow) if ((verb & EnbVerbs.KindMask) == kind) return verb;
            return null;
        }

        /// <summary>The corpse whose hold is open; and the warp, null: the client's own.</summary>
        public uint Hulk;
        public override uint OpenHulk => Hulk;
        public override void CloseHulk() => Hulk = 0;
        public Func<bool?>? Warps;
        public override bool? StartWarp() => Warps is { } warps ? warps() : base.StartWarp();

        public override bool UseVerb(uint verb)
        {
            Pressed?.Invoke(verb);
            return true;
        }
    }

    internal sealed class Cockpit : IEnbSClientCockpit
    {
        public EnbClientGameObject? ShownTarget { get; set; }
        public void ResetForStart() { }
        public bool Byte7C => false;
        public void Vt58() { }
        public int Count3C { get; set; } = 1;
        public void Vt60() { }
        public void Vt64() { }
        public void Vt5C() { }
        public void Vt88(EnbRenderObjClass? obj) { }
    }

    private sealed class Station : IEnbCockpitView
    {
        public IEnbCockpitObject174? Object174 => null;
        public void SetPresented(bool presented) { }
        public IEnbClientViewBase? GetClientViewBase() => null;
        public object? GetBoundSceneObject() => null;
        public void UpdateView() { }
        public int Render(bool flag) => 0;
    }

    public NextOwnWorld(IEnbFileFactory? files = null)
    {
        EnbRetailReport.DiagnosticManager = static (_, _, _, _, _, _) => { };
        if (files is null) (_text = new()).Files.AddBytes("galaxy_map_c.ini", "[GalaxyMap]\r\n"u8.ToArray());
        EnbClientGameObject.Files = files ?? new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        EnbRslSoundSystem.LoadAudioResource = static (_, _) => null;
        EnbPlayerRelationship.Forget();
        string[] kinds = ["Neutral", "Attacking", "Group", "PVPAttackable", "Player", "KOS", "Shun", "Friendly", "Adore"], pairs = ["Target", "Mouse", "NotTarget", "JumpStart"];
        EnbPlayerRelationship.LoadGutterColours(new EnbIniTestDocs.TextFiles(string.Concat(kinds.Select(kind => $"[{kind}]\r\n" + string.Concat(pairs.Select(pair => $"{pair}1=1,1,1\r\n{pair}2=1,1,1\r\n"))))), "gutter_color.ini");
        _vt->Base.SendPacket = &Send;
        _connection->Base.Base.Vt = &_vt->Base;
        (s_sent ??= []).Add((nint)_connection, Sent);
        Client = new() { FrameTime = 1000, PlayerObjectId = Player, ShipObjectId = Player, AvatarId = 555, StartId1138 = 77, IsLoading = false, Connection1124 = _connection, MainView1354 = new EnbMainView { Interface1D0 = Shown } };
        Client.ActiveView1350 = Client.MainView1354;
        Client.LocalPlayer.Initialize(Player);
        Client.Targeting12A4 = new EnbTargeting(Client);
        Client.Galaxy12A0 = EnbRetailHeap.AllocateMemory<EnbGalaxyMapClient>();
        EnbGalaxyMapClient.Construct(Client.Galaxy12A0, false);
        Client.MainView1354.Radar80 = Radar = new EnbRadarSystem(Client);
        Client.PutMode(0);
        AddObject(Player, 1, Vector3.Zero);
        Group->Object.Property.State = 1;
        Sent.Clear();
        Client.Lines.Clear();
    }

    public void Dispose()
    {
        Client.MainView1354!.Radar80 = null;
        Radar.Destroy();
        Client.MainView1354 = null;
        Client.ActiveView1350 = null;
        Client.CockpitView135C = null;
        EnbGalaxyMapClient.Destruct(Client.Galaxy12A0);
        EnbRetailHeap.FreeMemory(Client.Galaxy12A0);
        Client.Galaxy12A0 = null;
        Client.Destroy();
        Client.LocalPlayer.Destroy();
        s_sent!.Remove((nint)_connection);
        NativeMemory.Free(_connection);
        NativeMemory.Free(_vt);
        EnbPlayerRelationship.Forget();
        EnbRslSoundSystem.LoadAudioResource = _sound;
        EnbClientGameObject.Files = _files;
        _text?.Dispose();
        EnbRetailReport.DiagnosticManager = _report;
    }

    private static bool Send(EnbConnection* self, EnbPacket* packet)
    {
        var envelope = packet->Vt->MakeEnvelope(packet);
        if (s_sent?.TryGetValue((nint)self, out var sent) == true) sent.Add(envelope->Opcode.ToString("X2") + " " + Convert.ToHexString(new ReadOnlySpan<byte>(envelope->Buffer.Data, envelope->Buffer.Length)));
        EnbPacketEnvelope.Delete(envelope);
        return true;
    }

    /// <summary>What was sent since the last time.</summary>
    public string[] TakeSent()
    {
        string[] sent = [.. Sent];
        Sent.Clear();
        return sent;
    }

    // ---- the player

    public EnbLocalPlayerAuxData* Tree => (EnbLocalPlayerAuxData*)Client.LocalPlayer.Player;
    public EnbGroupInfoAuxData* Group => &Tree->GroupInfo;

    public static void Set<T>(EnbAuxDataValue<T>* to, T value) where T : unmanaged
    {
        to->Value = value;
        to->Property.State = 1;
    }

    public static void Set(EnbAuxDataString* to, string text)
    {
        EnbRuntimeHeap.Free(to->Value);
        fixed (byte* bytes = Encoding.Latin1.GetBytes(text + "\0")) to->Value = EnbRuntimeHeap.StrDup(bytes);
        to->Property.State = 1;
    }

    /// <summary>What the server tells of the player's class; null: not yet.</summary>
    public void SetPilot((int Race, int Profession)? pilot)
    {
        Tree->RPGInfo.Object.Property.State = pilot == null ? 0u : 1u;
        if (pilot is not { } of) return;
        Set(&Tree->RPGInfo.Race, (EnbPlayerRace)of.Race);
        Set(&Tree->RPGInfo.Profession, (EnbPlayerProfession)of.Profession);
    }

    public void SetFaction(int place, string key, float standing)
    {
        Tree->Reputation.Object.Property.State = 1;
        var faction = (EnbFactionAuxData*)Tree->Reputation.Faction.Begin[place];
        Set(&faction->Name, key);
        Set(&faction->Reaction, standing);
        Set(&faction->Order, place);
    }

    public void SetSkill(int place, int level) => Set(&((EnbSkillAuxData*)Tree->RPGInfo.Skills.Begin[place])->Level, level);

    // ---- where it is

    public void SetSector(int number) => Client.MainView1354!.OrbitalSector = number;
    public uint Sector => (uint)Client.MainView1354!.OrbitalSector;

    /// <summary>In a station, or out of it.</summary>
    public void SetDocked(bool docked)
    {
        Client.CockpitView135C = docked ? _station : null;
        Client.ActiveView1350 = docked ? _station : Client.MainView1354;
    }

    public EnbClientGameObject AddObject(uint id, byte type, Vector3 at, string? name = null, bool placed = true)
    {
        var obj = EnbClientGameObject.Create(Client, type, id);
        if (placed) Place(obj, at);
        if (name != null) Name(obj, name);
        Client.AddGameObject(obj);
        return obj;
    }

    public static void Place(EnbClientGameObject obj, Vector3? at)
    {
        EnbPositionState.Delete(obj.PositionState);
        obj.PositionState = null;
        if (at is not { } place)
        {
            obj.PositionState = EnbNullPositionState.New();
            return;
        }
        var data = new EnbConstantPositionalData { Position = place, Orientation = Quaternion.Identity };
        obj.PositionState = EnbFixedPositionState.New(&data);
    }

    public static void Name(EnbClientGameObject obj, string name) => Set(obj.FindAuxDataTextForTests(), name);

    /// <summary>A gate (type 0xB) that the map knows.</summary>
    public EnbClientGameObject AddGate(uint id, string name, Vector3 at = default, bool navigation = true, bool placed = true)
    {
        var gate = AddObject(id, 0xB, at, name, placed);
        if (navigation) Navigate(gate);
        return gate;
    }

    public static void Navigate(EnbClientGameObject obj, float seen = 30000f) => EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(obj.Address, true), seen, 0, 1, 0);

    public void Remove(uint id) => Client.RemoveGameObject(id)?.Destroy();

    // ---- the galaxy (the packet 0x97)

    private static byte[] Bytes(params object[] parts)
    {
        var to = new MemoryStream();
        foreach (object part in parts)
            to.Write(part switch
            {
                int i => BitConverter.GetBytes(i),
                uint u => BitConverter.GetBytes(u),
                float f => BitConverter.GetBytes(f),
                string s => Encoding.Latin1.GetBytes(s + "\0"),
                _ => throw new ArgumentException(part.ToString()),
            });
        return to.ToArray();
    }

    public void Galaxy(int type, ReadOnlySpan<byte> body)
    {
        Galaxy(Client, type, body);
        Sent.Clear();
    }

    private static void Galaxy(EnbSClient client, int type, ReadOnlySpan<byte> body)
    {
        fixed (byte* data = body)
        {
            EnbByteBuffer buffer = default;
            buffer.ConstructView(data, body.Length, 0x400, false);
            EnbGalaxyMapClient.Apply(client.Galaxy12A0, client, type, &buffer);
            buffer.Destruct();
        }
    }

    /// <summary>That galaxy for another client, whose place in it stays.</summary>
    public static void PutGalaxy(EnbSClient client, Net7GalaxyMapData map)
    {
        int entries = 0;
        foreach (var system in map.Systems) Galaxy(client, 5, Bytes(entries++, system.SystemHashId, system.Name, 1f, 1f, 1f, 0f, 0f, 0f, 1f, 3));
        foreach (var sector in map.Sectors) Galaxy(client, 6, Bytes(entries++, sector.SectorHashId, sector.Field2, sector.Name, (int)sector.Subtype, 0f, 0f, 0f));
        foreach (var gate in map.Gates) Galaxy(client, 9, Bytes(entries++, gate.SectorReferenceA, gate.SectorReferenceB));
    }

    /// <summary>Where the server says the player is, with the count of all entries.</summary>
    public void SetPlace(string system, string sector) => Galaxy(4, Bytes(1, system, sector, "", 0));

    public void AddSystem(uint id, string name) => Galaxy(5, Bytes(_entries++, id, name, 1f, 1f, 1f, 0f, 0f, 0f, 1f, 3));
    public void AddSector(uint id, uint system, string name, int type = 6) => Galaxy(6, Bytes(_entries++, id, system, name, type, 0f, 0f, 0f));
    public void AddWay(uint from, uint to) => Galaxy(9, Bytes(_entries++, from, to));
    public void RemoveEntry(int number) => Galaxy(2, Bytes(number));

    /// <summary>The same galaxy.</summary>
    public void PutGalaxy(Net7GalaxyMapData map)
    {
        SetPlace("", "");
        foreach (var system in map.Systems) AddSystem(system.SystemHashId, system.Name);
        foreach (var sector in map.Sectors) AddSector(sector.SectorHashId, sector.Field2, sector.Name, (int)sector.Subtype);
        foreach (var gate in map.Gates) AddWay(gate.SectorReferenceA, gate.SectorReferenceB);
    }

    internal static byte[] InstalledGalaxy() => File.ReadAllBytes(Path.Combine(EnbNext.Installation.EnbInstallDiscovery.RequireLauncher(), "database", "GalaxyMap.dat"));

    /// <summary>The packets of such a file for another client.</summary>
    public static void PutGalaxy(EnbSClient client, ReadOnlySpan<byte> raw)
    {
        for (int at = 0; at < raw.Length; at += BinaryPrimitives.ReadUInt16LittleEndian(raw[at..]))
            Galaxy(client, BinaryPrimitives.ReadInt32LittleEndian(raw[(at + 4)..]), raw.Slice(at + 12, BinaryPrimitives.ReadInt32LittleEndian(raw[(at + 8)..])));
    }

    /// <summary>The installed GalaxyMap.dat, packet by packet, as the proxy gives it to the client.</summary>
    public void PutInstalledGalaxy()
    {
        byte[] raw = InstalledGalaxy();
        SetPlace("", "");
        for (int at = 0; at < raw.Length; at += BinaryPrimitives.ReadUInt16LittleEndian(raw.AsSpan(at)))
            Galaxy(BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(at + 4)), raw.AsSpan(at + 12, BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(at + 8))));
    }
}

internal static unsafe class NextOwnWorldNames
{
    /// <summary>The "Name" of an object's tree, valid or not.</summary>
    public static EnbAuxDataString* FindAuxDataTextForTests(this EnbClientGameObject obj)
    {
        EnbAuxDataName name = default;
        name.Construct(EnbAuxDataNames.Name);
        return EnbAuxDataTrees.FindString(obj.AuxDataTree, &name);
    }
}
