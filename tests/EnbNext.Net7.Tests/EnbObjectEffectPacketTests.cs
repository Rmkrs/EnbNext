using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>What the tests of the effect packets share: definitions of an effect on one object (50) and between two (40), a client and its
/// objects.</summary>
public abstract unsafe class EnbEffectPacketTestBase : IDisposable
{
    private const string Definitions =
        "[EFFECT-40]\nEffectClass=RObjLookAtEffect\nBaseAssetID=12\nDuration=1\n[EFFECT-50]\nEffectClass=RObjEffect\nBaseAssetID=12\nDuration=1\n"
        + "[EFFECT-60]\nEffectClass=RObjLookAtEffect\nBaseAssetID=12\nDuration=3\n";

    private readonly IDisposable _jets;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files, _savedEffectFiles = EnbEffectFactory.FileFactory;
    private readonly EnbReadFiles _read = new();
    private readonly Action<uint, uint, int>? _savedObjectReport = EnbClientGameObject.ReportFailIfTriggered, _savedNodeReport = EnbLegoNode.ReportFailIfTriggered;
    protected readonly List<int> Lines = [];
    private protected readonly EnbPacketTestClient Client;

    protected EnbEffectPacketTestBase()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => Lines.Add(line);
        EnbClientGameObject.ReportFailIfTriggered = EnbLegoNode.ReportFailIfTriggered = EnbRetailReport.ReportFailIfTriggered;        // other tests leave null there
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        _jets = EnbTestJets.Make();
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        EnbLegoDefinition.Registry.Clear();
        EnbReadFiles.Legos = EnbRetailIniDocument.Parse("");
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-12]\nNULLOBJECT=1\n");
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles(Definitions);
        Client = new EnbPacketTestClient { FrameTime = 1000, PlayerObjectId = 1, ServerTimeOffset = 400 };
    }

    public void Dispose()
    {
        foreach (var effect in Client.Effects) effect.Delete();
        Client.Dispose();
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.ReportFailIfTriggered = _savedObjectReport;
        EnbLegoNode.ReportFailIfTriggered = _savedNodeReport;
        EnbClientGameObject.Files = _savedFiles;
        _jets.Dispose();
        EnbLegoDefinition.ReleaseIni();
        _read.Dispose();
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = _savedEffectFiles;
        GC.SuppressFinalize(this);
    }

    private protected EnbClientGameObject Add(uint id, EnbRenderObjClass? shown = null)
    {
        var obj = EnbClientGameObject.Create(Client, 0, id);
        if (shown != null)
        {
            obj.SetRenderObj(shown, 3, 1f);
            shown.ReleaseRef();
        }
        Client.AddGameObject(obj);
        Lines.Clear();
        return obj;
    }

    private protected void Run(short opcode, EnbPacketTestFrame body)
    {
        var packet = body.Make(opcode);
        Assert.True(packet->Vt->ProcessPacket(packet, Client));
        EnbPacket.Delete(packet);
    }

    /// <summary>The effect as 006E9490 makes it with these.</summary>
    private protected void AssertMade(EnbEffectBase effect, int definition, uint id, uint duration, uint start, float scale, Vector3 shift, float speedup, int link)
    {
        var same = EnbEffectFactory.CreateEffectFromDefinition(definition, id, duration, start, Client, scale, [shift.X, shift.Y, shift.Z], speedup, link, false)!;
        Assert.Equal(same.GetType(), effect.GetType());
        Assert.Equal((same.Id, same.StartTime, same.Duration, same.CycleTime, same.Float68), (effect.Id, effect.StartTime, effect.Duration, effect.CycleTime, effect.Float68));
        Assert.Equal((same.Float6C, same.Float70, same.Float74, same.Float78), (effect.Float6C, effect.Float70, effect.Float74, effect.Float78));
        same.Delete();
    }
}

