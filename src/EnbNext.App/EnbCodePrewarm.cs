using System.Reflection;
using System.Runtime.CompilerServices;

namespace EnbNext.App;

/// <summary>Prepares the game's own methods on a low-priority thread while the
/// client starts. Most already have ahead-of-time code and only get their entry
/// point resolved. The runtime rejects precompiled code that was built for CPU
/// features other than this machine's (vector width, LZCNT, AVX encodings);
/// such methods would otherwise be compiled on the frame thread the first time
/// play reaches them. Generic definitions are left out: their instantiations
/// are made by use.</summary>
internal static class EnbCodePrewarm
{
    private static int _started;
    /// <summary>Wall time of the pass and how many methods it prepared; 0 until it is done.</summary>
    internal static double ElapsedMilliseconds{get;private set;}
    internal static int PreparedMethods{get;private set;}

    internal static void Start()
    {
        if(Interlocked.Exchange(ref _started,1)!=0)return;
        if(Environment.GetEnvironmentVariable("ENBNEXT_NO_CODE_PREWARM")=="1")return;
        var thread=new Thread(RunContained){IsBackground=true,Priority=ThreadPriority.BelowNormal,Name="EnbNext code prewarm"};
        thread.Start();
    }

    // It only makes the start faster: whatever goes wrong, the client goes on without it.
    private static void RunContained()
    {
        try{Run(AppContext.BaseDirectory);}
        catch(Exception fault){EnbNext.Assets.EnbThreadFaults.Tell("the preparation of the code",fault);}
    }

    /// <summary>The game's own assemblies there. The published program has the code of all of them in one image beside them, EnbNext.r2r.dll, which is no assembly although it looks like one.</summary>
    internal static IEnumerable<string> Files(string folder)
        => Directory.EnumerateFiles(folder,"EnbNext*.dll").Where(static path=>!path.EndsWith(".r2r.dll",StringComparison.OrdinalIgnoreCase));

    internal static void Run(string folder)
    {
        long start=System.Diagnostics.Stopwatch.GetTimestamp();int prepared=0;
        const BindingFlags declared=BindingFlags.DeclaredOnly|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
        foreach(var path in Files(folder))
        {
            Assembly assembly;
            try{assembly=Assembly.Load(AssemblyName.GetAssemblyName(path));}
            catch(BadImageFormatException){continue;} // a native library sharing the prefix
            catch(IOException){continue;} // one that cannot be loaded, or that is not what its name says, costs itself
            Type?[] types;
            try{types=assembly.GetTypes();}
            catch(ReflectionTypeLoadException partial){types=partial.Types;}
            foreach(var type in types)
            {
                if(type is null||type.ContainsGenericParameters||type.IsInterface)continue;
                foreach(var method in type.GetMethods(declared))if(Prepare(method))prepared++;
                foreach(var constructor in type.GetConstructors(declared))if(Prepare(constructor))prepared++;
            }
        }
        PreparedMethods=prepared;
        ElapsedMilliseconds=Math.Max(0.001,System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    private static bool Prepare(MethodBase method)
    {
        if(method.IsAbstract||method.ContainsGenericParameters)return false;
        if((method.Attributes&MethodAttributes.PinvokeImpl)!=0)return false;
        var implementation=method.MethodImplementationFlags;
        if((implementation&(MethodImplAttributes.InternalCall|MethodImplAttributes.Runtime))!=0)return false;
        try{RuntimeHelpers.PrepareMethod(method.MethodHandle);return true;}
        catch(Exception ex) when(ex is not OutOfMemoryException){return false;}
    }
}
