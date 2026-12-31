using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>What one question for a place may cost when objects hang on objects and every update keeps the state before it
/// (EnbPositionUpdateChecks.RefusesLink).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLinkQuestionTests(Xunit.Abstractions.ITestOutputHelper output) : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;
    private readonly IEnbFileFactory? _savedFiles = EnbClientGameObject.Files;
    private readonly List<int> _lines = [];
    private readonly List<EnbClientBase> _clients = [];

    private EnbClientBase NewClient()
    {
        EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);
        EnbClientGameObject.Files = new EnbRawFileFactory(Path.Combine(Path.GetTempPath(), "enb-no-such-folder"));
        var client = new EnbClientBase { FrameTime = 100000 };
        _clients.Add(client);
        return client;
    }

    public void Dispose()
    {
        foreach (var client in _clients) client.Destroy();
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbClientGameObject.Files = _savedFiles;
    }

    // The stack a main thread has; the questions go down it object by object.
    private static void Ends(Action work)
    {
        Exception? failure = null;
        var thread = new Thread(() => { try { work(); } catch (Exception e) { failure = e; } }, 1 << 20) { IsBackground = true };
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)), "it does not end");
        if (failure is not null) throw new InvalidOperationException(failure.Message, failure);
    }

    private static EnbClientGameObject Add(EnbClientBase client, uint id)
    {
        var obj = new EnbClientGameObject { ObjectId = id };
        client.ClientAddGameObject(obj);
        return obj;
    }

    // Packet 0x41 as its handler does it. In retail there is no question before it.
    private static bool Hang(EnbClientBase client, uint id, uint on, Vector3 offset, bool ask = true)
    {
        if (ask && EnbPositionUpdateChecks.RefusesLink(client, id, on)) return false;
        var obj = client.FindClientObjectByObjectId(id)!;
        var data = new EnbParentRelativeData { ParentObjectId = on, Offset = offset };
        switch (obj.PositionState->Vt->Kind(obj.PositionState))
        {
            case 8: EnbShipPositionState.HangOn(obj.PositionState, client, &data); break;
            case 4: EnbLocalPlayerPositionState.HangOn(obj.PositionState, &data, client); break;
            default:
                EnbPositionState.Delete(obj.PositionState);
                obj.PositionState = EnbShipPositionState.New(client, &data);
                break;
        }
        return true;
    }

    private static EnbAdvancedPositionalData Flight(uint time, int offset = 0) => new()
    {
        Time = time, Position = new(10, 20, 30), Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.3f), Speed = 0.05f, SpeedTarget = 0.05f,
        YawRate = 0.0003f, YawTarget = 1000f, TimeOffset = offset,
    };

    private static void Fly(EnbClientBase client, EnbClientGameObject obj, int offset = 0)
    {
        var data = Flight(client.FrameTime, offset);
        EnbPositionState.Delete(obj.PositionState);
        obj.PositionState = EnbShipPositionState.New(client.FrameTime, &data);
    }

    private static EnbMatrix3D Transform(EnbClientGameObject obj, uint time)
    {
        EnbMatrix3D m;
        obj.PositionState->Vt->GetTransform(obj.PositionState, &m, time);
        return m;
    }

    private static Vector3 Velocity(EnbClientGameObject obj, uint time)
    {
        Vector3 v;
        obj.PositionState->Vt->GetVelocity(obj.PositionState, &v, time);
        return v;
    }

    private static Vector3 Place(EnbMatrix3D m) => new(m.M14, m.M24, m.M34);

    // How many states are asked, as the port counts them: the sum over everything the object's state owns and asks.
    private static long Count(EnbClientBase client, EnbSpatialState* node)
    {
        if (node == null) return 0;
        if (node->Vt == EnbSpatialTransition.Table || node->Vt == EnbFixedSpatialTransition.Table)
            return Count(client, ((EnbSpatialTransition*)node)->Start) + Count(client, ((EnbSpatialTransition*)node)->End);
        if (node->Vt == EnbCubicSpatialTransition.Table)
            return Count(client, ((EnbCubicSpatialTransition*)node)->Start) + Count(client, ((EnbCubicSpatialTransition*)node)->End);
        if (node->Vt == EnbKeyframedSpatialState.ComponentTable)
            return 1 + Count(client, client.FindClientObjectByObjectId(((EnbComponentKey*)((EnbKeyframedSpatialState*)node)->Current)->PulledToObjectId));
        if (node->Vt == EnbParentRelativeSpatialState.Table) return 1 + Count(client, client.FindClientObjectByObjectId(((EnbParentRelativeSpatialState*)node)->ParentObjectId));
        return 1;
    }

    private static long Count(EnbClientBase client, EnbClientGameObject? obj)
        => obj is null ? 0 : obj.PositionState->Vt->Kind(obj.PositionState) is 3 or 4 or 8 or 0xB ? Count(client, ((EnbOwnedPositionState*)obj.PositionState)->State) : 1;

    // How many of them lie in one another, or ask from inside one another.
    private static int Depth(EnbClientBase client, EnbSpatialState* node)
    {
        if (node == null) return 0;
        if (node->Vt == EnbSpatialTransition.Table || node->Vt == EnbFixedSpatialTransition.Table)
            return 1 + Math.Max(Depth(client, ((EnbSpatialTransition*)node)->Start), Depth(client, ((EnbSpatialTransition*)node)->End));
        if (node->Vt == EnbParentRelativeSpatialState.Table) return 1 + Depth(client, client.FindClientObjectByObjectId(((EnbParentRelativeSpatialState*)node)->ParentObjectId));
        return 1;
    }

    private static int Depth(EnbClientBase client, EnbClientGameObject? obj)
        => obj is null ? 0 : obj.PositionState->Vt->Kind(obj.PositionState) is 3 or 4 or 8 or 0xB ? Depth(client, Node(obj)) : 1;

    private static EnbSpatialState* Node(EnbClientGameObject obj) => ((EnbOwnedPositionState*)obj.PositionState)->State;

    [Theory]
    [InlineData(5, false)]
    [InlineData(5, true)]
    [InlineData(40, false)]
    [InlineData(40, true)]
    public void AChainThatIsHungAgainAndAgainIsAskedInTime(int updates, bool fromBelow)
    {
        const uint n = 40;
        var client = NewClient();
        for (uint i = 1; i <= n; i++) Add(client, i);
        Fly(client, client.FindClientObjectByObjectId(1)!);
        Ends(() =>
        {
            for (int u = 0; u < updates; u++)
            {
                client.FrameTime += 20;
                // Those below are asked for as well: hung again from below, every link looks cheap when it is made.
                for (uint i = 2; i <= n; i++) Hang(client, fromBelow ? n + 2 - i : i, (fromBelow ? n + 2 - i : i) - 1, new Vector3(1 + u, 2, 3));
                for (uint i = 1; i <= n; i++) Assert.InRange(Count(client, client.FindClientObjectByObjectId(i)), 1, EnbPositionUpdateChecks.MostQuestions);
            }
            client.FrameTime += 20;
            for (uint i = 1; i <= n; i++)
            {
                var m = Transform(client.FindClientObjectByObjectId(i)!, client.FrameTime);
                Assert.True(float.IsFinite(m.M14 + m.M24 + m.M34));
            }
        });
        // Nobody was left behind: each hangs on the one before it.
        for (uint i = 2; i <= n; i++)
        {
            var node = Node(client.FindClientObjectByObjectId(i)!);
            if (node->Vt == EnbSpatialTransition.Table) node = ((EnbSpatialTransition*)node)->End;
            Assert.True(node->Vt == EnbParentRelativeSpatialState.Table);
            Assert.Equal((i - 1, (float)updates), (((EnbParentRelativeSpatialState*)node)->ParentObjectId, ((EnbParentRelativeSpatialState*)node)->Offset.X));
        }
        Assert.Empty(_lines);
    }

    [Fact]
    public void OneMadeAnewUnderItsIdIsAskedAsBefore()
    {
        const uint n = 40;
        var client = NewClient();
        for (uint i = 1; i <= n; i++) Add(client, i);
        Ends(() =>
        {
            for (uint i = n; i >= 2; i--)
            {
                // It goes and comes again after others were hung on it, and then hangs on the next one.
                if (i < n)
                {
                    client.RemoveGameObject(i)!.Destroy();
                    Add(client, i);
                }
                for (int u = 0; u < 5; u++)
                {
                    client.FrameTime += 5;
                    Assert.True(Hang(client, i, i - 1, new Vector3(1 + u, 2, 3)));
                }
                Assert.InRange(Count(client, client.FindClientObjectByObjectId(n)), 1, EnbPositionUpdateChecks.MostQuestions);
            }
            Transform(client.FindClientObjectByObjectId(n)!, client.FrameTime);
        });
        Assert.Empty(_lines);
    }

    // Wherever the limit falls in the chain: nobody is refused, one next to it no more than another.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NobodyIsLeftBehindInAChainThatIsShortEnough(bool fromBelow)
    {
        for (int sides = 2; sides <= 12; sides++)
            for (uint n = 3; n <= 60; n += 3)
            {
                var client = NewClient();
                for (uint i = 1; i <= n; i++) Add(client, i);
                for (int u = 0; u < sides; u++)
                    for (uint i = 2; i <= n; i++)
                    {
                        client.FrameTime++;
                        uint id = fromBelow ? n + 2 - i : i;
                        Assert.True(Hang(client, id, id - 1, new Vector3(1, u, 0)));
                    }
                Assert.InRange(Count(client, client.FindClientObjectByObjectId(n)), 1, EnbPositionUpdateChecks.MostQuestions);
            }
        Assert.Empty(_lines);
    }

    [Fact]
    public void AFormationIsRetailsToTheBit()
    {
        EnbClientBase asked = NewClient(), retail = NewClient();
        foreach (var client in new[] { asked, retail })
        {
            for (uint i = 1; i <= 13; i++) Add(client, i);
            Fly(client, client.FindClientObjectByObjectId(1)!, 200);
        }
        int differs = 0;
        for (int u = 0; u < 200; u++)
        {
            foreach (var client in new[] { asked, retail })
            {
                client.FrameTime += 50;
                if (u % 10 == 9)
                {
                    var data = Flight(client.FrameTime - 100, 200);
                    data.Position = new Vector3(10 + u, 20, 30);
                    var leader = client.FindClientObjectByObjectId(1)!;
                    if (client == asked) Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 1, null));
                    EnbShipPositionState.Update(leader.PositionState, client.FrameTime, &data);
                }
                // A hundred times in five seconds, then left alone for five.
                if (u < 100)
                    for (uint i = 2; i <= 13; i++) Assert.True(Hang(client, i, 1, new Vector3(i, u % 7, -(float)i), client == asked));
            }
            for (uint i = 1; i <= 13; i++)
            {
                var a = asked.FindClientObjectByObjectId(i)!;
                var b = retail.FindClientObjectByObjectId(i)!;
                Assert.Equal((Transform(b, retail.FrameTime), Velocity(b, retail.FrameTime)), (Transform(a, asked.FrameTime), Velocity(a, asked.FrameTime)));
                Assert.Equal(Count(retail, b), Count(asked, a));
                if (Count(asked, a) > 100) differs++;
            }
        }
        Assert.True(differs > 100);     // the old sides did pile up
        Assert.Empty(_lines);
    }

    // Ships in a formation some deep, each with an 0x41 every so many ms and the first with four updates a second and so many ms behind: as long as the sides that still run stay under the limit, nothing but retail's.
    [Theory]
    [InlineData(2, 1000, 50, 700, false)]
    [InlineData(3, 1000, 50, 0, false)]
    [InlineData(3, 1000, 50, 450, false)]
    [InlineData(3, 1000, 50, 700, false)]
    [InlineData(4, 2500, 50, 700, false)]
    // 1953 that run; one side more of either of the two is above the limit.
    [InlineData(2, 170, 170, -1, true)]
    public void SidesThatAreOverDoNotCount(uint deep, int every, int frame, int offset, bool isClose)
    {
        EnbClientBase asked = NewClient(), retail = NewClient();
        foreach (var client in new[] { asked, retail })
        {
            for (uint i = 1; i <= deep + 1; i++) Add(client, i);
            Fly(client, client.FindClientObjectByObjectId(1)!, Math.Max(offset, 0));
        }
        long most = 0, before = 0;
        for (int t = frame; t <= 30000; t += frame)
        {
            foreach (var client in new[] { asked, retail })
            {
                client.FrameTime += (uint)frame;
                // Without an offset below 0 the first one steers its own way.
                if (offset >= 0 && t % 250 == 0)
                {
                    var data = Flight(client.FrameTime - 100, offset);
                    data.Position = new Vector3(10 + t * 0.05f, 20, 30);
                    if (client == asked) Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 1, null));
                    EnbShipPositionState.Update(client.FindClientObjectByObjectId(1)!.PositionState, client.FrameTime, &data);
                }
                if (t % every != 0) continue;
                for (uint i = 2; i <= deep + 1; i++) Assert.True(Hang(client, i, i - 1, new Vector3(-10, t / every % 7, i), client == asked));
                if (client == retail) before = Math.Max(before, Count(client, client.FindClientObjectByObjectId(deep + 1)));
            }
            for (uint i = 1; i <= deep + 1; i++)
            {
                EnbClientGameObject a = asked.FindClientObjectByObjectId(i)!, b = retail.FindClientObjectByObjectId(i)!;
                Assert.Equal((Transform(b, retail.FrameTime), Velocity(b, retail.FrameTime)), (Transform(a, asked.FrameTime), Velocity(a, asked.FrameTime)));
                most = Math.Max(most, Count(retail, b));
            }
        }
        output.WriteLine($"SIDES {deep} deep every {every} ms, {offset} ms behind: {most} that run, {before} with those that are over");
        Assert.InRange(most, 2, EnbPositionUpdateChecks.MostQuestions);
        Assert.Equal(isClose, before > EnbPositionUpdateChecks.MostQuestions);
        if (isClose) Assert.Equal(1953, most);
        if (offset == 700 && deep == 3) Assert.Equal(1122, most);
        Assert.Empty(_lines);
    }

    [Fact]
    public void UpToTheLimitEvenASideThatIsOverStays()
    {
        var client = NewClient();
        for (uint i = 1; i <= 3; i++) Fly(client, Add(client, i));
        Assert.True(Hang(client, 2, 1, Vector3.UnitX) && Hang(client, 3, 2, Vector3.UnitX));
        client.FrameTime += 6000;
        var nodes = (nint)Node(client.FindClientObjectByObjectId(2)!) + ((nint)Node(client.FindClientObjectByObjectId(3)!) << 1);
        Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 3, 2));
        Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 2, 1));
        // One behind the time may still ask for a moment before its end.
        Assert.Equal(nodes, (nint)Node(client.FindClientObjectByObjectId(2)!) + ((nint)Node(client.FindClientObjectByObjectId(3)!) << 1));
        Assert.True(Node(client.FindClientObjectByObjectId(2)!)->Vt == EnbSpatialTransition.Table);
    }

    // More updates in one moment than the limit, each blended over the second the ship is behind.
    private static void PileUp(EnbClientBase client, EnbClientGameObject obj)
    {
        var data = Flight(client.FrameTime, 1000);
        data.Position = Place(Transform(obj, client.FrameTime));
        for (int i = 0; i <= EnbPositionUpdateChecks.MostQuestions; i++) EnbShipPositionState.Update(obj.PositionState, client.FrameTime, &data);
    }

    // What is over goes of all that are counted, so the one that is looked at keeps its own old side.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void WhatIsOverGoesOfAllThatAreCounted(uint many)
    {
        var client = NewClient();
        for (uint i = 1; i <= 4; i++) Fly(client, Add(client, i), 1000);
        client.FrameTime += 6000;
        Assert.True(Hang(client, 3, 2, Vector3.UnitX) && Hang(client, 2, 1, Vector3.UnitX));
        // Far more than the limit in one place, all of it over 6 s later, and nobody asked it since.
        if (many is 1 or 4) PileUp(client, client.FindClientObjectByObjectId(many)!);
        else for (int i = 0; i <= EnbPositionUpdateChecks.MostQuestions; i++) Hang(client, many, many - 1, Vector3.UnitX, ask: false);
        client.FrameTime += 6000;
        var middle = client.FindClientObjectByObjectId(2)!;
        Hang(client, 2, 1, Vector3.UnitY, ask: false);
        var node = Node(middle);
        Assert.True(Count(client, client.FindClientObjectByObjectId(Math.Max(many, 2))) > EnbPositionUpdateChecks.MostQuestions);
        // 4 is a new leader, that nobody asks yet.
        Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 2, many == 4 ? 4u : 1u));
        Assert.True(node->Vt == EnbSpatialTransition.Table && Node(middle) == node);
        Assert.Equal((client.FrameTime, client.FrameTime + 5000), (((EnbSpatialTransition*)node)->StartTime, ((EnbSpatialTransition*)node)->EndTime));
        Assert.InRange(Count(client, client.FindClientObjectByObjectId(3)), 3, 12);
        if (many != 2) Assert.True(Node(client.FindClientObjectByObjectId(many)!)->Vt != EnbSpatialTransition.Table);
        Assert.Empty(_lines);
    }

    // A link that only fits when what is over goes is known afterwards as every other.
    [Fact]
    public void TheLinkIsKnownAlsoWhenOldSidesWentForIt()
    {
        var client = NewClient();
        EnbClientGameObject leader = Add(client, 1), obj = Add(client, 2);
        Fly(client, leader);
        Fly(client, obj, 1000);
        client.FrameTime += 6000;
        PileUp(client, obj);
        client.FrameTime += 6000;
        Assert.True(Count(client, obj) > EnbPositionUpdateChecks.MostQuestions);
        Assert.False(obj.IsAsker);
        Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 2, 1));
        Assert.True(obj.IsAsker && leader.IsAsked);
        Assert.Equal(1, Count(client, obj));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(4)]
    public void TheOldSideBecomesAFlightFromWhereTheObjectIs(int kind)
    {
        var client = NewClient();
        EnbClientGameObject leader = Add(client, 1), obj = Add(client, 2);
        Fly(client, leader);
        if (kind == 4)
        {
            var data = Flight(client.FrameTime);
            EnbPositionState.Delete(obj.PositionState);
            obj.PositionState = EnbLocalPlayerPositionState.New(client.FrameTime, &data);
        }
        else Fly(client, obj, 3000);
        client.FrameTime += 7000;
        // One deeper every time; 1 ms apart, so none is over.
        int updates = 0;
        while (updates < 1040 && Depth(client, obj) < EnbPositionUpdateChecks.MostDepth)
        {
            client.FrameTime++;
            Assert.True(Hang(client, 2, 1, new Vector3(5, updates++ % 50, 1)));
            Transform(obj, client.FrameTime);
        }
        Assert.InRange(updates, 190, 200);
        Assert.Equal(EnbPositionUpdateChecks.MostDepth, Depth(client, obj));
        client.FrameTime += 3;
        uint now = client.FrameTime;
        if (kind == 8) Assert.True(((EnbShipPositionState*)obj.PositionState)->Vt->GetTimeOffset((EnbShipPositionState*)obj.PositionState, now) > 1000);
        var before = (Transform(obj, now), Velocity(obj, now));
        Assert.NotEqual(Vector3.Zero, before.Item2);
        Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 2, 1));
        Assert.Equal(1, Count(client, obj));
        Assert.Equal(before, (Transform(obj, now), Velocity(obj, now)));
        if (kind == 4) Assert.True(((EnbLocalPlayerPositionState*)obj.PositionState)->Newest == null);
        Assert.True(Hang(client, 2, 1, new Vector3(5, 3, 1)));
        Assert.Equal(3, Count(client, obj));
        Assert.Equal(before, (Transform(obj, now), Velocity(obj, now)));
        // It goes on from there: 10 ms later it is 10 ms farther, and 10 more for a ship whose offset runs down with the time.
        var next = Transform(obj, now + 10);
        Assert.InRange((Place(next) - Place(before.Item1) - before.Item2 * (kind == 8 ? 20 : 10)).Length(), 0f, 0.2f);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ThoseThatAskItGiveUpTheirOldSidesWhereTheyAre()
    {
        var client = NewClient();
        for (uint i = 1; i <= 12; i++) Add(client, i);
        Fly(client, client.FindClientObjectByObjectId(1)!);
        for (uint i = 2; i <= 12; i++) Assert.True(Hang(client, i, i - 1, new Vector3(3, 0, 0)));
        client.FrameTime += 6000;
        // Each on its second side, from below: with 12 that would be 4094 questions.
        int cut = 0;
        for (uint i = 12; i >= 2; i--)
        {
            client.FrameTime += 400;
            uint now = client.FrameTime;
            var shown = Enumerable.Range(1, 12).Select(k => (Transform(client.FindClientObjectByObjectId((uint)k)!, now), Velocity(client.FindClientObjectByObjectId((uint)k)!, now))).ToArray();
            var ends = Enumerable.Range(2, 11).Select(k => (nint)End(client, (uint)k)).ToArray();
            Assert.False(EnbPositionUpdateChecks.RefusesLink(client, i, i - 1));
            for (int k = 0; k < 12; k++)
            {
                var obj = client.FindClientObjectByObjectId((uint)k + 1)!;
                var over = (EnbSpatialTransition*)Node(obj);
                if (Node(obj)->Vt == EnbSpatialTransition.Table && over->StartTime == now)
                {
                    cut++;
                    // One that asks it, still to the same end, and there when it would have been: 5 s after its own update.
                    Assert.True(k + 1 > i);
                    Assert.Equal(((nint)End(client, (uint)k + 1), now - 400 * ((uint)k + 1 - i) + 5000), (ends[k - 1], over->EndTime));
                }
                Assert.Equal(shown[k], (Transform(obj, now), Velocity(obj, now)));
            }
            Assert.True(Hang(client, i, i - 1, new Vector3(4, 0, 0), ask: false));
            for (uint k = 1; k <= 12; k++) Assert.InRange(Count(client, client.FindClientObjectByObjectId(k)), 1, EnbPositionUpdateChecks.MostQuestions);
        }
        Assert.True(cut > 0);
        Assert.Empty(_lines);
    }

    private static EnbSpatialState* End(EnbClientBase client, uint id)
    {
        var node = Node(client.FindClientObjectByObjectId(id)!);
        return node->Vt == EnbSpatialTransition.Table ? ((EnbSpatialTransition*)node)->End : null;
    }

    [Fact]
    public void UpdatesWithoutALinkPileUpAsWell()
    {
        var client = NewClient();
        EnbClientGameObject ship = Add(client, 1), part = Add(client, 2), simple = Add(client, 3), planet = Add(client, 4);
        Fly(client, ship, 2000);
        client.FrameTime += 6000;
        uint now = client.FrameTime;
        var flight = Flight(now, 2000);
        flight.Position = Place(Transform(ship, now));
        var pulled = new EnbComponentPositionalData { Time = now, Orientation = Quaternion.Identity, PullSpeed = 1f };
        var straight = new EnbSimplePositionalData { Time = now, Orientation = Quaternion.Identity, Velocity = Vector3.UnitX };
        EnbPositionState.Delete(part.PositionState);
        part.PositionState = EnbComponentPositionState.New(&pulled, client.Address);
        EnbPositionState.Delete(simple.PositionState);
        simple.PositionState = EnbSimplePositionState.New(&straight);
        long most = 0;
        for (int i = 0; i < 3000; i++)
        {
            foreach (uint id in new uint[] { 1, 2, 3 }) Assert.False(EnbPositionUpdateChecks.RefusesLink(client, id, null));
            EnbShipPositionState.Update(ship.PositionState, now, &flight);
            EnbComponentPositionState.Update(part.PositionState, &pulled, client.Address);
            EnbSimplePositionState.Update(simple.PositionState, &straight);
            foreach (var obj in new[] { ship, part, simple })
            {
                long count = Count(client, obj);
                Assert.Equal(count, Depth(client, obj));        // each in the next
                Assert.InRange(count, 2, EnbPositionUpdateChecks.MostDepth);
                most = Math.Max(most, count);
            }
        }
        Assert.Equal(EnbPositionUpdateChecks.MostDepth, most);
        // A planet's old state goes at once, whatever it was.
        var orbit = new EnbPlanetPositionalData { OrbitedObjectId = 1 };
        EnbPositionState.Delete(planet.PositionState);
        planet.PositionState = EnbPlanetPositionState.New(&orbit, client.Address);
        var node = Node(planet);
        for (int i = 0; i < 2000 && Count(client, ship) < EnbPositionUpdateChecks.MostDepth - 1; i++) EnbShipPositionState.Update(ship.PositionState, now, &flight);
        Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 4, 1));
        Assert.True(Node(planet) == node);
        // The first link of a ship that has to give up its old sides for it is known as well.
        Assert.False(ship.IsAsker);
        Assert.True(Hang(client, 1, 3, Vector3.UnitX));
        Assert.True(ship.IsAsker && simple.IsAsked && Node(planet) == node);
        Assert.InRange(Count(client, ship), 3, EnbPositionUpdateChecks.MostQuestions);
        Assert.Empty(_lines);
    }

    [Fact]
    public void ThePlayersNewestMovementGoesWithTheOldState()
    {
        var client = NewClient();
        var player = Add(client, 1);
        var data = Flight(client.FrameTime);
        EnbPositionState.Delete(player.PositionState);
        player.PositionState = EnbLocalPlayerPositionState.New(client.FrameTime, &data);
        var state = (EnbLocalPlayerPositionState*)player.PositionState;
        int gone = 0;
        for (int i = 0; i < 5000; i++)
        {
            Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 1, null));
            // The node it points at is freed with the rest.
            Assert.Equal(i > 0 && Count(client, player) == 1, state->Newest == null);
            if (state->Newest == null) gone++;
            EnbLocalPlayerPositionState.Update(player.PositionState, &data, client.FrameTime);
            Assert.True(state->Newest == End(client, 1));
        }
        Assert.Equal(25, gone);         // every 200th
        Assert.Empty(_lines);
    }

    [Fact]
    public void AnObjectThatHasNoPartInItChangesNothing()
    {
        var client = NewClient();
        for (uint i = 1; i <= 5; i++) Add(client, i);
        Assert.True(Hang(client, 2, 1, Vector3.UnitX));
        // Above the limit, as only a state that was not asked about can be.
        for (int i = 0; i < 1100; i++) Hang(client, 2, 1, Vector3.UnitX, ask: false);
        Assert.True(Hang(client, 4, 3, Vector3.UnitX) && Hang(client, 4, 3, Vector3.UnitX));
        Assert.Equal(4, Count(client, client.FindClientObjectByObjectId(4)));
        Assert.True(Hang(client, 5, 4, Vector3.UnitX));
        // 4 is asked by 5 now, so those that ask are looked at; 2 is not among those that ask 4.
        Assert.True(Hang(client, 4, 3, Vector3.UnitX));
        Assert.Equal((6L, 7L, 2202L), (Count(client, client.FindClientObjectByObjectId(4)), Count(client, client.FindClientObjectByObjectId(5)), Count(client, client.FindClientObjectByObjectId(2))));
        Assert.Empty(_lines);
    }

    [Fact]
    public void OnlyWhatAsksAnotherIsLookedAt()
    {
        var client = NewClient();
        for (uint i = 1; i <= 300; i++) Fly(client, Add(client, i), 200);
        client.FrameTime += 1000;
        uint[] Askers()
        {
            var ids = new List<uint>();
            for (var obj = client.FirstAsker; obj is not null; obj = obj.NextAsker) ids.Add(obj.ObjectId);
            return [.. ids.Order()];
        }
        Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 1, null));
        Assert.Empty(Askers());
        for (uint i = 2; i <= 6; i++) Assert.True(Hang(client, i, 1, Vector3.UnitX) && Hang(client, i, 1, Vector3.UnitX));
        Assert.Equal([2u, 3, 4, 5, 6], Askers());
        // One is destroyed, one is out of the registry, one flies on by itself: all between two that stay.
        EnbClientGameObject four = client.FindClientObjectByObjectId(4)!, five = client.FindClientObjectByObjectId(5)!;
        client.RemoveGameObject(4);
        client.RemoveGameObject(5);
        five.Destroy();
        Fly(client, client.FindClientObjectByObjectId(3)!);
        Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 1, null));
        Assert.Equal([2u, 6], Askers());
        four.Destroy();
        Assert.True(Hang(client, 6, 2, Vector3.UnitX));
        Assert.Equal([2u, 6], Askers());
        // Who is asked is known, and forgotten when nobody asks any more; nobody walks for the others.
        bool IsAsked(uint id) => client.FindClientObjectByObjectId(id)!.IsAsked;
        Assert.Equal((true, true, false, false), (IsAsked(1), IsAsked(2), IsAsked(6), IsAsked(7)));
        Fly(client, client.FindClientObjectByObjectId(6)!);
        EnbPositionUpdateChecks.RefusesLink(client, 7, null);
        Assert.Equal([2u, 6], Askers());
        EnbPositionUpdateChecks.RefusesLink(client, 2, 1);
        Assert.Equal((true, false), (IsAsked(1), IsAsked(2)));
        Assert.Equal([2u], Askers());
        // One that goes is let go at once, wherever it is in the list.
        for (uint i = 7; i <= 10; i++) Assert.True(Hang(client, i, 1, Vector3.UnitX));
        Assert.Equal([2u, 7, 8, 9, 10], Askers());
        foreach (uint gone in new uint[] { 10, 8 })
        {
            var obj = client.RemoveGameObject(gone)!;
            Assert.Equal((false, null), (obj.IsAsker, obj.NextAsker));
            obj.Destroy();
        }
        Assert.Equal([2u, 7, 9], Askers());
        for (uint i = 7; i <= 10; i++)
            if (client.FindClientObjectByObjectId(i) is null) Fly(client, Add(client, i), 200);
            else Fly(client, client.FindClientObjectByObjectId(i)!);
        EnbPositionUpdateChecks.RefusesLink(client, 1, null);
        Assert.Equal([2u], Askers());
        // One that is not there yet: when it comes, those that asked for it count.
        Assert.False(client.AsksMissing);
        Assert.True(Hang(client, 6, 777, Vector3.UnitX));
        Assert.True(client.AsksMissing);
        Fly(client, Add(client, 777), 200);
        Assert.False(EnbPositionUpdateChecks.RefusesLink(client, 777, null));
        Assert.Equal((true, false), (IsAsked(777), client.AsksMissing));

        // Updates of three hundred ships make no garbage, with a hundred that hang on others.
        for (uint i = 201; i <= 300; i++) Assert.True(Hang(client, i, i - 100, Vector3.UnitX));
        void Round()
        {
            for (uint i = 7; i <= 200; i++) EnbPositionUpdateChecks.RefusesLink(client, i, null);
            for (uint i = 201; i <= 300; i++) EnbPositionUpdateChecks.RefusesLink(client, i, i - 100);
        }
        Round();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10; i++) Round();
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        Assert.Empty(_lines);
    }

    [Fact]
    public void ALinkThatIsStillTooMuchIsRefused()
    {
        const uint most = EnbPositionUpdateChecks.MostDepth;
        var client = NewClient();
        for (uint i = 1; i <= most + 2; i++) Add(client, i);
        // One hangs on the next up to the limit: the first asks nobody.
        for (uint i = 2; i <= most; i++) Assert.True(Hang(client, i, i - 1, Vector3.UnitX));
        Assert.Equal((most, (int)most), (Count(client, client.FindClientObjectByObjectId(most)), Depth(client, client.FindClientObjectByObjectId(most))));
        var last = client.FindClientObjectByObjectId(most + 1)!;
        var state = last.PositionState;
        Assert.False(Hang(client, most + 1, most, Vector3.UnitX));
        Assert.True(last.PositionState == state);
        Assert.Equal([0], _lines);
        Assert.True(Hang(client, most + 1, most - 1, Vector3.UnitX));
        // The first may not hang on another: the last would ask one more than the limit. Its state stays.
        var first = client.FindClientObjectByObjectId(1)!;
        state = first.PositionState;
        Assert.False(Hang(client, 1, most + 2, Vector3.UnitX));
        Assert.True(first.PositionState == state);
        Assert.Equal([0, 0], _lines);
        // Nor may one in the middle go from its leader to one with a long chain; it gives up nothing for a link that is refused.
        var middle = client.FindClientObjectByObjectId(100)!;
        var node = Node(middle);
        for (uint i = 3001; i <= 3120; i++) Add(client, i);
        for (uint i = 3002; i <= 3120; i++) Assert.True(Hang(client, i, i - 1, Vector3.UnitX));
        Assert.False(Hang(client, 100, 3120, Vector3.UnitX));
        Assert.True(Node(middle) == node);
        Assert.Equal([0, 0, 0], _lines);
        Assert.True(Hang(client, 100, 3001, Vector3.UnitX));
        // An object that nobody asks has no part in it.
        Assert.True(Hang(client, most + 2, 1, Vector3.UnitX));
        // The longest chain there can be, on the stack of a main thread.
        Ends(() => Assert.True(float.IsFinite(Transform(client.FindClientObjectByObjectId(most)!, client.FrameTime).M14)));
    }

    // Few questions, but one in another: 3 hung on 2 once and has flown by itself since. For the link of 2 it gives up its old sides.
    [Fact]
    public void OneThatAsksItFromTooDeepGivesUpItsOldSides()
    {
        const uint last = 23;
        var client = NewClient();
        for (uint i = 1; i <= last; i++) Fly(client, Add(client, i), 1000);
        client.FrameTime += 6000;
        for (uint i = 5; i <= last; i++) Assert.True(Hang(client, i, i - 1, Vector3.UnitX));
        Assert.True(Hang(client, 3, 2, Vector3.UnitX));
        EnbClientGameObject three = client.FindClientObjectByObjectId(3)!, two = client.FindClientObjectByObjectId(2)!;
        var data = Flight(client.FrameTime, 1000);
        data.Position = Place(Transform(three, client.FrameTime));
        while (Depth(client, three) < EnbPositionUpdateChecks.MostDepth - 10) EnbShipPositionState.Update(three.PositionState, client.FrameTime, &data);
        Assert.InRange(Count(client, three), EnbPositionUpdateChecks.MostDepth - 10, EnbPositionUpdateChecks.MostQuestions / 2 - 100);
        Assert.InRange(Depth(client, client.FindClientObjectByObjectId(last)), 20, 60);
        var node = Node(three);
        Assert.True(Hang(client, 2, last, Vector3.UnitX));
        Assert.True(Node(three) != node);
        Assert.InRange(Depth(client, three), 1, EnbPositionUpdateChecks.MostDepth);
        Assert.InRange(Depth(client, two), 20, 70);
        Assert.Empty(_lines);
    }

    private static nint s_leaf;

    private static void NoteTheStack(EnbSpatialState* node, uint time, Vector3* position, Quaternion* orientation, Vector3* velocity, float* speed, Vector3* turnRate, bool ahead)
    {
        int here = 0;
        s_leaf = (nint)(&here);
        if (position != null) *position = Vector3.Zero;
        if (orientation != null) *orientation = Quaternion.Identity;
        if (velocity != null) *velocity = Vector3.Zero;
    }

    // As deep as it may be, a question leaves three quarters of the 1.5 MB a thread has, also in code that is not optimized yet.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TheDeepestQuestionTakesAQuarterOfTheStackAtTheMost(int kind)
    {
        var client = NewClient();
        for (uint i = 1; i <= EnbPositionUpdateChecks.MostDepth; i++) Add(client, i);
        var first = client.FindClientObjectByObjectId(1)!;
        var straight = new EnbSimplePositionalData { Time = client.FrameTime, Orientation = Quaternion.Identity, Velocity = Vector3.UnitX };
        EnbPositionState.Delete(first.PositionState);
        first.PositionState = EnbSimplePositionState.New(&straight);
        var leaf = Node(first);
        if (kind == 1) for (uint i = 2; i <= EnbPositionUpdateChecks.MostDepth; i++) Assert.True(Hang(client, i, i - 1, Vector3.UnitX));
        else if (kind == 2)
            for (uint i = 2; i <= EnbPositionUpdateChecks.MostDepth; i++)
            {
                // Pulled to the one before: a step of its key asks that one, which steps on for it.
                var data = new EnbComponentPositionalData { Time = client.FrameTime, Orientation = Quaternion.Identity, PullSpeed = 1f, PulledToObjectId = i - 1 };
                Assert.False(EnbPositionUpdateChecks.RefusesLink(client, i, i - 1));
                var obj = client.FindClientObjectByObjectId(i)!;
                EnbPositionState.Delete(obj.PositionState);
                obj.PositionState = EnbComponentPositionState.New(&data, client.Address);
            }
        else
            for (int i = 1; i < EnbPositionUpdateChecks.MostDepth; i++)
                ((EnbOwnedPositionState*)first.PositionState)->State = EnbSpatialTransition.New(Node(first), EnbSimpleSpatialState.New(&straight), client.FrameTime, client.FrameTime + 9000);
        var last = kind != 0 ? client.FindClientObjectByObjectId(EnbPositionUpdateChecks.MostDepth)! : first;
        if (kind != 2) Assert.Equal(EnbPositionUpdateChecks.MostDepth, Depth(client, last));
        EnbSpatialStateVt noting = *leaf->Vt;
        noting.Sample = &NoteTheStack;
        var saved = leaf->Vt;
        leaf->Vt = &noting;
        s_leaf = 0;
        EnbMatrix3D m;
        last.PositionState->Vt->GetTransform(last.PositionState, &m, client.FrameTime + (kind == 2 ? 30000u : 1u));
        leaf->Vt = saved;
        nint used = (nint)(&m) - s_leaf;
        output.WriteLine($"{used} bytes for {EnbPositionUpdateChecks.MostDepth}");
        Assert.InRange(used, 1, 0x180000 / 4);
    }
}
