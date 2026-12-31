using System.Buffers.Binary;
using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The sorting renderer's globals: the sorting list 00C0B728 (head 00C0B72C, tail 00C0B730), the free list
/// 00C0B700 (head 00C0B704, tail 00C0B708; 00984B60 pushes at the head), the batch 00C076F0 (0x1000 nodes) and its
/// counters.</summary>
public sealed class EnbSortingRenderer
{
    /// <summary>00C0B728: the nodes in descending view-space depth (node +0x294), equal depths oldest first.</summary>
    public EnbSortingNodeList List = new();
    /// <summary>00C0B700: the nodes drawn and released, reused by 00982C50 from the head.</summary>
    public EnbSortingNodeList FreeList = new();
    /// <summary>00C076F0: 0x1000 node pointers.</summary>
    public EnbSortingNode?[] Batch = new EnbSortingNode?[0x1000];
    /// <summary>00C0B6F8.</summary>
    public int BatchCount;
    /// <summary>00C0B6F4.</summary>
    public int BatchVertexTotal;
    /// <summary>00C0B710.</summary>
    public int BatchPolygonTotal;
    /// <summary>00C0B724.</summary>
    public int Word724;
    /// <summary>00BBB5D0: the byte 00983410 puts in 00BB9C40 (EnbDX8Wrapper.DevicePresent) for its draws; 1 in the image
    /// (its writers are not traced).</summary>
    public bool BatchDevicePresent = true;
    /// <summary>00C0B714 (capacity 00C0B71C): per batched triangle the batch index of its node; reallocated at the
    /// needed size when too small, never shrunk.</summary>
    public EnbHeapSimpleVec<uint> TriangleNodes;
    /// <summary>00C0B734 (capacity 00C0B718): per batched triangle its depth key.</summary>
    public EnbHeapSimpleVec<float> TriangleDepths;
    /// <summary>00C0B6F0 (capacity 00C0B6FC, in triangles of 6 bytes): per batched triangle its three indices into the
    /// dynamic VB.</summary>
    public EnbHeapSimpleVec<ushort> TriangleIndices;
    /// <summary>00C0B73C (capacity 00C0B738): per vertex of the node being copied its depth.</summary>
    public EnbHeapSimpleVec<float> VertexDepths;
    /// <summary>00C076E8 (capacity 00C0B70C): per batched triangle the 8-byte record {index 0, 1, 2, node index} (low to
    /// high word), sorted with the depth keys.</summary>
    public EnbHeapSimpleVec<ulong> TriangleRecords;

    /// <summary>00984820 (called by the device shutdown 00921DA0 at 00921E6D): each node of the sorting list, then each of the free list,
    /// unlinked from the head, its state's references released (00984A20) and freed; then the scratch arrays freed: the vertex depths,
    /// the triangle depths, the node indices, 00C076EC (nothing in the image fills it), the indices and the entries.</summary>
    public void Shutdown()
    {
        foreach (var list in (ReadOnlySpan<EnbSortingNodeList>)[List, FreeList])
        {
            while (list.Head is { } node)
            {
                EnbSortingNodeList.Unlink(node);
                node.DestroyState();
            }
        }
        VertexDepths.Free();
        TriangleDepths.Free();
        TriangleNodes.Free();
        TriangleIndices.Free();
        TriangleRecords.Free();
    }

    /// <summary>00983410's sort (asm 00983892..009839F5): nothing for n &lt;= 1; k = the number of i &lt; n-1 with
    /// keys[i] &lt;= keys[i+1]; all in order: nothing; k &lt; n/3: the first n/2 swapped with the last (both arrays), then
    /// the insertion sort when k &gt; 0; otherwise k &lt; 0x32: the insertion sort; else the quicksort 00984CE0(records,
    /// keys, 0, n-1). Each 8-byte entry moves with its key.</summary>
    public static void SortKeys(Span<float> keys, Span<ulong> records, int n)
    {
        if (n <= 1) return;
        int k = 0;
        for (int i = 0; i < n - 1; i++)
            if (keys[i] <= keys[i + 1]) k++;
        if (k + 1 == n) return;
        if (k < n / 3)
        {
            for (int lo = 0, hi = n - 1, c = n / 2; c > 0; c--, lo++, hi--)
            {
                (records[lo], records[hi]) = (records[hi], records[lo]);
                (keys[lo], keys[hi]) = (keys[hi], keys[lo]);
            }
            if (k != 0) InsertionSort(keys, records, n);
        }
        else if (k < 0x32) InsertionSort(keys, records, n);
        else QuickSort(records, keys, 0, n - 1);
    }

