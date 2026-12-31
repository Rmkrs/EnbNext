using System.Runtime.CompilerServices;

namespace EnbNext.Engine;

/// <summary>The hash node retail embeds in every client effect at +4 (the effect derives from it; the list sentinels are
/// bare nodes): +0 its vtable, +4 the next node, +8 the previous node, +0x10 the effect (effect +0x14), +0x14 the id
/// (effect +0x18), +0x18 the flags (effect +0x1C): 1 the first node of its bucket, 2 the last, 0x18 and 0x40 set by the
/// insert, 0x20 delete the node when it is removed.</summary>
public class EnbEffectHashNode
{
    /// <summary>+4</summary>
    public EnbEffectHashNode? Next;
    /// <summary>+8</summary>
    public EnbEffectHashNode? Prev;
    /// <summary>+0xC: the effect's base constructor 006E6710 points it at the node itself.</summary>
    public EnbEffectHashNode? Self;
    /// <summary>+0x10: the effect the node stands for.</summary>
    public EnbEffectBase? Record;
    /// <summary>+0x14: the id.</summary>
    public uint Key;
    /// <summary>+0x18</summary>
    public uint HashFlags;

    /// <summary>vt+0 with 1 (the deleting destructor), which 007278F0 / 00741BB0 call for a node with flag 0x20: the node
    /// vtable 00B0005C (set by 006E6710) slot 0 = thunk 004052B8 -> 006ECBF0 (decompile): the destructor 006ECB20 (vtable
    /// 00AE7D54; with both +4 and +8 set, +8's +4 = +4, +4's +8 = +8, then both 0), then FreeMemory (dropping the node).
    /// A derived object gives its own.</summary>
    protected internal virtual void DeleteFromHash()
    {
        if (Next is not null && Prev is not null)
        {
            Prev.Next = Next;
            Next.Prev = Prev;
            Prev = null;
            Next = null;
        }
    }
}

/// <summary>The SClient effect hash at client +0x448: the node list (a head sentinel +0x448 whose +4 is the first node,
/// then a tail sentinel +0x454 whose next stays 0, as 00741BB0 walks it), the 257 buckets +0x460 (id % 0x101; a bucket
/// points at its first node, its nodes follow it in the list up to the one with flag 2), the node count +0x864 and the
/// used-bucket count +0x868.</summary>
public sealed class EnbSClientEffectHash
{
    /// <summary>0x101 buckets.</summary>
    public const int BucketCount = 0x101;

    /// <summary>+0x460: the buckets.</summary>
    [InlineArray(BucketCount)]
    public struct BucketArray
    {
        private EnbEffectHashNode? _first;
    }

    /// <summary>+0x448: the head sentinel.</summary>
    public readonly EnbEffectHashNode Head = new();
    /// <summary>+0x454: the tail sentinel.</summary>
    public readonly EnbEffectHashNode Tail = new();
    /// <summary>+0x460</summary>
    public BucketArray Buckets;
    /// <summary>+0x864: the nodes in the hash.</summary>
    public int Count;
    /// <summary>+0x868: the buckets in use.</summary>
    public int UsedBuckets;

    /// <summary>The empty list, as ClientBaseCtor 00726100 builds it: the registry's vtable 00B02DF4 at +0x444,
    /// ConstructClientRegistrySentinelList 0040794B(+0x444) (both sentinels' links 0, the tail +0x454 linked after the
    /// head +0x448, so the head's next is the tail, the tail's previous the head, the head's previous and the tail's next
    /// 0), the 0x101 buckets zeroed, +0x864 / +0x868 = 0.</summary>
    public EnbSClientEffectHash()
    {
        Head.Next = Tail;
        Tail.Prev = Head;
    }

    /// <summary>The insert part of SClientRegisterEffect 00727780 (thiscall), in the asm order: the node's id = the
    /// effect's +0x30; flags = old | 0x40, then old | 0x58; the bucket id % 0x101. An empty bucket: a node that is linked
    /// (next and previous set) is unlinked first, then linked after the head; flags |= 3, the bucket = the node, +0x868 +
    /// 1. Else the same unlink, then linked after the bucket's first node, which hands its flag 2 (last) to the node. Then
    /// +0x864 + 1. <see cref="Register"/> runs the whole of 00727780.</summary>
    public void Link(EnbEffectBase effect)
    {
        EnbEffectHashNode node = effect;
        node.Key = effect.Id;
        uint old = node.HashFlags;
        uint bucket = effect.Id % BucketCount;
        node.HashFlags = old | 0x40;
        node.HashFlags = old | 0x58;
        var first = Buckets[(int)bucket];
        if (first is null)
        {
            Unlink(node);
            node.Prev = Head;
            node.Next = Head.Next;
            if (Head.Next is not null) Head.Next.Prev = node;
            Head.Next = node;
            node.HashFlags |= 3;
            Buckets[(int)bucket] = node;
            UsedBuckets++;
        }
        else
        {
            Unlink(node);
            node.Prev = first;
            node.Next = first.Next;
            if (first.Next is not null) first.Next.Prev = node;
            first.Next = node;
            if ((first.HashFlags & 2) != 0)
            {
                first.HashFlags &= ~2u;
                node.HashFlags |= 2;
            }
        }
        Count++;
    }

