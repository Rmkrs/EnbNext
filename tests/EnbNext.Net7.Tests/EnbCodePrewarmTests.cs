using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using EnbNext.App;

namespace EnbNext.Net7.Tests;

/// <summary>What the start prepares beside itself, over the folder of a published program: its one compiled image stands between the assemblies, and all behind it were never prepared.</summary>
public sealed class EnbCodePrewarmTests : IDisposable
{
    private readonly string _folder = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enbnext-prewarm-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    // An assembly that nobody finds by its name, as the image's.
    private void Make(string file)
    {
        var made = new PersistedAssemblyBuilder(new AssemblyName("ManifestMetadata"), typeof(object).Assembly);
        made.DefineDynamicModule("ManifestMetadata");
        made.Save(Path.Combine(_folder, file));
    }

    private int Prepared()
    {
        EnbCodePrewarm.Run(_folder);
        return EnbCodePrewarm.PreparedMethods;
    }

    [Fact]
    public void TheImageAndWhatCannotBeLoadedStopNothing()
    {
        File.Copy(Path.Combine(AppContext.BaseDirectory, "EnbNext.RetailMath.dll"), Path.Combine(_folder, "EnbNext.RetailMath.dll"));
        int alone = Prepared();
        Assert.True(alone > 100, alone.ToString());
        Make("EnbNext.Made.dll");
        Assert.Throws<FileNotFoundException>(() => Assembly.Load(AssemblyName.GetAssemblyName(Path.Combine(_folder, "EnbNext.Made.dll"))));
        File.Copy(Path.Combine(_folder, "EnbNext.Made.dll"), Path.Combine(_folder, "EnbNext.r2r.dll"));
        File.WriteAllText(Path.Combine(_folder, "EnbNext.Cef.dll"), "no assembly");
        Assert.Equal(["EnbNext.Cef.dll", "EnbNext.Made.dll", "EnbNext.RetailMath.dll"], EnbCodePrewarm.Files(_folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(alone, Prepared()); // each of the three comes before it
    }

    /// <summary>The release asks the program whether it can load all it is made of (--validate-runtime-cpu): the same files.</summary>
    [Fact]
    public void TheReleaseAsksForTheSameFiles()
    {
        string? root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "EnbNext.slnx"))) root = Path.GetDirectoryName(root);
        string main = File.ReadAllText(Path.Combine(root!, "src", "EnbNext.App", "Program.cs"));
        Assert.Contains("EnbCodePrewarm.Files(AppContext.BaseDirectory)", main);
        Assert.DoesNotMatch(new Regex(@"EnumerateFiles|GetFiles"), main);
    }
}
