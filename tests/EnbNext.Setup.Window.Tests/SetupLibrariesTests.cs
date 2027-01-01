using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;

namespace EnbNext.Setup.Tests;

/// <summary>A library is loaded only when it is the one the program was built with, whatever lies in its place.</summary>
public sealed class SetupLibrariesTests : IDisposable
{
    private const string Name = "libHarfBuzzSharp.dll";
    private readonly string _folder = Directory.CreateTempSubdirectory("enb-setup-").FullName;
    private readonly byte[] _real = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "runtimes", "win-x64", "native", Name));
    private readonly List<nint> _loaded = [];

    private string Sum => Convert.ToHexStringLower(SHA256.HashData(_real));
    private string Place => Path.Combine(_folder, Sum[..16], Name);
    private bool IsLoaded => Process.GetCurrentProcess().Modules.Cast<ProcessModule>().Any(m => m.FileName.StartsWith(_folder, StringComparison.OrdinalIgnoreCase));

    public void Dispose()
    {
        foreach (nint library in _loaded) System.Runtime.InteropServices.NativeLibrary.Free(library);
        Directory.Delete(_folder, true);
    }

    private static MemoryStream Packed(byte[] file)
    {
        var to = new MemoryStream();
        using (var packed = new BrotliStream(to, CompressionLevel.Fastest, true)) packed.Write(file);
        to.Position = 0;
        return to;
    }

    private void Load(byte[] packed) => _loaded.Add(SetupLibraries.Load(Packed(packed), Name, Sum, _folder));

    [Fact]
    public void ItIsWrittenIntoItsFolderAndTakenFromThere()
    {
        if (!OperatingSystem.IsWindows()) return;
        Load(_real);
        Load(_real);
        Assert.NotEqual(0, _loaded[0]);
        Assert.Equal(_loaded[0], _loaded[1]);
        Assert.True(IsLoaded);
        Assert.Equal([Place], Directory.GetFiles(_folder, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void AnotherFileInItsPlaceIsNotLoadedButWrittenAnew()
    {
        if (!OperatingSystem.IsWindows()) return;
        Plant();
        Load(_real);
        Assert.Equal(_real, File.ReadAllBytes(Place));
    }

    [Fact]
    public void AnotherFileThatCannotBeReplacedIsNotLoaded()
    {
        if (!OperatingSystem.IsWindows()) return;
        Plant();
        using (new FileStream(Place, FileMode.Open, FileAccess.Read, FileShare.Read)) Assert.Throws<InvalidDataException>(() => Load(_real));
        Assert.False(IsLoaded);
    }

    [Fact]
    public void WhatWasPackedWrongIsNotLoaded()
    {
        if (!OperatingSystem.IsWindows()) return;
        Assert.Throws<InvalidDataException>(() => Load(Changed()));
        Assert.False(IsLoaded);
    }

    [Fact]
    public void TheCopyThatTakesEverythingAwayWritesNothingIntoTheUsualFolder()
    {
        if (!OperatingSystem.IsWindows()) return;
        string copy = Path.Combine(Path.GetTempPath(), "EnbNext-Setup");
        Assert.Equal(copy, SetupLibraries.FolderFor(Path.Combine(copy, "EnbNext-Setup.exe")));
        using var elsewhere = EnbNext.Net7.Tests.EnbTestOwnPlaces.At(_folder);
        string usual = Path.Combine(_folder, "Local", "EnbNext", "setup");
        Assert.Equal(usual, SetupLibraries.FolderFor(Path.Combine(_folder, "EnbNextSetup.exe")));
        Assert.Equal(usual, SetupLibraries.FolderFor(null));
    }

    // It would load: only a few letters in it are others.
    private byte[] Changed()
    {
        byte[] other = (byte[])_real.Clone();
        other[0x50] ^= 1;
        return other;
    }

    private void Plant()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Place)!);
        File.WriteAllBytes(Place, Changed());
    }
}
