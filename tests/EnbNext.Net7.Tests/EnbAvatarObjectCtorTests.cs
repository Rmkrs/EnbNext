using System.Buffers.Binary;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The end of the avatar object's ctor 0077B870, 00780810 with 0062A0A0 / 0080FCE0 / 0080FD10, and
/// CreateAndCacheAvatar 0074C3B0 putting the object into the map.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbAvatarObjectCtorTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly Action<uint, uint, int>? _savedFail = EnbClientGameObject.ReportFailIfTriggered;
    private readonly List<int> _lines = [];

    public EnbAvatarObjectCtorTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbClientGameObject.ReportFailIfTriggered = (_, _, line) => _lines.Add(line);
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.ReportFailIfTriggered = _savedFail;
    }

    private sealed class Part(string name, int classId, params Part[] subs) : EnbRenderObjClass
    {
        public int Visits;
        public override int GetClassId()
        {
            Visits++;
            return classId;
        }
        public override EnbRenderObjClass Clone() => new Part(name, classId);
        public override string? GetName() => name;
        public override int GetNumSubObjects() => subs.Length;
        public override EnbRenderObjClass? GetSubObject(int index)
        {
            subs[index].AddRef();
            return subs[index];
        }
    }

    private static EnbClientAvatarObject Avatar()
    {
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        return new EnbClientAvatarObject(data, 0, 0, null);
    }

    private static void Put(EnbClientAvatarObject obj, int offset, int value) =>
        BinaryPrimitives.WriteInt32LittleEndian(obj.AvatarData.Bytes.AsSpan(offset - 0xF8), value);

    private static void PutF(EnbClientAvatarObject obj, int offset, float value) =>
        Put(obj, offset, BitConverter.SingleToInt32Bits(value));

    [Fact]
    public void NoMapDoesNothing()
    {
        var obj = Avatar();
        var body = new Part("BODY", 0);
        obj.F2BC = body;
        obj.ApplyShipColours(null);
        Assert.Equal(0, body.Visits);
        Assert.Empty(_lines);
    }

    [Fact]
    public void TheTwoEntriesTakeTheColoursOrOneByTheirIndex()
    {
        var obj = Avatar();
        Put(obj, 0x194, -1);
        Put(obj, 0x164, 0x7F800001);
        PutF(obj, 0x168, 0.5f);
        Put(obj, 0x16C, 0x7F800002);
        Put(obj, 0x198, 3);
        PutF(obj, 0x170, 0.25f);
        Put(obj, 0x19C, 0);
        PutF(obj, 0x17C, 0.75f);
        Put(obj, 0x1A0, -2);
        PutF(obj, 0x188, 0.1f);
        PutF(obj, 0x18C, 0.2f);
        PutF(obj, 0x190, 0.3f);
        Span<EnbShipColorizationEntry> entries = stackalloc EnbShipColorizationEntry[2];
        obj.AddShipColourEntries(entries);
        var a = entries[0];
        Assert.Equal(-1, a.Index0);
        // FLD / FSTP quiets the first colour's signalling NaN; the dword moves keep the third one as it is.
        Assert.Equal(0x7FC00001, BitConverter.SingleToInt32Bits(a.R0));
        Assert.Equal(0.5f, a.G0);
        Assert.Equal(0x7F800002, BitConverter.SingleToInt32Bits(a.B0));
        Assert.Equal(3, a.Index1);
        Assert.Equal((1f, 1f, 1f), (a.R1, a.G1, a.B1));
        var b = entries[1];
        Assert.Equal(0, b.Index0);
        Assert.Equal((1f, 1f, 1f), (b.R0, b.G0, b.B0));
        Assert.Equal(-2, b.Index1);
        Assert.Equal((0.1f, 0.2f, 0.3f), (b.R1, b.G1, b.B1));
    }

    [Fact]
    public void NullModelsReportTheRobjLineTwice()
    {
        var obj = Avatar();
        obj.ApplyShipColours(new EnbEnvironmentMap());
        Assert.Equal([0x12E, 0x12E], _lines);
    }

    [Fact]
    public void AContainerWalksAndReleasesItsSubObjects()
    {
        var obj = Avatar();
        var mesh = new Part("x.BODY1", 0);
        var inner = new Part("inner", 1);
        var head = new Part("HEADMODEL", 0x19, mesh, inner);
        obj.F2BC = head;
        obj.F2B8 = new Part("x.HEA", 0);
        obj.ApplyShipColours(new EnbEnvironmentMap());
        Assert.Equal(1, mesh.Visits);
        Assert.Equal(1, inner.Visits);
        Assert.Equal(1, mesh.RefCount);
        Assert.Equal(1, inner.RefCount);
        Assert.Empty(_lines);
    }

    [Fact]
    public void AColorizedMeshReaches00812390()
    {
        // 00812390: the part has no material info (vt+0x148 null) -> "!minfo" 0x3ED; the null +0x2B8 then
        // reports the robj line.
        var obj = Avatar();
        obj.F2BC = new Part("AVATAR.SHIRT2", 0);
        obj.ApplyShipColours(new EnbEnvironmentMap());
        Assert.Equal([0x3ED, 0x12E], _lines);
    }

    [Theory]
    [InlineData("SHIRT0", 0)]
    [InlineData("SHIRT", -1)]
    [InlineData("SHIRTA", -1)]
    [InlineData("ARM9", 0)]
    [InlineData("ARM:", -1)]
    [InlineData("HEADX", 0)]
    [InlineData("HEAD", -1)]
    [InlineData("PANT3", 1)]
    [InlineData("PANTS", -1)]
    [InlineData("pant3", -1)]
    [InlineData("BODY01", -1)]
    public void TheNamePicksTheKind(string name, int kind) =>
        Assert.Equal(kind, EnbShipUtils.ColorizationKind(name));

    [Fact]
    public void ATextAfterTheFirstDotIsTested()
    {
        var obj = Avatar();
        obj.F2BC = new Part("PANT1.BODY", 0);
        obj.F2B8 = new Part("A.B.PANT1", 0);
        obj.ApplyShipColours(new EnbEnvironmentMap());
        Assert.Empty(_lines);
    }

    [Fact]
    public void CreateAndCacheAvatarPutsTheBuiltObjectIntoTheMap()
    {
        var map = new EnbClientAvatarMap();
        var data = new EnbClientAvatarData();
        data.Bytes[0xD] = 2;
        map.CreateAndCacheAvatar(5, 7, data, null);
        var avatar = Assert.IsType<EnbClientAvatarObject>(map.Find(7)!.Avatar);
        Assert.Equal(0, avatar.F221);
        Assert.Equal(1, map.Count);
        // The client's own key goes on to 0053B7A0 after the Set.
        var bridge = EnbBridgeAvatarTests.Bridge();
        EnbBridgeAvatarTests.WithNoModels(() => map.CreateAndCacheAvatar(9, 9, data, bridge));
        Assert.Equal("t_i_bridge", bridge.Name0C);
        Assert.NotNull(map.Find(9)!.Avatar);
    }
}
