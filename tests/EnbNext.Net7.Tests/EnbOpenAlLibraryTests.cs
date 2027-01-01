using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The sound library on a PC with and without the runtime of Visual C++.</summary>
public sealed class EnbOpenAlLibraryTests
{
    private readonly List<string> _opened = [];

    private string? Load(Func<string, bool> opens) => EnbOpenAlLibrary.Load("program", path =>
    {
        string name = Path.GetFileName(path);
        _opened.Add(Path.GetFileName(Path.GetDirectoryName(path)) == EnbOpenAlLibrary.Folder ? EnbOpenAlLibrary.Folder + "/" + name : name);
        return opens(name) ? 1 : throw new DllNotFoundException(name + " does not load.");
    });

    [Fact]
    public void ThePcsOwnRuntimeIsTakenWhereThereIsOne()
    {
        Assert.Null(Load(static _ => true));
        Assert.Equal(["soft_oal.dll"], _opened);
    }

    [Fact]
    public void ThePackagesRuntimeIsTakenWhereThereIsNone()
    {
        Assert.Null(Load(name => name != "soft_oal.dll" || _opened.Contains("vcruntime/msvcp140.dll")));
        Assert.Equal(["soft_oal.dll", "vcruntime/vcruntime140.dll", "vcruntime/vcruntime140_1.dll", "vcruntime/msvcp140.dll", "soft_oal.dll"], _opened);
    }

    [Fact]
    public void ItIsSaidWhatDoesNotLoad()
    {
        Assert.Equal("vcruntime140.dll does not load.", Load(static _ => false));
    }

    [Fact]
    public void ItLoadsHere() => Assert.Null(EnbOpenAlLibrary.Load());
}