    // 00983410's insertion sort: each key moves down while it is below the one before it or unordered with it (FCOM,
    // TEST AH,1), stopping at index 0; stable.
    private static void InsertionSort(Span<float> keys, Span<ulong> records, int n)
    {
        for (int i = 1; i < n; i++)
        {
            float key = keys[i];
            ulong record = records[i];
            int j = i;
            while (!(key >= keys[j - 1]))
            {
                keys[j] = keys[j - 1];
                records[j] = records[j - 1];
                j--;
                if (j == 0) break;
            }
            keys[j] = key;
            records[j] = record;
        }
    }

    /// <summary>00984CE0(records, keys, lo, hi) (asm 00984CE0..00984E82): while hi - lo &gt; 8: pivot = keys[hi]; i = lo-1,
    /// j = hi; repeat { i up (stop at hi) while keys[i] is below the pivot or unordered; j down (stop at 0, not lo) while
    /// keys[j] is above it; swap i and j } until j &lt;= i; the last swap undone, i swapped with hi; the left part
    /// (lo, i-1) recursed when i-1 &gt; lo; lo = i+1, return when hi &lt;= lo. Then an insertion sort of lo..hi moving
    /// each key down while it is below the one before it or unordered, stopping at lo.</summary>
    public static void QuickSort(Span<ulong> records, Span<float> keys, int lo, int hi)
    {
        while (hi - lo > 8)
        {
            float pivot = keys[hi];
            int i = lo - 1, j = hi;
            ulong savedRecord;
            float savedKey;
            while (true)
            {
                do
                {
                    i++;
                    if (i >= hi) break;
                } while (!(keys[i] >= pivot));
                do
                {
                    j--;
                    if (j <= 0) break;
                } while (keys[j] > pivot);
                savedRecord = records[i];
                records[i] = records[j];
                records[j] = savedRecord;
                savedKey = keys[i];
                keys[i] = keys[j];
                keys[j] = savedKey;
                if (j <= i) break;
            }
            records[j] = records[i];
            records[i] = records[hi];
            records[hi] = savedRecord;
            keys[j] = keys[i];
            keys[i] = keys[hi];
            keys[hi] = savedKey;
            if (i - 1 > lo) QuickSort(records, keys, lo, i - 1);
            lo = i + 1;
            if (hi <= lo) return;
        }
        for (int i = lo + 1; i < hi + 1; i++)
        {
            float key = keys[i];
            ulong record = records[i];
            int j = i;
            while (!(key >= keys[j - 1]))
            {
                keys[j] = keys[j - 1];
                records[j] = records[j - 1];
                j--;
                if (j == lo) break;
            }
            keys[j] = key;
            records[j] = record;
        }
    }

    /// <summary>SortingRendererFlush 00984120: the view (cache 00BFFE8C, or the identity on 0x80000) and the world (00BFFE4C,
    /// or the identity on 0x40000) saved as transposing copies (saved[0..3] = cache[0], [4], [8], [12], ...), so the
    /// restore through 00511E00, which transposes again, puts each cache back exactly; the list's head, until it is empty, unlinked from its owner (00984AC0's
    /// cases, inlined with 00984BC0 / 00984C50) and, with +0x260 and +0x258 both in {1, 3}, batched (up to 0x1000, the totals 00C0B6F4 / 00C0B710 summed; beyond that
    /// only released by 00983300 and kept off the free list), otherwise drawn at once (ApplyNodeState, the triangle list
    /// 00925460 from +0x298 / +0x29A / +0x29C / +0x29E, ReleaseLiveState 00984740, ReleaseNodeReferences 00983300, then
    /// pushed at the head of the free list 00C0B700 by 00984B60); the batch drawn (00983410); the index and
    /// stream 0 buffers cleared (00924EC0(0, 0), 00924E20(0, 0)), 00C0B724 = 0; the staging cursors reset
    /// (EnbDynamicIBResetCursors 00951A70(0), EnbDynamicVBResetCursors 00950CA0(0)); the saved view (2) and world (0x100)
    /// passed to the cached SetTransform 00511E00, which transposes them into the caches (cache plus dirty, no device
    /// call). 00444160 closes the profiler scope and is not ported.</summary>
    public void Flush(EnbDX8Wrapper dx8)
    {
        var view = (dx8.Dirty & EnbDX8DirtyMask.ViewIdentity) != 0 ? Matrix4x4.Identity : Matrix4x4.Transpose(dx8.View);
        var world = (dx8.Dirty & EnbDX8DirtyMask.WorldIdentity) != 0 ? Matrix4x4.Identity : Matrix4x4.Transpose(dx8.World);
        while (List.Head is { } node)
        {
            EnbSortingNodeList.Unlink(node);
            if (node.StateWord260 is 1 or 3 && node.StateWord258 is 1 or 3)
            {
                if (BatchCount < 0x1000)
                {
                    Batch[BatchCount++] = node;
                    BatchVertexTotal += node.VertexCount;
                    BatchPolygonTotal += node.PolygonCount;
                }
                else ReleaseNodeReferences(dx8, node);
            }
            else
            {
                ApplyNodeState(dx8, node);
                dx8.DrawTriangleList(node.StartIndex, node.PolygonCount, node.MinIndex, node.VertexCount);
                ReleaseLiveState(dx8);
                ReleaseNodeReferences(dx8, node);
                FreeList.PushHead(node);
            }
        }
        DrawSortedBatch(dx8);
        dx8.SetIndexBuffer((EnbIndexBufferClass?)null, 0);
        dx8.SetVertexBuffer((EnbVertexBufferClass?)null, 0);
        Word724 = 0;
        EnbDynamicIBAccess.ResetCursors(false);
        EnbDynamicVBAccess.ResetCursors(false);
        dx8.SetTransformCached(2, view);
        dx8.SetTransformCached(0x100, world);
    }

