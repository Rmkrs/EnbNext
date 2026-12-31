using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>The asset name statistics at 00C0C8D8, one per client: six name tables with a count each. Nothing on the render path reads them
/// back. The constructor is 009A6BD0; the process frees the tables at its end (009A6C10).</summary>
public sealed class EnbAssetStatistics
{
    /// <summary>+0x01: whether the requests are counted. 0 from the constructor.</summary>
    public bool CountRequests;
    /// <summary>+0x04, +0x14, +0x24: how often a render object, an animation and a hierarchy were asked for that was not loaded.</summary>
    public EnbHashTemplateClass<int> RequestedNames = new(), AnimationRequestedNames = new(), HierarchyRequestedNames = new();
    /// <summary>+0x34, +0x44, +0x54: how often each of them was not found.</summary>
    public EnbHashTemplateClass<int> MissingNames = new(), AnimationMissingNames = new(), HierarchyMissingNames = new();

    /// <summary>009A6C10: the six tables and their names. Retail does it at the end of the process; here each asset manager has its own
    /// statistics object and ends it with itself.</summary>
    public void Destroy()
    {
        HierarchyMissingNames.Destruct();
        AnimationMissingNames.Destruct();
        MissingNames.Destruct();
        HierarchyRequestedNames.Destruct();
        AnimationRequestedNames.Destruct();
        RequestedNames.Destruct();
    }

    /// <summary>009A6F10.</summary>
    public void CountRequested(ReadOnlySpan<char> name)
    {
        if (CountRequests) Count(ref RequestedNames, name);
    }

    /// <summary>009A7110.</summary>
    public void CountAnimationRequested(ReadOnlySpan<char> name)
    {
        if (CountRequests) Count(ref AnimationRequestedNames, name);
    }

    /// <summary>009A7310.</summary>
    public void CountHierarchyRequested(ReadOnlySpan<char> name)
    {
        if (CountRequests) Count(ref HierarchyRequestedNames, name);
    }

    /// <summary>009A7510.</summary>
    public void CountMissing(ReadOnlySpan<char> name) => Count(ref MissingNames, name);

    /// <summary>009A7700.</summary>
    public void CountAnimationMissing(ReadOnlySpan<char> name) => Count(ref AnimationMissingNames, name);

    /// <summary>009A78F0.</summary>
    public void CountHierarchyMissing(ReadOnlySpan<char> name) => Count(ref HierarchyMissingNames, name);

    // The body the six have in common. Retail looks the name up twice, for the count and for the entry.
    private static unsafe void Count(ref EnbHashTemplateClass<int> table, ReadOnlySpan<char> name)
    {
        var key = EnbStringClass.LoweredCopy(name);
        int entry = table.Find(in key);
        if (entry != -1) table.Entries[entry].Value++;
        else table.Add(in key, 1);
        key.Free();
    }

    /// <summary>_strlwr 00A27F25 in the C locale (DAT_00C411F0 = 0): 'A'..'Z' get + 0x20, nothing else changes.</summary>
    public static string Lower(ReadOnlySpan<char> name)
        => string.Create(name.Length, name, (span, source) =>
        {
            for (int i = 0; i < source.Length; i++)
            {
                char c = source[i];
                span[i] = c is >= 'A' and <= 'Z' ? (char)(c + 0x20) : c;
            }
        });
}
