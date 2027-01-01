using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EnbNext.App;
using EnbNext.Installation;
using Xunit;

namespace EnbNext.Setup.Tests;

/// <summary>A PC and the servers, both made up: nothing of it is the player's, and nobody is asked.</summary>
internal sealed class World : IDisposable
{
    public readonly string Root = Directory.CreateTempSubdirectory("enbnext-setup-").FullName;
    public readonly Dictionary<string, byte[]> Net = [];
    public readonly Dictionary<string, byte[]> Files = new(StringComparer.OrdinalIgnoreCase);
    public readonly List<string> Asked = [], Started = [], Forgotten = [];
    public readonly List<(string File, string Program)> Shortcuts = [];
    public IReadOnlyDictionary<string, object>? Entry;
    public readonly List<string> Games = [], Locked = [];
    public bool GoesOn = true, HasNetwork = true, NextRuns;
    /// <summary>The line breaks off behind so many bytes, once.</summary>
    public int? BreaksAfter;
    public Func<HttpRequestMessage, HttpResponseMessage?>? Answers;
    public Func<HttpRequestMessage, HttpResponseMessage> Site = static _ => new(HttpStatusCode.InternalServerError);
    public readonly DemoPackage Demo;

    public World()
    {
        (Net["/eandb_demo.exe"], Demo) = SmallDemo.Make();
        foreach (var (_, path, bytes) in SmallDemo.Files) if (!path.EndsWith("Mss32.dll", StringComparison.Ordinal)) Files[path] = bytes;
        Files["release/client.exe"] = Encoding.ASCII.GetBytes("the one of today");
        Files["Data/client/art/new.dds"] = new byte[3000];
        Files["Data/client/ini/auth.ini"] = Encoding.ASCII.GetBytes("[a]");
        List();
        Net["/Net7/Version.txt"] = Encoding.ASCII.GetBytes("545");
        Net["/Net7/Files/bin/cdata.dat"] = new byte[500];
        Net["/Net7/Files/database/GalaxyMap.dat"] = new byte[50];
        Net["/Net7/Files.txt"] = Lines([("bin/cdata.dat", new byte[500]), ("bin/LaunchNet7.exe", new byte[9]), ("database/GalaxyMap.dat", new byte[50])]);
        Release("0.1.0");
        foreach (string folder in new[] { Desktop, StartMenu }) Directory.CreateDirectory(folder);
    }

    public bool NoShortcuts { get; set; }
    public Action? OnRuns { get; set; }
    public bool IsOtherDrive { get; set; }
    public Dictionary<string, long> Free { get; } = new() { ["C:\\"] = 100L << 30, ["D:\\"] = 100L << 30 };
    /// <summary>Each answer breaks off after so many bytes.</summary>
    public int? BreaksEach { get; set; }

    public string Local => Path.Combine(Root, "local");
    public string Desktop => Path.Combine(Root, "desktop");
    public string StartMenu => Path.Combine(Root, "menu");
    public string Game => Path.Combine(Root, "Games", "Earth & Beyond");
    public string Own(params string[] way) => Path.Combine([Local, "EnbNext", .. way]);

    private static byte[] Lines(IEnumerable<(string Path, byte[] Bytes)> files) => Encoding.ASCII.GetBytes(string.Concat(files.Select(static f => $"./{f.Path}\t{EnbUpdateFile.CrcOf(f.Bytes):X8}\t{f.Bytes.Length}\n")));

    public void List(string version = "320")
    {
        Net["/Client/Version.txt"] = Encoding.ASCII.GetBytes(version);
        Net["/Client/Files.txt"] = Lines(Files.Select(static f => (f.Key, f.Value)));
        foreach (var (path, bytes) in Files) Net["/Client/Files/" + path] = bytes;
    }

    public void Release(string version, byte[]? package = null)
    {
        var zip = new MemoryStream();
        if (package is not null) zip.Write(package);
        else using (var all = new ZipArchive(zip, ZipArchiveMode.Create, true))
            foreach (var (name, bytes) in new[] { ("EnbNext/EnbNext.exe", File.ReadAllBytes(typeof(World).Assembly.Location)), ("EnbNext/vcruntime/a.dll", new byte[10]), ("EnbNext/only-" + version + ".dll", new byte[7]), ("EnbNext/version.txt", Encoding.ASCII.GetBytes(version)) })
                using (var entry = all.CreateEntry(name).Open()) entry.Write(bytes);
        string file = $"EnbNext-{version}-win-x64.zip";
        Net["/" + file] = zip.ToArray();
        Net["/latest"] = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { tag_name = "v" + version, assets = new object[] { new { name = "EnbNext-linux-x64.tar.gz", size = 1, digest = "sha256:0", browser_download_url = "https://net.test/no" }, new { name = file, size = zip.Length, digest = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(zip.ToArray())), browser_download_url = "https://net.test/" + file } } }));
    }

    public SetupHost Host() => new(new SetupPlaces
    {
        Local = Local, Desktop = Desktop, StartMenu = StartMenu, DefaultGame = Game,
        Games = () => Games, Launcher = static () => null, Shadow = folder => Path.Combine(Root, "shadow"),
        Entry = values => Entry = values,
        Shortcut = (file, program, _) => { if (NoShortcuts) throw new UnauthorizedAccessException("protected"); Shortcuts.Add((file, program)); File.WriteAllText(file, program); },
        Handler = () => new Line(this), Site = () => new Net7SiteAccounts(new SiteLine(this)),
        Updates = [new("http://net.test/")], DemoAddress = new("https://net.test/eandb_demo.exe"), Release = new("https://net.test/latest"),
        Demo = Demo, HasNetwork = () => HasNetwork, Runs = folder => { OnRuns?.Invoke(); return NextRuns && folder.EndsWith("EnbNext", StringComparison.Ordinal); }, DriveOf = path => IsOtherDrive && path.StartsWith(Path.Combine(Root, "Games"), StringComparison.Ordinal) ? "D:\\" : "C:\\", FreeOn = drive => Free[drive], Start = program => { Started.Add(program); return new Begun(this); }, StartsWithin = StartsWithin, LooksEach = TimeSpan.FromMilliseconds(1), Forget = Forgotten.Add,
        MayWrite = file => !Locked.Exists(l => file.StartsWith(l, StringComparison.OrdinalIgnoreCase)),
        Missing = static client => File.ReadAllText(client) == "the one of today" ? null : "a piece",
        Program = typeof(World).Assembly.Location, Again = TimeSpan.Zero,
    });

    /// <summary>How an EnbNext that was started is found, one look after the other; the last one stays.</summary>
    public NextState[] Looks = [NextState.Stands];
    public TimeSpan StartsWithin = TimeSpan.FromMinutes(1);
    public int Looked, LetGo;

    private sealed class Begun(World world) : INextStart
    {
        public int Code => 7;
        public NextState Look() => world.Looks[Math.Min(world.Looked++, world.Looks.Length - 1)];
        public void Dispose() => world.LetGo++;
    }

    public void Dispose() => Directory.Delete(Root, true);

    private sealed class SiteLine(World world) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage asks, CancellationToken stop) => Task.FromResult(world.Site(asks));
    }

    private sealed class Line(World world) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage asks, CancellationToken stop) => Task.FromResult(Send(asks, stop));

        protected override HttpResponseMessage Send(HttpRequestMessage asks, CancellationToken stop)
        {
            string path = Uri.UnescapeDataString(asks.RequestUri!.AbsolutePath);
            long from = asks.Headers.Range?.Ranges.First().From ?? 0;
            lock (world.Asked) world.Asked.Add(path + (from > 0 ? "@" + from : ""));
            if (!world.HasNetwork) throw new HttpRequestException("no network");
            if (world.Answers?.Invoke(asks) is { } own) return own;
            if (!world.Net.TryGetValue(path, out byte[]? bytes)) return new(HttpStatusCode.NotFound);
            if (!world.GoesOn) from = 0;
            byte[] rest = bytes[(int)from..];
            var says = new HttpResponseMessage(from > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK) { Content = world.BreaksAfter is { } most && most < rest.Length ? new StreamContent(new Breaks(rest[..most])) : new ByteArrayContent(rest) };
            world.BreaksAfter = world.BreaksEach;
            says.Content.Headers.ContentLength = rest.Length;
            if (from > 0) says.Content.Headers.ContentRange = new(from, bytes.Length - 1, bytes.Length);
            if (world.GoesOn) says.Headers.AcceptRanges.Add("bytes");
            return says;
        }
    }

    private sealed class Breaks(byte[] bytes) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken stop = default)
            => Position == Length ? throw new IOException("broken", new System.Net.Sockets.SocketException(10054)) : base.ReadAsync(buffer, stop);
    }
}

