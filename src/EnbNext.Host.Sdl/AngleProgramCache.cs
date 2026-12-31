using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace EnbNext.Host.Sdl;

/// <summary>
/// EGL_ANDROID_blob_cache for ANGLE: the shader programs ANGLE compiles are kept on disk between runs, so a
/// later start links them from the stored binaries instead of compiling every program again (Direct3D shader
/// compilation is the slow part of starting the world on older processors). ANGLE checks each binary it gets
/// back and compiles again when one does not fit this device. A store that cannot be read or written only
/// costs that compilation; nothing here may throw into ANGLE.
/// </summary>
internal static unsafe class AngleProgramCache
{
    private const int Extensions=0x3055;
    private const long Limit=256L<<20;
    private static volatile string? directory;

    /// <summary>Installs the cache on an initialized display, before any context compiles a program.</summary>
    internal static void Install(nint display,Func<string,nint> procAddress,delegate* unmanaged<nint,int,byte*> queryString,string scope)
    {
        try
        {
            string extensions=Marshal.PtrToStringUTF8((nint)queryString(display,Extensions))??"";
            if(!extensions.Split(' ').Contains("EGL_ANDROID_blob_cache"))return;
            nint install=procAddress("eglSetBlobCacheFuncsANDROID");
            if(install==0)return;
            if(directory is null)
            {
                string root=EnbNext.Installation.EnbOwnPlaces.Of("ShaderCache");
                string scoped=Path.Combine(root,Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(scope)))[..16]);
                Directory.CreateDirectory(scoped);
                Trim(root);
                directory=scoped;
            }
            // A display keeps the first functions it was given; installing again after a card switch is refused harmlessly.
            ((delegate* unmanaged<nint,delegate* unmanaged<void*,nint,void*,nint,void>,delegate* unmanaged<void*,nint,void*,nint,nint>,void>)install)(
                display,&Set,&Get);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){directory=null;}
    }

    // The whole store is dropped when it grows past its limit; ANGLE fills it again as programs are compiled.
    private static void Trim(string root)
    {
        long size=0;
        foreach(var file in new DirectoryInfo(root).EnumerateFiles("*",SearchOption.AllDirectories))size+=file.Length;
        if(size<=Limit)return;
        foreach(var file in new DirectoryInfo(root).EnumerateFiles("*",SearchOption.AllDirectories))
            try{file.Delete();}catch(IOException){}catch(UnauthorizedAccessException){}
    }

    private static string? PathOf(void* key,nint keySize)
        => directory is {} root && keySize>0 ? Path.Combine(root,Convert.ToHexString(SHA256.HashData(new ReadOnlySpan<byte>(key,checked((int)keySize))))) : null;

    [UnmanagedCallersOnly]
    private static void Set(void* key,nint keySize,void* value,nint valueSize)
    {
        try
        {
            if(PathOf(key,keySize) is not {} path || valueSize<=0)return;
            // Several clients may store the same program: each writes its own file and replaces the entry whole.
            string temporary=path+"."+Environment.ProcessId+"."+Environment.CurrentManagedThreadId+".tmp";
            using(var stream=new FileStream(temporary,FileMode.Create,FileAccess.Write,FileShare.None))
                stream.Write(new ReadOnlySpan<byte>(value,checked((int)valueSize)));
            File.Move(temporary,path,true);
        }
        catch(Exception){ /* An unstored program is compiled again on a later start. */ }
    }

    [UnmanagedCallersOnly]
    private static nint Get(void* key,nint keySize,void* value,nint valueSize)
    {
        try
        {
            if(PathOf(key,keySize) is not {} path)return 0;
            using var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete);
            long length=stream.Length;
            if(length<=0||length>int.MaxValue)return 0;
            // A smaller buffer asks for the size only.
            if(valueSize<length)return (nint)length;
            var destination=new Span<byte>(value,(int)length);
            int read=0;
            while(read<destination.Length){int n=stream.Read(destination[read..]);if(n==0)return 0;read+=n;}
            return (nint)length;
        }
        catch(Exception){return 0;}
    }
}