    /// <summary>EnbSortingInsertTriangles 00982C50(sphere, indexStart, triCount, minVertex, vertexCount): with
    /// EnbTriangleSortingEnabled 00BB9644 clear, EnbDX8DrawTriangleList 00925460 at once. Otherwise 00993350(the low 16
    /// of triCount, the low 16 of vertexCount) (00982C94..00982CB4: the renderer statistics 00C0B7A0 / 00C0B7DC), then a node: the free list's head
    /// unlinked (00984AC0), or a new one (00983270); the live state snapshot into it (00982F00(node +0xC,
    /// &amp;EnbDX8CachedShader)); the sphere to +0x27C..+0x288; the words +0x298 indexStart, +0x29C minVertex, +0x29A
    /// triCount, +0x29E vertexCount; M = 008E5FFC(node world +0x1D8, node view +0x218); the sphere centre through
    /// 008E5971 with M to +0x28C..+0x294; then the node linked into 00C0B728 in front of the first node whose depth
    /// (+0x294) is less than its own, else at the tail.</summary>
    public void InsertTriangles(EnbDX8Wrapper dx8, bool triangleSorting, in EnbSphereClass sphere, int indexStart, int triCount, ushort minVertex, int vertexCount)
    {
        if (!triangleSorting)
        {
            dx8.DrawTriangleList(indexStart, triCount, minVertex, vertexCount);
            return;
        }
        dx8.RecordSortedStatistics(triCount & 0xFFFF, vertexCount & 0xFFFF);
        EnbSortingNode node;
        if (FreeList.Head is { } free)
        {
            EnbSortingNodeList.Unlink(free);
            node = free;
        }
        else node = new EnbSortingNode();
        dx8.CaptureStateBlock(node.State);
        node.Sphere = sphere;
        node.StartIndex = (ushort)indexStart;
        node.MinIndex = minVertex;
        node.PolygonCount = (ushort)triCount;
        node.VertexCount = (ushort)vertexCount;
        var m = EnbD3DXMath.MatrixMultiply(node.State.World, node.State.View);
        var centre = EnbD3DXMath.Vec3Transform(sphere.Center, m);
        node.ViewCenter = new Vector3(centre.X, centre.Y, centre.Z);
        for (var p = List.Head; p is not null; p = p.Next)
        {
            if (p.ViewCenter.Z < node.ViewCenter.Z)
            {
                EnbSortingNodeList.InsertBefore(node, p);
                return;
            }
        }
        List.AddTail(node);
    }

    /// <summary>00984120's state steps for a node drawn at once: the bound IB's and stream VBs' engine references released
    /// (00950E10 ib+8, 0094F020 vb+0x10), 00982F00(&amp;EnbDX8CachedShader, node +0xC), EnbDX8DirtyMask = 0xFFFFFFFF, then
    /// the now-bound IB's and VBs' engine references added (00950E00, 0094F010).</summary>
    public static void ApplyNodeState(EnbDX8Wrapper dx8, EnbSortingNode node)
    {
        ReleaseEngineRefs(dx8);
        dx8.AssignStateBlock(node.State);
        dx8.Dirty = (EnbDX8DirtyMask)0xFFFFFFFF;
        dx8.IndexClass?.AddEngineRef();
        dx8.StreamClass(0)?.AddEngineRef();
        dx8.StreamClass(1)?.AddEngineRef();
    }

