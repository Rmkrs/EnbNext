using System.Buffers.Binary;
using EnbNext.Assets;

namespace EnbNext.RetailRender;

/// <summary>The SGI STL hashtable prime lists three hash_map instantiations of retail search (28 dwords each, 53 up to
/// 4294967291): 00B03DC4 (the bucket count of the lit scene's environment map, inline in its constructor 007629B0),
/// 00AE7270 (__stl_next_prime 004334D0, the resize of 007621A0) and 00AFF270 (the UI layered list's three maps, inline in
/// their constructors 006DD4F0 / 006DD770 / 006DD9F0). All are read at run time from the installed client.exe, each
/// checked by its sha256 (the same bytes at all three).</summary>
public sealed class EnbStlHashPrimes
{
    public const uint LitSceneListVa = 0x00B03DC4;
    public const uint NextPrimeListVa = 0x00AE7270;
    public const uint UiListVa = 0x00AFF270;
    private const int Count = 0x1C;
    private const string ListSha256 = "944cc711b4e43b13dd3f55534a27a5bd27c5909e970d0eca14bd139a98f0fabe";

    private readonly uint[] _litScene;
    private readonly uint[] _nextPrime;
    private readonly uint[] _ui;

    private EnbStlHashPrimes(uint[] litScene, uint[] nextPrime, uint[] ui) { _litScene = litScene; _nextPrime = nextPrime; _ui = ui; }

    private static EnbStlHashPrimes? s_installed;

    /// <summary>The lists read at run time from the installed client.exe (EnbInstalledAssetLocator).</summary>
    public static EnbStlHashPrimes Installed => LazyInitializer.EnsureInitialized(ref s_installed, static () => Load(
        EnbInstalledAssetLocator.TryLocate()?.ClientExecutablePath
        ?? throw new InvalidOperationException("004334D0: no installed client.exe to read the hashtable primes 00AE7270 from")));

    /// <summary>Reads 00B03DC4, 00AE7270 and 00AFF270 (0x70 bytes each) from the client executable, each checked by its
    /// sha256.</summary>
    public static EnbStlHashPrimes Load(string clientExecutablePath)
    {
        return new EnbStlHashPrimes(Range(clientExecutablePath, LitSceneListVa), Range(clientExecutablePath, NextPrimeListVa),
            Range(clientExecutablePath, UiListVa));
    }

    /// <summary>The lower_bound 007629B0 inlines over 00B03DC4: a binary search (count 0x1C, half = count / 2, a value
    /// below n moves past it) for the first prime not below n; past the end (00B03E34) the last one (00B03E30).</summary>
    public uint LitSceneBucketCount(uint n) => LowerBound(_litScene, n);

    /// <summary>__stl_next_prime 004334D0(n): the same search over 00AE7270 (the end 00AE72E0, the last 00AE72DC).</summary>
    public uint NextPrime(uint n) => LowerBound(_nextPrime, n);

    /// <summary>The lower_bound 006DD4F0 / 006DD770 / 006DD9F0 inline over 00AFF270 (the end 00AFF2E0, the last 00AFF2DC).</summary>
    public uint UiListBucketCount(uint n) => LowerBound(_ui, n);

    private static uint LowerBound(uint[] list, uint n)
    {
        int first = 0;
        int count = Count;
        do
        {
            int half = count / 2;
            if (list[first + half] < n)
            {
                first = first + half + 1;
                half = count + (-1 - half);
            }
            count = half;
        } while (0 < count);
        return first == Count ? list[Count - 1] : list[first];
    }

    private static uint[] Range(string path, uint va)
    {
        var bytes = EnbClientImage.Read(path, va, Count * 4, ListSha256, "the hashtable primes").AsSpan();
        var list = new uint[Count];
        for (int k = 0; k < Count; k++) list[k] = BinaryPrimitives.ReadUInt32LittleEndian(bytes[(k * 4)..]);
        return list;
    }
}
