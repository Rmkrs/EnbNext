namespace EnbNext.RetailRender.Tests;

public sealed class EnbSortingBatchTests
{
    [Fact]
    public void AscendingKeysAreLeft()
    {
        float[] keys = [1, 2, 2, 5];
        ulong[] records = [10, 11, 12, 13];
        EnbSortingRenderer.SortKeys(keys, records, 4);
        Assert.Equal([1f, 2, 2, 5], keys);
        Assert.Equal([10ul, 11, 12, 13], records);
    }

    [Fact]
    public void DescendingKeysAreReversed()
    {
        float[] keys = [3, 2, 1];
        ulong[] records = [10, 11, 12];
        EnbSortingRenderer.SortKeys(keys, records, 3);
        Assert.Equal([1f, 2, 3], keys);
        Assert.Equal([12ul, 11, 10], records);
    }

    [Fact]
    public void MixedKeysTakeTheInsertionSort()
    {
        float[] keys = [2, 1, 3, 0];
        ulong[] records = [10, 11, 12, 13];
        EnbSortingRenderer.SortKeys(keys, records, 4);
        Assert.Equal([0f, 1, 2, 3], keys);
        Assert.Equal([13ul, 11, 10, 12], records);
    }

    [Fact]
    public void TheInsertionSortKeepsEqualKeysInOrder()
    {
        float[] keys = [2, 1, 2, 1, 0];
        ulong[] records = [10, 11, 12, 13, 14];
        EnbSortingRenderer.SortKeys(keys, records, 5);
        Assert.Equal([0f, 1, 1, 2, 2], keys);
        Assert.Equal([14ul, 11, 13, 10, 12], records);
    }

    [Fact]
    public void ManyInOrderTakeTheQuicksort()
    {
        var keys = new float[60];
        var records = new ulong[60];
        for (int i = 0; i < 60; i++) { keys[i] = i; records[i] = (ulong)i; }
        foreach (int i in new[] { 5, 15, 25, 35 }) keys[i] = -1;
        var original = (float[])keys.Clone();
        int k = 0;
        for (int i = 0; i < 59; i++) if (keys[i] <= keys[i + 1]) k++;
        Assert.True(k >= 50 && k < 59);
        EnbSortingRenderer.SortKeys(keys, records, 60);
        Assert.Equal(original.Order(), keys);
        for (int i = 0; i < 60; i++) Assert.Equal(original[records[i]], keys[i]);
    }

    [Fact]
    public void TheQuicksortPartitionsAroundTheLastKey()
    {
        // 00984CE0 on 10 keys: pivot 5 (the last key); the scans swap indices 0/8, 2/7, 3/6, then 5/4 with j <= i, so
        // that swap is undone and index 5 takes the pivot (its key 6 goes to index 9). 0..4 and 6..9 then go through
        // the insertion sort (both short).
        float[] keys = [9, 1, 7, 8, 6, 3, 2, 0, 4, 5];
        ulong[] records = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9];
        EnbSortingRenderer.QuickSort(records, keys, 0, 9);
        Assert.Equal([0f, 1, 2, 3, 4, 5, 6, 7, 8, 9], keys);
        Assert.Equal([7ul, 1, 6, 5, 8, 9, 4, 2, 3, 0], records);
    }

    [Fact]
    public void AnEmptyBatchDrawsNothing()
    {
        var device = new RecordingDX8Device();
        var renderer = new EnbSortingRenderer();
        renderer.DrawSortedBatch(new EnbDX8Wrapper(device) { Caps = TestCaps.Make() });
        Assert.Empty(device.Calls);
        Assert.Equal(0x1000, renderer.Batch.Length);
    }
}
