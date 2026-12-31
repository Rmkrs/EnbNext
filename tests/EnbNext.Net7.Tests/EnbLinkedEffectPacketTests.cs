using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What the packets of the effects from an object to another one, to an effect and to a point do.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbLinkedEffectPacketTests : EnbEffectPacketTestBase
{
    private static readonly Vector3 s_shift = new(0.1f, 0.2f, 0.3f);

    private static EnbPacketTestFrame ToObject(short effect, int source, int target, string bones = "", short distance = 0, short angle = 0, float x = 0, float y = 0, float z = 0, bool outside = false)
        => new EnbPacketTestFrame().Short((short)(outside ? 0xFFF : 0xFDF)).Int(source, target).Short(effect).Text(bones).Int(77, 1500).Short(250).Float(x, y, z).Short(distance, angle)
            .Float(2, 0.1f, 0.2f, 0.3f, 1.5f);

    private static EnbPacketTestFrame WithLengthOf(short length, short effect, int source, int target, short distance = 0, byte outside = 0, float x = 0)
        => new EnbPacketTestFrame().Int(77, 1500, source).Text("").Int(target).Short(length, effect).Float(x, 0, 0).Short(distance, 0).Byte(outside).Float(2, 0.1f, 0.2f, 0.3f, 1.5f);

    private static EnbPacketTestFrame ToPoint(short effect, int source, string bones = "")
        => new EnbPacketTestFrame().Int(77, 1500, source).Text(bones).Float(10, 20, 30).Short(250, effect).Float(2, 0.1f, 0.2f, 0.3f, 1.5f);

    private static EnbPacketTestFrame ToEffect(short effect, int source, int target, short middle = 0)
        => new EnbPacketTestFrame().Int(77, 1500, source).Text("").Int(target).Short(250, effect).Float(0, 0, 0).Short(middle, 0).Float(2, 0.1f, 0.2f, 0.3f, 1.5f);

    private EnbClientGameObject At(uint id, float x, float y, float z, float turnZ = 0, float turnW = 1)
    {
        var obj = Add(id, new EnbNullRenderObjClass("NULL"));
        Run(0x40, new EnbPacketTestFrame().Int((int)id).Float(x, y, z, 0, 0, turnZ, turnW));
        return obj;
    }

    private EnbRenderObjectEffect Only() => Assert.IsType<EnbRenderObjectEffect>(Assert.Single(Client.Effects));

    [Fact]
    public void AnEffectGoesFromOneObjectToAnother()
    {
        var source = At(5, 1, 2, 3);
        var target = At(6, 101, 2, 3);
        Run(0x0B, ToObject(40, 5, 6, outside: true));
        var effect = Only();
        Assert.Same(source, effect.SourceObject);
        Assert.Same(target, effect.TargetObject);
        Assert.Equal((0x2000u, 0), (effect.Flags & 0x2000, effect.BoneNameChain.Count));
        AssertMade(effect, 40, 77, 250, 1100, 2, s_shift, 1.5f, -1);
        Assert.Empty(Lines);
        Client.Effects.Clear();
        effect.Delete();
        Run(0x0B, ToObject(40, 5, 6));
        Assert.Equal(0u, Only().Flags & 0x2000);
    }

    [Fact]
    public void TheBonesOfTheSourceAreNamedInTheText()
    {
        At(5, 0, 0, 0);
        At(6, 100, 0, 0);
        Run(0x0B, ToObject(40, 5, 6, "arm/hand"));
        Assert.Equal(["arm", "hand"], Only().BoneNameChain.AsSpan().ToArray());
        Client.Effects[0].Delete();
        Client.Effects.Clear();
        Run(0x0D, ToPoint(40, 5, "tail"));
        Assert.Equal(["tail"], Only().BoneNameChain.AsSpan().ToArray());
    }

    [Fact]
    public void AnEffectOfTheOtherKindOrWithoutADefinitionIsReported()
    {
        At(5, 0, 0, 0);
        At(6, 100, 0, 0);
        (short Opcode, Func<short, EnbPacketTestFrame> Body, int Missing, int Kind)[] all =
        [
            (0x0B, static effect => ToObject(effect, 5, 6), 0x29E, 0x2AF), (0x0C, static effect => ToEffect(effect, 5, 6), 0x2C4, 0x2E0),
            (0x0D, static effect => ToPoint(effect, 5), 0x31E, 0x32C), (0x0E, static effect => WithLengthOf(-1, effect, 5, 6), 0x2F7, 0x308),
        ];
        for (int i = 0; i < all.Length; i++)
        {
            Lines.Clear();
            Run(all[i].Opcode, all[i].Body(99));
            Assert.Contains(all[i].Missing, Lines);
            Assert.Equal(i, Client.Effects.Count);
            Lines.Clear();
            Run(all[i].Opcode, all[i].Body(50));
            Assert.Equal([all[i].Kind, all[i].Kind + 1], Lines);
            Assert.Null(Assert.IsType<EnbRObjEffect>(Client.Effects[i]).Source);
        }
    }

    [Fact]
    public void AnEffectGoesToAPoint()
    {
        var source = At(5, 1, 2, 3);
        Run(0x0D, ToPoint(40, 5));
        var effect = Only();
        Assert.Same(source, effect.SourceObject);
        Assert.Equal((10f, 20f, 30f, (EnbClientGameObject?)null), (effect.TargetX, effect.TargetY, effect.TargetZ, effect.TargetObject));
        AssertMade(effect, 40, 77, 250, 1100, 2, s_shift, 1.5f, -1);
        Assert.Empty(Lines);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(60)]
    public void AnEffectCanLastAsLongAsAnotherDefinition(short other)
    {
        At(5, 1, 2, 3);
        var target = At(6, 101, 2, 3);
        Run(0x0E, WithLengthOf(other, 40, 5, 6, outside: 1, x: 7));
        var effect = Only();
        Assert.Same(target, effect.TargetObject);
        Assert.Equal((0x2000u, 7f), (effect.Flags & 0x2000, effect.OffsetX));
        AssertMade(effect, 40, 77, 0, 1100, 2, s_shift, 1.5f, other);
    }

    [Fact]
    public void WithoutADistanceTheOffsetTurnsWithTheTarget()
    {
        At(5, 0, 0, 0);
        At(6, 100, 0, 0, MathF.Sqrt(0.5f), MathF.Sqrt(0.5f));       // a quarter turn to the left
        Run(0x0B, ToObject(40, 5, 6, angle: 90, x: 1, y: 2, z: 3));
        var effect = Only();
        Assert.Equal(-2f, effect.OffsetX, 1e-5f);
        Assert.Equal(1f, effect.OffsetY, 1e-5f);
        Assert.Equal(3f, effect.OffsetZ, 1e-5f);
        Client.Effects[0].Delete();
        Client.Effects.Clear();
        // A quarter turn round Y.
        Run(0x40, new EnbPacketTestFrame().Int(6).Float(100, 0, 0, 0, MathF.Sqrt(0.5f), 0, MathF.Sqrt(0.5f)));
        Run(0x0B, ToObject(40, 5, 6, x: 1, y: 2, z: 3));
        Assert.Equal(3f, Only().OffsetX, 1e-5f);
        Assert.Equal(2f, Only().OffsetY, 1e-5f);
        Assert.Equal(-1f, Only().OffsetZ, 1e-5f);
    }

    // The way is 100 along X. 1.25 times that is 25 past the target; the distance is at a right angle to it.
    [Theory]
    [InlineData(true, -10, 0, 0f, 12.5f)]
    [InlineData(true, -10, 90, -12.5f, 0f)]
    [InlineData(true, -10, -90, 12.5f, 0f)]
    [InlineData(true, -10, 180, 0f, -12.5f)]
    [InlineData(true, 40, 0, 0f, float.NaN)]        // 40 parts of 200 of the way, and 0.67 of the radius
    [InlineData(false, -10, 0, 0f, 12.5f)]          // nobody has the source: from its point
    public void WithADistanceTheEffectGoesPastTheTarget(bool hasSource, short distance, short angle, float y, float z)
    {
        if (hasSource) At(5, 3, 4, 5);
        var target = At(6, hasSource ? 103 : 100, hasSource ? 4 : 0, hasSource ? 5 : 0);
        target.Radius = 30;
        Run(0x0B, ToObject(40, 5, 6, distance: distance, angle: angle, x: 1, y: 2, z: 3));
        var effect = Only();
        Assert.Equal(hasSource, effect.SourceObject != null);
        if (float.IsNaN(z))
        {
            z = (30 * 0.67f + 20) * 1.25f;
        }
        Assert.Equal(25f, effect.OffsetX, 0.01f);
        Assert.Equal(y, effect.OffsetY, 0.01f);
        Assert.Equal(z, effect.OffsetZ, 0.01f);
    }

    [Fact]
    public void TheWayUpIsAcrossTheOtherWay()
    {
        // Straight up there is no level side: nothing stands off, and the effect goes a quarter past the target.
        At(5, 0, 0, 0);
        At(6, 0, 0, 100);
        Run(0x0B, ToObject(40, 5, 6, distance: -10));
        Assert.Equal((0f, 0f, 25f), (Only().OffsetX, Only().OffsetY, Only().OffsetZ));
        Client.Effects[0].Delete();
        Client.Effects.Clear();
        // Along Y with a rise: the side is -X, the second axis lies in the plane of the way.
        At(7, 0, 80, 60);
        Run(0x0B, ToObject(40, 5, 7, distance: -10));
        Assert.Equal(0f, Only().OffsetX, 0.01f);
        Assert.Equal(20f - 0.6f * 0.8f * 12.5f, Only().OffsetY, 0.05f);
        Assert.Equal(15f + 0.64f * 12.5f, Only().OffsetZ, 0.05f);
        Client.Effects[0].Delete();
        Client.Effects.Clear();
        // From where it stands: nothing is divided by 0.
        At(8, 0, 0, 0);
        Run(0x0B, ToObject(40, 5, 8, distance: -10));
        Assert.Equal((0f, 0f, 0f), (Only().OffsetX, Only().OffsetY, Only().OffsetZ));
    }

    [Theory]
    [InlineData(0, 100f, 200f, 300f)]
    [InlineData(1, 100f, 200f, 300f)]
    public void AnEffectOnOneObjectIsATargetWhereItStands(short middle, float x, float y, float z)
    {
        At(5, 1, 2, 3);
        Run(0x0A, new EnbPacketTestFrame().Int(88, 1500).Float(100, 200, 300).Short(-1, 50).Float(1, 0, 0, 0));
        Run(0x0C, ToEffect(40, 5, 88, middle));
        var effect = Assert.IsType<EnbRenderObjectEffect>(Client.Effects[1]);
        Assert.Equal((x, y, z, (EnbClientGameObject?)null), (effect.TargetX, effect.TargetY, effect.TargetZ, effect.TargetObject));
        AssertMade(effect, 40, 77, 250, 1100, 2, s_shift, 1.5f, -1);
        Assert.Equal([0x297], Lines);          // the object 0 first, which nobody has (006E81B0)
    }

    private sealed class Ray(IEnbGameObjectClient client) : EnbEffectObjectBase(client, 88, 0, 0, 0)
    {
        public Vector3 Asked;
        public override Vector3 PlaceFor(Vector3 p)
        {
            Asked = p;
            return new(10, 20, 30);
        }
    }

    [Theory]
    [InlineData(0, 10f, 20f, 30f)]
    [InlineData(1, 55f, 110f, 165f)]
    public void ARayIsHitWhereItIsNearestOrInTheMiddleOfTheRest(short middle, float x, float y, float z)
    {
        At(5, 1, 2, 3);
        var ray = new Ray(Client);
        ray.SetTargetPoint(new(100, 200, 300));
        Client.AddEffect(ray);
        Run(0x0C, ToEffect(40, 5, 88, middle));
        var effect = Assert.IsType<EnbRenderObjectEffect>(Client.Effects[1]);
        Assert.Equal(new Vector3(1, 2, 3), ray.Asked);
        Assert.Equal((x, y, z), (effect.TargetX, effect.TargetY, effect.TargetZ));
    }

    [Fact]
    public void AnEffectToOneNobodyHasIsReportedAndGoes()
    {
        var source = At(5, 1, 2, 3);
        var listener = source.FirstListener;
        Run(0x0C, ToEffect(40, 5, 88));
        Assert.Equal([0x297, 0], Lines);       // its target is the object 0 first, which nobody has (006E81B0)
        Assert.Empty(Client.Effects);
        Assert.Same(listener, source.FirstListener);
    }

    [Fact]
    public void EveryKindOfEffectSaysWhereItIsNearest()
    {
        // vt+8 of the classes: the line's point on the line, the others where they stand.
        var line = new EnbLineEffectObject(Client, 1, 0, 0, 0, null, 0f, 0f, 0, 0, 0f, 0f, 0f);
        line.SetSourcePoint(new(0, 0, 0));
        line.SetTargetPoint(new(100, 0, 0));
        var near = line.PlaceFor(new(40, 30, 0));
        Assert.Equal(40f, near.X, 0.01f);
        Assert.Equal((0f, 0f), (near.Y, near.Z));
        line.Delete();
        Assert.Equal(default, new EnbEffectBase(Client, 1, 0, 0, 0).PlaceFor(new(1, 2, 3)));
    }
}
