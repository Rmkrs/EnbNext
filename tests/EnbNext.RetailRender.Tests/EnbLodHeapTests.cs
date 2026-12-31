namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbLodHeapTests
{
    private static EnbLodHeapEntry[] Heap(params float[] keys)
    {
        var heap = new EnbLodHeapEntry[keys.Length + 1];
        for (int i = 0; i < keys.Length; i++) heap[i + 1] = new EnbLodHeapEntry { Key = keys[i] };
        return heap;
    }

    [Fact]
    public void GrowHeapsOnlyGrows()
    {
        var (dec, inc, cap) = (EnbPredictiveLodOptimizer.DecrementHeap, EnbPredictiveLodOptimizer.IncrementHeap, EnbPredictiveLodOptimizer.HeapCapacity);
        try
        {
            EnbPredictiveLodOptimizer.HeapCapacity = 0;
            EnbPredictiveLodOptimizer.GrowHeaps(3);
            Assert.Equal(3, EnbPredictiveLodOptimizer.HeapCapacity);
            Assert.Equal(4, EnbPredictiveLodOptimizer.DecrementHeap.Length);
            Assert.Equal(4, EnbPredictiveLodOptimizer.IncrementHeap.Length);
            var kept = EnbPredictiveLodOptimizer.DecrementHeap;
            EnbPredictiveLodOptimizer.GrowHeaps(2);
            Assert.Same(kept, EnbPredictiveLodOptimizer.DecrementHeap);
            Assert.Equal(3, EnbPredictiveLodOptimizer.HeapCapacity);
        }
        finally
        {
            (EnbPredictiveLodOptimizer.DecrementHeap, EnbPredictiveLodOptimizer.IncrementHeap, EnbPredictiveLodOptimizer.HeapCapacity) = (dec, inc, cap);
        }
    }

    [Fact]
    public void HeapifyPutsTheLargestOnTop()
    {
        var heap = Heap(1, 5, 3, 4);
        for (int i = 4 / 2; i >= 1; i--) EnbPredictiveLodOptimizer.SiftDown(heap, 4, i);
        Assert.Equal(5f, heap[1].Key);
        for (int i = 2; i <= 4; i++) Assert.True(heap[i / 2].Key >= heap[i].Key);
    }

    [Fact]
    public void SiftDownStopsOnAnEqualChild()
    {
        var a = new TestRenderObjClass();
        var b = new TestRenderObjClass();
        var heap = Heap(2, 2);
        heap[1].Obj = a; heap[2].Obj = b;
        EnbPredictiveLodOptimizer.SiftDown(heap, 2, 1);
        Assert.Same(a, heap[1].Obj);
        Assert.Same(b, heap[2].Obj);
    }

    [Fact]
    public void SiftUpMovesAnEqualKeyAbove()
    {
        var a = new TestRenderObjClass();
        var b = new TestRenderObjClass();
        var heap = Heap(2, 2);
        heap[1].Obj = a; heap[2].Obj = b;
        EnbPredictiveLodOptimizer.SiftUp(heap, 2);
        Assert.Same(b, heap[1].Obj);
        Assert.Same(a, heap[2].Obj);
    }

    [Fact]
    public void SiftUpOfANewLargestReachesTheTop()
    {
        var heap = Heap(9, 5, 7, 1, 2, 3, 20);
        EnbPredictiveLodOptimizer.SiftUp(heap, 7);
        Assert.Equal(20f, heap[1].Key);
        Assert.Equal(float.MaxValue, heap[0].Key);
        Assert.Equal(0x7F7FFFFF, BitConverter.SingleToInt32Bits(heap[0].Key));
    }
}