    /// <summary>00984740: the bound IB's and VBs' engine references released (00950E10, 0094F020), then the live stream
    /// VBs, IB, material and stage textures (below caps +0x124) released and cleared.</summary>
    public static void ReleaseLiveState(EnbDX8Wrapper dx8)
    {
        ReleaseEngineRefs(dx8);
        dx8.ReleaseBoundState();
    }

    // The engine references of the bound IB (00950E10) and stream VBs (0094F020).
    private static void ReleaseEngineRefs(EnbDX8Wrapper dx8)
    {
        dx8.IndexClass?.ReleaseEngineRef();
        dx8.StreamClass(0)?.ReleaseEngineRef();
        dx8.StreamClass(1)?.ReleaseEngineRef();
    }

    /// <summary>00983300(node): the node's references released (-1; vt+0 at 0) and
    /// cleared: the stream VBs +0x26C / +0x270 and the IB +0x274, the material +0x10 and the textures from +0x14 below
    /// caps +0x124.</summary>
    public static void ReleaseNodeReferences(EnbDX8Wrapper dx8, EnbSortingNode node)
    {
        var state = node.State;
        for (int stream = 0; stream < 2; stream++)
        {
            state.StreamClasses[stream]?.ReleaseRef();
            state.StreamClasses[stream] = null;
            state.StreamBuffers[stream] = null;
        }
        state.IndexClass?.ReleaseRef();
        state.IndexClass = null;
        state.IndexBuffer = null;
        if (state.Material is { } material) material.ReleaseRef();
        state.Material = null;
        for (int stage = 0; stage < dx8.Caps!.MaxTextureStages; stage++)
        {
            if (state.Textures[stage] is { } texture) texture.ReleaseRef();
            state.Textures[stage] = null;
        }
    }

    /// <summary>DAT_00B12F4C: 1/3 as a float (0x3EAAAAAB).</summary>
    public const float OneThird = 0.33333334f;

