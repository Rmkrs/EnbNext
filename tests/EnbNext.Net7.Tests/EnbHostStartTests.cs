using System.Reflection;
using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using SkiaSharp;
using Stage = EnbNext.Net7.Tests.EnbLoginTaskTests.Stage;
using LoginWorld = EnbNext.Net7.Tests.EnbLoginTaskTests.World;

namespace EnbNext.Net7.Tests;

/// <summary>What the host gives the ported client at its start: one clock, the pictures of the screen, and a login from the launch arguments. Names and passwords are made up.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbHostStartTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-host-start-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    // ---- the clock

    [Fact]
    public void EveryClockOfThePortIsTheOneOfTheSystem()
    {
        EnbTimerOrigin.Reset();
        List<string> clocks = [];
        foreach (var assembly in (Assembly[])[typeof(EnbSystemTimer).Assembly, typeof(EnbTextureLoader).Assembly, typeof(EnbProxy).Assembly, typeof(EnbKernel).Assembly])
            foreach (var type in assembly.GetTypes())
            {
                if (type.ContainsGenericParameters || type.Name.Contains('<')) continue;
                foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (field.FieldType == typeof(Func<uint>)) clocks.Add(type.Name + "." + field.Name + ((Func<uint>?)field.GetValue(null) == EnbSystemTimer.TimeGetTime ? "" : " another"));
            }
        Assert.Equal(["EnbSoundClock.s_time", "EnbTextSoundList.TimeGetTime", "EnbTextureLoader.TimeGetTime", "EnbTimerOrigin.TimeGetTime"], clocks.Order(StringComparer.Ordinal));
    }

    // ---- the pictures

    private static SKBitmap Picture(int width = 16, int height = 8)
    {
        var image = new SKBitmap(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        image.Erase(new SKColor(200, 100, 50));
        return image;
    }

    [Theory]
    [InlineData(0, "tga")]
    [InlineData(1, "bmp")]
    [InlineData(2, "jpg")]
    public void APictureGoesIntoTheFolderInTheKindThatIsAskedFor(int format, string end)
    {
        List<Exception> failed = [];
        var pictures = new EnbHostScreenshots(_root, () => Picture(), null, failed.Add);
        Assert.False(Directory.Exists(_root));
        pictures.Take("ScreenShot", 1.3f, format);
        Assert.True(pictures.Finish(TimeSpan.FromMinutes(1)));
        pictures.Take("ScreenShot", 1.3f, format);
        Assert.True(pictures.Finish(TimeSpan.FromMinutes(1)));
        Assert.Empty(failed);
        string[] files = Directory.GetFiles(_root);
        Assert.Equal(2, files.Length);
        Assert.All(files, f => Assert.Matches(@"^ScreenShot\d\d+\." + end + "$", Path.GetFileName(f)));
        Assert.All(files, f => Assert.True(new FileInfo(f).Length > 60));
    }

    [Fact]
    public void SixClientsAtOnceNeverWriteOverAPicture()
    {
        Directory.CreateDirectory(_root);
        // Each number that comes next is there already, from another day.
        string first;
        using (var image = Picture()) first = SdlScreenshot.SaveOutput(image, _root, "ScreenShot", EnbNext.Rendering.EnbScreenshotFormat.Bmp);
        int number = int.Parse(Path.GetFileNameWithoutExtension(first)["ScreenShot".Length..], System.Globalization.CultureInfo.InvariantCulture);
        string[] old = [.. Enumerable.Range(number + 1, 5).Select(n => Path.Combine(_root, $"ScreenShot{n:D2}.bmp"))];
        foreach (string path in old) File.WriteAllText(path, "old");
        List<Exception> failed = [];
        var clients = Enumerable.Range(0, 6).Select(_ => new EnbHostScreenshots(_root, () => Picture(), null, ex => { lock (failed) failed.Add(ex); })).ToArray();
        foreach (var client in clients) client.Take("ScreenShot", 1.3f, 1);
        Assert.All(clients, c => Assert.True(c.Finish(TimeSpan.FromMinutes(1))));
        Assert.Empty(failed);
        Assert.All(old, path => Assert.Equal("old", File.ReadAllText(path)));
        Assert.Equal(1 + 5 + 6, Directory.GetFiles(_root).Length);
    }

    [Fact]
    public void WithoutACompositorItIsTakenOutOfTheFrameThatIsDrawn()
    {
        int read = 0;
        var pictures = new EnbHostScreenshots(_root, null, () => { read++; return Picture(); });
        pictures.FrameDrawn();
        Assert.Equal(0, read);                      // nobody asked
        pictures.Take("ScreenShot", 1.3f, 1);
        pictures.Take("ScreenShot", 1.3f, 1);       // the key is held
        Assert.Equal(0, read);
        pictures.FrameDrawn();
        pictures.FrameDrawn();
        Assert.True(pictures.Finish(TimeSpan.FromMinutes(1)));
        Assert.Equal(1, read);
        Assert.Single(Directory.GetFiles(_root));
    }

    [Fact]
    public void OneAtATimeAndNoFrameWaits()
    {
        using var go = new ManualResetEventSlim();
        int taken = 0;
        var pictures = new EnbHostScreenshots(_root, () => { Interlocked.Increment(ref taken); go.Wait(); return Picture(); }, null);
        for (int i = 0; i < 5; i++) pictures.Take("ScreenShot", 1.3f, 1);
        Assert.False(pictures.Finish(TimeSpan.Zero));
        go.Set();
        Assert.True(pictures.Finish(TimeSpan.FromMinutes(1)));
        Assert.Equal(1, taken);
        Assert.Single(Directory.GetFiles(_root));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OneThatCannotBeMadeIsToldAndTheNextOneIsMade(bool compositor)
    {
        List<Exception> failed = [];
        bool fails = true;
        SKBitmap Make() => fails ? throw new InvalidOperationException("no image") : Picture();
        var pictures = new EnbHostScreenshots(_root, compositor ? Make : null, Make, failed.Add);
        pictures.Take("ScreenShot", 1.3f, 1);
        pictures.FrameDrawn();
        Assert.True(pictures.Finish(TimeSpan.FromMinutes(1)));
        Assert.Equal("no image", Assert.Single(failed).Message);
        fails = false;
        File.WriteAllText(_root, "");           // a file where the folder should be
        pictures.Take("ScreenShot", 1.3f, 1);
        pictures.FrameDrawn();
        Assert.True(pictures.Finish(TimeSpan.FromMinutes(1)));
        Assert.Equal(2, failed.Count);
        File.Delete(_root);
        pictures.Take("ScreenShot", 1.3f, 1);
        pictures.FrameDrawn();
        Assert.True(pictures.Finish(TimeSpan.FromMinutes(1)));
        Assert.Single(Directory.GetFiles(_root));
        Assert.Equal(2, failed.Count);
    }

    // ---- the launch arguments

    private static void With(string[] arguments, string password, Action<Stage, EnbHostLaunch, List<string>> body, LoginWorld? world = null)
    {
        using var globals = new EnbLoginTaskTests();
        EnbLoginTaskTests.With((EnbInstalledInterfaceRig rig) =>
        {
            List<string> failed = [];
            var launch = new EnbHostLaunch(StartupLogin.Parse(arguments)!, failed.Add);
            using var stage = new Stage(rig, EnbHostLaunch.FirstMode(launch), world);
            launch.Begin(stage.Task, password);
            body(stage, launch, failed);
        });
    }

    private static void Frames(Stage s, EnbHostLaunch launch, int count)
    {
        for (int i = 0; i < count; i++)
        {
            s.Frame();
            launch.Step(s.Task);
        }
    }

    private static readonly string[] s_account = ["--username", "madeup", "--character", "aaa bbb"];

    [InstalledRetailFact(windowsOnly: true)]
    public void ASavedAccountGoesIntoTheGameWithItsCharacter() => With(s_account, "n\u00F1t\u20ACreal", (s, launch, failed) =>
    {
        Assert.Equal((EnbLoginTask.ModeLogsIn, true), (s.Task.Mode24, launch.Active));
        s.World.Knows = Knows;
        Frames(s, launch, 1);
        Assert.Equal("connect GlobalServer_Client True; version; fetch madeup 8; ticket 13 123456", s.World.Took());
        Frames(s, launch, 10);
        Assert.Equal((EnbLoginTask.ModeWaits, true), (s.Task.Mode24, launch.Active));
        s.World.Send(0x70, EnbLoginTaskTests.List((0, 11, "Aaa", 0, 0, 0), (3, 12, "Aaa Bbb", 2, 1, 1)));
        Frames(s, launch, 3);
        Assert.Equal(("enter 3", EnbLoginTask.ModeEnters, 3, false), (s.World.Took(), s.Task.Mode24, s.Task.Slot1080, launch.Active));
        Assert.Null(s.View.Screen1B4);          // no screen was made on the way
        Assert.Empty(failed);
    });

    // The letters as the ported boxes have them, code page 1252.
    private static unsafe bool Knows(nint password) => new ReadOnlySpan<byte>((void*)password, 9).SequenceEqual((ReadOnlySpan<byte>)[0x6E, 0xF1, 0x74, 0x80, 0x72, 0x65, 0x61, 0x6C, 0]);

    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("nobody")]
    [InlineData("twice")]
    [InlineData("no galaxy")]
    [InlineData("refused")]
    [InlineData("refused without a word")]
    [InlineData("no password")]
    [InlineData("wrong arguments")]
    public void WhenItCannotThePlayerIsToldAndTheAnswerEndsTheClient(string what)
    {
        var world = new LoginWorld { Refuses = what.StartsWith("refused", StringComparison.Ordinal), Why = what == "refused" ? "No." : "" };
        With(what == "wrong arguments" ? ["--username", "madeup"] : s_account, what == "no password" ? "" : "notreal1", (s, launch, failed) =>
        {
            Frames(s, launch, 2);
            string expected = "OK|Character not found on this account.";
            switch (what)
            {
                case "nobody": s.World.Send(0x70, EnbLoginTaskTests.List((0, 11, "Ccc", 0, 0, 0))); break;
                case "twice": s.World.Send(0x70, EnbLoginTaskTests.List((0, 11, "Aaa Bbb", 0, 0, 0), (1, 11, "AAA BBB", 0, 0, 0))); break;
                case "no galaxy":
                    s.World.Send(0x70, EnbLoginTaskTests.List((0, 13, "Aaa Bbb", 0, 0, 0)));
                    expected = "OK|The galaxy this character resides on is currently unavailable.  Please try again later.";
                    break;
                case "refused": expected = "OK_SMALL|No."; break;
                case "refused without a word": expected = "OK|The login was refused."; break;
                case "wrong arguments": expected = "OK|Supply a saved username and character, or a group name."; break;
                default: expected = "OK|No saved game password for this account. Log in with Remember login first."; break;
            }
            Frames(s, launch, 3);
            Assert.Equal((EnbLoginTask.ModeError, expected, false), (s.Task.Mode24, s.Asked, launch.Active));
            Assert.Single(failed);
            Assert.DoesNotContain("end", s.World.Took());
            s.Answer('O');
            Frames(s, launch, 40);
            Assert.Equal((EnbLoginTask.ModeEnd, "end"), (s.Task.Mode24, s.World.Took()));
            Assert.Single(failed);
        }, world);
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void AServerThatIsNotThereIsToldByTheTask() => With(s_account, "notreal1", (s, launch, failed) =>
    {
        Frames(s, launch, 3);
        Assert.Equal((EnbLoginTask.ModeError, "OK|Couldn't connect to the server, try again later.", false), (s.Task.Mode24, s.Asked, launch.Active));
        Assert.Single(failed);
    }, new LoginWorld { Reachable = false });

    [Theory]
    [InlineData("-PASSWORD", "x")]
    [InlineData("-LOGIN", "x")]
    [InlineData("--password", "x")]
    public void RetailsArgumentsAreNotOffered(string key, string value)
    {
        Assert.NotNull(StartupLogin.Parse(["--username", "a", "--character", "b", key, value])!.Error);
        Assert.Equal((EnbLoginTask.ModeLogin, EnbLoginTask.ModeLogsIn), (EnbHostLaunch.FirstMode(null), EnbHostLaunch.FirstMode(new EnbHostLaunch(StartupLogin.ForMember("a", "b", "c")))));
    }
}
