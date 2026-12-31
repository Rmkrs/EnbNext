using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The way from an object to another over the navigation points (0x20 bytes, vtable 00B0626C over <see cref="EnbObjectIdList"/>; nav_list_builder.cpp 00B9EE4C). The radar has two: the one the
/// star map shows and the one of the warp. The way does not have the start in it. <para>Not as in retail: the start or the end at no place (not finite) is reported and there is no way, a navigation
/// point at no place is left out, and what is still too far when the range has become infinite is given up; retail's search never ends there. Reports that cannot come are left out: its lines 0xC3,
/// 0x113 to 0x116, 0x152, 0x1A5, 0x1A6, 0x1A9, 0x1AC and 0x1C8 test for a client, a start and an end that are always there, and for a link to the start, which is never made.</para></summary>
public sealed unsafe class EnbNavigationRoute
{
    private const uint File = 0x00B9EE4C;

    /// <summary>+4 and +0x14.</summary>
    public EnbObjectIdList List;

    /// <summary>+0x18: the client.</summary>
    private readonly EnbSClient _client18;

    /// <summary>+0x1C: one more each time the list begins anew; who draws it sees by it that it is another.</summary>
    public int Version1C { get; private set; }

    /// <summary>RadarObjectIdCollectionCtor (client).</summary>
    public EnbNavigationRoute(EnbSClient client)
    {
        _client18 = client;
        List.Construct();
    }

    /// <summary>007B7C60.</summary>
    public void Destroy() => List.Destruct();

    /// <summary>vt+4, 007B81E0.</summary>
    public void Clear()
    {
        List.Clear();
        Version1C++;
    }

    /// <summary>Its operator =, inline in 007BD980: all of the other one, its version too.</summary>
    public void Assign(EnbNavigationRoute right)
    {
        fixed (EnbObjectIdList* from = &right.List)
        {
            List.Ids.Assign(&from->Ids);
            List.Current = from->Current;
        }
        Version1C = right.Version1C;
    }

