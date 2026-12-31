namespace EnbNext.RetailRender;

/// <summary>HKEY_LOCAL_MACHINE (0x80000002) as retail's registry wrapper 009D1580 opens keys in it. An adapter outside the
/// wall implements it; with none set every open fails.</summary>
public interface IEnbRegistryHive
{
    /// <summary>RegCreateKeyExA(HKLM, path, 0, null, 0, KEY_ALL_ACCESS 0xF003F, null, &amp;key, &amp;disposition); null when
    /// the call fails.</summary>
    IEnbRegistryKey? Create(string path);
    /// <summary>RegOpenKeyExA(HKLM, path, 0, access, &amp;key) with access KEY_READ 0x20019 or KEY_ALL_ACCESS 0xF003F; null
    /// when the call fails.</summary>
    IEnbRegistryKey? Open(string path, uint access);
}

/// <summary>An open registry key (the HKEY at the wrapper's +0).</summary>
public interface IEnbRegistryKey
{
    /// <summary>RegQueryValueExA(key, name, null, &amp;type, &amp;value, &amp;size): true with the DWORD when the call succeeds and
    /// the type is REG_DWORD (4).</summary>
    bool TryQueryDword(string name, out int value);
    /// <summary>RegCloseKey.</summary>
    void Close();
}

/// <summary>Retail's 8-byte registry wrapper: +0 the HKEY, +4 the open byte. Constructor 009D1580, Get_Int 009D16A0,
/// destructor 009D1680.</summary>
public sealed class EnbRegistryClass
{
    /// <summary>The hive the wrapper opens keys in (HKLM); set by the host.</summary>
    public static IEnbRegistryHive? LocalMachine;
    /// <summary>DAT_00C1E1D8: when set the constructor opens with KEY_READ and never creates. 0 at start; its writer is not
    /// traced.</summary>
    public static bool ReadOnly;

    /// <summary>+0: the key.</summary>
    public IEnbRegistryKey? Key;
    /// <summary>+4: 1 when the key is open.</summary>
    public bool IsValid;

    /// <summary>009D1580(path, create): +4 = 0; without create, or with DAT_00C1E1D8 set, RegOpenKeyExA(HKLM, path, 0,
    /// DAT_00C1E1D8 ? 0x20019 : 0xF003F); otherwise RegCreateKeyExA(HKLM, path, .., 0xF003F, ..). On success +4 = 1 and
    /// +0 = the key.</summary>
    public EnbRegistryClass(string path, bool create)
    {
        IsValid = false;
        IEnbRegistryKey? key = !create || ReadOnly
            ? LocalMachine?.Open(path, ReadOnly ? 0x20019u : 0xF003Fu)
            : LocalMachine?.Create(path);
        if (key is not null)
        {
            IsValid = true;
            Key = key;
        }
    }

    /// <summary>009D16A0(name, default): RegQueryValueExA on +0; the value when the call succeeds with type 4, else the
    /// default. (It does not test +4: a wrapper that never opened queries a key that is not there and gets the
    /// default.)</summary>
    public int GetInt(string name, int defaultValue)
        => Key is not null && Key.TryQueryDword(name, out int value) ? value : defaultValue;

    /// <summary>009D1680: with +4 set, RegCloseKey(+0) and +4 = 0.</summary>
    public void Close()
    {
        if (IsValid)
        {
            Key!.Close();
            IsValid = false;
        }
    }
}
