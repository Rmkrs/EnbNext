using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>Gives a test an empty profiler name registry (as the static initialiser 009E9EF0 leaves it) for the nodes it
/// builds through 009E9FB0, and puts the process's registry back on dispose, untouched (the nodes register into the
/// test's own tables).</summary>
public sealed class EnbProfileRegistryScope : IDisposable
{
    private readonly int[]? _buckets = EnbProfileManager.NameBuckets;
    private readonly EnbProfileManager.NameEntry[]? _entries = EnbProfileManager.NameEntries;
    private readonly int _free = EnbProfileManager.NameFreeHead;
    private readonly int _count = EnbProfileManager.NameBucketCount;
    private readonly int _next = EnbProfileManager.NextId;

    public EnbProfileRegistryScope()
    {
        EnbProfileManager.NameBuckets = null;
        EnbProfileManager.NameEntries = null;
        EnbProfileManager.NameFreeHead = -1;
        EnbProfileManager.NameBucketCount = 0;
        EnbProfileManager.NextId = 0;
    }

    public void Dispose()
    {
        EnbProfileManager.NameBuckets = _buckets;
        EnbProfileManager.NameEntries = _entries;
        EnbProfileManager.NameFreeHead = _free;
        EnbProfileManager.NameBucketCount = _count;
        EnbProfileManager.NextId = _next;
    }
}