    /// <summary>007B7C80(from, to) (RET 8): on land, both of them and nothing between. Always true. No end: an empty one; no start: reported (line 0x96), and empty.</summary>
    public bool SetEnds(EnbClientGameObject? from, EnbClientGameObject? to)
    {
        Clear();
        if (to == null) return true;
        if (from == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9EBD8, File, 0x96);
            return true;
        }
        List.Ids.Append(from.ObjectId);
        List.Ids.Append(to.ObjectId);
        return true;
    }

    /// <summary>NavigationRoutePlannerBuildRoute 007B7EF0(range, from, to) (RET 0xC): the shortest way whose steps are all within reach; <paramref name="range"/>, how far the player sees, is doubled
    /// until there is one. An end that is no navigation point: only that. No end: an empty one; no start: reported (line 0xA4), and empty; both true.</summary>
    public bool Build(float range, EnbClientGameObject? from, EnbClientGameObject? to)
    {
        Clear();
        if (to == null) return true;
        if (from == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9EEA4, File, 0xA4);
            return true;
        }
        if (EnbNavigationData.FindOrCreate(to.Address, false) == null)
        {
            List.Ids.Append(to.ObjectId);
            return true;
        }
        while (true)
        {
            EnbHeapVector<NodeRef> points = default;
            points.Construct();
            bool found = false, placed = FindPoints(ref points, from, to, range);
            if (placed)
            {
                Link(ref points, from.GetDistanceRadius(), range);
                found = Solve(ref points, ref List.Ids);
            }
            foreach (var point in points.Entries)
            {
                point.Node->Links.Destruct();
                NodePool.Free(point.Node);
            }
            points.Destruct();
            if (found) return true;
            if (!placed) return false;
            if (float.IsPositiveInfinity(range))
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B9EEB0, File, 0x1AC);
                return false;
            }
            range = range > 0f ? range + range : 1f;
        }
    }

    /// <summary>A step from a point to another (8 bytes).</summary>
    private struct Step
    {
        public Node* To;
        public float Distance;
    }

    /// <summary>A point of the search (0x24 bytes).</summary>
    private struct Node
    {
        /// <summary>+0: retail has the object here and asks it for its place each time; it does not move meanwhile.</summary>
        public uint Id;
        public Vector3 Place;
        /// <summary>+4: from how far it is seen.</summary>
        public float Range;
        /// <summary>+8.</summary>
        public EnbHeapVector<Step> Links;
        /// <summary>+0x18: how far it is from the start on the shortest way known.</summary>
        public float Cost;
        /// <summary>+0x20: the one before it on that way; the next free one while it is in the pool.</summary>
        public Node* Previous;
    }

    private struct NodeRef
    {
        public Node* Node;
    }

    /// <summary>The pool 00BE8738 of the points: blocks of 16, never given back.</summary>
    private static class NodePool
    {
        private const int NodesInABlock = 16;
        private static int s_lock;       // 00BE8748
        private static Node* s_free;     // 00BE8738
        private static void** s_blocks;  // 00BE873C: +0 of a block is the one before it

        /// <summary>AllocateNavigationRouteNode 007B96A0, and the point's constructor. Not in retail: without memory the lock is given back, and the free list is as it was.</summary>
        public static Node* Allocate(uint id, Vector3 place, float range)
        {
            Node* node;
            EnbTextureLoader.Acquire(ref s_lock); // 009CEFF0
            try
            {
                node = s_free;
                if (node == null)
                {
                    void** before = s_blocks;
                    s_blocks = (void**)EnbRetailHeap.AllocateMemory((uint)(sizeof(void*) + NodesInABlock * sizeof(Node)));
                    *s_blocks = before;
                    node = s_free = (Node*)(s_blocks + 1);
                    for (int i = 0; i < NodesInABlock; i++) node[i].Previous = node + i + 1;
                    node[NodesInABlock - 1].Previous = null;
                }
                s_free = node->Previous;
            }
            finally { Volatile.Write(ref s_lock, 0); }
            *node = new Node { Id = id, Place = place, Range = range };
            return node;
        }

        /// <summary>007B9780.</summary>
        public static void Free(Node* node)
        {
            EnbTextureLoader.Acquire(ref s_lock);
            node->Previous = s_free;
            s_free = node;
            Volatile.Write(ref s_lock, 0);
        }
    }

    private static bool IsPlace(Vector3 place, float range) =>
        float.IsFinite(place.X) && float.IsFinite(place.Y) && float.IsFinite(place.Z) && float.IsFinite(range);

    /// <summary>NavigationRouteBuilderPopulateCandidateNodes 007B8210(points, from, range, to) (RET 0x10; raw): the start, the end, then every navigation point of type 1 that the star map knows. The end
    /// is seen from its own size further. An entry without an object is reported (00B7EAFC, line 0x12B).</summary>
    private bool FindPoints(ref EnbHeapVector<NodeRef> points, EnbClientGameObject from, EnbClientGameObject to, float range)
    {
        var place = from.GetPosition();
        if (!IsPlace(place, from.GetDistanceRadius()))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9EEA4, File, 0x115);
            return false;
        }
        points.Append(new NodeRef { Node = NodePool.Allocate(from.ObjectId, place, range) });
        float seen = to.GetDistanceRadius() + EnbNavigationData.FindOrCreate(to.Address, false)->Signature;
        place = to.GetPosition();
        if (!IsPlace(place, seen))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9EEB0, File, 0x116);
            return false;
        }
        points.Append(new NodeRef { Node = NodePool.Allocate(to.ObjectId, place, seen) });
        for (var node = _client18.GameObjects.First; node != null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            if (node.NodeObject is not { } obj)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B7EAFC, File, 0x12B);
                continue;
            }
            if (obj == to) continue;
            var data = EnbNavigationData.FindOrCreate(obj.Address, false);
            if (data == null || data->Value10 != 1 || EnbStarMapObjectPresentation.FindOrCreate(obj, false) == null) continue;
            place = obj.GetPosition();
            if (!IsPlace(place, data->Signature))
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B7EAFC, File, 0x12B);
                continue;
            }
            points.Append(new NodeRef { Node = NodePool.Allocate(obj.ObjectId, place, data->Signature) });
        }
        return true;
    }

    /// <summary>NavigationRouteSearchInitialize 007B8510(points, radius, range) (RET 0xC; raw), with 00832010 (raw) for two of them: there is a step to a point that is seen from where one is, by its own
    /// range, the size of who goes and the range tried. None from the end, none to the start.</summary>
    private static void Link(ref EnbHeapVector<NodeRef> points, float radius, float range)
    {
        for (int i = 0; i < points.Count; i++)
        {
            var one = points.First[i].Node;
            for (int j = i + 1; j < points.Count; j++)
            {
                var other = points.First[j].Node;
                float x = one->Place.X - other->Place.X, y = one->Place.Y - other->Place.Y, z = one->Place.Z - other->Place.Z;
                float square = z * z + x * x + y * y;
                float toOne = one->Range + radius + range, toOther = other->Range + radius + range;
                // As the x87 compares: what is no number is seen.
                bool oneSeen = !(square >= toOne * toOne), otherSeen = !(square >= toOther * toOther);
                float distance = MathF.Sqrt(square);
                if (i != 1 && otherSeen) one->Links.Append(new Step { To = other, Distance = distance });
                if (i != 0 && oneSeen) other->Links.Append(new Step { To = one, Distance = distance });
            }
        }
    }

    /// <summary>NavigationRouteSearchTrySolve 007B8880(points, result) (RET 8; raw): from the start on, all that can be reached by one more step, until there are no new ones. One that was reached before
    /// is only told of a shorter way; those behind it are not gone through again, so the way is not always the shortest. False when the end was not reached.</summary>
    private static bool Solve(ref EnbHeapVector<NodeRef> points, ref EnbHeapVector<uint> result)
    {
        Node* from = points.First[0].Node, to = points.First[1].Node;
        EnbHeapVector<NodeRef> next = default, now = default;
        next.Construct();
        now.Construct();
        now.Append(new NodeRef { Node = from });
        while (now.Count != 0)
        {
            foreach (var entry in now.Entries)
            {
                var node = entry.Node;
                foreach (ref var step in node->Links.Entries)
                {
                    float cost = node->Cost + step.Distance;
                    if (step.To->Previous == null)
                    {
                        step.To->Previous = node;
                        step.To->Cost = cost;
                        next.Append(new NodeRef { Node = step.To });
                    }
                    else if (cost < step.To->Cost)
                    {
                        step.To->Previous = node;
                        step.To->Cost = cost;
                    }
                }
            }
            (next, now) = (now, next);
            next.Clear();
        }
        // Retail puts each in front of those it has.
        for (var node = to; node->Previous != null; node = node->Previous) result.Append(node->Id);
        result.Entries.Reverse();
        next.Destruct();
        now.Destruct();
        return result.Count != 0;
    }
}
