using System.Runtime.InteropServices;

namespace EnbNext.Engine;

/// <summary>soft_oal.dll on Windows. It needs the runtime of Visual C++, which Windows itself does not have; the package has it in the folder "vcruntime". It is taken from there only when the library does not load with what the PC has: beside the program it would also take
/// the place of a newer one for everything else in the process, the drivers of the graphics among them.</summary>
internal static class EnbOpenAlLibrary
{
    internal const string Folder = "vcruntime", Name = "soft_oal.dll";
    /// <summary>In the order in which they need each other.</summary>
    internal static readonly string[] Runtime = ["vcruntime140.dll", "vcruntime140_1.dll", "msvcp140.dll"];

    /// <summary>Loads it for the whole process; the bindings then find it there. Null: it is there, or it is not Windows; else why not.</summary>
    public static string? Load() => OperatingSystem.IsWindows() ? Load(AppContext.BaseDirectory, NativeLibrary.Load) : null;

    /// <param name="open">Loads a library by its whole path, or throws.</param>
    internal static string? Load(string program, Func<string, nint> open)
    {
        string library = Path.Combine(program, Name);
        if (!File.Exists(library)) library = Path.Combine(program, "runtimes", "win-x64", "native", Name); // not published
        try
        {
            open(library);
            return null;
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException) { }

        try
        {
            foreach (string file in Runtime) open(Path.Combine(program, Folder, file));
            open(library);
            return null;
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException) { return e.Message; }
    }
}