    /// <summary>SClientRegisterEffect 00727780(effect, scene, camera) (client vt+0x48; thunk 00412B93): the insert
    /// (<see cref="Link"/>), then 006E74B0(scene) (thunk 0040BF50) and 006E6ED0(camera) (thunk 0040AAB5) on the effect.
    /// ProcessObjectToObjectEffectPacket 00735280 passes MainView +0x1354's vt+0x64 (the game scene) and vt+0x7C (the
    /// camera).</summary>
    public void Register(EnbEffectBase effect, EnbNext.RetailRender.IEnbSceneClass? scene, EnbNext.RetailRender.EnbRefCountClass? camera)
    {
        Link(effect);
        effect.SetScene(scene);
        effect.SetCamera(camera);
    }

    // The inline unlink both 00727780 branches and 007278F0 run: only a node with both links set is taken out.
    private static void Unlink(EnbEffectHashNode node)
    {
        if (node.Next is null || node.Prev is null) return;
        node.Prev.Next = node.Next;
        node.Next.Prev = node.Prev;
        node.Prev = null;
        node.Next = null;
    }

    // The bucket walk 00727AD0 and 007278F0 share: from the bucket's first node, next until the id, giving up at a
    // node with flag 2 (the bucket's last) that is not the id. The next link is read without a test, as retail.
    private EnbEffectHashNode? Lookup(uint id)
    {
        var node = Buckets[(int)(id % BucketCount)];
        if (node is null) return null;
        while (node.Key != id)
        {
            if ((node.HashFlags & 2) != 0) return null;
            node = node.Next!;
        }
        return node;
    }

    /// <summary>SClientFindLiveEffectById 00727AD0 (thiscall; client vt+0x50, thunk 00408FEE): the effect (+0x10) of
    /// the first node of the id in its bucket, or none.</summary>
    public EnbEffectBase? Find(uint id) => Lookup(id)?.Record;

    /// <summary>SClientUnregisterEffect 007278F0 (thiscall), in the asm order, for every node of the id: the result = its
    /// effect (+0x10). Not the bucket's first: with flag 2 it is cleared and the previous node gets 2. The first: flag 1
    /// cleared; not also the last -> the next node (0 unless it and its next and previous are set) becomes the bucket's
    /// and gets flag 1 (retail writes through it without a test); also the last -> flags 1 and 2 cleared, the bucket 0,
    /// +0x868 - 1. Then flags &amp;= ~0x18; without 0x20 the node is unlinked (when both links are set), with it deleted
    /// (vt+0(1)); +0x864 - 1; and the bucket is searched again. Returns the last effect, or none when the id was not
    /// there.</summary>
    public EnbEffectBase? Remove(uint id)
    {
        var node = Lookup(id);
        if (node is null) return null;
        while (true)
        {
            var record = node.Record;
            Take(node);
            node = Lookup(id);
            if (node is null) return record;
        }
    }

    /// <summary>One node out of the hash, as <see cref="Remove"/> does it and as the frame 00744260, the change of sector 00745750 and 00741BB0 have it inline
    /// (0074431A..007443CC): its flags go to its neighbours, then its links.</summary>
    public void Take(EnbEffectHashNode node)
    {
        if ((node.HashFlags & 1) == 0)
        {
            if ((node.HashFlags & 2) != 0)
            {
                node.HashFlags &= ~2u;
                var prev = node.Prev!;
                prev.HashFlags |= 2;
            }
        }
        else
        {
            uint flags = node.HashFlags;
            node.HashFlags = flags & ~1u;
            if ((flags & 2) == 0)
            {
                var next = node.Next;
                if (next is null || next.Next is null || next.Prev is null) next = null;
                Buckets[(int)(node.Key % BucketCount)] = next;
                (next!).HashFlags |= 1;
            }
            else
            {
                node.HashFlags = flags & ~3u;
                Buckets[(int)(node.Key % BucketCount)] = null;
                UsedBuckets--;
            }
        }
        uint last = node.HashFlags;
        node.HashFlags = last & ~0x18u;
        if ((last & 0x20) == 0) Unlink(node);
        else node.DeleteFromHash();
        Count--;
    }

    /// <summary>ProcessRemoveEffectPacket 00735D50 (thiscall on the 0x000F packet): the context's vt+0x50 (FindLiveEffectById)
    /// of the packet's +0xC id, a found effect MarkEffectTreeForRemoval 006E6E30; reported handled (1). Retail wraps this in a
    /// profiler scope (ProfilerEnterScope "RemoveEffectPacketClass::Process" / ProfilerLeaveScope) only while the profiler
    /// flag DAT_00C40488 is set; the port has no profiler, so the scope is not taken.</summary>
    public static bool ProcessRemoveEffectPacket(IEnbGameObjectClient context, uint effectId)
    {
        var effect = context.FindLiveEffectById(effectId);
        effect?.MarkTreeForRemoval();
        return true;
    }
}
