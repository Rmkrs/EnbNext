using System.Numerics;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>No update makes a ring of objects that ask one another where they are, and a ring that is there all the same ends no process.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLinkRingTests : EnbEffectPacketTestBase
{
    // A quarter of what the thread of the frame has.
    private static void Ends(Action work)
    {
        Exception? failure = null;
        var thread = new Thread(() => { try { work(); } catch (Exception e) { failure = e; } }, 1 << 20) { IsBackground = true };
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "it does not end");
        if (failure is not null) throw new InvalidOperationException(failure.Message, failure);
    }

    private const byte Component = 4;

    private void Place(uint id)
    {
        if (Client.FindClientObjectByObjectId(id) is null) Client.AddGameObject(EnbClientGameObject.Create(Client, Component, id));
        Run(0x40, new EnbPacketTestFrame().Int((int)id).Float(id * 100 + 7, 2, 3, 0, 0, 0, 1));
        Lines.Clear();
    }

    // The three updates that make an object ask another one.
    private EnbPacketTestFrame Link(int opcode, uint id, uint on) => opcode switch
    {
        0x41 => new EnbPacketTestFrame().Int((int)id, (int)on).Float(1, 2, 3),
        0x3F => new EnbPacketTestFrame().Int((int)id, 1000).Float(5, 6, 7).Int((int)on).Float(50, 0, 0.01f, 0, 0.1f, 0),
        _ => new EnbPacketTestFrame().Int((int)id, 1000).Float(id, 1, 2, 0, 0, 0, 1, 0, 0, 0).Float(0.5f, 3).Int((int)on, 0),
    };

    private void AskAll(params uint[] ids) => Ends(() =>
    {
        foreach (uint id in ids)
        {
            var state = Client.FindClientObjectByObjectId(id)!.PositionState;
            EnbMatrix3D m;
            Vector3 v;
            state->Vt->GetTransform(state, &m, Client.FrameTime);
            Assert.True(float.IsFinite(m.M14 + m.M24 + m.M34));
            state->Vt->PeekTransform(state, &m, Client.FrameTime + 50);
            state->Vt->PeekPosition(state, &v, Client.FrameTime + 50);
            state->Vt->GetVelocity(state, &v, Client.FrameTime);
            state->Vt->GetTurnRate(state, &v, Client.FrameTime);
        }
    });

    public static IEnumerable<object[]> Pairs() =>
        from first in new[] { 0x41, 0x3F, 0x46 } from second in new[] { 0x41, 0x3F, 0x46 } from ids in new[] { (0u, 1u), (1u, 0u), (2u, 3u) } select new object[] { first, second, ids.Item1, ids.Item2 };

    /// <summary>A ring: 0x41 of the object 0 onto the ship, and 0x41 of the ship onto the object 0, whose number the check took for "no link".</summary>
    [Theory]
    [MemberData(nameof(Pairs))]
    public void TwoUpdatesMakeNoRing(int first, int second, uint a, uint b)
    {
        Place(a);
        Place(b);
        Run((short)first, Link(first, a, b));
        bool asks = b != 0 || first == 0x41;                      // for a planet and a component 0 is nobody
        Assert.Empty(Lines);
        Run((short)second, Link(second, b, a));
        bool ring = asks && (a != 0 || second == 0x41);
        Assert.Equal(ring ? [0] : [], Lines);
        Lines.Clear();
        for (int i = 0; i < 4; i++)
        {
            Client.FrameTime += 700;
            AskAll(a, b);
        }
        Assert.Empty(Lines);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(5u)]
    public void AnObjectDoesNotHangOnItself(uint id)
    {
        Place(id);
        foreach (int opcode in new[] { 0x41, 0x3F, 0x46 })
        {
            Lines.Clear();
            Run((short)opcode, Link(opcode, id, id));
            Assert.Equal(id != 0 || opcode == 0x41 ? [0] : [], Lines);
            AskAll(id);
        }
    }

    [Fact]
    public void AnObjectThatComesAgainUnderItsIdFindsThoseThatAskIt()
    {
        foreach (uint id in new uint[] { 0, 1, 2 }) Place(id);
        Run(0x41, Link(0x41, 1, 0));
        Run(0x41, Link(0x41, 2, 1));
        Run(0x07, new EnbPacketTestFrame().Int(0));
        Assert.Null(Client.FindClientObjectByObjectId(0));
        AskAll(1, 2);
        Place(0);
        Run(0x41, Link(0x41, 0, 2));
        Assert.Equal([0], Lines);
        Run(0x3E, new EnbPacketTestFrame().Short(0).Int(1, 1000).Float(1, 2, 3, 0, 0, 0, 1).Int(1));          // 1 flies by itself: its old side asks 0 until it is over
        Lines.Clear();
        Run(0x41, Link(0x41, 0, 2));
        Client.FrameTime += 20000;
        AskAll(0, 1, 2);
        Lines.Clear();
        Run(0x41, Link(0x41, 0, 2));
        AskAll(0, 1, 2);
    }

    // Type 8, a light: the one Create that needs no model.
    private void Create(int id) => Run(0x04, new EnbPacketTestFrame().Int(id).Float(1f).Short(1).Byte(8).Float(0, 0, 0));

    private int Named(uint id)
    {
        int count = 0;
        for (var node = Client.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
            if (node.NodeObject!.ObjectId == id) count++;
        return count;
    }

    /// <summary>A ring: a second 0x04 of an id, whose old object came to light again with its link when the new one went. Behind another of its bucket (id + 257) the new one stood in front, alone
    /// in it the old one.</summary>
    [Theory]
    [InlineData(false, 0x41, 0x41)]
    [InlineData(true, 0x41, 0x41)]
    [InlineData(true, 0x3F, 0x41)]
    [InlineData(true, 0x41, 0x3F)]
    [InlineData(true, 0x3F, 0x3F)]
    public void AnIdIsNeverThereTwice(bool neighbour, int first, int second)
    {
        if (neighbour) Create(3 + 257);
        Create(3);
        Create(5);
        int count = Client.GameObjects.Count;
        Run((short)first, Link(first, 3, 5));
        var old = Client.FindClientObjectByObjectId(3);
        Create(3);
        Assert.NotSame(old, Client.FindClientObjectByObjectId(3));
        Assert.Equal((1, count), (Named(3), Client.GameObjects.Count));
        Run((short)second, Link(second, 5, 3));
        Assert.Empty(Lines);
        AskAll(3, 5);
        Run(0x07, new EnbPacketTestFrame().Int(3));
        Assert.Equal((0, count - 1), (Named(3), Client.GameObjects.Count));
        Assert.Null(Client.FindClientObjectByObjectId(3));
        AskAll(5);
    }

    [Fact]
    public void ASecondCreateLeavesNothingOfTheFirst()
    {
        Create(7);
        for (int i = 0; i < 20; i++) Create(7);
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        uint blocks = heap->GetUsedBlocks();
        for (int i = 0; i < 100; i++)
        {
            Create(7);
            if (i % 3 == 0) Run(0x4A, new EnbPacketTestFrame().Net(7, 8, 0));         // and what hung on it goes, as with 0x07
        }
        Assert.Equal((1, blocks), (Named(7), heap->GetUsedBlocks()));
    }

    // ---- a ring that is there: made past the check ----

    private void HangPastTheCheck(uint id, uint on, bool transition)
    {
        var obj = Client.FindClientObjectByObjectId(id)!;
        var data = new EnbParentRelativeData { ParentObjectId = on, Offset = new Vector3(1, 2, 3) };
        if (transition) EnbShipPositionState.HangOn(obj.PositionState, Client, &data);
        else
        {
            EnbPositionState.Delete(obj.PositionState);
            obj.PositionState = EnbShipPositionState.New(Client, &data);
        }
    }

    private Vector3 Where(uint id)
    {
        var state = Client.FindClientObjectByObjectId(id)!.PositionState;
        EnbMatrix3D m;
        state->Vt->GetTransform(state, &m, Client.FrameTime);
        return new Vector3(m.M14, m.M24, m.M34);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void InARingEachStaysWhereItWasLast(int many)
    {
        for (uint id = 0; id <= many; id++) Place(id);
        for (uint id = 1; id <= many; id++) HangPastTheCheck(id, id - 1, false);
        Assert.Equal(new Vector3(7 + many, 2 + 2 * many, 3 + 3 * many), Where((uint)many));
        var before = Enumerable.Range(1, many).Select(id => Where((uint)id)).ToArray();
        var state = Client.FindClientObjectByObjectId(1)!.PositionState;
        ((EnbParentRelativeSpatialState*)((EnbOwnedPositionState*)state)->State)->ParentObjectId = (uint)many;
        for (int frame = 0; frame < 5; frame++)
        {
            Client.FrameTime += 40;
            Lines.Clear();
            Ends(() => Assert.Equal(before, Enumerable.Range(1, many).Select(id => Where((uint)id))));
            Assert.Equal(many, Lines.Count);                        // one report for a question
            AskAll([.. Enumerable.Range(1, many).Select(static id => (uint)id)]);
        }
        ((EnbParentRelativeSpatialState*)((EnbOwnedPositionState*)state)->State)->ParentObjectId = 0;            // and on as before
        Place(0);
        Assert.Equal(new Vector3(7 + many, 2 + 2 * many, 3 + 3 * many), Where((uint)many));
        Assert.Empty(Lines);
    }

    [Fact]
    public void ARingWhoseSidesBothAskEndsInTime()
    {
        const uint many = 12;
        for (uint id = 1; id <= many; id++) Place(id);
        for (uint id = 1; id <= many; id++) HangPastTheCheck(id, id % many + 1, false);
        for (uint id = 1; id <= many; id++) HangPastTheCheck(id, (id + 1) % many + 1, true);         // two leaders each: 2^200 questions without a limit
        Client.FrameTime += 100;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        AskAll([.. Enumerable.Range(1, (int)many).Select(static id => (uint)id)]);
        Assert.NotEmpty(Lines);
        Assert.True(clock.Elapsed.TotalSeconds < 10);
        Lines.Clear();
        Ends(() => Where(1));
        Assert.Equal(2, Lines.Count);           // the transition asks its two sides: each is stopped once, and nobody asks on
    }

    // No ring, but both sides of each ask the one below: 2 to the power of n questions, n deep.
    private void Pairs(uint many)
    {
        for (uint id = 0; id <= many; id++) Place(id);
        for (uint id = 1; id <= many; id++) HangPastTheCheck(id, id - 1, false);
        for (uint id = 1; id <= many; id++) HangPastTheCheck(id, id - 1, true);
        Client.FrameTime += 100;
    }

    [Fact]
    public void TooManyQuestionsAreStoppedWithoutARingToo()
    {
        Pairs(24);
        var before = Where(1);
        Lines.Clear();
        Ends(() => Assert.True(float.IsFinite(Where(24).X)));
        Assert.Equal(2, Lines.Count);
        Lines.Clear();
        Assert.Equal(before, Where(1));
        Assert.Empty(Lines);
    }

    [Fact]
    public void EachQuestionHasItsOwnCount()
    {
        Pairs(11);                              // about four thousand of the six
        Ends(() => { for (int i = 0; i < 5; i++) Assert.Equal(Where(11), Where(11)); });
        Assert.Empty(Lines);
    }

    [Fact]
    public void PlanetsAndPartsInARingEndToo()
    {
        foreach (int opcode in new[] { 0x3F, 0x46 })
        {
            for (uint id = 1; id <= 2; id++) Place(id);
            Run((short)opcode, Link(opcode, 1, 2));
            Assert.Empty(Lines);
            // the other half past the check: 2 asks 1
            HangPastTheCheck(2, 1, false);
            Client.FrameTime += 1000;
            AskAll(1, 2);
            // A part asks for the time its key is at already, so a ring over it ends by itself.
            if (opcode == 0x3F) Assert.NotEmpty(Lines);
            else Assert.Empty(Lines);
            Lines.Clear();
            Place(2);
            AskAll(1, 2);
            Assert.Empty(Lines);
        }
    }

    private EnbPlanetPositionState* Round(uint id, uint on, float rate)
    {
        var data = new EnbPlanetPositionalData { Time = Client.FrameTime, Position = new Vector3(8, 9, 10), OrbitedObjectId = on, OrbitRadius = 50, OrbitRate = rate };
        var obj = Client.FindClientObjectByObjectId(id)!;
        EnbPositionState.Delete(obj.PositionState);
        obj.PositionState = EnbPlanetPositionState.New(&data, Client.Address);
        return (EnbPlanetPositionState*)obj.PositionState;
    }

    private static EnbMatrix3D Shown(EnbClientGameObject obj, uint time)
    {
        EnbMatrix3D m;
        obj.PositionState->Vt->GetTransform(obj.PositionState, &m, time);
        return m;
    }

    [Fact]
    public void PlanetsRoundOneAnotherStayWhereTheyWere()
    {
        for (uint id = 1; id <= 3; id++) Place(id);
        Round(1, 2, 0.001f);
        Round(2, 1, 0.001f);
        Round(3, 999, 0.001f);                   // nobody there: retail's own answer
        Client.FrameTime += 1000;
        Ends(() =>
        {
            Assert.Equal(new Vector3(8, 9, 10), Where(1));
            Vector3 velocity, without;
            var state = Client.FindClientObjectByObjectId(1)!.PositionState;
            state->Vt->GetVelocity(state, &velocity, Client.FrameTime);
            state = Client.FindClientObjectByObjectId(3)!.PositionState;
            state->Vt->GetVelocity(state, &without, Client.FrameTime);
            Assert.NotEqual(Vector3.Zero, without);
            Assert.Equal(without, velocity);
        });
        Assert.Equal(2, Lines.Count);
    }

    [Fact]
    public void InARingTheOrientationStaysToo()
    {
        for (uint id = 0; id <= 2; id++) Place(id);
        Run(0x40, new EnbPacketTestFrame().Int(0).Float(1, 2, 3, 0, 0, 0.70710677f, 0.70710677f));
        HangPastTheCheck(1, 0, false);
        HangPastTheCheck(2, 1, false);
        var obj = Client.FindClientObjectByObjectId(1)!;
        var before = Shown(obj, Client.FrameTime);
        Assert.True(MathF.Abs(before.M12) > 0.9f);
        ((EnbParentRelativeSpatialState*)((EnbOwnedPositionState*)obj.PositionState)->State)->ParentObjectId = 2;
        Client.FrameTime += 40;
        Ends(() => Assert.Equal(before, Shown(obj, Client.FrameTime)));
    }

    [Fact]
    public void InARingNobodyWasAskedInBeforeTheAnswerIsThatWithoutALeader()
    {
        for (uint id = 1; id <= 2; id++) Place(id);
        EnbPacketTestFrame.Dirty(0x3F);
        HangPastTheCheck(1, 2, false);
        HangPastTheCheck(2, 1, false);
        Ends(() => Assert.Equal((EnbMatrix3D.Identity, EnbMatrix3D.Identity), (Shown(Client.FindClientObjectByObjectId(1)!, Client.FrameTime), Shown(Client.FindClientObjectByObjectId(2)!, Client.FrameTime))));
    }

    [Fact]
    public void AChainAsLongAsMayBeIsAskedToItsEnd()
    {
        uint many = EnbPositionUpdateChecks.MostDepth;
        for (uint id = 0; id <= many + 1; id++) Place(id);
        for (uint id = 1; id <= many; id++) HangPastTheCheck(id, id - 1, false);
        Ends(() => Assert.Equal(new Vector3(7 + many, 2 + 2 * many, 3 + 3 * many), Where(many)));
        Assert.Empty(Lines);
        HangPastTheCheck(many + 1, many, false);
        AskAll(many + 1);
        Assert.NotEmpty(Lines);

        // A part that is pulled there: no answer, no pull, and a planet that goes round it stays where it was.
        const uint part = 900, planet = 901;
        Place(part);
        var pulled = new EnbComponentPositionalData { Time = Client.FrameTime, Position = new Vector3(5, 6, 7), Orientation = Quaternion.Identity, PullSpeed = 30, PulledToObjectId = many + 1 };
        var obj = Client.FindClientObjectByObjectId(part)!;
        EnbPositionState.Delete(obj.PositionState);
        obj.PositionState = EnbComponentPositionState.New(&pulled, Client.Address);
        Place(planet);
        var round = new EnbPlanetPositionalData { Time = Client.FrameTime, Position = new Vector3(8, 9, 10), OrbitedObjectId = many + 1, OrbitRadius = 50 };
        var other = Client.FindClientObjectByObjectId(planet)!;
        EnbPositionState.Delete(other.PositionState);
        other.PositionState = EnbPlanetPositionState.New(&round, Client.Address);
        Client.FrameTime += 1000;
        Vector3 velocity;
        Ends(() =>
        {
            Assert.Equal(new Vector3(5, 6, 7), Where(part));
            Assert.Equal(new Vector3(8, 9, 10), Where(planet));
        });
        Assert.NotEmpty(Lines);
        obj.PositionState->Vt->GetVelocity(obj.PositionState, &velocity, Client.FrameTime);
        Assert.Equal(Vector3.Zero, velocity);
    }
}