public sealed class SetupHostTests : IDisposable
{
    private readonly World _world = new();
    public void Dispose() => _world.Dispose();

    private static readonly SetupChoice s_yes = new(Agreed: true);

    private static async Task All(SetupHost host, SetupChoice? choice = null)
    {
        foreach (var step in new[] { SetupStep.Game, SetupStep.GameFiles, SetupStep.Next }) Assert.Equal((step, SetupFault.None), (step, await host.DoAsync(step, choice ?? s_yes)));
    }

    [Fact]
    public async Task FromNothingToPlaying()
    {
        await using var host = _world.Host();
        await host.LookAsync();
        Assert.Equal([StepState.Missing, StepState.Waits, StepState.Missing, StepState.Missing], host.Now.Steps.Select(static s => s.State));
        Assert.Equal((_world.Game, _world.Demo.Length, false, null), (host.Now[SetupStep.Game].Folder, host.Now[SetupStep.Game].Bytes, host.Now.CanPlay, host.Now.IsModern));
        Assert.Empty(_world.Asked);
        Assert.False(Directory.Exists(_world.Own()));

        Assert.Equal(SetupFault.NotAgreed, await host.DoAsync(SetupStep.Game, new()));
        Assert.Empty(_world.Asked);
        var seen = new List<SetupProgress>();
        host.Changed += () => { if (host.Now.Progress is { } p) lock (seen) seen.Add(p); };
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.Game, s_yes));
        Assert.Equal((StepState.Ready, true, StepState.Missing), (host.Now[SetupStep.Game].State, host.Now[SetupStep.Game].IsOurs, host.Now[SetupStep.GameFiles].State));
        foreach (var (_, path, bytes) in SmallDemo.Files) Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(_world.Game, path)));
        Assert.Contains(seen, static p => p is { Work: SetupWork.Downloading, Keeps: true });
        Assert.Contains(seen, static p => p is { Work: SetupWork.Placing, CanStop: false });

        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.GameFiles, s_yes));
        Assert.Equal((StepState.Ready, "320", false), (host.Now[SetupStep.GameFiles].State, host.Now[SetupStep.GameFiles].Version, host.Now.CanPlay));
        foreach (var (path, bytes) in _world.Files) Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(_world.Game, path)));
        Assert.DoesNotContain("/Net7/Files/bin/LaunchNet7.exe", _world.Asked);
        Assert.False(File.Exists(_world.Own("setup", "eandb_demo.exe")));

        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.Next, s_yes));
        Assert.Equal((StepState.Ready, "0.1.0", true, true), (host.Now[SetupStep.Next].State, host.Now[SetupStep.Next].Version, host.Now.CanPlay, host.Now.IsModern));
        string program = Path.Combine(_world.Local, "Programs", "EnbNext", "EnbNext.exe");
        Assert.Equal([(Path.Combine(_world.StartMenu, "EnbNext.lnk"), program), (Path.Combine(_world.Desktop, "EnbNext.lnk"), program)], _world.Shortcuts);
        Assert.Equal($"\"{_world.Own("setup", "EnbNext-Setup.exe")}\" --remove", _world.Entry!["UninstallString"]);
        Assert.Equal("""{"QuickSetup":{"Wish":"Modern"}}""", File.ReadAllText(_world.Own("startup.json")));
        // What EnbNext reads at its start.
        var kept = EnbInstallSettings.Load(_world.Own("install.json"));
        Assert.Equal((_world.Game, _world.Own("Net-7")), (kept.EarthAndBeyondFolder, kept.Net7Folder));
        Assert.True(EnbInstallDiscovery.IsLauncherFolder(kept.Net7Folder));
        Assert.Equal(SetupFault.None, await host.PlayAsync(default));
        Assert.Equal([program], _world.Started);
        Assert.Equal(["Programs", "EnbNext"], new[] { "Programs", "EnbNext" }.Where(d => Directory.Exists(Path.Combine(_world.Local, d))));
        Assert.Equal(["EnbNext"], Directory.GetDirectories(Path.Combine(_world.Local, "Programs")).Select(Path.GetFileName));
        Assert.Equal(["Earth & Beyond"], Directory.GetDirectories(Path.GetDirectoryName(_world.Game)!).Select(Path.GetFileName));
    }

    [Fact]
    public async Task PlayWaitsForTheWindow()
    {
        await using var host = _world.Host();
        await All(host, s_yes);
        _world.Looks = [NextState.Starting, NextState.Starting, NextState.Stands];
        Assert.Equal(SetupFault.None, await host.PlayAsync(default));
        Assert.Equal((3, 1), (_world.Looked, _world.LetGo));

        (_world.Looked, _world.Looks) = (0, [NextState.Starting, NextState.Ended]);
        Assert.Equal(SetupFault.Other, await host.PlayAsync(default));
        Assert.Contains("EnbNext ended with 7 before its window was there.", File.ReadAllText(host.LogFile));

        // Nobody waits any more: it is let go of, and not ended.
        (_world.Looked, _world.Looks) = (0, [NextState.Starting]);
        using var stop = new CancellationTokenSource(30);
        Assert.Equal(SetupFault.Stopped, await host.PlayAsync(stop.Token));
        Assert.Equal((3, 3), (_world.LetGo, _world.Started.Count));
    }

    [Fact]
    public async Task AnEnbNextThatTakesTooLongIsLeftAlone()
    {
        _world.StartsWithin = TimeSpan.FromMilliseconds(40);
        await using var host = _world.Host();
        await All(host, s_yes);
        _world.Looks = [NextState.Starting];
        Assert.Equal(SetupFault.None, await host.PlayAsync(default));
        Assert.True(_world.Looked > 1);
    }

    [Fact]
    public async Task AProgramThatEndsWithoutAWindowHasEnded()
    {
        if (!OperatingSystem.IsWindows()) return;
        var how = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c exit 3") { UseShellExecute = false, CreateNoWindow = true };
        using var next = new NextStart(how);
        for (int i = 0; i < 1000 && next.Look() == NextState.Starting; i++) await Task.Delay(10);
        Assert.Equal((NextState.Ended, 3), (next.Look(), next.Code));
    }

    [Fact]
    public async Task AnotherStartFindsItAll()
    {
        await using (var host = _world.Host()) await All(host, s_yes with { IsModern = false, DesktopShortcut = false });
        _world.Asked.Clear();
        await using var again = _world.Host();
        await again.LookAsync();
        Assert.Equal([StepState.Ready, StepState.Unchecked, StepState.Ready, StepState.Missing], again.Now.Steps.Select(static s => s.State));
        Assert.Equal((true, false), (again.Now.CanPlay, again.Now.IsModern));
        Assert.Single(_world.Shortcuts);
        Assert.Empty(_world.Asked);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ADownloadThatBreaksOffGoesOn(bool server)
    {
        _world.GoesOn = server;
        _world.BreaksAfter = 20_000;
        await using var host = _world.Host();
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.Game, s_yes));
        Assert.Equal(["/eandb_demo.exe", "/eandb_demo.exe@20000"], _world.Asked);
    }

    [Fact]
    public async Task ItIsStoppedAndGoesOnAnotherTime()
    {
        await using (var host = _world.Host())
        {
            host.Changed += () => { if (host.Now.Progress is { Work: SetupWork.Downloading, Bytes: > 0 }) host.Stop(); };
            _world.Answers = asks =>
            {
                var says = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new Slow(_world.Net["/eandb_demo.exe"])) };
                says.Content.Headers.ContentLength = _world.Demo.Length;
                return says;
            };
            Assert.Equal(SetupFault.Stopped, await host.DoAsync(SetupStep.Game, s_yes));
            Assert.Equal((StepState.Missing, SetupFault.Stopped, null), (host.Now[SetupStep.Game].State, host.Now[SetupStep.Game].Fault, host.Now.Progress));
        }

        Assert.False(Directory.Exists(_world.Game));
        long part = new FileInfo(_world.Own("setup", "eandb_demo.exe.part")).Length;
        Assert.InRange(part, 1, _world.Demo.Length - 1);
        _world.Answers = null;
        _world.Asked.Clear();
        await using var again = _world.Host();
        Assert.Equal(SetupFault.None, await again.DoAsync(SetupStep.Game, s_yes));
        Assert.Equal(["/eandb_demo.exe@" + part], _world.Asked);
    }

    private sealed class Slow(byte[] bytes) : MemoryStream(bytes)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken stop = default)
        {
            await Task.Delay(200, stop);
            return await base.ReadAsync(buffer[..Math.Min(buffer.Length, 5000)], stop);
        }
    }

    public enum Wrong { Longer, OtherOfTheSameLength, DamagedOnce, DamagedEachTime }

    [Theory]
    [InlineData(Wrong.Longer, SetupFault.OtherFile)]
    [InlineData(Wrong.OtherOfTheSameLength, SetupFault.OtherFile)]
    [InlineData(Wrong.DamagedOnce, SetupFault.None)]
    [InlineData(Wrong.DamagedEachTime, SetupFault.Damaged)]
    public async Task AnotherDemoIsNeverUsed(Wrong wrong, SetupFault fault)
    {
        byte[] right = _world.Net["/eandb_demo.exe"];
        int times = 0;
        _world.Answers = _ =>
        {
            byte[] sent = wrong == Wrong.Longer ? [.. right, 0] : [.. right];
            times++;
            if (wrong == Wrong.OtherOfTheSameLength || wrong == Wrong.DamagedOnce && times == 1) sent[500] ^= 1;
            if (wrong == Wrong.DamagedEachTime) sent[500 + times] ^= 1;
            return new(HttpStatusCode.OK) { Content = new ByteArrayContent(sent) };
        };
        await using var host = _world.Host();
        Assert.Equal(fault, await host.DoAsync(SetupStep.Game, s_yes));
        Assert.Equal(fault == SetupFault.None, Directory.Exists(_world.Game));
        Assert.False(File.Exists(_world.Own("setup", "eandb_demo.exe.part")));
        Assert.Equal(wrong == Wrong.Longer ? 1 : 2, times);
    }

    [Fact]
    public async Task WithoutAServerItSaysWhich()
    {
        await using var host = _world.Host();
        _world.Answers = static _ => new(HttpStatusCode.BadGateway);
        Assert.Equal(SetupFault.Line, await host.DoAsync(SetupStep.Game, s_yes));
        Assert.Equal(SetupFault.Line, await host.DoAsync(SetupStep.Next, s_yes));
        _world.HasNetwork = false;
        Assert.Equal(SetupFault.Offline, await host.DoAsync(SetupStep.Game, s_yes));
        _world.HasNetwork = true;
        _world.Answers = null;
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.Game, s_yes));
        Assert.Equal(SetupFault.None, host.Now[SetupStep.Game].Fault);
        _world.Answers = static asks => asks.RequestUri!.AbsolutePath.EndsWith("new.dds", StringComparison.Ordinal) ? new(HttpStatusCode.BadGateway) : null;
        Assert.Equal(SetupFault.Line, await host.DoAsync(SetupStep.GameFiles, s_yes));
        Assert.Equal(SmallDemo.Files[0].Bytes, File.ReadAllBytes(Path.Combine(_world.Game, "release", "client.exe"))); // nothing was put in place
        Assert.False(host.Now.CanPlay);
    }

    [Fact]
    public async Task WhatIsBrokenIsFoundAndMended()
    {
        await using var host = _world.Host();
        await All(host);
        Assert.Equal(SetupFault.None, await host.CheckAsync());
        Assert.Equal(StepState.Ready, host.Now[SetupStep.GameFiles].State);
        string art = Path.Combine(_world.Game, "Data", "client", "art", "new.dds"), mix = Path.Combine(_world.Game, "Data", "client", "mixfiles", "art.mix");
        byte[] spoilt = File.ReadAllBytes(mix);
        spoilt[7] ^= 1;
        File.WriteAllBytes(mix, spoilt);
        File.WriteAllText(Path.Combine(_world.Game, "Data", "client", "ini", "auth.ini"), "the server's name");
        Assert.Equal(SetupFault.None, await host.CheckAsync());
        Assert.Equal((StepState.Broken, 1, 200_000L), (host.Now[SetupStep.GameFiles].State, host.Now[SetupStep.GameFiles].Files, host.Now[SetupStep.GameFiles].Bytes));
        Assert.Equal(spoilt, File.ReadAllBytes(mix)); // it only looked
        File.Delete(art);
        await host.LookAsync();
        Assert.Equal((StepState.Broken, 1, 3000L, false), (host.Now[SetupStep.GameFiles].State, host.Now[SetupStep.GameFiles].Files, host.Now[SetupStep.GameFiles].Bytes, host.Now.CanPlay));
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.GameFiles, s_yes));
        Assert.Equal(_world.Files["Data/client/mixfiles/art.mix"], File.ReadAllBytes(mix));
        Assert.Equal(StepState.Ready, host.Now[SetupStep.GameFiles].State);
        Assert.Equal("the server's name", File.ReadAllText(Path.Combine(_world.Game, "Data", "client", "ini", "auth.ini")));
    }

    [Fact]
    public async Task AGameThatIsThereIsTakenAsItIs()
    {
        string game = Path.Combine(_world.Root, "elsewhere", "E&B");
        foreach (var (path, bytes) in _world.Files) Write(Path.Combine(game, path), bytes);
        _world.Games.Add(game);
        await using var host = _world.Host();
        await host.LookAsync();
        Assert.Equal((StepState.Ready, game, false, null), (host.Now[SetupStep.Game].State, host.Now[SetupStep.Game].Folder, host.Now[SetupStep.Game].IsOurs, host.Now[SetupStep.Game].From));
        Assert.Equal(StepState.Missing, host.Now[SetupStep.GameFiles].State); // nobody knows yet whether it is that of today
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.GameFiles, s_yes));
        Assert.DoesNotContain(_world.Asked, static a => a.StartsWith("/Client/Files/", StringComparison.Ordinal));
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.Next, s_yes));
        Assert.Equal((null, 0L), ((await host.LookAtRemovalAsync()).GameFolder, (await host.LookAtRemovalAsync()).GameBytes));
        Assert.Equal(SetupFault.None, await host.RemoveAsync(new(Game: true, OwnFiles: true, Settings: true)));
        foreach (var (path, bytes) in _world.Files) Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(game, path)));
    }

    private static void Write(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    [Fact]
    public async Task AGameWhereNobodyMayWriteGivesItsFilesToASecondOne()
    {
        string old = Path.Combine(_world.Root, "Program Files", "E&B");
        foreach (var (_, path, bytes) in SmallDemo.Files) Write(Path.Combine(old, path), bytes);
        foreach (var (path, bytes) in _world.Files) Write(Path.Combine(old, path), bytes);
        Write(Path.Combine(old, "EBCONFIG", "MSS32.DLL"), new byte[4]); // not the demo's, and in no list
        Write(Path.Combine(old, "release", "d3d8.dll"), new byte[4]);
        Write(Path.Combine(old, "Data", "client", "output", "keymap.ini"), [1]);
        Write(Path.Combine(old, "Data", "client", "output", "player1.ini"), [2]);
        Write(Path.Combine(_world.Root, "shadow", "Data", "client", "output", "keymap.ini"), [3]);
        _world.Files.Remove("EBCONFIG/MSS32.DLL");
        _world.List();
        var before = Snapshot(old);
        _world.Games.Add(old);
        _world.Locked.Add(old);
        await using var host = _world.Host();
        await host.LookAsync();
        Assert.Equal((StepState.Missing, _world.Game, old, 0L), (host.Now[SetupStep.Game].State, host.Now[SetupStep.Game].Folder, host.Now[SetupStep.Game].From, host.Now[SetupStep.Game].Bytes));
        Assert.Equal(FolderAnswer.HasGameWithoutRights, (await host.LookAtFolderAsync(old)).Answer);
        await All(host, new());
        Assert.DoesNotContain("/eandb_demo.exe", _world.Asked);
        Assert.Equal(before, Snapshot(old));
        Assert.Equal((_world.Game, true, null), (host.Now[SetupStep.Game].Folder, host.Now[SetupStep.Game].IsOurs, host.Now[SetupStep.Game].From));
        string output = Path.Combine(_world.Game, "Data", "client", "output");
        Assert.Equal([3], File.ReadAllBytes(Path.Combine(output, "keymap.ini")));
        Assert.Equal([2], File.ReadAllBytes(Path.Combine(output, "player1.ini")));
        Assert.False(File.Exists(Path.Combine(_world.Game, "release", "d3d8.dll")) || File.Exists(Path.Combine(_world.Game, "EBCONFIG", "MSS32.DLL")));
        foreach (var (path, bytes) in _world.Files) Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(_world.Game, path)));

        // It had all of today: nothing of it is fetched, and a repair looks there too.
        Assert.DoesNotContain(_world.Asked, static a => a.StartsWith("/Client/Files/", StringComparison.Ordinal));
        string broken = Path.Combine(_world.Game, "Data", "client", "art", "new.dds");
        File.WriteAllBytes(broken, [1]);
        Assert.Equal(SetupFault.None, await host.CheckAsync());
        Assert.Equal(StepState.Broken, host.Now[SetupStep.GameFiles].State);
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.GameFiles, s_yes));
        Assert.Equal(_world.Files["Data/client/art/new.dds"], File.ReadAllBytes(broken));
        Assert.DoesNotContain(_world.Asked, static a => a.StartsWith("/Client/Files/", StringComparison.Ordinal));
        Assert.Equal(before, Snapshot(old));
    }

    [Fact]
    public async Task WhatTheOldGameHasOtherwiseIsFetched()
    {
        string old = Path.Combine(_world.Root, "Program Files", "E&B");
        foreach (var (_, path, bytes) in SmallDemo.Files) Write(Path.Combine(old, path), bytes);
        foreach (var (path, bytes) in _world.Files) Write(Path.Combine(old, path), bytes);
        byte[] other = new byte[3000];
        other[2999] = 1;
        Write(Path.Combine(old, "Data", "client", "art", "new.dds"), other); // as long as the right one
        string before = Snapshot(old);
        _world.Games.Add(old);
        _world.Locked.Add(old);
        await using var host = _world.Host();
        await host.LookAsync();
        await All(host, new());
        Assert.Equal("/Client/Files/Data/client/art/new.dds", Assert.Single(_world.Asked, static a => a.StartsWith("/Client/Files/", StringComparison.Ordinal)));
        foreach (var (path, bytes) in _world.Files) Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(_world.Game, path)));
        Assert.Empty(Directory.GetFiles(_world.Game, "*.enbnext-*", SearchOption.AllDirectories));
        Assert.Equal(before, Snapshot(old));
    }

    private static string Snapshot(string folder) => string.Join('\n', new DirectoryInfo(folder).GetFiles("*", SearchOption.AllDirectories).OrderBy(static f => f.FullName, StringComparer.Ordinal).Select(static f => $"{f.FullName} {f.Length} {f.LastWriteTimeUtc:O}"));

    [Fact]
    public async Task ARemovedGameLeavesWhatThePlayerMade()
    {
        string output = Path.Combine(_world.Game, "Data", "client", "output", "keymap.ini"), picture = Path.Combine(_world.Game, "release", "Screenshots", "a.jpg");
        await using var host = _world.Host();
        await All(host);
        Write(output, [1]);
        Write(picture, [2]);
        Write(Path.Combine(_world.Game, "Data", "client", "mixfiles", "art.th6"), [9]);
        var can = await host.LookAtRemovalAsync();
        Assert.Equal((_world.Game, true, true), (can.GameFolder, can.HasOwnFiles, can.HasSettings));
        _world.NextRuns = true;
        Assert.Equal(SetupFault.Runs, await host.RemoveAsync(new(Game: true)));
        Assert.NotNull(_world.Entry);
        _world.NextRuns = false;

        // EnbNext alone.
        Assert.Equal(SetupFault.None, await host.RemoveAsync(new()));
        Assert.Equal((StepState.Ready, StepState.Missing, null), (host.Now[SetupStep.Game].State, host.Now[SetupStep.Next].State, _world.Entry));
        Assert.Empty(Directory.GetFiles(_world.Desktop).Concat(Directory.GetFiles(_world.StartMenu)));
        Assert.True(File.Exists(_world.Own("startup.json")));

        Assert.Equal(SetupFault.None, await host.RemoveAsync(new(Game: true)));
        Assert.Equal(["a.jpg", "keymap.ini", SetupHost.Mark], Directory.GetFiles(_world.Game, "*", SearchOption.AllDirectories).Select(static f => Path.GetFileName(f)).OrderBy(static n => n.Length));
        Assert.Equal(StepState.Missing, host.Now[SetupStep.Game].State);

        // And there once more, with them.
        Assert.Equal(FolderAnswer.Fine, (await host.LookAtFolderAsync(_world.Game)).Answer);
        await All(host);
        Assert.Equal([1], File.ReadAllBytes(output));
        Assert.Equal([2], File.ReadAllBytes(picture));

        Assert.Equal(SetupFault.None, await host.RemoveAsync(new(Game: true, OwnFiles: true, Settings: true)));
        Assert.False(Directory.Exists(_world.Game));
        Assert.Equal(["setup"], Directory.GetFileSystemEntries(_world.Own()).Select(Path.GetFileName));
        Assert.Contains("site-login", _world.Forgotten);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WhatLiesBehindALinkIsNeverTouched(bool ownFiles)
    {
        string behind = Path.Combine(_world.Root, "behind"), link = Path.Combine(_world.Game, "Data", "client", "linked");
        Write(Path.Combine(behind, "client.exe"), [1]);
        await using var host = _world.Host();
        await All(host);
        using (var makes = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{behind}\"") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true })!)
            await makes.WaitForExitAsync();
        Assert.NotNull(new DirectoryInfo(link).LinkTarget);
        Assert.Equal(SetupFault.None, await host.RemoveAsync(new(Game: true, OwnFiles: ownFiles)));
        Assert.Equal([1], File.ReadAllBytes(Path.Combine(behind, "client.exe")));
        Assert.True(Directory.Exists(link));
        await All(host);
        Assert.Equal([1], File.ReadAllBytes(Path.Combine(behind, "client.exe")));
        Directory.Delete(link);
    }

    [Fact]
    public async Task OnlyWhatTheInstallerHasPutThereIsMovedOrRemoved()
    {
        string picked = Path.Combine(_world.Root, "mine"), game = Path.Combine(picked, "Earth & Beyond"), other = Path.Combine(game, "Other Game", "save.dat"), mod = Path.Combine(game, "Data", "client", "mods", "x.txt"), keys = Path.Combine(game, "Data", "client", "output", "keymap.ini");
        Write(Path.Combine(picked, "other.txt"), [5]);
        await using var host = _world.Host();
        await All(host, s_yes with { GameFolder = picked });
        Assert.Equal((game, true), (host.Now[SetupStep.Game].Folder, host.Now[SetupStep.Game].IsOurs));
        Assert.Equal(["other.txt"], Directory.GetFiles(picked).Select(Path.GetFileName));
        foreach (string file in new[] { other, mod, keys }) Write(file, [6]);
        Directory.CreateDirectory(Path.Combine(game, "empty"));
        Write(Path.Combine(game, "Data", "client", "mixfiles", "art.th6"), [9]);

        Assert.Equal(SetupFault.None, await host.RemoveAsync(new(Game: true, OwnFiles: true, Settings: true)));
        Assert.Equal(["save.dat", "x.txt"], Directory.GetFiles(game, "*", SearchOption.AllDirectories).Where(static f => !f.EndsWith(SetupHost.Mark, StringComparison.Ordinal)).Select(static f => Path.GetFileName(f)).Order());
        Assert.True(Directory.Exists(Path.Combine(game, "empty")));
        Assert.True(File.Exists(Path.Combine(picked, "other.txt")));

        // There once more, while somebody holds one of the others.
        using (new FileStream(other, FileMode.Open, FileAccess.Read, FileShare.None))
            await All(host, s_yes with { GameFolder = picked });
        Assert.Equal((game, true), (host.Now[SetupStep.Game].Folder, host.Now[SetupStep.Game].IsOurs));
        Assert.False(Directory.Exists(game + ".enbnext-new"));
        Assert.Equal([6], File.ReadAllBytes(other));
        Assert.Equal(SetupFault.None, await host.RemoveAsync(new(Game: true, OwnFiles: true)));
        Assert.Equal([6], File.ReadAllBytes(other));

        // What another installer puts there later is not ours.
        foreach (var (path, bytes) in _world.Files) Write(Path.Combine(game, path), bytes);
        _world.Games.Add(game);
        await host.LookAsync();
        Assert.Equal((StepState.Ready, game, false), (host.Now[SetupStep.Game].State, host.Now[SetupStep.Game].Folder, host.Now[SetupStep.Game].IsOurs));
        Assert.Null((await host.LookAtRemovalAsync()).GameFolder);
    }

    [Fact]
    public async Task WhatThePlayerPutIntoTheFolderOfEnbNextStays()
    {
        string next = Path.Combine(_world.Local, "Programs", "EnbNext"), his = Path.Combine(next, "notes", "a.txt");
        await using var host = _world.Host();
        await All(host);
        Write(his, [1]);
        _world.Release("0.2.0");
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.Next, s_yes));
        Assert.Equal((true, true, false), (File.Exists(his), File.Exists(Path.Combine(next, "only-0.2.0.dll")), File.Exists(Path.Combine(next, "only-0.1.0.dll"))));
        Assert.Equal(["EnbNext"], Directory.GetDirectories(Path.GetDirectoryName(next)!).Select(Path.GetFileName));
        Assert.Equal(SetupFault.None, await host.RemoveAsync(new()));
        Assert.Equal([his], Directory.GetFiles(next, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task TexturePacksAndRecordingsStayWithoutTheSettings()
    {
        await using var host = _world.Host();
        await All(host);
        string[] stay = [_world.Own("TextureOverrides", "pack", "a.dds"), _world.Own("recordings", "a.enbrec"), _world.Own("something", "else.txt")];
        foreach (string file in stay) Write(file, [1]);
        foreach (string file in new[] { _world.Own("characters", "a.json"), _world.Own("modern-chat", "a.json"), _world.Own("groups.json"), _world.Own("Thumbnails", "a.png"), _world.Own("setup", "0123456789ABCDEF", "lib.dll") }) Write(file, [2]);
        Assert.Equal(SetupFault.None, await host.RemoveAsync(new(Game: true, OwnFiles: true, Settings: true)));
        Assert.Equal(stay.Order(), Directory.GetFiles(_world.Own(), "*", SearchOption.AllDirectories).Where(f => !f.StartsWith(_world.Own("setup"), StringComparison.Ordinal)).Order());
        Assert.Empty(Directory.GetDirectories(_world.Own("setup")));
    }

    [Fact]
    public async Task APackageThatFailsLeavesNothing()
    {
        string programs = Path.Combine(_world.Local, "Programs");
        await using var host = _world.Host();
        await All(host);
        var zip = new MemoryStream();
        using (var all = new ZipArchive(zip, ZipArchiveMode.Create, true))
            foreach (string name in new[] { "EnbNext/EnbNext.exe", "../out.txt" })
                using (var entry = all.CreateEntry(name).Open()) entry.Write(new byte[9]);
        _world.Release("0.3.0", zip.ToArray());
        Assert.Equal(SetupFault.Damaged, await host.DoAsync(SetupStep.Next, s_yes));
        Assert.Equal([Path.Combine(programs, "EnbNext")], Directory.GetFileSystemEntries(programs));
        Assert.Equal("0.1.0", File.ReadAllText(Path.Combine(programs, "EnbNext", "version.txt")));

        // And what one that was cut off has left goes with the removal.
        Write(Path.Combine(programs, "EnbNext.enbnext-new", "a"), [1]);
        Assert.Equal(SetupFault.None, await host.RemoveAsync(new()));
        Assert.Empty(Directory.GetFileSystemEntries(programs));
    }

    [Fact]
    public async Task AShortcutThatCannotBeMadeIsNoFault()
    {
        _world.NoShortcuts = true;
        await using var host = _world.Host();
        await All(host);
        Assert.NotNull(_world.Entry);
        Assert.Contains("shortcut", File.ReadAllText(host.LogFile), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AWeakLineComesToItsEnd()
    {
        (_world.BreaksAfter, _world.BreaksEach) = (_world.Net["/eandb_demo.exe"].Length / 9, _world.Net["/eandb_demo.exe"].Length / 9);
        await using var host = _world.Host();
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.Game, s_yes));
        Assert.InRange(_world.Asked.Count, 9, 10);

        // One that begins anew each time gets nowhere, and that is said.
        await host.RemoveAsync(new(Game: true, OwnFiles: true));
        _world.GoesOn = false;
        _world.Asked.Clear();
        Assert.Equal(SetupFault.Line, await host.DoAsync(SetupStep.Game, s_yes));
        Assert.InRange(_world.Asked.Count, 4, 12);
    }

    [Fact]
    public async Task ANewerEnbNextIsSeenAlsoWithoutNet7()
    {
        await using var host = _world.Host();
        Assert.Equal(SetupFault.None, await host.CheckAsync()); // there is no game yet
        Assert.Equal((StepState.Missing, "0.1.0"), (host.Now[SetupStep.Next].State, host.Now[SetupStep.Next].Offers));
        await All(host);
        _world.Release("0.2.0");
        _world.Net.Remove("/Client/Version.txt");
        Assert.Equal(SetupFault.Line, await host.CheckAsync());
        Assert.Equal((StepState.Old, "0.2.0"), (host.Now[SetupStep.Next].State, host.Now[SetupStep.Next].Offers));
        _world.List();
        _world.Net.Remove("/latest");
        Assert.Equal((SetupFault.None, StepState.Ready), (await host.CheckAsync(), host.Now[SetupStep.GameFiles].State));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FilesThatNeedANewerEnbNextAskForIt(bool answers)
    {
        await using var host = _world.Host();
        await All(host);
        _world.Files["release/client.exe"] = Encoding.ASCII.GetBytes("one of another day");
        _world.List("321");
        _world.Release("0.2.0");
        if (!answers) _world.Net.Remove("/latest");
        Assert.Equal(SetupFault.TooNew, await host.DoAsync(SetupStep.GameFiles, s_yes));
        Assert.Equal((SetupFault.TooNew, answers ? StepState.Old : StepState.Ready), (host.Now[SetupStep.GameFiles].Fault, host.Now[SetupStep.Next].State));
        Assert.Equal("the one of today", File.ReadAllText(Path.Combine(_world.Game, "release", "client.exe")));
    }

    [Fact]
    public async Task ARemovalThatIsStoppedInTimeRemovesNothing()
    {
        await using var host = _world.Host();
        await All(host);
        _world.OnRuns = host.Stop;
        Assert.Equal(SetupFault.Stopped, await host.RemoveAsync(new(Game: true, OwnFiles: true, Settings: true)));
        _world.OnRuns = null;
        Assert.True(host.Now.CanPlay);
        Assert.NotNull(_world.Entry);
    }

    [Theory]
    [InlineData(false, 100, 1, "C:")]
    [InlineData(true, 0, 100, "D:")]
    [InlineData(true, 100, 0, "C:")]
    [InlineData(true, 100, 2, null)]
    public async Task TheRoomIsLookedAtOnBothDrives(bool isOther, long onD, long onC, string? full)
    {
        _world.IsOtherDrive = isOther;
        (_world.Free["C:\\"], _world.Free["D:\\"]) = ((onC << 30) + 1, onD << 30);
        await using var host = _world.Host();
        var place = await host.LookAtFolderAsync(_world.Game);
        Assert.Equal((full is null ? FolderAnswer.Fine : FolderAnswer.Space, full), (place.Answer, place.FullDrive));
        Assert.Equal(full is not null, place.Lacks > 500 << 20);
        Assert.Equal(full is null ? SetupFault.None : SetupFault.Space, await host.DoAsync(SetupStep.Game, s_yes));
        Assert.Equal((full, place.Lacks), (host.Now[SetupStep.Game].FullDrive, host.Now[SetupStep.Game].Lacks));
    }

    [Fact]
    public async Task WhatIsDownloadedAlreadyNeedsNoRoom()
    {
        await using var host = _world.Host();
        long needs = (await host.LookAtFolderAsync(_world.Game)).Needs;
        _world.Free["C:\\"] = needs - 20_000;
        Assert.Equal(20_000, (await host.LookAtFolderAsync(_world.Game)).Lacks);
        Write(_world.Own("setup", "eandb_demo.exe.part"), _world.Net["/eandb_demo.exe"][..20_000]);
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.Game, s_yes));
        Assert.Equal(["/eandb_demo.exe@20000"], _world.Asked);
    }

    /// <summary>A page is nothing the game needs: all is as if it were right.</summary>
    [Fact]
    public async Task APageThatIsNotRightAtNet7IsNoFault()
    {
        _world.Files["news/index.html"] = Encoding.ASCII.GetBytes("<html>news</html>");
        _world.List();
        _world.Net["/Client/Files/news/index.html"] = [1, 2, 3];
        await using var host = _world.Host();
        await All(host);
        Assert.Equal((StepState.Ready, true), (host.Now[SetupStep.GameFiles].State, host.Now.CanPlay));
        Assert.Equal(_world.Own("Net-7"), EnbInstallSettings.Load(_world.Own("install.json")).Net7Folder);
        Assert.Equal((SetupFault.None, StepState.Ready), (await host.CheckAsync(), host.Now[SetupStep.GameFiles].State));
        Assert.Contains("index.html", File.ReadAllText(host.LogFile), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFileThatIsNotRightAtNet7IsNamed()
    {
        const string path = "Data/client/art/new.dds";
        _world.Net["/Client/Files/" + path] = [1, 2, 3];
        await using var host = _world.Host();
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.Game, s_yes));
        Assert.Equal(SetupFault.WrongFile, await host.DoAsync(SetupStep.GameFiles, s_yes));
        Assert.Equal((SetupFault.WrongFile, "new.dds"), (host.Now[SetupStep.GameFiles].Fault, host.Now[SetupStep.GameFiles].WrongFile));
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.Next, s_yes));
        Assert.False(host.Now.CanPlay);
        _world.List();
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.GameFiles, s_yes));
        Assert.Equal((StepState.Ready, true), (host.Now[SetupStep.GameFiles].State, host.Now.CanPlay));
    }

    /// <summary>The list of Net-7 is not there before the first success, and what was fetched for it goes all the same.</summary>
    [Fact]
    public async Task WhoGivesUpInTheMiddleKeepsNothing()
    {
        _world.Answers = static asks => asks.RequestUri!.AbsolutePath.EndsWith("auth.ini", StringComparison.Ordinal) ? new(HttpStatusCode.BadGateway) : null;
        await using var host = _world.Host();
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.Game, s_yes));
        Assert.Equal(SetupFault.Line, await host.DoAsync(SetupStep.GameFiles, s_yes));
        Assert.NotEmpty(Directory.GetFiles(_world.Game, "*.enbnext-new", SearchOption.AllDirectories));
        Assert.Equal(SetupFault.None, await host.RemoveAsync(new(Game: true)));
        Assert.False(Directory.Exists(_world.Game));
    }

    [Fact]
    public async Task ThatTheGameAccountIsKnownIsKeptUntilEnbNextGoes()
    {
        await using (var host = _world.Host())
        {
            await All(host);
            Assert.False(host.Now.SkipsAccount);
            host.SkipAccount();
            Assert.True(host.Now.SkipsAccount);
        }

        await using var again = _world.Host();
        await again.LookAsync();
        Assert.True(again.Now.SkipsAccount);
        Assert.Equal(SetupFault.None, await again.RemoveAsync(new()));
        Assert.False(again.Now.SkipsAccount);
    }

    [Fact]
    public async Task ANewerEnbNextTakesThePlaceOfTheOldOne()
    {
        await using var host = _world.Host();
        await All(host);
        Assert.True(host.Now.HasLook);
        File.WriteAllText(_world.Own("startup.json"), """{"Server":"his own"}""");
        _world.Release("0.2.0");
        Assert.Equal(SetupFault.None, await host.CheckAsync());
        Assert.Equal((StepState.Old, "0.1.0", "0.2.0", true), (host.Now[SetupStep.Next].State, host.Now[SetupStep.Next].Version, host.Now[SetupStep.Next].Offers, host.Now.CanPlay));
        string version = Path.Combine(_world.Local, "Programs", "EnbNext", "version.txt");
        _world.NextRuns = true;
        Assert.Equal(SetupFault.Runs, await host.DoAsync(SetupStep.Next, s_yes));
        Assert.Equal("0.1.0", File.ReadAllText(version));
        _world.NextRuns = false;
        Assert.Equal(SetupFault.None, await host.DoAsync(SetupStep.Next, s_yes));
        Assert.Equal(("0.2.0", """{"Server":"his own"}"""), (File.ReadAllText(version), File.ReadAllText(_world.Own("startup.json"))));
    }

    [Fact]
    public async Task APlaceIsLookedAtBefore()
    {
        await using var host = _world.Host();
        async Task<FolderAnswer> Ask(string folder) => (await host.LookAtFolderAsync(folder)).Answer;
        Assert.Equal(FolderAnswer.Fine, await Ask(_world.Game));
        Assert.False(Directory.Exists(Path.GetDirectoryName(_world.Game)));
        Write(Path.Combine(_world.Root, "full", "a.txt"), [1]);
        Assert.Equal(FolderAnswer.Fine, await Ask(Path.Combine(_world.Root, "full"))); // a folder of its own in it
        Write(Path.Combine(_world.Root, "other", "Earth & Beyond", "a.txt"), [1]);
        Assert.Equal(FolderAnswer.NotEmpty, await Ask(Path.Combine(_world.Root, "other")));
        Assert.Equal(SetupFault.NotEmpty, await host.DoAsync(SetupStep.Game, s_yes with { GameFolder = Path.Combine(_world.Root, "other") }));
        Assert.Equal(FolderAnswer.NotAPlace, await Ask(Path.Combine(_world.Root, "full", "a.txt")));
        Assert.Equal(FolderAnswer.NotAPlace, await Ask(_world.Own("game")));
        Assert.Equal(FolderAnswer.NotAPlace, await Ask(@"\\other\share\game"));
        Assert.Equal(FolderAnswer.NotAPlace, await Ask(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "game")));
    }

    [Fact]
    public async Task OneThingAtATimeAndOneWindow()
    {
        await using var host = _world.Host();
        await host.DoAsync(SetupStep.Game, s_yes);
        await using var other = _world.Host();
        Assert.Equal(SetupFault.Another, await other.DoAsync(SetupStep.GameFiles, s_yes));
        var first = host.DoAsync(SetupStep.GameFiles, s_yes);
        Assert.Equal(SetupFault.Another, await host.DoAsync(SetupStep.Next, s_yes));
        Assert.Equal(SetupFault.None, await first);
    }

    [Fact]
    public async Task TheAccountsComeAndNothingOfTheLoginStays()
    {
        string answer = """{"result":{"accounts":[],"avatars":[]}}""";
        bool refuses = true;
        var sent = new List<string>();
        _world.Site = asks =>
        {
            if (asks.Content is { } content) lock (sent) sent.Add(content.ReadAsStringAsync().Result);
            return asks.RequestUri!.AbsolutePath == "/api/account" ? refuses ? new(HttpStatusCode.Unauthorized) : new(HttpStatusCode.OK) { Content = new StringContent(answer) } : new(HttpStatusCode.OK) { Content = new StringContent("") };
        };
        await using var host = _world.Host();
        Assert.Equal(SetupFault.Refused, (await host.AskAccountsAgainAsync()).Fault);
        Assert.Equal(SetupFault.Refused, (await host.AskAccountsAsync("TheMaster", "notreal1")).Fault);
        refuses = false;
        var none = await host.AskAccountsAsync("TheMaster", "notreal1");
        Assert.Equal((SetupFault.None, 0), (none.Fault, none.Accounts.Count));
        Assert.False(File.Exists(_world.Own("accounts.json")));
        answer = """{"result":{"accounts":[{"id":1,"username":"StarTrader7"}],"avatars":[{"id":5,"account_id":1,"slot":1,"avatar":{"name":"Old Bolt"}},{"id":6,"account_id":1,"slot":0,"avatar":{"name":"Mira"}}]}}""";
        int signs = sent.Count;
        var found = await host.AskAccountsAgainAsync();
        Assert.Equal((SetupFault.None, signs), (found.Fault, sent.Count));
        Assert.Equal(("StarTrader7", "Mira, Old Bolt"), (found.Accounts.Single().Name, string.Join(", ", found.Accounts.Single().Characters)));
        Assert.Equal((StepState.Ready, "StarTrader7"), (host.Now[SetupStep.Account].State, host.Now.Accounts.Single().Name));
        foreach (string file in Directory.GetFiles(_world.Local, "*", SearchOption.AllDirectories).Where(static f => !f.EndsWith(".lock", StringComparison.Ordinal)))
        {
            string text = File.ReadAllText(file);
            Assert.False(text.Contains("TheMaster", StringComparison.Ordinal) || text.Contains("notreal1", StringComparison.Ordinal), file);
            Assert.Equal(file.EndsWith("accounts.json", StringComparison.Ordinal), text.Contains("StarTrader7", StringComparison.Ordinal));
        }
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"tag_name":"v1","assets":[]}""")]
    [InlineData("""{"tag_name":"v1","assets":[{"name":"a-win-x64.zip","size":1,"digest":null,"browser_download_url":"https://a/"}]}""")]
    [InlineData("""{"tag_name":"v1","assets":[{"name":"a-win-x64.zip","size":1,"digest":"sha256:0000000000000000000000000000000000000000000000000000000000000000","browser_download_url":"http://a/"}]}""")]
    [InlineData("""{"tag_name":"v1","assets":[{"name":"../a-win-x64.zip","size":1,"digest":"sha256:0000000000000000000000000000000000000000000000000000000000000000","browser_download_url":"https://a/"}]}""")]
    public void AReleaseWithoutAChecksumIsNone(string json) => Assert.Throws<SetupException>(() => NextRelease.Parse(json));

    [Fact]
    public void AShortcutIsMade()
    {
        string file = Path.Combine(_world.Root, "a", "b.lnk");
        ShellLink.Write(file, typeof(World).Assembly.Location, "Earth & Beyond");
        Assert.Contains(Path.GetFileName(typeof(World).Assembly.Location), Encoding.Unicode.GetString(File.ReadAllBytes(file)) + Encoding.Unicode.GetString(File.ReadAllBytes(file)[1..]), StringComparison.OrdinalIgnoreCase);
    }
}
