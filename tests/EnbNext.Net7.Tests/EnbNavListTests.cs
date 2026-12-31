using System.Collections.Immutable;
using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The way over the navigation points (nav_list_builder.cpp).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class EnbNavListTests
{
    private readonly List<(uint Text, int Line)> _reports = [];
    private EnbSClient _client = null!;
    private EnbNavigationRoute _route = null!;

    private void With(Action body) => Rig.With(rig =>
    {
        var saved = EnbRetailReport.DiagnosticManager;
        EnbRetailReport.DiagnosticManager = (_, _, _, line, format, argument) => _reports.Add((argument.Text == null ? argument.Address : format, line));
        _client = new() { FrameTime = 1000 };
        _route = new(_client);
        try { body(); }
        finally
        {
            _route.Destroy();
            _client.Destroy();
            EnbRetailReport.DiagnosticManager = saved;
        }
    });

    private sealed class Placed(EnbClientBase client, uint id, Vector3 at, float radius) : EnbClientGameObject(client, 0, id)
    {
        public Vector3 At = at;
        public float Size = radius;
        public override Vector3 GetPosition() => At;
        public override float GetDistanceRadius() => Size;
    }

    private Placed Add(uint id, Vector3 at, float? seen = null, int type = 1, bool onMap = true, float radius = 0f)
    {
        var obj = new Placed(_client, id, at, radius);
        _client.AddGameObject(obj);
        if (seen is { } range) EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(obj.Address, true), range, 0, type, 0);
        if (onMap) EnbStarMapObjectPresentation.FindOrCreate(obj, true);
        _reports.Clear();
        return obj;
    }

    private Placed Add(uint id, float at, float? seen = null, int type = 1, bool onMap = true, float radius = 0f) => Add(id, new Vector3(at, 0f, 0f), seen, type, onMap, radius);

    private uint[] Ids => _route.List.Ids.Entries.ToArray();

    [Fact]
    public void TheListKnowsItsCurrentOne()
    {
        EnbObjectIdList list = default;
        list.Construct();
        Assert.Equal((uint.MaxValue, false, false), (list.CurrentId, list.IsAtLast, list.Contains(0, false)));
        Assert.False(list.SetCurrent(0));
        Assert.Equal((-1, true), (list.Current, list.IsAtLast)); // as retail counts it
        foreach (uint id in (uint[])[7, 8, 9]) list.Ids.Append(id);
        Assert.Equal((uint.MaxValue, false), (list.CurrentId, list.IsAtLast));
        Assert.Equal((true, false), (list.Contains(7, false), list.Contains(7, true))); // none is the current one: none is ahead
        Assert.True(list.SetCurrent(1));
        Assert.Equal((8u, false), (list.CurrentId, list.IsAtLast));
        Assert.Equal((false, true, true, false, true), (list.Contains(7, true), list.Contains(8, true), list.Contains(9, true), list.Contains(6, true), list.Contains(7, false)));
        EnbObjectIdList copy = default;
        copy.ConstructCopy(&list);
        Assert.True(list.SetCurrent(2));
        Assert.Equal((9u, true, 8u), (list.CurrentId, list.IsAtLast, copy.CurrentId));
        Assert.False(list.SetCurrent(3));
        Assert.False(list.SetCurrent(uint.MaxValue));
        Assert.Equal(-1, list.Current);
        list.Clear();
        Assert.Equal((0, 0, 3), (list.Current, list.Ids.Count, copy.Ids.Count));
        Assert.True(list.Ids.First != copy.Ids.First);
        list.Destruct();
        copy.Destruct();
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void OnLandItIsBothEnds() => With(() =>
    {
        var from = Add(1, 0f);
        var to = Add(2, 1000f);
        Assert.True(_route.SetEnds(from, to));
        Assert.Equal([1u, 2u], Ids);
        Assert.True(_route.SetEnds(from, to)); // begun anew
        Assert.Equal((2, 2), (Ids.Length, _route.Version1C));
        Assert.True(_route.SetEnds(from, null));
        Assert.Empty(Ids);
        Assert.Empty(_reports);
        Assert.True(_route.SetEnds(null, to));
        Assert.Equal([(0x00B9EBD8u, 0x96)], _reports);
        Assert.Equal((0, 4), (Ids.Length, _route.Version1C));
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WithoutAStartOrAnEndItIsEmpty() => With(() =>
    {
        var from = Add(1, 0f);
        var to = Add(2, 1000f);
        Assert.True(_route.Build(0f, from, to)); // no navigation point: only that
        Assert.Equal([2u], Ids);
        _route.List.SetCurrent(5);
        Assert.True(_route.Build(0f, from, null));
        Assert.Equal((0, 0, 2), (Ids.Length, _route.List.Current, _route.Version1C));
        Assert.Empty(_reports);
        Assert.True(_route.Build(0f, null, to));
        Assert.Equal([(0x00B9EEA4u, 0xA4)], _reports);
        Assert.Empty(Ids);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItGoesOverThePointsThatAreSeenFromTheOneBefore() => With(() =>
    {
        var from = Add(1, 0f, 5000f); // that the start is a navigation point itself changes nothing
        var end = Add(4, 30f, 11f);
        Add(2, 10f, 11f);
        var third = Add(3, 20f, 11f);
        Assert.True(_route.Build(0f, from, end));
        Assert.Equal([2u, 3u, 4u], Ids);
        // What sees further needs fewer; its own size counts, and that of the end.
        Assert.True(_route.Build(9.5f, from, end));
        Assert.Equal([3u, 4u], Ids);
        from.Size = 9.5f;
        Assert.True(_route.Build(0f, from, end));
        Assert.Equal([3u, 4u], Ids);
        from.Size = 0f;
        end.Size = 9.5f;
        Assert.True(_route.Build(0f, from, end));
        Assert.Equal([2u, 4u], Ids);
        end.Size = 0f;
        // Just as far as it is seen is too far; then the range is 1, 2, ...: at 1 all are within reach again.
        EnbNavigationData.FindOrCreate(third.Address, false)->Signature = 10f;
        Assert.True(_route.Build(0f, from, end));
        Assert.Equal([2u, 3u, 4u], Ids);
        // Without the points between, the range is doubled until the end is seen: from 1 on, or from what it was.
        EnbNavigationData.Delete(third.Address);
        Add(5, 15f, 0f, 2); // of another type
        Add(6, 15f, 20f, onMap: false);
        Assert.True(_route.Build(0f, from, end));
        Assert.Equal([2u, 4u], Ids);
        Assert.Empty(_reports);
        Assert.Equal(6, _route.Version1C);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheRangeIsDoubledUntilTheEndIsSeen() => With(() =>
    {
        var from = Add(1, 0f);
        var end = Add(9, 100f, 0f);
        var way = Add(2, 40f, 0f);
        // 40 is seen at 64 when it begins with 1, and 100 from 40 too.
        Assert.True(_route.Build(0f, from, end));
        Assert.Equal([2u, 9u], Ids);
        Assert.True(_route.Build(-3f, from, end));
        Assert.Equal([2u, 9u], Ids);
        // From 51 it is 102: the end is seen at once.
        Assert.True(_route.Build(51f, from, end));
        Assert.Equal([9u], Ids);
        // What is reached first is told of a shorter way, which begins anew nowhere.
        way.At = new(50f, 80f, 0f);
        Assert.True(_route.Build(95f, from, end));
        Assert.Equal([2u, 9u], Ids);
        Assert.Empty(_reports);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AShorterWayTakesThePlaceOfTheOneFoundFirst() => With(() =>
    {
        var from = Add(1, 0f);
        var end = Add(9, new Vector3(30f, 0f, 0f), 11f);
        Add(2, new Vector3(20f, 15f, 0f), 26f); // seen from the start, 25 away
        Add(3, new Vector3(20f, 0f, 0f), 21f); // seen from the start, 20 away
        end.Size = 8f; // seen from both: 18.03 and 10
        Assert.True(_route.Build(0f, from, end));
        Assert.Equal([3u, 9u], Ids);
        // Of two that are as long the one found first stays; the client has the newest object first.
        Add(4, new Vector3(20f, 0f, 0f), 21f);
        Assert.True(_route.Build(0f, from, end));
        Assert.Equal([4u, 9u], Ids);
    });

    /// <summary>Points at random: the way as recorded while the planner of the client before the port found the same.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItIsTheWayFoundBefore() => With(() =>
    {
        var random = new Random(264);
        var points = new Placed[24];
        for (uint i = 0; i < points.Length; i++) points[i] = Add(i + 1, Vector3.Zero, i == 0 ? null : 0f);
        int longer = 0;
        for (int round = 0; round < 300; round++)
        {
            float range = random.Next(0, 4) * 10f, size = random.Next(0, 5);
            for (int i = 0; i < points.Length; i++)
            {
                points[i].At = new(random.Next(-200, 200), random.Next(-200, 200), random.Next(-50, 50));
                float seen = random.Next(10, 70);
                if (i != 0) EnbNavigationData.FindOrCreate(points[i].Address, false)->Signature = seen;
            }
            points[0].Size = size;
            int end = random.Next(1, points.Length);
            Assert.True(_route.Build(range, points[0], points[end]));
            NextFixed.Is(Ids);
            if (Ids.Length > 2) longer++;
        }
        Assert.True(longer > 30, $"{longer}");
        Assert.Empty(_reports);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItsCopyHasAllOfIt() => With(() =>
    {
        var from = Add(1, 0f);
        var end = Add(4, 30f, 11f);
        Add(2, 10f, 11f);
        Add(3, 20f, 11f);
        var other = new EnbNavigationRoute(_client);
        _route.Build(0f, from, end);
        _route.List.SetCurrent(1);
        other.SetEnds(from, null);
        other.Clear();
        other.Assign(_route);
        Assert.Equal((3u, 1, 1), (other.List.CurrentId, other.Version1C, _route.Version1C));
        Assert.Equal(Ids, other.List.Ids.Entries.ToArray());
        _route.Clear();
        Assert.Equal(3, other.List.Ids.Count);
        other.Destroy();
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void WhatIsNowhereIsReportedAndEndsTheSearch() => With(() =>
    {
        var from = Add(1, 0f);
        var end = Add(4, 30f, 11f);
        var second = Add(2, 10f, 11f);
        Add(3, 20f, 11f);
        second.At = new(float.NaN, 0f, 0f);
        Assert.True(_route.Build(0f, from, end));
        Assert.DoesNotContain(2u, Ids);
        Assert.Contains((0x00B7EAFCu, 0x12B), _reports);
        _reports.Clear();
        second.At = new(10f, 0f, 0f);
        end.At = new(0f, float.PositiveInfinity, 0f);
        Assert.False(_route.Build(0f, from, end));
        Assert.Equal([(0x00B9EEB0u, 0x116)], _reports);
        _reports.Clear();
        end.At = new(30f, 0f, 0f);
        from.Size = float.NaN;
        Assert.False(_route.Build(0f, from, end));
        Assert.Equal([(0x00B9EEA4u, 0x115)], _reports);
        _reports.Clear();
        from.Size = 0f;
        end.At = new(3e38f, 0f, 0f); // the square of it is no number any more: never within reach
        Assert.False(_route.Build(0f, from, end));
        Assert.Equal([(0x00B9EEB0u, 0x1AC)], _reports);
        Assert.Empty(Ids);
        _reports.Clear();
        end.At = new(30f, 0f, 0f);
        Assert.True(_route.Build(float.NaN, from, end)); // seen at once, as the x87 compares
        Assert.Equal([4u], Ids);
        Assert.Empty(_reports);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AHundredLeaveNothing() => With(() =>
    {
        var from = Add(1, 0f);
        var end = Add(50, 400f, 11f);
        for (uint i = 0; i < 40; i++) Add(2 + i, 10f * i, 11f);
        uint before = 0;
        for (int round = 0; round < 102; round++)
        {
            var route = new EnbNavigationRoute(_client);
            Assert.True(route.Build(0f, from, end));
            Assert.True(route.List.Ids.Count > 30);
            route.Destroy();
            uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
            if (round == 1) before = used;
            else if (round > 1) Assert.Equal(before, used);
        }
        EnbAllocations.None(20, () => _route.Build(0f, from, end));
    });
}
