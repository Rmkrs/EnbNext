using System.Runtime.Versioning;
using EnbNext.RetailRender;
using Microsoft.Win32;

namespace EnbNext.Engine;

/// <summary>The wall's HKEY_LOCAL_MACHINE (IEnbRegistryHive) over the Windows registry in its 32-bit view, the view the
/// 32-bit client.exe opens. A call the registry refuses (no rights, no key, not Windows) is a failed open.</summary>
public sealed class EnbWindowsRegistryHive : IEnbRegistryHive
{
    public IEnbRegistryKey? Create(string path)
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            var key = machine.CreateSubKey(path, true);
            return key is null ? null : new Key(key);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            return null;
        }
    }

    public IEnbRegistryKey? Open(string path, uint access)
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            using var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            var key = machine.OpenSubKey(path, access == 0xF003F);
            return key is null ? null : new Key(key);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            return null;
        }
    }

    [SupportedOSPlatform("windows")]
    private sealed class Key(RegistryKey key) : IEnbRegistryKey
    {
        public bool TryQueryDword(string name, out int value)
        {
            value = 0;
            if (key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not int dword
                || key.GetValueKind(name) != RegistryValueKind.DWord) return false;
            value = dword;
            return true;
        }

        public void Close() => key.Dispose();
    }
}
