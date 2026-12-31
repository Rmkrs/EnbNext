using System.Runtime.InteropServices;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>A client for the tests of the packet handlers: the client base with the sclient's part, and a connection that keeps what is
/// sent.</summary>
internal sealed unsafe class EnbPacketTestClient : EnbClientBase, IEnbPacketSClient, IEnbServerLines, IEnbServerQuestion, IEnbServerChat, IEnbServerGroup, IEnbServerFriends, IEnbServerIgnored, IEnbServerChannels, IEnbServerMembers, IEnbServerGuild, IDisposable
{
    public bool HasFriends = true, HasIgnored = true, HasChannels = true, HasMembers = true, HasGuild = true, GuildOpen = true, InGuild = true;
    public int PageA0 { get; set; }
    public bool Open7C => GuildOpen;
    public bool IsInGuild() => InGuild;
    public void MarkSpeaker(byte* name, int kind) => Heard.Add($"mark {Said(name)} {kind}");
    IEnbServerFriends? IEnbServerChat.FriendsDC => HasFriends ? this : null;
    IEnbServerIgnored? IEnbServerChat.IgnoredD8 => HasIgnored ? this : null;
    IEnbServerChannels? IEnbServerChat.ChannelsE4 => HasChannels ? this : null;
    IEnbServerMembers? IEnbServerChat.MembersE8 => HasMembers ? this : null;
    IEnbServerGuild? IEnbServerChat.GuildE0 => HasGuild ? this : null;
    private static string All(EnbHeapVector<EnbHeapString>* names) => string.Join(",", names->Entries.ToArray().Select(static name => name.ToString()));
    void IEnbServerChat.ChannelChanged(int what, EnbHeapString* channel, EnbHeapString* who, bool flag) => Heard.Add($"changed {what} {channel->ToString()}|{who->ToString()}|{flag}");
    void IEnbServerChat.ChannelRefused(int why) => Heard.Add("refused " + why);
    void IEnbServerFriends.ShowList(EnbHeapVector<EnbHeapString>* names, EnbHeapVector<EnbHeapString>* texts) => Heard.Add($"friends {All(names)}|{All(texts)}");
    void IEnbServerFriends.Add(EnbHeapString* name, EnbHeapString* text) => Heard.Add($"friends+ {name->ToString()}|{text->ToString()}");
    void IEnbServerFriends.Remove(EnbHeapString* name) => Heard.Add("friends- " + name->ToString());
    void IEnbServerIgnored.ShowList(EnbHeapVector<EnbHeapString>* names) => Heard.Add("ignored " + All(names));
    void IEnbServerIgnored.Add(EnbHeapString* name) => Heard.Add("ignored+ " + name->ToString());
    void IEnbServerIgnored.Remove(EnbHeapString* name) => Heard.Add("ignored- " + name->ToString());
    void IEnbServerChannels.ShowList(int page, EnbHeapVector<EnbHeapString>* names) => Heard.Add($"channels {page} {All(names)}");
    void IEnbServerChannels.Add(int page, EnbHeapString* name) => Heard.Add($"channels+ {page} {name->ToString()}");
    void IEnbServerChannels.Remove(int page, EnbHeapString* name) => Heard.Add($"channels- {page} {name->ToString()}");
    void IEnbServerMembers.ShowList(EnbHeapVector<EnbHeapString>* names) => Heard.Add("members " + All(names));
    void IEnbServerMembers.Add(EnbHeapString* name) => Heard.Add("members+ " + name->ToString());
    void IEnbServerMembers.Remove(EnbHeapString* name) => Heard.Add("members- " + name->ToString());
    void IEnbServerGuild.AskForList() => Heard.Add("guild");
    void IEnbServerGuild.ShowMembers(EnbHeapVector<EnbHeapString>* lines) => Heard.Add("members " + string.Join("|", lines->Entries.ToArray()));
    void IEnbServerGuild.ShowTexts(EnbHeapVector<EnbHeapString>* lines) => Heard.Add("texts " + string.Join("|", lines->Entries.ToArray()));
    void IEnbServerGuild.SetPermissions(uint a, uint b, uint c, uint d) => Heard.Add($"permissions {a} {b} {c} {d}");
    void IEnbServerGuild.SetRankNames(EnbHeapVector<EnbGuildRankName>* ranks) => Heard.Add("ranks " + ranks->Count);
    public void SetQuestionAbout(ReadOnlySpan<byte> text) => Heard.Add("about " + System.Text.Encoding.ASCII.GetString(text));
    public void ShowGameMasterTexts(bool inventory, uint id, EnbHeapVector<EnbHeapString>* texts) => Heard.Add($"master {inventory} {id} {All(texts)}");
    public IEnbServerCockpit? ServerCockpit1D0 { get; set; }
    public EnbGadgetListManager? Gadgets1278 { get; set; }
    public uint ManufacturingLabObjectId { get; set; }
    public int BonusPoints14F4 { get; set; }
    public IEnbServerStation? ServerStation135C { get; set; }
    public IEnbServerTalk? ServerTalk1298 { get; set; }
    public EnbVerbManager? Verbs1294 { get; set; }
    public IEnbServerFound? Found;
    IEnbServerFound? IEnbServerChat.FoundF8 => Found;

