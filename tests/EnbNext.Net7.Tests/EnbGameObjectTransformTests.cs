using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The game object source transform 00725AD0 and its vt+0x28 006F4610 with the bank 006F3FA0 and the thrust
/// jets.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbGameObjectTransformTests
{
    private sealed class Client : IEnbGameObjectClient
    {
        public EnbClientGameObject? FindObject(uint id) => null;
        public void RemoveGameObjectAndNotify(uint id) { }
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
        public uint Id112C => 0;
        public uint Time10BC { get; init; } = 1234;
        public float ZMin10D4 { get; init; } = -1000f;
        public float ZMax10D8 { get; init; } = 1000f;
        public float XMin10DC { get; init; } = -1000f;
        public float YMin10E0 { get; init; } = -1000f;
        public float XMax10E4 { get; init; } = 1000f;
        public float YMax10E8 { get; init; } = 1000f;
    }

    private sealed class Slot : IEnbGameObjectEffectSlot
    {
        public bool Active;
        public readonly List<string> Calls = [];
        public void Attach(EnbRenderObjClass? renderObject, int index) { }
        public bool IsActive() => Active;
        public void Activate(int value) => Calls.Add("6C(" + value + ")");
        public void SetEnding(int value) => Calls.Add("A0(" + value + ")");
        public void Deactivate() => Calls.Add("70");
        public void ReleaseRef() => Calls.Add("rel");
    }

    private static EnbMeshClass Mesh()
    {
        var model = new EnbMeshModelClass { Name = "JET", VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2], Positions = [new(0f, 0f, 0f), new(1f, 0f, 0f), new(0f, 1f, 0f)] };
        model.CurrentMaterial.UVSetIndex[0] = -1;
        return new EnbMeshClass { Model = model };
    }

    private static EnbMatrix3D Pose(float tx, float ty, float tz) => new()
    {
        M11 = 0.6f, M12 = -0.8f, M13 = 0f, M14 = tx,
        M21 = 0.8f, M22 = 0.6f, M23 = 0f, M24 = ty,
        M31 = 0f, M32 = 0f, M33 = 1f, M34 = tz,
    };

    [Fact]
    public void SourceTransformIsTheProviderTimesTheLocal()
    {
        var provider = EnbTestPositionState.New(Pose(5f, 6f, 7f));
        var obj = new EnbClientGameObject { ObjectType = 5 };
        obj.Client = new Client { Time10BC = 777 };
        EnbTestPositionState.Give(obj, provider);
        obj.LocalTransform = new EnbMatrix3D { M11 = 1f, M22 = 2f, M33 = 0.5f, M14 = 1f, M24 = 2f, M34 = 3f };
        var result = obj.GetSourceTransform();
        Assert.Equal(EnbMatrix3D.MultiplyTransform(provider->Transform, obj.LocalTransform), result);
        Assert.Equal((777u, 1), (provider->TransformTime, provider->TransformCalls));
    }

    [Fact]
    public void NullProviderGivesTheLocalTransform()
    {
        var obj = new EnbClientGameObject { ObjectType = 3 };
        obj.Client = new Client();
        obj.LocalTransform = Pose(1f, 2f, 3f);
        Assert.Equal(0, obj.PositionState->Vt->Kind(obj.PositionState));
        Assert.Equal(EnbMatrix3D.MultiplyTransform(EnbMatrix3D.Identity, obj.LocalTransform), obj.GetSourceTransform());
    }

    [Fact]
    public void TypeOneIsClampedToTheSectorUnlessTheKindSkipsIt()
    {
        var client = new Client { XMin10DC = -10f, XMax10E4 = 10f, YMin10E0 = -20f, YMax10E8 = 20f, ZMin10D4 = 0f, ZMax10D8 = 5f };
        var provider = EnbTestPositionState.New(Pose(100f, -50f, 7f));
        var obj = new EnbClientGameObject { ObjectType = 1 };
        obj.Client = client;
        EnbTestPositionState.Give(obj, provider);
        var m = obj.GetTransform28(false);
        Assert.Equal((10f, -20f, 5f), (m.M14, m.M24, m.M34));
        Assert.Equal(0.6f, m.M11);
        provider->KindValue = 0xD;
        m = obj.GetTransform28(false);
        Assert.Equal((100f, -50f, 7f), (m.M14, m.M24, m.M34));
        // Only z out of range: z clamped, x and y kept.
        provider->KindValue = 0;
        provider->Transform = Pose(1f, 2f, -3f);
        m = obj.GetTransform28(false);
        Assert.Equal((1f, 2f, 0f), (m.M14, m.M24, m.M34));
        // Another type is not clamped.
        var other = new EnbClientGameObject { ObjectType = 0 };
        other.Client = client;
        EnbTestPositionState.Give(other, EnbTestPositionState.New(Pose(100f, -50f, 7f)));
        m = other.GetTransform28(false);
        Assert.Equal((100f, -50f, 7f), (m.M14, m.M24, m.M34));
    }

    [Fact]
    public void BankRateBuildsFromTheType()
    {
        Assert.Equal(0.02f * 0.1f, new EnbClientGameObject { ObjectType = 1 }.BankRate.Rate);
        Assert.Equal(0.025f * 0.0125f, new EnbClientGameObject().BankRate.Rate);
        Assert.False(new EnbClientGameObject().BankRate.Active);
    }

    [Fact]
    public void BankRotatesTheSecondAndThirdColumns()
    {
        var provider = EnbTestPositionState.New(Pose(1f, 2f, 3f));
        var obj = new EnbClientGameObject { ObjectType = 0 };
        obj.Client = new Client();
        EnbTestPositionState.Give(obj, provider);
        obj.BankRate.Construct(0.1f, 0.1f, obj.BankRate.Rate);
        var m = obj.GetTransform28(true);
        float angle = obj.BankAngle;
        Assert.True(angle > 0f && angle <= 0.1f);
        float s = (float)Math.Sin(angle);
        double c = Math.Cos(angle);
        var p = provider->Transform;
        Assert.Equal(EnbX87.MulToFloat(p.M12, c) + p.M13 * s, m.M12);
        Assert.Equal(EnbX87.MulToFloat(p.M13, c) - p.M12 * s, m.M13);
        Assert.Equal(EnbX87.MulToFloat(p.M22, c) + p.M23 * s, m.M22);
        Assert.Equal(EnbX87.MulToFloat(p.M33, c) - p.M32 * s, m.M33);
        Assert.Equal(p.M11, m.M11);
        Assert.Equal(p.M14, m.M14);
        // The target (006F3ED0 with spin 0 -> 0): no push.
        Assert.Equal(0f, obj.BankRate.Target);
    }

    [Fact]
    public void OrganicShipsAreNotBanked()
    {
        var provider = EnbTestPositionState.New(Pose(1f, 2f, 3f));
        var obj = new EnbClientGameObject { ObjectType = 1 };
        obj.Client = new Client();
        EnbTestPositionState.Give(obj, provider);
        EnbTestShipTree.Organic(obj, 1, 1);
        obj.BankRate.Construct(0.1f, 0.1f, obj.BankRate.Rate);
        Assert.Equal(provider->Transform, obj.GetTransform28(true));
        Assert.Equal(0f, obj.BankAngle);
    }

    [Fact]
    public void TheHeadingErrorSetsTheBankTarget()
    {
        // Facing +y (x = 0, y = 1: acos 0 = pi/2) with yaw 0 and a positive spin: the error (0 + 2pi) - pi/2 is above
        // 0.1745, so r = 1.5 * (0.001 * -500) = -0.75, clamped to -0.6283; above the limit 0.025 and below the angle 0:
        // the target is -0.025.
        var provider = EnbTestPositionState.New(new EnbMatrix3D { M11 = 0f, M21 = 1f, M33 = 1f });
        provider->TurnRate = new(0f, 0f, 0.001f);
        var obj = new EnbClientGameObject { ObjectType = 0 };
        obj.Client = new Client();
        EnbTestPositionState.Give(obj, provider);
        obj.GetTransform28(true);
        Assert.Equal(-0.025f, obj.BankRate.Target);
        Assert.True(obj.BankRate.Active);
    }

    private static (EnbClientGameObject Obj, EnbMeshClass[] Jets, Slot Slot) Jetted(float angle)
    {
        var obj = new EnbClientGameObject { ObjectType = 3 };
        obj.Client = new Client();
        var jets = Enumerable.Range(0, 6).Select(_ => Mesh()).ToArray();
        for (int i = 0; i < 6; i++) obj.ThrustJets[i] = jets[i];
        obj.ThrustJetsReady = true;
        var slot = new Slot();
        obj.EffectSlots[3] = slot;
        obj.BankAngle = angle;
        return (obj, jets, slot);
    }

    private static string Hidden(EnbMeshClass[] jets) => string.Concat(jets.Select(j => j.IsHidden() ? "1" : "0"));

    [Fact]
    public void ThrustStateTwoShowsTheLastTwoJets()
    {
        var (obj, jets, slot) = Jetted(0f);
        EnbTestShipTree.Thrust(obj, 1, 2);
        obj.GetTransform28(true);
        Assert.Equal("111100", Hidden(jets));
        Assert.Equal(["6C(1)"], slot.Calls);
    }

    [Fact]
    public void TheBankAngleChoosesTheJets()
    {
        var (obj, jets, slot) = Jetted(0.2f);
        obj.GetTransform28(true);
        Assert.Equal("011011", Hidden(jets));
        Assert.Equal(["6C(1)"], slot.Calls);

        (obj, jets, slot) = Jetted(-0.2f);
        EnbTestShipTree.Thrust(obj, 1, 1);
        obj.GetTransform28(true);
        Assert.Equal("100111", Hidden(jets));
        Assert.Empty(slot.Calls);

        (obj, jets, slot) = Jetted(0.1f);
        slot.Active = true;
        obj.GetTransform28(true);
        Assert.Equal("111111", Hidden(jets));
        Assert.Equal(["A0(1)", "70"], slot.Calls);
    }

    [Fact]
    public void WithoutBankNothingTouchesTheJets()
    {
        var (obj, jets, slot) = Jetted(0.2f);
        obj.GetTransform28(false);
        Assert.Equal("000000", Hidden(jets));
        Assert.Empty(slot.Calls);
    }

    [Fact]
    public void AcceleratorMovesTowardsItsTarget()
    {
        var acc = new EnbAccelerator();
        acc.Construct(0f, 0f, 0.5f);
        acc.SetTarget(1f);
        Assert.True(acc.Active);
        Assert.Equal(0.5f, acc.Update(1f));
        Assert.Equal(1f, acc.Update(2f));
        Assert.False(acc.Active);
        acc.SetTarget(0f);
        Assert.Equal(0.25f, acc.Update(1.5f));
        // A zero target within 1e-4 of the value snaps it to 0.
        acc.Construct(0.00005f, 0f, 1f);
        acc.SetTarget(0f);
        Assert.Equal(0f, acc.Current);
        Assert.False(acc.Active);
    }
}
