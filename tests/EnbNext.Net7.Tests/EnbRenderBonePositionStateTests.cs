using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The position state on a bone of a render object, 007192A0..00719610.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbRenderBonePositionStateTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly List<(uint Text, int Line)> _reports = [];
    private readonly List<string> _log = [];

    public EnbRenderBonePositionStateTests() => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, text) => _reports.Add((text.Address, line));

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedManager;

    private sealed class Obj(string name, List<string> log) : EnbRenderObjClass
    {
        public EnbRenderObjClass? Holder;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
        public override EnbRenderObjClass? GetContainer() => Holder;
        public override int GetBoneIndex(ReadOnlySpan<char> bone) => bone is "hand" ? 3 : 0;
        public override void ValidateTransform() => log.Add(name + " valid");
        public override void UpdateSubObjectTransforms() => log.Add(name + " parts");
        public override EnbMatrix3D GetBoneTransform(int index)
        {
            log.Add($"{name} bone {index}");
            return Place(index);
        }
    }

    private static EnbMatrix3D Place(int from) => new()
    {
        M11 = from, M12 = from + 1, M13 = from + 2, M14 = from + 3, M21 = from + 4, M22 = from + 5, M23 = from + 6, M24 = from + 7,
        M31 = from + 8, M32 = from + 9, M33 = from + 10, M34 = from + 11,
    };

    private string[] TakeLog()
    {
        string[] log = [.. _log];
        _log.Clear();
        return log;
    }

    private static (EnbMatrix3D Transform, Vector3 Position) Ask(EnbPositionState* state)
    {
        EnbMatrix3D m;
        Vector3 v;
        state->Vt->GetTransform(state, &m, 5);
        state->Vt->GetPosition(state, &v, 5);
        return (m, v);
    }

    [Fact]
    public void ABoneSaysWhereItIs()
    {
        var obj = new Obj("man", _log) { Holder = new Obj("ship", _log), Transform = Place(100) };
        var state = EnbRenderBonePositionState.New(obj, null, "hand");
        Assert.Equal((0xF, true), (state->Vt->Kind(state), state->Vt->KeepsPrevious(state)));
        var (transform, position) = Ask(state);
        Assert.Equal((Place(3), new Vector3(6, 10, 14)), (transform, position));
        // What it hangs on places its parts for the whole transform only.
        Assert.Equal(["ship parts", "man bone 3", "man bone 3"], TakeLog());
        obj.Holder = null;
        Assert.Equal(Place(3), Ask(state).Transform);
        Vector3 v = Vector3.One;
        state->Vt->GetVelocity(state, &v, 5);
        Assert.Equal(Vector3.Zero, v);
        v = Vector3.One;
        state->Vt->GetTurnRate(state, &v, 5);
        Assert.Equal(Vector3.Zero, v);
        Assert.Empty(_reports);
        // The object is not counted.
        Assert.Equal(1, obj.RefCount);
        EnbPositionState.Delete(state);
        Assert.Equal(1, obj.RefCount);
    }

    [Fact]
    public void WithoutABoneTheObjectItselfCounts()
    {
        var obj = new Obj("man", _log) { Holder = new Obj("ship", _log), Transform = Place(100) };
        var state = EnbRenderBonePositionState.New(obj, null, null);
        Assert.Equal((Place(100), new Vector3(103, 107, 111)), Ask(state));
        Assert.Equal(["man valid", "man valid"], TakeLog());
        Assert.Empty(_reports);
        EnbPositionState.Delete(state);
        // A bone it does not have is its root.
        state = EnbRenderBonePositionState.New(obj, null, "tail");
        Assert.Equal([(0x00B94900u, 0x592)], _reports);
        Assert.Equal(Place(100), Ask(state).Transform);
        EnbPositionState.Delete(state);
    }

    [Fact]
    public void WithoutAnObjectItIsReported()
    {
        var state = EnbRenderBonePositionState.New(null, null, "hand");
        Assert.Equal([(0x00B94314u, 0x58E), (0x00B94900u, 0x592)], _reports);
        _reports.Clear();
        Assert.Equal((EnbMatrix3D.Identity, Vector3.Zero), Ask(state));
        Assert.Equal([(0x00B94314u, 0x5A1), (0x00B94314u, 0x5B1)], _reports);
        EnbPositionState.Delete(state);
    }

    [Fact]
    public void TheStateBeforeItIsDeleted()
    {
        var obj = new Obj("man", _log);
        // The block of the first one is free when the second is asked for; so the third gets a block that a deleted one had.
        var first = EnbRenderBonePositionState.New(obj, null, null);
        var second = EnbRenderBonePositionState.New(obj, first, null);
        var third = EnbRenderBonePositionState.New(obj, second, null);
        Assert.True(third == first);
        EnbPositionState.Delete(third);
    }
}

/// <summary>The handles are counted for the whole process.</summary>
[Collection(LoadSensitiveCollection.Name)]
public sealed unsafe class EnbRenderBonePositionStateHandleTests
{
    private sealed class Obj : EnbRenderObjClass
    {
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
    }

    [Fact]
    public void AHundredLeaveNoHandleAndAskingTakesNothing()
    {
        var obj = new Obj();
        EnbPositionState* state = null;
        int live = EnbManagedHandles.Live;
        for (int i = 0; i < 100; i++) state = EnbRenderBonePositionState.New(obj, state, null);
        Assert.Equal(live + 1, EnbManagedHandles.Live);
        for (int round = 0; round < 2; round++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++)
            {
                EnbMatrix3D m;
                Vector3 v;
                state->Vt->GetTransform(state, &m, 5);
                state->Vt->GetPosition(state, &v, 5);
            }
            if (round == 1) Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        EnbPositionState.Delete(state);
        Assert.Equal(live, EnbManagedHandles.Live);
    }
}