    /// <summary>00983410, the batched sorted draw: nothing with an empty batch. The scratch arrays grown to the triangle
    /// total 00C0B710; a dynamic VB access (type 2, FVF 0x252, the vertex total 00C0B6F4) locked; per batched node b:
    /// M = transpose(008E5FFC(world +0x1D8, view +0x218)) (008E60DF), and for each of its +0x29E vertices from its CPU VB
    /// (+0x26C, +0x18) at (+0x278 + +0x264 + +0x29C) * 0x2C the depth ((M[9]*y + M[10]*z) + M[8]*x) + M[11] (asm
    /// 0098361C..00983654) and the 0x2C bytes copied on; for each of its +0x29A triangles (CPU IB +0x274, +0x14, from
    /// +0x298 + +0x268) the indices less +0x29C, the depth ((d2 + d1) + d0) * DAT_00B12F4C (asm 0098370B..0098372F), the
    /// node index b, and the indices plus the vertices copied so far; then +0x29C = the vertices copied before the node.
    /// Unlocked; the records built, sorted with the depths (SortKeys); a dynamic IB access (type 2, 3 per triangle)
    /// filled from the sorted records; 00924FF0(ib, 0), 00924F60(vb), EnbDX8ApplyDirtyState 009254A0; 00BB9C40 saved and
    /// set to 00BBB5D0; per run of equal node index 00983BF0(node +0xC) and EnbDX8DrawTriangleList 00925460(first*3,
    /// count, +0x29C, +0x29E); every batched node released (00983300) and pushed at the free list's head (00984B60
    /// inlined); 00C0B6F8, 00C0B710 and 00C0B6F4 zeroed; 00BB9C40 restored; the IB access retired, then the VB access.
    /// With no triangles the first entry of 00C076E8 is read all the same, as retail reads it.</summary>
    public void DrawSortedBatch(EnbDX8Wrapper dx8)
    {
        if (BatchCount == 0) return;
        int n = BatchPolygonTotal;
        TriangleNodes.UninitialisedGrow(n);
        TriangleDepths.UninitialisedGrow(n);
        TriangleIndices.UninitialisedGrow(n * 3);
        var vb = new EnbDynamicVBAccess(dx8, 2, 0x252, (ushort)BatchVertexTotal);
        var dest = vb.Lock();
        int triangle = 0, copied = 0;
        for (int b = 0; b < BatchCount; b++)
        {
            var node = Batch[b]!;
            var state = node.State;
            int vertexCount = node.VertexCount;
            VertexDepths.UninitialisedGrow(vertexCount);
            var source = state.StreamClasses[0]!.SystemVertices!;
            int first = state.IndexBaseVertex + state.DynamicBaseVertex + node.MinIndex;
            var m = Matrix4x4.Transpose(EnbD3DXMath.MatrixMultiply(state.World, state.View));
            float m8 = m[2, 0], m9 = m[2, 1], m10 = m[2, 2], m11 = m[2, 3];
            for (int v = 0; v < vertexCount; v++)
            {
                var vertex = source.AsSpan((first + v) * 0x2C, 0x2C);
                float x = BinaryPrimitives.ReadSingleLittleEndian(vertex);
                float y = BinaryPrimitives.ReadSingleLittleEndian(vertex[4..]);
                float z = BinaryPrimitives.ReadSingleLittleEndian(vertex[8..]);
                float py = m9 * y;
                float pz = m10 * z;
                float depth = py + pz;
                float px = m8 * x;
                depth += px;
                depth += m11;
                VertexDepths[v] = depth;
                vertex.CopyTo(dest[((copied + v) * 0x2C)..]);
            }
            var indices = state.IndexClass!.SystemIndices!;
            int at = node.StartIndex + state.IndexStart;
            ushort min = node.MinIndex, rebase = (ushort)copied;
            for (int t = 0; t < node.PolygonCount; t++, triangle++, at += 3)
            {
                ushort i0 = (ushort)(indices[at] - min), i1 = (ushort)(indices[at + 1] - min), i2 = (ushort)(indices[at + 2] - min);
                float depth = VertexDepths[i2] + VertexDepths[i1];
                depth += VertexDepths[i0];
                depth *= OneThird;
                TriangleDepths[triangle] = depth;
                TriangleNodes[triangle] = (uint)b;
                TriangleIndices[triangle * 3] = (ushort)(i0 + rebase);
                TriangleIndices[triangle * 3 + 1] = (ushort)(i1 + rebase);
                TriangleIndices[triangle * 3 + 2] = (ushort)(i2 + rebase);
            }
            node.MinIndex = rebase;
            copied += vertexCount;
        }
        vb.Unlock();
        TriangleRecords.UninitialisedGrow(n);
        for (int t = 0; t < n; t++)
            TriangleRecords[t] = TriangleIndices[t * 3] | (ulong)TriangleIndices[t * 3 + 1] << 16
                | (ulong)TriangleIndices[t * 3 + 2] << 32 | (ulong)(ushort)TriangleNodes[t] << 48;
        SortKeys(TriangleDepths.Span, TriangleRecords.Span, n);
        var ib = new EnbDynamicIBAccess(dx8, 2, (ushort)(n * 3));
        var target = ib.Lock();
        for (int t = 0; t < n; t++)
        {
            ulong record = TriangleRecords[t];
            target[t * 3] = (ushort)record;
            target[t * 3 + 1] = (ushort)(record >> 16);
            target[t * 3 + 2] = (ushort)(record >> 32);
        }
        ib.Unlock();
        dx8.SetDynamicIndexBuffer(ib, 0);
        dx8.SetDynamicVertexBuffer(vb);
        dx8.ApplyDirtyState();
        bool devicePresent = dx8.DevicePresent;
        dx8.DevicePresent = BatchDevicePresent;
        int current = (ushort)(TriangleRecords[0] >> 48), count = 1, start = 0;
        for (int t = 1; t < n; t++)
        {
            int owner = (ushort)(TriangleRecords[t] >> 48);
            if (owner != current)
            {
                DrawRun(dx8, Batch[current]!, start, count);
                count = 0;
                current = owner;
                start = t;
            }
            count++;
        }
        if (count != 0) DrawRun(dx8, Batch[current]!, start, count);
        for (int b = 0; b < BatchCount; b++)
        {
            var node = Batch[b]!;
            ReleaseNodeReferences(dx8, node);
            FreeList.PushHead(node);
        }
        BatchCount = 0;
        BatchPolygonTotal = 0;
        BatchVertexTotal = 0;
        dx8.DevicePresent = devicePresent;
        ib.Retire();
        vb.Retire();
    }

    // One run of 00983410: 00983BF0(node +0xC), then EnbDX8DrawTriangleList(first*3, count, +0x29C, +0x29E).
    private static void DrawRun(EnbDX8Wrapper dx8, EnbSortingNode node, int first, int count)
    {
        dx8.ApplySortGroupState(node.State);
        dx8.DrawTriangleList(first * 3, count, node.MinIndex, node.VertexCount);
    }
}