/// <summary>What the packets of the effects on one object or at a point and of the render states do.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbObjectEffectPacketTests : EnbEffectPacketTestBase
{
    private static EnbPacketTestFrame OnObject(int id, short effect, short duration = 250, int time = 1500)
        => new EnbPacketTestFrame().Byte(0x7F).Int(id).Short(effect).Int(77, time).Short(duration).Float(2, 0.1f, 0.2f, 0.3f);

    private static EnbPacketTestFrame AtPoint(short effect, short duration = 250)
        => new EnbPacketTestFrame().Int(78, 1500).Float(10, 20, 30).Short(duration, effect).Float(2, 0.1f, 0.2f, 0.3f);

    [Theory]
    [InlineData(250, 250u)]
    [InlineData(5000, 5000u)]
    [InlineData(0, 0u)]
    [InlineData(-1, uint.MaxValue)]
    [InlineData(short.MinValue, uint.MaxValue)]
    public void AnEffectOnAnObjectStartsInTheClientsTime(short duration, uint length)
    {
        var obj = Add(5);
        Run(0x09, OnObject(5, 50, duration));
        var effect = Assert.IsType<EnbRObjEffect>(Assert.Single(Client.Effects));
        Assert.Same(obj, effect.Source);
        AssertMade(effect, 50, 77, length, 1100, 2, new(0.1f, 0.2f, 0.3f), 1, -1);
        Assert.Empty(Lines);
    }

    [Fact]
    public void AnEffectWithoutADefinitionIsReportedAndThereIsNone()
    {
        Add(5);
        Run(0x09, OnObject(5, 99));
        Assert.Contains(0x267, Lines);
        Lines.Clear();
        Run(0x0A, AtPoint(99));
        Assert.Contains(0x283, Lines);
        Assert.Empty(Client.Effects);
    }

    [Fact]
    public void AnEffectOfTwoObjectsIsReportedAndGoesInWithoutOne()
    {
        Add(5);
        Run(0x09, OnObject(5, 40));
        Assert.Equal([0x26D, 0x26E], Lines);
        Lines.Clear();
        Run(0x0A, AtPoint(40));
        Assert.Equal([0x289, 0x28A], Lines);
        Assert.Equal(2, Client.Effects.Count);
        Assert.All(Client.Effects, static effect => Assert.Null(Assert.IsType<EnbRenderObjectEffect>(effect).SourceObject));
    }

    [Fact]
    public void AnEffectAtAPointStandsThere()
    {
        Run(0x0A, AtPoint(50, -1));
        var effect = Assert.IsType<EnbRObjEffect>(Assert.Single(Client.Effects));
        Assert.Null(effect.Source);
        var place = EnbMatrix3D.Identity;
        (place.M14, place.M24, place.M34) = (10, 20, 30);
        Assert.Equal(place, effect.SourceTransform);
        AssertMade(effect, 50, 78, uint.MaxValue, 1100, 2, new(0.1f, 0.2f, 0.3f), 1, -1);
        Assert.Empty(Lines);
    }

    [Fact]
    public void AnEffectIsTakenOutByItsId()
    {
        Add(5);
        Run(0x09, OnObject(5, 50));
        Run(0x0A, AtPoint(50));
        Run(0x0F, new EnbPacketTestFrame().Int(79));
        Assert.All(Client.Effects, static effect => Assert.Equal(0u, effect.Flags & 4));
        Run(0x0F, new EnbPacketTestFrame().Int(78));
        Assert.Equal([0u, 4u], Client.Effects.Select(static effect => effect.Flags & 4));
    }

    private sealed class State(int id, uint flags, List<string> log) : EnbRenderStateClass(null, id, -1, flags)
    {
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => throw new NotSupportedException();
        public override void Activate(EnbRslRenderObjClass host) => log.Add("on " + Id);
        public override void Deactivate(EnbRslRenderObjClass host) => log.Add("off " + Id);
        public override void SetLink(EnbRslRenderObjClass host, int link) => log.Add($"link {Id} {link}");
        public override void TriggerNext() => log.Add("next " + Id);
    }

    [Theory]
    [InlineData(0x2F, "link 6 9")]
    [InlineData(0x30, "on 6")]
    [InlineData(0x31, "next 6")]
    [InlineData(0x32, "off 6")]
    public void ARenderStateIsThatOfTheObjectsRenderObject(short opcode, string done)
    {
        var log = new List<string>();
        var host = new EnbRslRenderObjClass(0);
        host.States.StateHead = new State(6, 0, log) { Owner = host.States };
        Add(5, host);
        Add(6, new EnbNullRenderObjClass("NULL"));      // no states
        Add(7);                                         // nothing to show
        Run(opcode, new EnbPacketTestFrame().Int(5, 6, 9));
        Assert.Equal([done], log);
        Run(opcode, new EnbPacketTestFrame().Int(6, 6, 9));
        Run(opcode, new EnbPacketTestFrame().Int(99, 6, 9));
        Assert.Empty(Lines);
        Run(opcode, new EnbPacketTestFrame().Int(7, 6, 9));
        Assert.Equal([0], Lines);
        Assert.Single(log);
    }

    [Fact]
    public void TheRenderStatesMakeNothingOnTheGcHeap()
    {
        EnbRetailReport.DiagnosticManager = null;
        Add(5, new EnbRslRenderObjClass(0));
        int i = 0;
        void Round()
        {
            var packet = s_frame.Make((short)(0x2F + i++ % 4));
            packet->Vt->ProcessPacket(packet, Client);
            EnbPacket.Delete(packet);
        }
        for (int k = 0; k < 8; k++) Round();
        EnbAllocations.None(1000, Round);
    }

    private static readonly EnbPacketTestFrame s_frame = new EnbPacketTestFrame().Int(5, 6, 9);
}
