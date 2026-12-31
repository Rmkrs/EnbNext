using EnbNext.Assets;
using EnbNext.RetailRender.Tests;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace EnbNext.Net7.Tests;

/// <summary>Where the game is not installed (a runner at GitHub), a test that asks for it is skipped, and nothing else is; where it has to be there, nothing is skipped for it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbWithoutGameTests
{
    private sealed class Bus : IMessageBus
    {
        public List<IMessageSinkMessage> Got { get; } = [];
        public bool QueueMessage(IMessageSinkMessage message) { Got.Add(message); return true; }
        public void Dispose() { }
    }

    private static class AskedOnce
    {
        public static readonly object? Value = EnbInstalledAssetLocator.TryLocate();
    }

    private static IMessageSinkMessage[] Told(out int skipped, params (Type Class, Exception Fault)[] faults)
    {
        var bus = new Bus();
        var told = new EnbTestRun.Told(bus);
        foreach (var (type, fault) in faults) Assert.True(told.QueueMessage(new TestFailed(Test(type), 0m, "", fault)));
        skipped = told.Skipped;
        return [.. bus.Got];
    }

    private static XunitTest Test(Type type)
    {
        var assembly = new TestAssembly(Reflector.Wrap(type.Assembly));
        var method = type.GetMethods().First(static m => m.IsDefined(typeof(FactAttribute), true));
        return new(new XunitTestCase(new Xunit.Sdk.NullMessageSink(), TestMethodDisplay.ClassAndMethod, TestMethodDisplayOptions.None, new TestMethod(new TestClass(new TestCollection(assembly, null, "made up"), Reflector.Wrap(type)), Reflector.Wrap(method))), "made up");
    }

    [Fact]
    public void WhoAsksForTheGameIsSkippedAndNobodyElse()
    {
        var before = EnbTestInstallation.NoGame;
        EnbTestInstallation.NoGame = static () => new EnbNoGameException();
        try
        {
            var asked = Assert.Throws<EnbNoGameException>(static () => EnbInstalledAssetLocator.TryLocate());
            Assert.Throws<EnbNoGameException>(static () => EnbNext.Installation.EnbInstallDiscovery.RequireLauncher());
            // A class that keeps it says so each time, also to those that come later.
            Assert.Throws<TypeInitializationException>(static () => AskedOnce.Value);
            var kept = Assert.Throws<TypeInitializationException>(static () => AskedOnce.Value);
            string folder = Path.Combine(Path.GetTempPath(), "enbnext-no-game-" + Guid.NewGuid().ToString("N"));
            Assert.Null(EnbInstalledAssetLocator.TryResolveRoot(folder)); // a folder that a test makes itself is not the installed game
            Type here = typeof(EnbWithoutGameTests), other = typeof(EnbTestInstallationTests);
            var told = Told(out int skipped, (here, new NullReferenceException()), (here, asked), (other, new InvalidOperationException(EnbNoGameException.Reason)), (typeof(EnbHostFilesTests), kept), (typeof(EnbHostPagesTests), new InvalidOperationException("around", asked)), (here, new DivideByZeroException()), (other, new DivideByZeroException()), (typeof(EnbOwnPlacesTests), Assert.ThrowsAny<XunitException>(() => Assert.Null(asked))));
            Assert.Equal(4, skipped); // the last because its test took the fault and looked at it; not the one behind another of its class
            Assert.Equal([false, true, false, true, true, false, false, true], told.Select(static m => m is TestSkipped));
            Assert.All(told, static m => Assert.True(m is TestFailed || m is TestSkipped { Reason: EnbNoGameException.Reason }));
        }
        finally { EnbTestInstallation.NoGame = before; }
    }

    /// <summary>The check-up at GitHub names its tests; a name that is no more would run nothing, and nobody would know.</summary>
    [Fact]
    public void EachTestOfTheCheckUpIsThere()
    {
        string? root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "EnbNext.slnx"))) root = Path.GetDirectoryName(root);
        // Where it lies here, or where GitHub takes it from.
        string[] places = [Path.Combine(root!, "tools", "github", "release.yml"), Path.Combine(root!, ".github", "workflows", "release.yml")];
        string job = File.ReadAllText(places.First(File.Exists));
        string names = System.Text.RegularExpressions.Regex.Match(job, @"\$classes = @\(([^)]*)\)").Groups[1].Value;
        string[] asked = [.. System.Text.RegularExpressions.Regex.Matches(names, @"'(\w+)'").Select(static m => m.Groups[1].Value)];
        Assert.InRange(asked.Length, 20, 60);
        var there = typeof(EnbWithoutGameTests).Assembly.GetTypes().Where(static t => t.IsPublic && t.GetMethods().Any(static m => m.IsDefined(typeof(FactAttribute), true))).Select(static t => t.Name).ToArray();
        Assert.All(asked, name => Assert.Contains(there, t => t.EndsWith(name, StringComparison.Ordinal)));
    }

    [Fact]
    public void WhereItHasToBeThereNothingIsSkipped()
    {
        Assert.Equal(Environment.GetEnvironmentVariable("ENBNEXT_GAME_NEEDED") == "1", EnbTestInstallation.Needed);
        if (!EnbTestInstallation.Needed)
        {
            Assert.Equal(EnbTestInstallation.Real is null, EnbTestInstallation.Without is not null);
            Assert.Equal(EnbTestInstallation.Real is null, EnbTestInstallation.NoGame is not null);
            return;
        }

        Assert.Null(EnbTestInstallation.Without);
        Assert.Null(EnbTestInstallation.NoGame);
        Assert.NotNull(EnbInstalledAssetLocator.TryLocate());
        Assert.Null(new InstalledRetailFactAttribute().Skip);
    }
}
