namespace EnbNext.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args is ["--validate-runtime-cpu"])
        {
            // Packaging smoke test: load managed project dependencies without
            // constructing a window, audio output or a GL context.
            foreach (var path in EnbCodePrewarm.Files(AppContext.BaseDirectory))
            {
                using var stream = File.OpenRead(path);
                using var pe = new System.Reflection.PortableExecutable.PEReader(stream);
                if (!pe.HasMetadata) continue; // Native libraries are not managed assemblies.
                var name = System.Reflection.AssemblyName.GetAssemblyName(path);
                _ = System.Reflection.Assembly.Load(name).GetTypes();
            }
            Console.WriteLine("CPU-only runtime loading passed");
            return 0;
        }
        return EnbHostProgram.Run(args);
    }
}
