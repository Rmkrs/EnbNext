namespace EnbNext.RetailRender;

/// <summary>PTR_00BC77DC: the file factory all of the client reads its files through. A global of its own in retail: there before the
/// first object of the client and still there when the asset manager is gone. So it depends on no graphics host: the texture loader's
/// thread and the sound threads read through it while a host ends or another is made.</summary>
public static class EnbGameFiles
{
    private static IEnbFileFactory? s_factory;

    /// <summary>The factory. Before <see cref="Start"/>, which only the client calls, that of the asset manager there is.</summary>
    public static IEnbFileFactory Factory => Volatile.Read(ref s_factory) ?? EnbW3DAssetManager.Instance?.FileFactory!;

    /// <summary>Sets it for the whole run; a later call changes nothing.</summary>
    public static void Start(IEnbFileFactory files)
    {
        ArgumentNullException.ThrowIfNull(files);
        Interlocked.CompareExchange(ref s_factory, files, null);
    }

    /// <summary>Tests only: as before the start.</summary>
    public static void StartOver() => Volatile.Write(ref s_factory, null);
}