    public void SetMode(int mode) => Heard.Add("mode " + mode);
    public void OpenStation(bool ask, int station) => Heard.Add($"in {ask} {station}");
    public void CloseStation(bool ask, int station, int mode) => Heard.Add($"out {ask} {station} {mode}");
    public void ShowMainWindows() => Heard.Add("windows");
    public void StartCamera(int cameraEvent, EnbCameraTarget at, uint id) => Heard.Add($"camera {cameraEvent} {at} {id}");
    public void FadeMusicOut() => Heard.Add("music out");
    public void LogOff() => Heard.Add("log off");
    public void HandOff(EnbSectorJoinData* join, ReadOnlySpan<byte> fromSector, ReadOnlySpan<byte> fromSystem, ReadOnlySpan<byte> toSector, ReadOnlySpan<byte> toSystem)
        => Heard.Add($"handoff {join->Sector} {string.Join("|", ((byte[][])[fromSector.ToArray(), fromSystem.ToArray(), toSector.ToArray(), toSystem.ToArray()]).Select(static name => System.Text.Encoding.ASCII.GetString(name)))}");
    public void EnterSector(int environment, int sector) => Heard.Add($"enter {environment} {sector}");
    /// <summary>What the windows of the chat and the group heard, and the actions.</summary>
    public readonly List<string> Heard = [];
    public bool HasChat = true, HasGroup = true, Leads;
    public IEnbServerChat? ServerChat127C => HasChat ? this : null;
    public IEnbServerGroup? ServerGroup1D8 => HasGroup ? this : null;
    public bool LooksForGroup13C0 { get; set; }
    /// <summary>The sclient makes an avatar ready when it is asked for (0077E610); of that only the NLP is made here.</summary>
    public bool MakesReady = true;
    public EnbClientAvatarObject? FindAvatar(uint id)
    {
        var avatar = Avatars.Find(id)?.Avatar;
        if (avatar != null && MakesReady) avatar.Nlp ??= new EnbPlayerNlp { Personality = Breathes() };
        return avatar;
    }
    // A personality with the one gesture each speech ends with.
    internal static EnbNlpPersonality Breathes()
    {
        var personality = new EnbNlpPersonality { BanimCount = 1, Banims = [new EnbNlpNamedValue { Name = "breathe1\0"u8.ToArray(), Value = 7 }] };
        personality.Words[0x200 + 'b' * 2 + 1] = 1;
        return personality;
    }
    public bool IsGroupLeader() => Leads;
    public void OfferAction(byte* text, uint id, int type) => Heard.Add($"offer {Said(text)} {id} {type}");
    public void EndAction(int type, uint id) => Heard.Add($"end {type} {id}");
    void IEnbServerChat.SetSpeaker(uint id) => Heard.Add("speaker " + id);
    void IEnbServerChat.HeardFrom(byte* name) => Heard.Add("from " + Said(name));
    void IEnbServerGroup.StopLooking() => Heard.Add("stop");
    void IEnbServerGroup.StartLooking() => Heard.Add("start");
    void IEnbServerGroup.OfferPlayer(int avatarId) => Heard.Add("player " + avatarId);
    void IEnbServerGroup.ShowSign(byte* text, byte* name, int kind) => Heard.Add($"sign {Said(text)}|{Said(name)}|{kind}");
    /// <summary>The lines of the chat, the lines over the screen, and what was asked.</summary>
    public readonly List<(int Kind, string Text, bool Plain)> Chat = [];
    public readonly List<string> Lines = [];
    public readonly List<(string Name, bool AtMouse, string Text, int Width, bool Closes, bool First)> Asked = [];
    public bool HasLines = true, HasView = true;
    private static string Said(byte* text) => System.Runtime.InteropServices.Marshal.PtrToStringAnsi((nint)text)!;
    public void AddChatMessage(int kind, byte* text, bool plain) => Chat.Add((kind, Said(text), plain));
    public IEnbServerLines? ServerLines1280 => HasLines ? this : null;
    public IEnbServerQuestion? ServerQuestion34 => HasView ? this : null;
    void IEnbServerLines.Show(byte* text, int milliseconds, byte* kind, int priority) => Lines.Add($"{Said(text)}|{milliseconds}|{Said(kind)}|{priority}");
    void IEnbServerLines.ShowSuperLine(byte* text) => Lines.Add("super " + Said(text));
    void IEnbServerLines.Clear() => Lines.Add("clear");
    void IEnbServerQuestion.Ask(ReadOnlySpan<byte> name, bool atMouse, ReadOnlySpan<byte> text, int width, bool closes, bool first)
        => Asked.Add((System.Text.Encoding.ASCII.GetString(name), atMouse, System.Text.Encoding.ASCII.GetString(text), width, closes, first));

    public static readonly List<(int Opcode, byte[] Body)> Sent = [];
    public readonly List<string> Calls = [];
    public readonly Cockpit TheCockpit = new();
    public bool ShowsCockpit;

