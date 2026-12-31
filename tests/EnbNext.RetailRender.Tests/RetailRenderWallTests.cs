using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;

namespace EnbNext.RetailRender.Tests;

// The reference wall of EnbNext.RetailRender: the project reaches only the projects on the allowed list, directly or
// through any project it references, and compiles nothing from outside its own folder.
public sealed class RetailRenderWallTests
{
    // The projects RetailRender may reach: none of them holds a listed name.
    private static readonly string[] Allowed = ["EnbNext.RetailMath", "EnbNext.Assets", "EnbNext.Installation"];

    private const string WalledProject = "EnbNext.RetailRender";

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "EnbNext.slnx"))) return dir.FullName;
        throw new InvalidOperationException("No folder holding EnbNext.slnx above the test assembly.");
    }

    private static string WalledProjectFile()
        => Path.Combine(RepositoryRoot(), "src", WalledProject, WalledProject + ".csproj");

    // Every project reached from the start project through ProjectReference items, each path resolved relative to the
    // csproj that names it (both separators, any case). The start project itself is not in the result.
    internal static IReadOnlyCollection<string> ReferenceClosure(string projectFile)
    {
        var reached = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<string>();
        pending.Push(Path.GetFullPath(projectFile));
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (pending.Count != 0)
        {
            string project = pending.Pop();
            if (!visited.Add(project)) continue;
            string folder = Path.GetDirectoryName(project)!;
            foreach (var reference in XDocument.Load(project).Descendants().Where(e => e.Name.LocalName == "ProjectReference"))
            {
                if (reference.Attribute("Include")?.Value is not { } include) continue;
                string target = Path.GetFullPath(Path.Combine(folder, include.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar)));
                reached[Path.GetFileNameWithoutExtension(target)] = target;
                pending.Push(target);
            }
        }
        return reached.Keys;
    }

    [Fact]
    public void ClosureIsAllowed()
    {
        var outside = ReferenceClosure(WalledProjectFile()).Where(name => !Allowed.Contains(name, StringComparer.OrdinalIgnoreCase)).ToArray();
        Assert.True(outside.Length == 0, $"{WalledProject} reaches {string.Join(", ", outside)}");
    }

    [Fact]
    public void NoInternalsOrLinkedSources()
    {
        string project = WalledProjectFile();
        string folder = Path.GetDirectoryName(Path.GetFullPath(project))! + Path.DirectorySeparatorChar;
        var failures = new List<string>();
        foreach (var item in XDocument.Load(project).Descendants())
        {
            string name = item.Name.LocalName;
            if (name == "InternalsVisibleTo") failures.Add($"InternalsVisibleTo {item.Attribute("Include")?.Value}");
            if (name is not ("Compile" or "None" or "Content")) continue;
            foreach (var attribute in new[] { item.Attribute("Include"), item.Attribute("Link") })
            {
                if (attribute?.Value is not { } path) continue;
                string full = Path.GetFullPath(Path.Combine(folder, path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar)));
                if (!full.StartsWith(folder, StringComparison.OrdinalIgnoreCase)) failures.Add($"{name} {attribute.Name.LocalName}={path}");
            }
        }
        foreach (string source in Directory.EnumerateFiles(Path.GetDirectoryName(project)!, "*.cs", SearchOption.AllDirectories))
            if (!source.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
                File.ReadAllText(source).Contains("InternalsVisibleTo", StringComparison.Ordinal))
                failures.Add($"InternalsVisibleTo in {Path.GetFileName(source)}");
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    // Every project of the closure compiles only files inside its own folder: no file of the closure lives in an old
    // project, linked or included.
    [Fact]
    public void NoLinkedSourcesInClosure()
    {
        string src = Path.Combine(RepositoryRoot(), "src");
        var failures = new List<string>();
        foreach (string name in ReferenceClosure(WalledProjectFile()).Append(WalledProject))
        {
            string project = Path.Combine(src, name, name + ".csproj");
            string folder = Path.GetDirectoryName(Path.GetFullPath(project))! + Path.DirectorySeparatorChar;
            foreach (var item in XDocument.Load(project).Descendants())
            {
                if (item.Name.LocalName is not ("Compile" or "None" or "Content")) continue;
                foreach (var attribute in new[] { item.Attribute("Include"), item.Attribute("Link") })
                {
                    if (attribute?.Value is not { } path) continue;
                    string full = Path.GetFullPath(Path.Combine(folder, path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar)));
                    if (!full.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
                        failures.Add($"{name}: {item.Name.LocalName} {attribute.Name.LocalName}={path}");
                }
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    // What the build linked, whatever props, imports, HintPaths or conditions added it.
    [Fact]
    public void BuiltAssemblyReferencesAllowed()
    {
        var allowed = new HashSet<string>(Allowed.Append(WalledProject), StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<Assembly>([Assembly.Load(WalledProject)]);
        var failures = new List<string>();
        while (pending.Count != 0)
        {
            var assembly = pending.Pop();
            if (!visited.Add(assembly.GetName().Name!)) continue;
            foreach (var reference in assembly.GetReferencedAssemblies())
            {
                if (reference.Name is not { } name || !name.StartsWith("EnbNext", StringComparison.Ordinal)) continue;
                if (!allowed.Contains(name)) { failures.Add($"{assembly.GetName().Name} -> {name}"); continue; }
                pending.Push(Assembly.Load(reference));
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    // The Compile items MSBuild evaluates (Directory.Build.props, imports and globs included) for the walled project and
    // every allowed project: each one lies inside its own project's folder.
    [Fact]
    public void EvaluatedCompileItemsInsideProject()
    {
        string src = Path.Combine(RepositoryRoot(), "src");
        var failures = new List<string>();
        foreach (string name in Allowed.Append(WalledProject))
        {
            string project = Path.Combine(src, name, name + ".csproj");
            string folder = Path.GetDirectoryName(Path.GetFullPath(project))! + Path.DirectorySeparatorChar;
            var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (string argument in new[] { "msbuild", project, "-getItem:Compile", "-nologo" }) start.ArgumentList.Add(argument);
            using var process = Process.Start(start)!;
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, $"{name}: msbuild evaluation failed: {output}");
            using var json = JsonDocument.Parse(output);
            foreach (var item in json.RootElement.GetProperty("Items").GetProperty("Compile").EnumerateArray())
            {
                string full = Path.GetFullPath(item.GetProperty("FullPath").GetString()!);
                if (!full.StartsWith(folder, StringComparison.OrdinalIgnoreCase)) failures.Add($"{name}: {full}");
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    // The walled assembly grants its internals to no one, and no project outside the wall grants its internals to the
    // walled project or its tests.
    [Fact]
    public void NoInternalsGrantsAcrossWall()
    {
        var failures = new List<string>();
        foreach (var grant in Assembly.Load(WalledProject).GetCustomAttributes<System.Runtime.CompilerServices.InternalsVisibleToAttribute>())
            failures.Add($"{WalledProject} grants {grant.AssemblyName}");
        string src = Path.Combine(RepositoryRoot(), "src");
        string separator = Path.DirectorySeparatorChar.ToString();
        foreach (string file in Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories))
        {
            if (!(file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)) ||
                file.Contains($"{separator}obj{separator}", StringComparison.Ordinal) || file.Contains($"{separator}bin{separator}", StringComparison.Ordinal)) continue;
            string owner = Path.GetFileName(Path.GetDirectoryName(Path.GetRelativePath(src, file)) is { Length: > 0 } relative
                ? Path.Combine(src, relative.Split(Path.DirectorySeparatorChar)[0]) : src);
            if (Allowed.Contains(owner, StringComparer.OrdinalIgnoreCase) || owner == WalledProject) continue;
            foreach (string line in File.ReadLines(file))
                if (line.Contains("InternalsVisibleTo", StringComparison.Ordinal) && line.Contains(WalledProject, StringComparison.Ordinal))
                    failures.Add($"{owner} grants {WalledProject}: {line.Trim()}");
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    // The trace support the walled side reads goldens through references nothing: the new side never reaches an old
    // project through it.
    [Fact]
    public void DrawTraceSupportHasNoProjectReferences()
    {
        string project = Path.Combine(RepositoryRoot(), "tests", "EnbNext.DrawTrace", "EnbNext.DrawTrace.csproj");
        var references = XDocument.Load(project).Descendants()
            .Where(e => e.Name.LocalName is "ProjectReference" or "PackageReference" or "Reference")
            .Select(e => $"{e.Name.LocalName} {e.Attribute("Include")?.Value}").ToArray();
        Assert.True(references.Length == 0, string.Join("\n", references));
    }

    [Fact]
    public void WalkerReportsTransitiveReference()
    {
        string root = Path.Combine(Path.GetTempPath(), "enbnext-wall-" + Guid.NewGuid().ToString("N"));
        try
        {
            void Write(string name, params string[] references)
            {
                string folder = Path.Combine(root, name);
                Directory.CreateDirectory(folder);
                var items = string.Concat(references.Select(r => $"<ProjectReference Include=\"..\\{r}\\{r}.csproj\" />"));
                File.WriteAllText(Path.Combine(folder, name + ".csproj"), $"<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup>{items}</ItemGroup></Project>");
            }
            Write("A", "B");
            Write("B", "EnbNext.Rendering");
            Write("EnbNext.Rendering");
            var closure = ReferenceClosure(Path.Combine(root, "A", "A.csproj"));
            Assert.Contains("EnbNext.Rendering", closure);
            Assert.Contains("B", closure);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
