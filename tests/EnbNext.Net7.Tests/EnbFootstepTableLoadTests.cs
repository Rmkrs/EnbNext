using System.Text;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The footstep tables' load 00442650 (footsteps.ini through 009C7DA0).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbFootstepTableLoadTests : IDisposable
{
    private static byte[] B(string text) => System.Text.Encoding.Latin1.GetBytes(text + "\0");
    private static string? S(byte[]? name) => name is null ? null : EnbRslSoundSystem.Text(name);
    private static string?[] S(byte[]?[] names) => [.. names.Select(S)];

    private readonly byte[]?[] _walking = (byte[]?[])EnbFootstepSounds.Walking.Clone();
    private readonly byte[]?[] _running = (byte[]?[])EnbFootstepSounds.Running.Clone();
    private readonly byte[]?[] _tail = (byte[]?[])EnbFootstepSounds.RunningTail.Clone();
    private readonly EnbRetailReport.DiagnosticQueue? _savedReport = EnbRetailReport.DiagnosticManager;
    private readonly List<int> _lines = [];

    public EnbFootstepTableLoadTests()
        => EnbRetailReport.DiagnosticManager = (_, _, _, line, _, _) => _lines.Add(line);

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedReport;
        _walking.CopyTo(EnbFootstepSounds.Walking, 0);
        _running.CopyTo(EnbFootstepSounds.Running, 0);
        _tail.CopyTo(EnbFootstepSounds.RunningTail, 0);
    }

    private sealed class Files(string? text) : IEnbFileFactory
    {
        public readonly List<string> Asked = [];
        public int Returned;
        public IEnbFileClass? GetFile(string name)
        {
            Asked.Add(name);
            return text is null ? null : new EnbIniTestDocs.TextFile(name, Encoding.Latin1.GetBytes(text));
        }
        public void ReturnFile(IEnbFileClass file) => Returned++;
    }

    private static string Sections(int count, Func<int, string> body)
    {
        var s = new StringBuilder();
        for (int i = 0; i < count; i++) s.Append($"[S{i}]\r\n").Append(body(i));
        return s.ToString();
    }

    [Fact]
    public void EachSectionFillsItsSurfaceAndTheOldNamesAreCleared()
    {
        EnbFootstepSounds.Walking[7] = B("old");
        EnbFootstepSounds.Running[7] = B("old");
        var files = new Files(
            "[DIRT]\r\nSoundWalking=walk_dirt\r\nSoundRunning=run_dirt\r\n" +
            "[METAL]\r\nSoundWalking=  walk_metal  \r\nOther=1\r\n" +
            "[WATER]\r\nSoundRunning=run_water\r\n");
        EnbFootstepSounds.Load(files);
        Assert.Equal(["footsteps.ini"], files.Asked);
        Assert.Equal(1, files.Returned);
        Assert.Equal(new string?[] { "walk_dirt", "walk_metal", null, null }, S(EnbFootstepSounds.Walking[..4]));
        Assert.Equal(new string?[] { "run_dirt", null, "run_water", null }, S(EnbFootstepSounds.Running[..4]));
        Assert.Null(EnbFootstepSounds.Walking[7]);
        Assert.Null(EnbFootstepSounds.Running[7]);
        // Three sections, not SURFACE_TYPE_MAX: the 0x50 assert, reported and on.
        Assert.Equal([0x50], _lines);
    }

    [Fact]
    public void ThirtyTwoSectionsFillEverySurfaceWithoutAnAssert()
    {
        EnbFootstepSounds.Load(new Files(Sections(32, i => $"SoundWalking=w{i}\r\nSoundRunning=r{i}\r\n")));
        for (int i = 0; i < 32; i++)
        {
            Assert.Equal($"w{i}", S(EnbFootstepSounds.Walking[i]));
            Assert.Equal($"r{i}", S(EnbFootstepSounds.Running[i]));
        }
        Assert.Empty(_lines);
    }

    [Fact]
    public void AValueIsCutTo0x7FBytes()
    {
        string longName = new('a', 0x90);
        EnbFootstepSounds.Load(new Files($"[A]\r\nSoundWalking={longName}\r\n"));
        Assert.Equal(new string('a', 0x7F), S(EnbFootstepSounds.Walking[0]));
    }

    [Fact]
    public void A33rdWalkingNameIsAssertedAndLandsInTheRunningTable()
    {
        // 00BDAC84 + 0x80 is 00BDAD04: the walking store past entry 0x1F writes the running table's entry 0.
        EnbFootstepSounds.Load(new Files(Sections(33, i => i < 32 ? $"SoundWalking=w{i}\r\n" : "SoundWalking=spill\r\n")));
        Assert.Equal("w31", S(EnbFootstepSounds.Walking[31]));
        Assert.Equal("spill", S(EnbFootstepSounds.Running[0]));
        Assert.Equal([0x41, 0x50], _lines);
    }

    [Fact]
    public void FortySectionsLoadWithTheRunningStoresPast0x1FInTheBytesAfterTheTable()
    {
        // Retail writes 00BDAD84.. (unreferenced) and carries on.
        EnbFootstepSounds.Load(new Files(Sections(40, i => $"SoundWalking=w{i}\r\nSoundRunning=r{i}\r\n")));
        Assert.Equal("w31", S(EnbFootstepSounds.Walking[31]));
        // Walking 0x20..0x27 land in the running table's 0..7, then the running stores of the same sections.
        // (each section stores walking then running, so they overwrite the r0..r7 of the earlier sections).
        Assert.Equal("w32", S(EnbFootstepSounds.Running[0]));
        Assert.Equal("w39", S(EnbFootstepSounds.Running[7]));
        Assert.Equal("r8", S(EnbFootstepSounds.Running[8]));
        for (int i = 0x20; i < 40; i++) Assert.Equal($"r{i}", S(EnbFootstepSounds.RunningTail[i - 0x20]));
        // One 0x41 per section past 0x1F, then the 0x50 count assert.
        Assert.Equal([.. Enumerable.Repeat(0x41, 8), 0x50], _lines);
    }

    [Fact]
    public void NoFileLeavesTheTablesClearedWithTheCountAssert()
    {
        EnbFootstepSounds.Walking[0] = B("old");
        var files = new Files(null);
        EnbFootstepSounds.Load(files);
        Assert.All(EnbFootstepSounds.Walking, Assert.Null);
        Assert.All(EnbFootstepSounds.Running, Assert.Null);
        Assert.Equal(0, files.Returned);
        Assert.Equal([0x50], _lines);
    }

    [InstalledRetailFact]
    public void TheInstalledFootstepsIniLoads()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var files = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog));
        EnbFootstepSounds.Load(files);
        Assert.Empty(_lines);
        Assert.NotNull(EnbFootstepSounds.Walking[0]);
        Assert.NotNull(EnbFootstepSounds.Running[0]);
    }
}
