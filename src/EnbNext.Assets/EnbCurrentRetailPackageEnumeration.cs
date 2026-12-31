using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace EnbNext.Assets;

/// <summary>004E4D10/00A28A53/00A28B20 package registration order. The
/// Windows result sequence is retained without sorting the package names.</summary>
public static class EnbCurrentRetailPackageEnumeration
{
    public static bool TryRead(string directory,out IReadOnlyList<string> names)
    {
        names=[];
        if(!OperatingSystem.IsWindows())
        {
            string resolved=EnbNext.Installation.EnbPathCase.Resolve(directory);
            if(!Directory.Exists(resolved))return false;
            names=EnbNext.Installation.EnbPathCase.FileNames(resolved,"*.MIX");
            return true;
        }
        nint handle=FindFirstFile(Path.Combine(directory,"*.MIX"),out var data);
        if(handle==-1)return Marshal.GetLastWin32Error()==2;
        var result=new List<string>();
        try
        {
            do{result.Add(NameOf(ref data));}while(FindNextFile(handle,out data));
            if(Marshal.GetLastWin32Error()!=18)return false;
            names=result.AsReadOnly();
            return true;
        }
        finally{FindClose(handle);}
    }

    // The entry's name up to its terminator: the only text read from an entry.
    private static string NameOf(ref FindData data)
    {
        ReadOnlySpan<char> name=MemoryMarshal.Cast<ushort,char>((ReadOnlySpan<ushort>)data.Name);
        int end=name.IndexOf('\0');
        return new string(end<0?name:name[..end]);
    }

    [StructLayout(LayoutKind.Sequential,Pack=4)]
    private struct FindData
    {
        public uint Attributes;
        public long CreationTime,LastAccessTime,LastWriteTime;
        public uint SizeHigh,SizeLow,Reserved0,Reserved1;
        public NameChars Name;
        public AlternateChars AlternateName;
    }
    [InlineArray(260)]private struct NameChars{private ushort _first;}
    [InlineArray(14)]private struct AlternateChars{private ushort _first;}

    [DllImport("kernel32.dll",EntryPoint="FindFirstFileW",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    private static extern nint FindFirstFile(string pattern,out FindData data);
    [DllImport("kernel32.dll",EntryPoint="FindNextFileW",CharSet=CharSet.Unicode,ExactSpelling=true,SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool FindNextFile(nint handle,out FindData data);
    [DllImport("kernel32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool FindClose(nint handle);
}
