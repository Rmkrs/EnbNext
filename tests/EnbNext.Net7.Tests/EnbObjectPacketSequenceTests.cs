using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The packets of an object's life and of its movement in every order: none may throw, and at the end nothing is left on the retail heap and
/// no render object has a reference.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbObjectPacketSequenceTests : IDisposable
{
    private const int NoObject = 13, Mounted = 1559;

    private readonly IDisposable _jets;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly EnbReadFiles _read = new();
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly List<int> _lines = [];
    private readonly List<Shown> _made = [];
    private EnbPacketTestClient _client = null!;

    private sealed class Shown : EnbRenderObjClass
    {
        public override void SetLodBias(float bias) { }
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

    public EnbObjectPacketSequenceTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        _jets = EnbTestJets.Make();
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        EnbReadFiles.Mounts = EnbRetailIniDocument.Parse("[BASE-1559]\nMount0=0\nMount1=0\nMount2=0\n");
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-13]\nNothing=1\n");
        var assets = new EnbW3DAssetManager { FileFactory = EnbClientGameObject.Files };
        assets.AddPrototype(new Proto("missing", () => { var shown = new Shown(); _made.Add(shown); return shown; }));
        EnbW3DAssetManager.Instance = assets;
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
        _jets.Dispose();
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
        EnbW3DAssetManager.Instance = _savedAssets;
    }

    private void Run(short opcode, EnbPacketTestFrame body)
    {
        var packet = body.Make(opcode);
        try { Assert.True(packet->Vt->ProcessPacket(packet, _client)); }
        finally { EnbPacket.Delete(packet); }
    }

    private void Create(int id, byte type = 0, short asset = Mounted) => Run(0x04, new EnbPacketTestFrame().Int(id).Float(1f).Short(asset).Byte(type).Float(0, 0, 0));
    private void Remove(int id) => Run(0x07, new EnbPacketTestFrame().Int(id));
    private void Attach(int parent, int child, int slot) => Run(0x4A, new EnbPacketTestFrame().Net(parent, child, slot));
    private void Asset(int id, int asset) => Run(0x26, new EnbPacketTestFrame().Int(id, asset).Float(1, 0, 0, 0));
    private void Player(int id) => Run(0x37, new EnbPacketTestFrame().Int(id));

    private void Move(int kind, int id, int other)
    {
        int time = (int)_client.FrameTime;
        var simple = new EnbPacketTestFrame().Int(id, time).Float(id, 2, 3).Float(0, 0, 0, 1).Float(1, 0, 0);
        switch (kind)
        {
            case 0: Run(0x08, simple); break;
            case 1: Run(0x3E, new EnbPacketTestFrame().Short(0x100).Int(id, time).Float(id, 2, 3).Float(0, 0, 0, 1).Int(1).Int(0)); break;
            case 2: Run(0x3F, new EnbPacketTestFrame().Int(id, time).Float(id, 2, 3).Int(other).Float(10, 0, 1, 0, 0, 0)); break;
            case 3: Run(0x40, new EnbPacketTestFrame().Int(id).Float(id, 2, 3).Float(0, 0, 0, 1)); break;
            case 4: Run(0x41, new EnbPacketTestFrame().Int(id, other).Float(1, 2, 3)); break;
            default: Run(0x46, simple.Float(5, 1).Int(other, 0)); break;
        }
    }

    private void Try(Action steps)
    {
        _client = new EnbPacketTestClient { FrameTime = 1000 };
        _made.Clear();
        _lines.Clear();
        steps();
        _client.Dispose();
        Assert.All(_made, static shown => Assert.Equal(0, shown.RefCount));
    }

    [Fact]
    public void AClientAvatarWithoutItsObjectIsReportedAndDoesNothing()
    {
        Try(() => { Player(5); Assert.Equal([0], _lines); });                                       // before the create
        Try(() =>
        {
            Create(5, 1);
            Player(5);
            Remove(5);
            _lines.Clear();
            EnbPacketTestClient.Sent.Clear();
            Player(6);
            Player(0);
            Assert.Equal([0, 0], _lines);
            Assert.Equal(5u, _client.PlayerObjectId);
            Assert.Empty(EnbPacketTestClient.Sent);
        });
    }

    [Fact]
    public void ABaseAssetWithoutARenderObjectIsReportedAndDoesNothing()
    {
        Try(() =>
        {
            byte[] types = [0, 2, 0x0A, 0x18, 0x1C];
            foreach (byte type in types) Create(5, type, NoObject);     // the first time makes what stays
            _lines.Clear();
            uint blocks = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            foreach (byte type in types) Create(5, type, NoObject);
            Assert.Equal(5, _lines.Count(static line => line == 0xE1));
            Assert.Equal((0, 0, 0), (_client.GameObjects.Count, _client.InfluenceObjects.CountC8C, _client.NextOwnId));
            Assert.Equal(blocks, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
            Create(5, 1);
            var obj = _client.FindClientObjectByObjectId(5)!;
            var shown = obj.RenderObject;
            _lines.Clear();
            Asset(5, NoObject);
            Assert.Equal([0], _lines);
            Assert.Equal((Mounted, 2), (obj.BaseId, shown!.RefCount));
            Assert.Same(shown, obj.RenderObject);
        });
    }

    /// <summary>Every link has two ends, both ends are objects of the client, an object has one carrier, and its root is the end of the way up.</summary>
    private void CheckMounts()
    {
        for (var node = _client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            var obj = node.NodeObject!;
            int carriers = 0;
            for (int i = 0; i < obj.Mounts.Count; i++)
            {
                if (obj.Mounts[i].Mounted is { } child)
                {
                    Assert.Same(child, _client.FindClientObjectByObjectId(child.ObjectId));
                    Assert.Same(obj, child.Carrier);
                    for (int k = 0; k < i; k++) Assert.NotSame(child, obj.Mounts[k].Mounted);
                }
                if (obj.Mounts[i].MountedOn is not { } carrier) continue;
                carriers++;
                Assert.Same(carrier, _client.FindClientObjectByObjectId(carrier.ObjectId));
                Assert.Contains(obj, Enumerable.Range(0, carrier.Mounts.Count).Select(k => carrier.Mounts[k].Mounted));
            }
            Assert.InRange(carriers, 0, 1);
            int up = 0;
            for (var at = obj.Carrier; at != null; at = at.Carrier) Assert.True(++up < 10);
        }
    }

    [Fact]
    public void TheNewestAttachmentHolds()
    {
        Try(() =>
        {
            for (int id = 1; id <= 4; id++) Create(id);
            EnbClientGameObject Obj(uint id) => _client.FindClientObjectByObjectId(id)!;
            Attach(1, 3, 0);
            Attach(2, 3, 1);
            Assert.Equal((null, Obj(3)), (Obj(1).Mounts[0].Mounted, Obj(2).Mounts[1].Mounted));
            CheckMounts();
            Attach(2, 4, 1);
            Assert.Null(Obj(3).Carrier);
            CheckMounts();
            Attach(2, 3, 0);
            Remove(1);
            Assert.Equal(3, _client.GameObjects.Count);
            Remove(2);
            Assert.Equal(0, _client.GameObjects.Count);
            Assert.Empty(_lines);
        });
    }

    [Fact]
    public void ObjectsThatCarryEachOtherGoInAnyOrder()
    {
        Try(() => { Create(5); Create(5); Remove(5); });
        Try(() => { Create(1); Create(2); Create(3); Attach(1, 3, 0); Attach(2, 3, 0); Remove(2); Remove(1); });
        Try(() => { Create(1); Create(2); Create(3); Attach(1, 3, 0); Attach(2, 3, 0); Remove(3); Create(4); Attach(1, 4, 1); Remove(1); });
        Try(() => { Create(1); Create(3); Attach(1, 3, 0); Attach(1, 3, 1); Remove(3); Remove(1); });
        Try(() => { Create(1); Create(3); Create(4); Attach(1, 3, 0); Attach(1, 4, 0); Remove(1); Remove(3); });
        Try(() => { Create(1); Create(3); Create(4); Attach(1, 3, 0); Attach(1, 4, 0); Remove(4); Remove(3); Remove(1); });
        Try(() => { Create(1); Create(3); Attach(1, 3, 0); Create(3); Remove(1); Remove(3); });
        Try(() => { Create(1); Create(2); Create(3); Attach(1, 3, 0); Attach(2, 3, 0); Remove(3); Create(3); Attach(1, 3, 0); Attach(2, 3, 1); Remove(2); Remove(1); });
    }

    [Fact]
    public void NoOrderOfPacketsThrowsOrLeavesAnything()
    {
        byte[] types = [0, 1, 2, 3, 0x1D, 8, 0x04, 0x23];
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint before = 0;
        for (int run = 0; run < 2000; run++)
        {
            // Each twice: the first time something can be made that stays, as a table.
            int seed = run / 2;
            var r = new Random(seed);
            var log = new StringBuilder();
            if (run % 2 == 1) before = heap->GetUsedBlocks();
            try
            {
                Try(() =>
                {
                    for (int k = r.Next(5, 80); k > 0; k--)
                    {
                        int a = r.Next(1, 7), b = r.Next(0, 7);
                        switch (r.Next(12))
                        {
                            case 0 or 1: byte type = types[r.Next(types.Length)]; log.Append($"C{a}:{type:X} "); Create(a, type, r.Next(12) == 0 ? (short)NoObject : (short)Mounted); break;
                            case 2: log.Append($"R{a} "); Remove(a); break;
                            case 3 or 4: int slot = r.Next(-1, 4); log.Append($"A{a}<{b}@{slot} "); Attach(a, b, slot); break;
                            case 5: log.Append($"B{a} "); Asset(a, r.Next(3) == 0 ? NoObject : Mounted); break;
                            case 6: log.Append($"P{b} "); Player(b); break;
                            case 7 or 8 or 9: int kind = r.Next(6); log.Append($"M{kind}:{a}>{b} "); Move(kind, a, b); break;
                            case 10: _client.FrameTime += (uint)r.Next(1, 3000); log.Append($"T{_client.FrameTime} "); break;
                            default: log.Append($"W{a}-{b} "); Walk(a, b); break;
                        }
                        CheckMounts();
                    }
                    log.Append("END");
                });
                if (run % 2 == 1) Assert.Equal(before, heap->GetUsedBlocks());
            }
            catch (Exception fault)
            {
                throw new InvalidOperationException($"seed {seed}: {log}", fault);
            }
        }
    }

    /// <summary>Every object is asked where it is; at one of them another goes, or that one itself. The walk goes on from there when the object is
    /// still in the list.</summary>
    private void Walk(int at, int removed)
    {
        int left = _client.GameObjects.Count;
        for (var node = _client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            Assert.True(--left >= 0);
            var obj = node.NodeObject!;
            uint id = obj.ObjectId;
            obj.GetPosition();
            if (id != at) continue;
            Remove(removed);
            left = _client.GameObjects.Count;
            if (obj.ObjectId != id) break;          // it went, itself or with what carried it
        }
    }

    [InstalledRetailFact]
    public void TheInstalledBaseAssetsWithoutARenderObject()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var files = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!));
        var basset = EnbRenderStateListStore.ReadIni(files, "basset.ini")!;
        var definitions = new EnbRenderStateListStore();
        definitions.LoadRenderSettingsIni(files, "rs.ini");
        string[] kinds = ["NULLOBJECT", "RSLID", "FILE", "Width"];
        int all = 0;
        List<int> nothing = [], undefined = [];
        foreach (var (name, values) in basset.EnumerateSections())
        {
            if (!EnbRetailIniDocument.TryParseSectionId(name, "BASE-", out int id)) continue;
            all++;
            if (!kinds.Any(values.ContainsKey))
            {
                Assert.Null(EnbBaseAssetRenderObjectFactory.CreateBaseAssetRenderObjectFromConfig(basset, id, definitions, 1f, [0f, 0f, 0f]));
                nothing.Add(id);
            }
            else if (!values.ContainsKey("NULLOBJECT") && values.ContainsKey("RSLID") && EnbRetailIni.GetInt(basset, "BASE-" + id, "RSLID", -1) is not -1 and var list
                && definitions.Get(list) == null) undefined.Add(id);
        }
        Assert.Equal((3213, 124, 2122, 2437), (all, nothing.Count, nothing.Min(), nothing.Max()));
        Assert.Empty(undefined);
    }
}