    private static readonly EnbPacketCacheConnectionVt* s_vt = MakeTable();

    private static EnbPacketCacheConnectionVt* MakeTable()
    {
        var table = (EnbPacketCacheConnectionVt*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnectionVt));
        table->Base.SendPacket = &Send;
        return table;
    }

    /// <summary>With it only the number of packets is counted, so that the test's own lists are not measured.</summary>
    public static bool CountOnly;
    public static int Counted;

    public EnbPacketTestClient()
    {
        Sent.Clear();
        CountOnly = false;
        Connection1124 = (EnbPacketCacheConnection*)NativeMemory.AllocZeroed((nuint)sizeof(EnbPacketCacheConnection));
        Connection1124->Base.Base.Vt = &s_vt->Base;
    }

    private static bool Send(EnbConnection* self, EnbPacket* packet)
    {
        var envelope = packet->Vt->MakeEnvelope(packet);
        if (CountOnly) Counted++;
        else
        {
            Assert.Equal(envelope->Buffer.Length + 4, envelope->Size);
            Sent.Add((envelope->Opcode, new ReadOnlySpan<byte>(envelope->Buffer.Data, envelope->Buffer.Length).ToArray()));
        }
        EnbPacketEnvelope.Delete(envelope);
        return true;
    }

    public void Dispose()
    {
        Destroy();
        NativeMemory.Free(Connection1124);
        Connection1124 = null;
    }

    public sealed class Cockpit : IEnbCockpitView, IEnbCockpitObject174
    {
        public IEnbCockpitObject174? Object174 => this;
        public bool Byte18C { get; set; }
        public void SetPresented(bool presented) { }
        public IEnbClientViewBase? Base;
        public IEnbClientViewBase? GetClientViewBase() => Base;
        public object? GetBoundSceneObject() => null;
        public void UpdateView() { }
        public int Render(bool flag) => 0;
    }

    public override IEnbMainViewSClient? GetSClient() => this;
    public uint TradePartner1134 { get; set; }
    public int StartId1138 { set => Calls.Add("start " + value); }
    public EnbClientAvatarMap Avatars { get; } = new();
    public EnbClientBridge? Bridge128C => null;
    public EnbEnvironmentMap? EnvironmentMap1338 { get; set; }
    public EnbDecalDefinitionManager? DecalDefinitions1334 { get; set; }
    public EnbGalaxyMapClient* Galaxy12A0 { get; set; }
    public void PrepareMainViewForStart() => Calls.Add("prepare");
    public void ResetLoadedMap() => Calls.Add("map, sent " + Sent.Count);
    public void RenderStalledView() { }
    public EnbRenderStateListStore? Definitions { get; set; }
    public bool OverbrightOnCreate => false;
    public byte LandFlag => 1;
    public EnbMainView? MainView1354 { get; set; }
    public IEnbDamageFeedback? DamageFeedback { get; set; }
    public EnbNextLabels? OwnLabels { get; set; }
    public uint Id112C => PlayerObjectId;
    /// <summary>What the ship of the player shows cannot be made (006FCB70 asks for the view of its cockpit).</summary>
    public bool ViewFails;
    public IEnbPresentedView? ActiveView1350 => ViewFails ? throw new InvalidOperationException() : ShowsCockpit ? TheCockpit : null;
    public IEnbCockpitView? CockpitView135C => TheCockpit;
    public IEnbMainViewBoundTarget? Target128C => null;
    public int DebugPage14EC => 0;
    public IEnbMainViewDebugOverlay DebugOverlay => null!;
    public readonly List<EnbEffectBase> Effects = [];
    public void AddEffect(EnbEffectBase effect) => Effects.Add(effect);
    public int OverInterface;
    public void AddEffectOverInterface(EnbEffectBase effect)
    {
        OverInterface++;
        Effects.Add(effect);
    }

    public override EnbEffectBase? FindLiveEffectById(uint id) => Effects.Find(effect => effect.Id == id);
    public int Mode => 0;
    public bool CameraRunsEngine => false;
    public bool CameraFollows => false;
    public EnbProjectedDecalManager? DecalManager => null;
    public uint TakeOwnEffectId() => (uint)--NextOwnId;
    public void AddChatMessage(int kind, ReadOnlySpan<byte> text, bool plain) => Calls.Add($"say {kind:x} {System.Text.Encoding.Latin1.GetString(text)}");
    public void QueueCameraEvent(int cameraEvent) => Calls.Add("camera " + cameraEvent);
}

