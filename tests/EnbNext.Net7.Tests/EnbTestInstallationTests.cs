using System.Reflection;
using System.Runtime.CompilerServices;
using EnbNext.Assets;
using EnbNext.Installation;
using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The rule that nothing of ours writes into the player's Earth &amp; Beyond folder, held for the tests (<see cref="EnbTestInstallation"/>).</summary>
public sealed class EnbTestInstallationTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-guard-" + Guid.NewGuid().ToString("N"));

    public EnbTestInstallationTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        EnbTestInstallation.Erase(_folder);
    }

    private static bool Below(string path, string root) => Path.GetFullPath(path).StartsWith(Path.GetFullPath(root).TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>No path that a test can get leads there: neither by the locator, whatever it is asked, nor by the settings.</summary>
    [InstalledRetailFact]
    public void A_test_does_not_know_the_players_folder()
    {
        string real = EnbTestInstallation.Real!, root = EnbTestInstallation.Root!;
        Assert.False(Below(root, real) || Below(real, root));
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        Assert.Equal(root, paths.RootDirectory, ignoreCase: true);
        Assert.Equal(root, EnbInstallSettings.Load().EarthAndBeyondFolder);
        foreach (var text in typeof(EnbInstalledAssetPaths).GetProperties().Where(static p => p.PropertyType == typeof(string)))
            Assert.False(Below((string)text.GetValue(paths)!, real), text.Name);
        Assert.True(paths.TryResolveRetailLooseResource("splines.wsd", out string loose));
        Assert.True(Below(loose, root) && !Below(loose, real), loose);
        Assert.True(File.Exists(paths.ClientExecutablePath) && Directory.GetFiles(paths.MixFilesDirectory).Length > 100);
    }

    /// <summary>What a client writes goes into the copy; the rest of the copy cannot be written at all. The player's folder is the same afterwards.</summary>
    [InstalledRetailFact]
    public void What_is_written_goes_into_the_copy()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        Assert.Equal(EnbTestInstallation.Root, paths.RootDirectory, ignoreCase: true); // not a byte before this holds
        var before = EnbTestInstallation.Look(EnbTestInstallation.Real!);
        string options = Path.Combine(paths.ClientOutputDirectory, "player32343_options.ini");
        File.WriteAllText(options, "x");
        File.Delete(options);
        string log = Path.Combine(Path.GetDirectoryName(paths.ClientExecutablePath)!, "chat-of-a-test.log");
        File.WriteAllText(log, "x");
        File.Delete(log);
        Assert.Throws<UnauthorizedAccessException>(() => new FileStream(paths.BassetIniPath, FileMode.Open, FileAccess.ReadWrite).Dispose());
        Assert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(paths.SpaceCameraIniPath, ""));
        var after = EnbTestInstallation.Look(EnbTestInstallation.Real!);
        Assert.DoesNotContain(EnbTestInstallation.Changes(before, after), name => name.Contains("chat-of-a-test", StringComparison.Ordinal) || name.EndsWith(Path.GetFileName(options), StringComparison.Ordinal));
        Assert.NotEmpty(before);
    }

    private string Game(string name)
    {
        string root = Path.Combine(_folder, name);
        foreach (var (file, text) in new[] { ("release/client.exe", "exe"), ("release/chat.log", "log"), ("Data/client/ini/basset.ini", "ini"), ("Data/client/mixfiles/a.mix", "mix"), ("Data/client/output/sector_1.pld", "one"), ("Data/common/x.ini", "x") })
        {
            string path = Path.Combine(root, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }
        return root;
    }

    // The files of a folder that have one of the names in them, as the game or as Windows writes text, or in their own name. No name is ever told, not by a red test either.
    private static string[] With(string root, params string[] names)
    {
        var found = new List<string>();
        foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
        {
            string path = Path.GetRelativePath(root, file);
            byte[] bytes = File.ReadAllBytes(file);
            string wide = System.Text.Encoding.Unicode.GetString(bytes), odd = bytes.Length > 1 ? System.Text.Encoding.Unicode.GetString(bytes, 1, bytes.Length - 1) : "", narrow = System.Text.Encoding.Latin1.GetString(bytes);
            foreach (string name in names)
            {
                if (path.Contains(name, StringComparison.OrdinalIgnoreCase)) found.Add("the name of a file (" + Path.GetExtension(path) + ")");
                else if (new[] { narrow, wide, odd }.Any(text => text.Contains(name, StringComparison.OrdinalIgnoreCase))) found.Add(path);
            }
        }
        return [.. found.Distinct()];
    }

    private static string LastPlayer(string root) => File.ReadLines(Path.Combine(root, "Data", "client", "output", "login.ini"), System.Text.Encoding.Latin1).Where(static line => line.StartsWith("Name=", StringComparison.OrdinalIgnoreCase)).Select(static line => line[5..].Trim()).FirstOrDefault("");

    /// <summary>Whoever plays here: the tests have another name, and the player's own is nowhere in what they get. The login screen of every picture shows the name in login.ini.</summary>
    [InstalledRetailFact]
    public void The_player_is_not_in_the_copy()
    {
        string real = EnbTestInstallation.Real!, copy = Path.Combine(_folder, "copy");
        Assert.True(LastPlayer(EnbTestInstallation.Root!) == EnbTestInstallation.Player, "login.ini has another name than the tests'."); // the one that this process has
        EnbTestInstallation.Own(real, copy);
        Assert.True(LastPlayer(copy) == EnbTestInstallation.Player, "login.ini has another name than the tests'.");
        Assert.True(File.Exists(Path.Combine(copy, "release", "client.exe")));
        Assert.DoesNotContain(Directory.GetFiles(Path.Combine(copy, "Data", "client", "output")), static file => Path.GetExtension(file) != ".pld" && Path.GetFileName(file) != "login.ini");
        if (!File.Exists(Path.Combine(real, "Data", "client", "output", "login.ini")) || LastPlayer(real) is not { Length: > 0 } own || own.Equals(EnbTestInstallation.Player, StringComparison.OrdinalIgnoreCase)) return; // nobody ever logged in
        Assert.NotEmpty(With(Path.Combine(real, "Data", "client", "output"), own)); // it is found where it is
        Assert.Empty(With(copy, own));
    }

    /// <summary>The same with a game of ours that has the names wherever a game has them.</summary>
    [Fact]
    public void Nothing_personal_is_copied()
    {
        string real = Game("played"), copy = Path.Combine(_folder, "copy"), output = Path.Combine(real, "Data", "client", "output");
        const string account = "Wolpertinger", character = "Elwetritsch";
        foreach (string file in new[] { "release/_except.txt", "release/launch.bat", "release/ScreenShot0001.jpg", "release/crash.dmp", "release/logs/client_d3d9.log", "Data/client/output/player1_log-2.ini", "Data/client/output/chat.ini", "Data/client/output/shortcut.ini", "Data/client/output/startup.arg", "Data/client/output/force.txt" })
        {
            string path = Path.Combine(real, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "x" + account + " as " + character, file.EndsWith(".dmp", StringComparison.Ordinal) ? System.Text.Encoding.Unicode : System.Text.Encoding.Latin1);
        }
        File.WriteAllText(Path.Combine(output, "login.ini"), "[LOGIN_DATA]\r\nName=" + account + "\r\n\r\n");
        foreach (string chosen in new[] { "cam7.ini", "keymap.ini", "player1_options.ini" }) File.WriteAllText(Path.Combine(output, chosen), "his choice");
        File.WriteAllText(Path.Combine(real, "release", "tutorial.dat"), "he has played it");
        Assert.Equal(11, With(real, account, character).Length);
        var before = EnbTestInstallation.Look(real);
        EnbTestInstallation.Own(real, copy);
        Assert.Empty(With(copy, account, character));
        Assert.Equal(EnbTestInstallation.Player, LastPlayer(copy));
        Assert.Equal(["client.exe", "login.ini", "sector_1.pld"], Directory.GetFiles(copy, "*", SearchOption.AllDirectories).Select(Path.GetFileName).Order(StringComparer.Ordinal)); // what he has chosen is not there, what is no one's is
        Assert.Empty(EnbTestInstallation.Changes(before, EnbTestInstallation.Look(real))); // the player's own is only read
    }

    /// <summary>The guard sees each kind of change, and nothing where there is none.</summary>
    [Fact]
    public void The_guard_sees_a_change()
    {
        string root = Game("game");
        string[] After(Action change)
        {
            var before = EnbTestInstallation.Look(root);
            change();
            return EnbTestInstallation.Changes(before, EnbTestInstallation.Look(root));
        }
        string log = Path.Combine(root, "release", "chat.log"), options = Path.Combine(root, "Data", "client", "output", "sector_1.pld"), camera = Path.Combine(root, "Data", "client", "output", "cam77.ini");
        Assert.Empty(After(() => File.ReadAllText(log)));
        Assert.Equal([Path.GetRelativePath(root, log)], After(() => File.AppendAllText(log, "one line more")));
        Assert.Equal([Path.GetRelativePath(root, camera)], After(() => File.WriteAllText(camera, "")));
        Assert.Equal([Path.GetRelativePath(root, options)], After(() => File.SetLastWriteTimeUtc(options, new DateTime(2026, 12, 24, 0, 0, 0, DateTimeKind.Utc)))); // the same size
        Assert.Equal([Path.GetRelativePath(root, camera)], After(() => File.Delete(camera)));
        foreach (string beside in new[] { "gpatch.cfg", "news.txt" }) Assert.Equal([beside], After(() => File.WriteAllText(Path.Combine(root, beside), ""))); // the folder itself, not only release and Data
    }

    /// <summary>The game runs, and has two of its files for itself for a moment: the process waits for them. Without global.th6, which the game deletes when it starts, there is a copy too.</summary>
    [Fact]
    public void The_game_runs_meanwhile()
    {
        string real = Game("running"), below = Path.Combine(_folder, "beside");
        string options = Path.Combine("Data", "client", "output", "sector_1.pld"), pictures = Path.Combine("Data", "client", "mixfiles", "global.th6");
        File.WriteAllText(Path.Combine(real, pictures), "th6");
        var held = new[] { pictures, options }.Select(f => new FileStream(Path.Combine(real, f), FileMode.Open, FileAccess.ReadWrite, FileShare.None)).ToArray();
        var game = new Thread(() =>
        {
            foreach (var file in held)
            {
                Thread.Sleep(400);
                file.Dispose();
            }
        });
        game.Start();
        string root = EnbTestInstallation.Make(real, below, out var mine);
        game.Join();
        Assert.Equal(("one", "th6"), (File.ReadAllText(Path.Combine(root, options)), File.ReadAllText(Path.Combine(root, pictures))));
        EnbTestInstallation.Leave(root, mine);

        File.Delete(Path.Combine(real, pictures));
        root = EnbTestInstallation.Make(real, below, out mine);
        Assert.False(File.Exists(Path.Combine(root, pictures)));
        Assert.Equal("one", File.ReadAllText(Path.Combine(root, options)));
        EnbTestInstallation.Leave(root, mine);
    }

    /// <summary>Two processes at once: each has its own folder to write, both read the same copy; a place that is free again begins anew.</summary>
    [Fact]
    public void Each_process_has_its_own()
    {
        string real = Game("real"), below = Path.Combine(_folder, "below");
        var before = EnbTestInstallation.Look(real);
        string first = EnbTestInstallation.Make(real, below, out var one), second = EnbTestInstallation.Make(real, below, out var two);
        Assert.NotEqual(first, second);
        string Read(string root, string file) => File.ReadAllText(Path.Combine(root, file));
        Assert.Equal(("ini", "mix", "x", "one", "exe"), (Read(first, "Data/client/ini/basset.ini"), Read(first, "Data/client/mixfiles/a.mix"), Read(first, "Data/common/x.ini"), Read(first, "Data/client/output/sector_1.pld"), Read(first, "release/client.exe")));
        Assert.False(File.Exists(Path.Combine(first, "release", "chat.log")));
        File.WriteAllText(Path.Combine(first, "release", "chat.log"), "a test");
        File.WriteAllText(Path.Combine(first, "Data", "client", "output", "sector_1.pld"), "changed");
        Assert.Equal("one", Read(second, "Data/client/output/sector_1.pld"));
        Assert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(Path.Combine(first, "Data", "client", "ini", "basset.ini"), "changed"));
        one.Dispose();
        // What is there already is not made again: somebody has a file of it open, which could not be replaced then.
        using (File.OpenRead(Path.Combine(first, "Data", "client", "mixfiles", "a.mix"))) Assert.Equal(first, EnbTestInstallation.Make(real, below, out one));
        Assert.Equal("one", Read(first, "Data/client/output/sector_1.pld"));
        Assert.False(File.Exists(Path.Combine(first, "release", "chat.log")));
        Assert.Empty(EnbTestInstallation.Changes(before, EnbTestInstallation.Look(real)));
        one.Dispose();
        two.Dispose();
    }

    /// <summary>A process that ends leaves empty folders; what a killed one left goes with the next start, and so does the copy of a game that is another one now. Nothing goes behind a link.</summary>
    [Fact]
    public void What_a_process_left_goes()
    {
        string real = Game("real"), below = Path.Combine(_folder, "below");
        string first = EnbTestInstallation.Make(real, below, out var one), second = EnbTestInstallation.Make(real, below, out var two), third = EnbTestInstallation.Make(real, below, out var three);
        string Own(string root) => Path.Combine(root, "release", "client.exe");
        EnbTestInstallation.Leave(first, one);
        Assert.False(File.Exists(Own(first)));
        two.Dispose(); // killed
        Assert.True(File.Exists(Own(second)));
        string shared = Path.Combine(below, Path.GetFileName(third)[..^2]), mix = Path.Combine(shared, "Data", "client", "mixfiles", "a.mix");
        Assert.True(File.Exists(mix));
        // Somebody else's folder there is not ours.
        string other = Path.Combine(below, "of another program");
        Directory.CreateDirectory(other);

        Assert.Equal(first, EnbTestInstallation.Make(real, below, out one));
        Assert.True(File.Exists(Own(first)) && !File.Exists(Own(second)) && File.Exists(Own(third)) && File.Exists(mix)); // the third lives
        EnbTestInstallation.Leave(first, one);

        // The game was patched: another copy; the old one stays as long as a process has it.
        File.WriteAllText(Path.Combine(real, "Data", "client", "ini", "basset.ini"), "patched");
        string patched = EnbTestInstallation.Make(real, below, out var four);
        Assert.NotEqual(shared, Path.Combine(below, Path.GetFileName(patched)[..^2]));
        Assert.Equal("patched", File.ReadAllText(Path.Combine(patched, "Data", "client", "ini", "basset.ini")));
        Assert.True(File.Exists(mix) && File.Exists(Own(third)) && !Directory.Exists(first));
        EnbTestInstallation.Leave(third, three);
        EnbTestInstallation.Leave(patched, four);
        EnbTestInstallation.Leave(EnbTestInstallation.Make(real, below, out four), four);
        Assert.False(Directory.Exists(shared) || Directory.Exists(third));
        Assert.True(Directory.Exists(other) && File.Exists(Path.Combine(real, "Data", "client", "mixfiles", "a.mix")));
    }

    /// <summary>Only the tests say which game it is: the setter is internal, only assemblies of tests see it, and no line of src sets it.</summary>
    [Fact]
    public void Nothing_in_the_client_sets_the_folder()
    {
        var setter = typeof(EnbInstallSettings).GetProperty("OfThisProcess", BindingFlags.Static | BindingFlags.NonPublic)!.SetMethod!;
        Assert.True(setter.IsAssembly);
        Assert.Equal(["EnbNext.RetailRender.Tests", "EnbNext.Setup.Tests", "EnbNext.Setup.Window.Tests", "EnbNext.TestSupport"], typeof(EnbInstallSettings).Assembly.GetCustomAttributes<InternalsVisibleToAttribute>().Select(static a => a.AssemblyName).Order());
        if (Sources() is not { } src) return; // the tests run without them
        Assert.Equal(["EnbInstallDiscovery.cs", "EnbInstallSettings.cs"], Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories).Where(static file => !file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && File.ReadAllText(file).Contains("OfThisProcess", StringComparison.Ordinal)).Select(Path.GetFileName).Order());
        foreach (string file in new[] { "EnbInstallSettings.cs", "EnbInstallDiscovery.cs" }) Assert.DoesNotMatch(@"OfThisProcess\s*=(?!>)", File.ReadAllText(Path.Combine(src, "EnbNext.Installation", file)));
    }

    private static string? Sources([CallerFilePath] string here = "")
    {
        string src = Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "src");
        return Directory.Exists(src) ? Path.GetFullPath(src) : null;
    }
}
