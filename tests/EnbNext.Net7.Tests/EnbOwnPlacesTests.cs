using System.Reflection;
using System.Text.RegularExpressions;
using EnbNext.App;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Installation;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The player's own folder of Next (%LOCALAPPDATA%\EnbNext, and EnbNext in his documents and his music) is his: no test can write there, also not one that forgot to say where else (152 thumbnails of tests lay
/// there).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOwnPlacesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enbnext-places-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private static string Repository()
    {
        string? root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "EnbNext.slnx"))) root = Path.GetDirectoryName(root);
        return root!;
    }

    /// <summary>What a started client keeps it keeps where its test has said: with folders that stand in for the player's, nothing is in them when it has ended. The thumbnails lie in the folder that was given.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AStartedClientOfATestLeavesNothingInThePlayersFolders() => EnbHostLoopTests.Alone(server =>
    {
        string his = Path.Combine(_root, "his"), kept = Path.Combine(_root, "kept");
        using (EnbTestOwnPlaces.At(his))
        using (var client = new Whole(Path.Combine(_root, "test"), server, thumbnails: kept))
        {
            client.Enter();
            for (int i = 0; i < 100; i++) client.Host.Turn();
        }

        Assert.True(!Directory.Exists(his) || Directory.GetFiles(his, "*", SearchOption.AllDirectories).Length == 0, "there: " + string.Join(' ', Directory.Exists(his) ? Directory.GetFiles(his, "*", SearchOption.AllDirectories).Select(Path.GetFileName) : []));
        Assert.NotEmpty(Directory.GetFiles(kept, "*.th6"));
    });

    /// <summary>A class that asks Windows for a folder of the player by itself has a default that no test process can refuse.</summary>
    [Fact]
    public void OnlyOnePlaceAsksWindowsForThePlayersFolders()
    {
        string root = Repository();
        string[] asks = [.. Directory.GetFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories).Where(static f => !Regex.IsMatch(f, @"[\\/](bin|obj)[\\/]"))
            .Where(static f => Regex.IsMatch(File.ReadAllText(f), @"SpecialFolder\.(?!UserProfile\b)|SHGetKnownFolderPath|SHGetFolderPath|""(LOCALAPPDATA|APPDATA|XDG_(DATA|CONFIG|CACHE|STATE)_HOME)""")).Select(static f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];
        // EnbInstallDiscovery only reads there, what the Net-7 launcher has kept about its own folder.
        Assert.Equal(["EnbInstallDiscovery.cs", "EnbOwnPlaces.cs", "SetupHost.cs", "SetupPlaces.cs"], asks);
        // The installer: no game goes into the folder of Windows; and where its shortcuts go and a game can lie stands in the one list of its places, which no test process can make, for the player's own folder is in it.
        string[] Folders(string file) => [.. Regex.Matches(File.ReadAllText(Path.Combine(root, "src", "EnbNext.Setup", file)), @"SpecialFolder\.(?!UserProfile\b)(\w+)").Select(static m => m.Groups[1].Value).Distinct().Order(StringComparer.Ordinal)];
        Assert.Equal(["Windows"], Folders("SetupHost.cs"));
        Assert.Equal(["DesktopDirectory", "ProgramFiles", "ProgramFilesX86", "Programs"], Folders("SetupPlaces.cs"));
        // And no class of the client puts others in their place.
        Assert.DoesNotContain(Directory.GetFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories), static f => Regex.IsMatch(File.ReadAllText(f), @"EnbOwnPlaces\.Elsewhere"));
    }

    /// <summary>Nor does a test ask Windows by itself: what it found there would be the player's, and the refusal would not know.</summary>
    [Fact]
    public void NoTestAsksWindowsForThePlayersFolders()
    {
        string[] asks = [.. Directory.GetFiles(Path.Combine(Repository(), "tests"), "*.cs", SearchOption.AllDirectories).Where(static f => !Regex.IsMatch(f, @"[\\/](bin|obj)[\\/]"))
            .Where(static f => Regex.IsMatch(File.ReadAllText(f), @"SpecialFolder\.(?!UserProfile\b)|SHGetKnownFolderPath|SHGetFolderPath|(LOCALAPPDATA|APPDATA|XDG_(DATA|CONFIG|CACHE|STATE)_HOME)""")).Select(static f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];
        // This one looks for the words, EnbTestOwnPlaces puts folders of the test in their place, and the installer's asks for the folder of Windows.
        Assert.Equal(["EnbOwnPlacesTests.cs", "EnbTestOwnPlaces.cs", "SetupHostTests.cs"], asks);
    }

    /// <summary>The refusal is there before the first test of every project of tests that can reach those classes.</summary>
    [Fact]
    public void EveryProjectOfTestsStartsWithIt()
    {
        string tests = Path.Combine(Repository(), "tests");
        var projects = Directory.GetFiles(tests, "*.Tests.csproj", SearchOption.AllDirectories);
        int reach = 0;
        foreach (string project in projects)
        {
            if (!Reaches(project)) continue;
            reach++;
            string start = File.ReadAllText(Path.Combine(Path.GetDirectoryName(project)!, "EnbTestInstallationStart.cs"));
            Assert.Matches(@"\[ModuleInitializer\]\s+internal static void Start\(\) => [\w.]*EnbTestInstallation\.Use\(\);", start);
        }

        Assert.True(reach >= 2);

        static bool Reaches(string project) => Path.GetFileName(project) == "EnbNext.Installation.csproj"
            || Regex.Matches(File.ReadAllText(project), @"<ProjectReference Include=""([^""]+)""").Any(m => Reaches(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(project)!, m.Groups[1].Value.Replace('\\', '/')))));
    }
}