/// <summary>What the packets of an object's life do.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbObjectPacketProcessTests : IDisposable
{
    private readonly IDisposable _jets;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbReadFiles _read = new();
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly List<int> _lines = [];
    private readonly List<Shown> _made = [];
    private readonly EnbPacketTestClient _client;

    /// <summary>A render object that keeps its detail bias.</summary>
    private sealed class Shown : EnbRenderObjClass
    {
        public float Bias;
        public override void SetLodBias(float bias) => Bias = bias;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 0x17;
    }

    private sealed class Proto(string name, Func<EnbRenderObjClass> make) : EnbPrototypeClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0x19;
        public override EnbRenderObjClass Create() => make();
        public override void Destroy() { }
    }

    public EnbObjectPacketProcessTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        _jets = EnbTestJets.Make();
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        EnbReadFiles.Mounts = EnbRetailIniDocument.Parse("");
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        // A base asset without a section is "missing"; one with an empty section has no render object.
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-13]\nNothing=1\n" + EnbTestJets.Sections);
        var assets = new EnbW3DAssetManager { FileFactory = EnbClientGameObject.Files };
        assets.AddPrototype(new Proto("missing", () => { var shown = new Shown(); _made.Add(shown); return shown; }));
        EnbW3DAssetManager.Instance = assets;
        _client = new EnbPacketTestClient { FrameTime = 1000 };
    }

    public void Dispose()
    {
        _client.Dispose();
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
        _jets.Dispose();
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
        EnbW3DAssetManager.Instance = _savedAssets;
    }

    private bool Run(short opcode, EnbPacketTestFrame body)
    {
        var packet = body.Make(opcode);
        try { return packet->Vt->ProcessPacket(packet, _client); }
        finally { EnbPacket.Delete(packet); }
    }

    private EnbClientGameObject Create(int id, byte type, short baseAsset = 1558)
    {
        Assert.True(Run(0x04, new EnbPacketTestFrame().Int(id).Float(2.5f).Short(baseAsset).Byte(type).Float(0, 0, 0)));
        return _client.FindClientObjectByObjectId((uint)id)!;
    }

    [Theory]
    [InlineData((byte)0, 0f, typeof(EnbClientGameObject))]
    [InlineData((byte)2, 0.1f, typeof(EnbClientGameObject))]        // a decoration is shown with less detail
    [InlineData((byte)0x18, 0f, typeof(EnbClientGameObjectType18))]
    [InlineData((byte)0x1C, 0f, typeof(EnbClientGameObjectType1C))]
    public void ACreateMakesTheObjectAndShowsItsBaseAsset(byte type, float bias, Type made)
    {
        var obj = Create(0x40001234, type);
        Assert.Equal((made, 0x40001234u, type), (obj.GetType(), obj.ObjectId, obj.ObjectType));
        var shown = Assert.Single(_made);
        Assert.Same(shown, obj.RenderObject);
        Assert.Equal((1558, 2.5f, bias, 2), (obj.BaseId, obj.Scale, shown.Bias, shown.RefCount));       // the object and its Lego controller
        Assert.Equal(1, obj.Mounts.Count);          // the one every object has (007251C0)
        Assert.Same(_client, obj.Client);
        Assert.DoesNotContain(0xE1, _lines);
    }

    [Fact]
    public void ALightHasNoBaseAsset()
    {
        var obj = Create(9, 8, 13);
        Assert.Equal(0, Assert.IsType<EnbLightClass>(obj.RenderObject).Type);       // a point light
        Assert.Equal((13, 2), (obj.BaseId, obj.RenderObject!.RefCount));
        Assert.Empty(_made);
    }

    [Fact]
    public void AnInfluenceTakesTheRenderObjectAndTheObjectShowsNothing()
    {
        // Every base asset is a mesh here: the influence paints one of its own (0x137).
        var made = new List<EnbHLodClass>();
        var assets = new EnbW3DAssetManager { FileFactory = EnbClientGameObject.Files };
        assets.AddPrototype(new Proto("missing", () =>
        {
            var model = new EnbMeshModelClass { Name = ".nebula_root", VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2], Positions = [new(-1, -1, 0), new(1, 0, 0), new(0, 1, 1)] };
            model.CurrentMaterial.UVSetIndex[0] = -1;
            model.MaterialInfo.VertexMaterials.Add(new EnbVertexMaterialClass());
            var mesh = new EnbMeshClass { Model = model };
            var holder = new EnbHLodClass("NEB", [mesh], 1);
            mesh.ReleaseRef();
            made.Add(holder);
            return holder;
        }));
        EnbW3DAssetManager.Instance = assets;
        var first = Create(20, 0x0A);
        var second = Create(21, 0x0A);
        Assert.IsType<EnbNullRenderObjClass>(first.RenderObject);
        Assert.Equal((-1, 1f, 2), (first.BaseId, first.Scale, first.RenderObject!.RefCount));
        Assert.Equal((-2, 2), (_client.NextOwnId, _client.InfluenceObjects.CountC8C));
        var nodes = _client.InfluenceObjects.List.Select(static node => node.Owner).ToArray();
        Assert.Equal([-1, -2], nodes.Select(static owner => owner.Word24).OrderDescending());
        Assert.Same(first, nodes.Single(static owner => owner.Word24 == -1).Tracked);
        Assert.Same(second, nodes.Single(static owner => owner.Word24 == -2).Tracked);
        foreach (var owner in nodes)
        {
            _client.InfluenceObjects.Remove(owner.Node);
            owner.Destroy();
        }
        Assert.Equal(4, made.Count);
        Assert.All(made, static shown => Assert.Equal(0, shown.RefCount));
    }

    // A hundred Creates that all end in a fault: no object, no block and no handle of them is left.
    private void AssertNothingIsLeft(byte type)
    {
        void One() => Assert.ThrowsAny<Exception>(() => Run(0x04, new EnbPacketTestFrame().Int(5).Float(1f).Short(1558).Byte(type).Float(0, 0, 0)));
        One();
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        int handles = EnbManagedHandles.Live;
        for (int i = 0; i < 100; i++) One();
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        Assert.Equal(handles, EnbManagedHandles.Live);
        Assert.Equal(0, _client.GameObjects.Count);
        Assert.Null(_client.FindClientObjectByObjectId(5));
        Assert.All(_made, static shown => Assert.Equal(0, shown.RefCount));
    }

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)1)]
    [InlineData((byte)0x0A)]
    [InlineData((byte)0x18)]
    [InlineData((byte)0x1C)]
    public void ACreateWhoseAssetIsNotThereLeavesNothing(byte type)
    {
        EnbW3DAssetManager.Instance = null;
        AssertNothingIsLeft(type);
    }

    [Theory]
    [InlineData((byte)0)]
    [InlineData((byte)8)]           // a light
    [InlineData((byte)0x18)]
    [InlineData((byte)0x1C)]
    public void ACreateThatFailsWithItsRenderObjectLeavesNothing(byte type)
    {
        (_client.PlayerObjectId, _client.ViewFails) = (5, true);
        AssertNothingIsLeft(type);
    }

    [Fact]
    public void ACreateWithoutARenderObjectLeavesNothing()
    {
        Create(5, 0, 13);
        uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        for (int i = 0; i < 100; i++) Assert.Null(Create(5, 0, 13));
        Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        Assert.Equal(0, _client.GameObjects.Count);
        Assert.Contains(0xE1, _lines);
    }

    [Fact]
    public void AnInfluenceThatFailsTakesItsObjectOutOfTheClient()
    {
        // The object is in the client by then, and the influence has its rooms: its own asset (0x137) fails.
        var made = new List<EnbRenderObjClass>();
        bool second = false;
        var assets = new EnbW3DAssetManager { FileFactory = EnbClientGameObject.Files };
        assets.AddPrototype(new Proto("missing", () =>
        {
            second = !second;
            if (!second) throw new InvalidOperationException();
            var model = new EnbMeshModelClass { Name = ".nebula_root", VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2], Positions = [new(-1, -1, 0), new(1, 0, 0), new(0, 1, 1)] };
            model.CurrentMaterial.UVSetIndex[0] = -1;
            model.MaterialInfo.VertexMaterials.Add(new EnbVertexMaterialClass());
            var mesh = new EnbMeshClass { Model = model };
            var holder = new EnbHLodClass("NEB", [mesh], 1);
            mesh.ReleaseRef();
            made.Add(mesh);
            made.Add(holder);
            return holder;
        }));
        EnbW3DAssetManager.Instance = assets;
        AssertNothingIsLeft(0x0A);
        Assert.Equal(202, made.Count);
        Assert.All(made, static shown => Assert.Equal(0, shown.RefCount));
        Assert.Equal(0, _client.InfluenceObjects.CountC8C);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]              // the room gets a copy of a model of the whole tree too
    public void AnInfluenceWithARoomWithoutABoundaryLeavesNoRoom(bool more)
    {
        // The rooms are made and hold a copy of the mesh each when the first is asked for its boundary.
        var models = new List<EnbMeshModelClass>();
        var assets = new EnbW3DAssetManager { FileFactory = EnbClientGameObject.Files };
        assets.AddPrototype(new Proto("missing", () =>
        {
            var model = new EnbMeshModelClass { Name = "no room's", VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2], Positions = [new(-1, -1, 0), new(1, 0, 0), new(0, 1, 1)] };
            model.CurrentMaterial.UVSetIndex[0] = -1;
            var mesh = new EnbMeshClass { Model = model };
            var holder = new EnbHLodClass("NEB", [mesh], 1);
            if (more) holder.AdditionalModels.SubObjects.Add(new EnbHLodSubObject { RenderObj = mesh.Clone(), Pivot = 0 });
            mesh.ReleaseRef();
            models.Add(model);
            return holder;
        }));
        EnbW3DAssetManager.Instance = assets;
        AssertNothingIsLeft(0x0A);
        Assert.Equal(101, models.Count);
        Assert.All(models, static model => Assert.Equal(0, model.RefCount));
    }

    /// <summary>A light with a ship's model would fault in every frame when its data are written into it.</summary>
    [Fact]
    public void ALightKeepsItsLightWhenAPacketGivesItAModel()
    {
        var light = Create(6, 8);
        var shown = light.RenderObject;
        Assert.IsType<EnbLightClass>(shown);
        int made = _made.Count, lines = _lines.Count;
        Run(0x26, new EnbPacketTestFrame().Int(6, 70000).Float(3, 0, 0, 0));
        Assert.Same(shown, light.RenderObject);
        Assert.Equal((made, lines + 1), (_made.Count, _lines.Count));
    }

    [Fact]
    public void AnotherBaseAssetThatFailsIsHeldByItsObjectAlone()
    {
        var obj = Create(5, 0);
        (_client.PlayerObjectId, _client.ViewFails) = (5, true);
        Assert.Throws<InvalidOperationException>(() => Run(0x26, new EnbPacketTestFrame().Int(5, 70000).Float(3, 0, 0, 0)));
        Assert.Same(_made[1], obj.RenderObject);
        Assert.Equal((0, 2), (_made[0].RefCount, _made[1].RefCount));
        _client.ViewFails = false;
        Assert.True(Run(0x07, new EnbPacketTestFrame().Int(5)));
        Assert.Equal(0, _made[1].RefCount);
    }

    [Theory]
    [InlineData((short)1558, null)]                     // no section
    [InlineData((short)14, null)]                       // its file is not there
    [InlineData((short)14, "this is no W3D file, not at all")]
    [InlineData((short)15, null)]                       // a list of states (RSLID) of no client that has them
    public void AnAssetThatIsNotThereOrDoesNotLoadIsShownAsMissingAndTheObjectStays(short asset, string? file)
    {
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-14]\nFILE=none.w3d\nNAME=none\n[BASE-15]\nRSLID=7\n" + EnbTestJets.Sections);
        var assets = new EnbGameAssetManager { Dx8 = EnbMainViewOptionsApplyTests.Dx8(), AutoLoad = true, FileFactory = file == null ? EnbClientGameObject.Files : new EnbIniTestDocs.TextFiles(file) };
        assets.AddPrototype(new Proto("missing", () => { var shown = new Shown(); _made.Add(shown); return shown; }));
        EnbW3DAssetManager.Instance = assets;
        var obj = Create(5, 0, asset);
        Assert.Same(Assert.Single(_made), obj.RenderObject);
        Assert.Equal((asset, 5u, 1), (obj.BaseId, obj.ObjectId, _client.GameObjects.Count));
        Assert.DoesNotContain(0xE1, _lines);
        Assert.True(Run(0x07, new EnbPacketTestFrame().Int(5)));
        Assert.Equal((0, 0), (_client.GameObjects.Count, _made[0].RefCount));
    }

    [Fact]
    public void AStartIsAnsweredWithTheTimeAndTheId()
    {
        Assert.True(Run(0x05, new EnbPacketTestFrame().Int(0x12345678)));
        Assert.Equal(["start 305419896", "prepare", "map, sent 0"], _client.Calls);
        Assert.Equal([(0x44, 4), (0x06, 4)], EnbPacketTestClient.Sent.Select(static sent => (sent.Opcode, sent.Body.Length)));
        Assert.Equal(0x12345678, BitConverter.ToInt32(EnbPacketTestClient.Sent[1].Body));
        uint time = BitConverter.ToUInt32(EnbPacketTestClient.Sent[0].Body);
        Assert.True(time <= EnbTimerOrigin.GetMilliseconds());
    }

    [Fact]
    public void ARemovedObjectGoesWithWhatIsMountedOnIt()
    {
        var mount = Create(5, 0);
        Create(6, 0);
        Assert.True(mount.Mount(_client.FindClientObjectByObjectId(6), 0, 0));
        Assert.True(Run(0x07, new EnbPacketTestFrame().Int(99)));       // nobody has it
        Assert.True(Run(0x07, new EnbPacketTestFrame().Int(5)));
        Assert.Null(_client.FindClientObjectByObjectId(5));
        Assert.Null(_client.FindClientObjectByObjectId(6));
        Assert.Equal((uint.MaxValue, 0), (mount.ObjectId, _client.GameObjects.Count));
        Assert.All(_made, static shown => Assert.Equal(0, shown.RefCount));
    }

    private EnbClientAvatarObject Avatar(uint key)
    {
        var avatar = new EnbClientAvatarObject(EnbClientAvatarData.CreateDefault(0, 0, 0), 0, 1, null);
        _client.Avatars.Set(key, avatar);
        return avatar;
    }

    [Fact]
    public void TheAvatarOfARemovedObjectGoesButNotInTheCockpit()
    {
        var avatar = Avatar(5);
        var other = Avatar(6);
        _client.ShowsCockpit = true;
        Run(0x07, new EnbPacketTestFrame().Int(5));
        Assert.Same(avatar, _client.Avatars.Find(5)!.Avatar);
        _client.ShowsCockpit = false;
        Run(0x07, new EnbPacketTestFrame().Int(5));
        Assert.Null(_client.Avatars.Find(5));
        Assert.Equal((0, 1, 1), (avatar.RefCount, other.RefCount, _client.Avatars.Count));
        Run(0x07, new EnbPacketTestFrame().Int(5));
        Assert.Equal(1, _client.Avatars.Count);
        _client.Avatars.ReleaseAll();
    }

    [Fact]
    public void AnAvatarGoesOutOfTheMiddleAndTheHeadOfItsChain()
    {
        // All in one bucket, whether there are 53, 97 or 193 of them: out of the middle, from the end, then the head.
        for (uint i = 0; i < 6; i++) Avatar(i * 992213);
        uint[] order = [2, 0, 5, 3, 1, 4];
        for (int i = 0; i < order.Length; i++)
        {
            _client.Avatars.Remove(order[i] * 992213);
            Assert.Equal(5 - i, _client.Avatars.Count);
            for (int k = 0; k < order.Length; k++) Assert.Equal(k > i, _client.Avatars.Find(order[k] * 992213) != null);
        }
        for (uint key = 0; key < 200; key++) Avatar(key * 53);
        for (uint key = 0; key < 200; key += 2) _client.Avatars.Remove(key * 53);
        Assert.Equal(100, _client.Avatars.Count);
        for (uint key = 0; key < 200; key++) Assert.Equal(key % 2 == 1, _client.Avatars.Find(key * 53) != null);
        for (uint key = 199; key < 200; key -= 2) _client.Avatars.Remove(key * 53);
        Assert.Equal(0, _client.Avatars.Count);
        Assert.Null(_client.Avatars.Begin());
    }

    [Theory]
    [InlineData((byte)1, true, true)]
    [InlineData((byte)1, false, false)]
    [InlineData((byte)0, true, false)]
    public void AnotherBaseAssetTakesTheOldOnesPlace(byte type, bool cockpit, bool told)
    {
        var obj = Create(5, type);
        _client.ShowsCockpit = cockpit;
        Assert.True(Run(0x26, new EnbPacketTestFrame().Int(6, 70000).Float(3, 0, 0, 0)));       // nobody has it
        Assert.Single(_made);
        Assert.True(Run(0x26, new EnbPacketTestFrame().Int(5, 70000).Float(3, 0, 0, 0)));
        Assert.Equal((70000, 3f), (obj.BaseId, obj.Scale));
        Assert.Same(_made[1], obj.RenderObject);
        Assert.Equal((0, 2), (_made[0].RefCount, _made[1].RefCount));
        Assert.Equal(told, _client.TheCockpit.Byte18C);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void TheClientAvatarIsThePlayersObjectAndTheServerHearsOfIt(bool flag, int sent)
    {
        Create(5, 1);
        _client.Flag11 = flag;
        Assert.True(Run(0x37, new EnbPacketTestFrame().Int(5)));
        Assert.Equal((5u, 1e9f), (_client.PlayerObjectId, _made[0].Bias));
        var (opcode, body) = Assert.Single(EnbPacketTestClient.Sent);
        Assert.Equal((0x1A, 12), (opcode, body.Length));
        Assert.Equal([5, 0x21, sent], MemoryMarshal.Cast<byte, int>(body).ToArray());
        Assert.Equal(5u, _client.SetPlayerObjectId(7));
    }

    [Fact]
    public void TheClientShipIsTheTarget()
    {
        Assert.True(Run(0x47, new EnbPacketTestFrame().Int(77)));
        Assert.Equal((77u, 0u), (_client.ShipObjectId, _client.PlayerObjectId));
        Assert.Empty(EnbPacketTestClient.Sent);
    }

    [Theory]
    [InlineData(5, 6, 0, true)]
    [InlineData(5, 6, 3, false)]            // it has no such place
    [InlineData(5, 7, 0, false)]
    [InlineData(7, 6, 0, false)]
    public void AnAttachmentMountsTheSecondOnTheFirst(int parent, int child, int slot, bool mounted)
    {
        var mount = Create(5, 0);
        var carried = Create(6, 0);
        Assert.True(Run(0x4A, new EnbPacketTestFrame().Net(parent, child, slot)));
        Assert.Equal(mounted, ReferenceEquals(carried, mount.Mounts[0].Mounted));
        Assert.Equal(mounted, ReferenceEquals(mount, carried.SpatialRoot));
    }

    [Fact]
    public void TheNumberOfAnAttachmentIsThePlaceOnTheFirstObject()
    {
        EnbReadFiles.Mounts = EnbRetailIniDocument.Parse("[BASE-1559]\nMount0=0\nMount1=0\n");
        var mount = Create(5, 0, 1559);
        var carried = Create(6, 0);
        Assert.Equal((2, 1), (mount.Mounts.Count, carried.Mounts.Count));
        Run(0x4A, new EnbPacketTestFrame().Net(5, 6, 1));
        Assert.Null(mount.Mounts[0].Mounted);
        Assert.Same(carried, mount.Mounts[1].Mounted);
        Assert.Same(mount, carried.Mounts[0].MountedOn);
    }

    [Fact]
    public void ARingOfObjectsThatCarryEachOtherIsRefused()
    {
        var first = Create(5, 0);
        var second = Create(6, 0);
        Run(0x4A, new EnbPacketTestFrame().Net(5, 6, 0));
        _lines.Clear();
        Assert.True(Run(0x4A, new EnbPacketTestFrame().Net(6, 5, 0)));
        Assert.True(Run(0x4A, new EnbPacketTestFrame().Net(5, 5, 0)));
        Assert.Equal(2, _lines.Count);
        // To another carrier it moves, and back.
        var third = Create(7, 0);
        Assert.True(Run(0x4A, new EnbPacketTestFrame().Net(7, 6, 0)));
        Assert.Equal((null, second, third), (first.Mounts[0].Mounted, third.Mounts[0].Mounted, second.Mounts[0].MountedOn));
        Assert.True(Run(0x4A, new EnbPacketTestFrame().Net(5, 6, 0)));
        Assert.Equal(2, _lines.Count);
        Run(0x07, new EnbPacketTestFrame().Int(7));
        Assert.Equal(2, _client.GameObjects.Count);
        Assert.Same(second, first.Mounts[0].Mounted);
        Assert.Null(second.Mounts[0].Mounted);
        Run(0x07, new EnbPacketTestFrame().Int(5));
        Assert.Equal(0, _client.GameObjects.Count);
    }

    // A block of 0x38: the count, then per spline its CRC, its type and its data.
    private static EnbPacketTestFrame Splines(short count, Action<EnbPacketTestFrame> splines)
    {
        var block = new EnbPacketTestFrame().Short(count);
        splines(block);
        return new EnbPacketTestFrame().Int(block.Length).Append(block);
    }

    [Fact]
    public void ASplinePacketMakesAndChangesSplines()
    {
        Assert.True(Run(0x38, Splines(4, static block => block
            .Int(0x11).Byte(1).Int(1, 2, 3)
            .Int(0)                                             // skipped, nothing behind it
            .Int(0x22).Byte(3, 1).Int(2).Float(5, 0, 6, 1)
            .Int(0x33).Byte(2).Float(0.5f).Int(8, 9))));
        var splines = _client.Splines;
        Assert.Equal(3, splines->Count);
        Assert.Equal((1u, 2u, 3u), (splines->FindSpline(0x11)->RedCrc, splines->FindSpline(0x11)->GreenCrc, splines->FindSpline(0x11)->BlueCrc));
        Assert.Equal((EnbSplineType.Blend, 8u, 9u), (splines->FindSpline(0x33)->Type, splines->FindSpline(0x33)->BlendCrcA, splines->FindSpline(0x33)->BlendCrcB));
        var line = splines->FindSpline(0x22);
        Assert.Equal(EnbSplineType.Linear, line->Type);
        Run(0x38, Splines(1, static block => block.Int(0x11).Byte(1).Int(4, 5, 6)));
        Assert.Equal((3, 4u), (splines->Count, splines->FindSpline(0x11)->RedCrc));
        Assert.Empty(_lines);
    }

    [Fact]
    public void ADamagedSplineBlockEndsWithItsBytes()
    {
        Run(0x38, Splines(-1, static block => block.Int(0x11).Byte(1).Int(1).Byte(7)));             // 65535 splines, one with one of three numbers
        Assert.Equal((1, 1u, 0u, 0u), (_client.Splines->Count, _client.Splines->FindSpline(0x11)->RedCrc, _client.Splines->FindSpline(0x11)->GreenCrc,
            _client.Splines->FindSpline(0x11)->BlueCrc));
        Run(0x38, Splines(1, static block => block.Int(0x22).Byte(3, 0).Int(-1).Float(5, 0)));      // 2^32 - 1 keys, one there
        Assert.Equal(2, _client.Splines->Count);
        float value;
        var curve = _client.Splines->FindSpline(0x22)->Curve;
        curve->Vt->Evaluate(curve, 0f, &value);
        Assert.Equal(5f, value);
        Run(0x38, Splines(1, static block => block.Int(0x44).Byte(3, 0).Int(2).Float(5, 1, 9)));     // half of the second key
        curve = _client.Splines->FindSpline(0x44)->Curve;
        curve->Vt->Evaluate(curve, 0f, &value);
        Assert.Equal(5f, value);
        Run(0x38, Splines(1, static block => block.Int(0x33)));                                     // nothing behind the CRC
        Assert.Equal(EnbSplineType.None, _client.Splines->FindSpline(0x33)->Type);
        int count = _client.Splines->Count;
        Assert.True(Run(0x38, new EnbPacketTestFrame().Int(100).Short(5)));                         // a refused block
        Assert.True(Run(0x38, new EnbPacketTestFrame().Int(1).Byte(5)));                            // not even a count
        Assert.Equal(count, _client.Splines->Count);
    }

    [Fact]
    public void NothingIsLeftAndNothingIsMadeOnTheGcHeap()
    {
        Create(5, 1);
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        var start = new EnbPacketTestFrame().Int(5).Make(0x37);
        var ship = new EnbPacketTestFrame().Int(5).Make(0x47);
        EnbPacketTestClient.CountOnly = true;
        EnbPacketTestClient.Counted = 0;
        long managed = 0;
        uint blocks = 0;
        for (int i = 0; i < 1010; i++)
        {
            if (i == 10)
            {
                blocks = heap->GetUsedBlocks();
                managed = GC.GetAllocatedBytesForCurrentThread();
            }
            start->Vt->ProcessPacket(start, _client);
            ship->Vt->ProcessPacket(ship, _client);
            _client.SendRequestTime();
        }
        Assert.Equal(managed, GC.GetAllocatedBytesForCurrentThread());
        Assert.Equal((blocks, 2020), (heap->GetUsedBlocks(), EnbPacketTestClient.Counted));
        EnbPacket.Delete(start);
        EnbPacket.Delete(ship);
    }
}
