using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The thrust jets every ship has (006FCB70), for the tests that are about something else: they are there and show nothing.</summary>
internal static class EnbTestJets
{
    internal const string Sections = "[BASE-1559]\nNULLOBJECT=1\n[BASE-1560]\nNULLOBJECT=1\n[BASE-1855]\nNULLOBJECT=1\n";

    private sealed class Saved(EnbReadFiles files, EnbW3DAssetManager? assets) : IDisposable
    {
        public void Dispose()
        {
            files.Dispose();
            EnbW3DAssetManager.Instance = assets;
        }
    }

    internal static IDisposable Make()
    {
        var saved = new Saved(new EnbReadFiles(), EnbW3DAssetManager.Instance);
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse(Sections);
        EnbW3DAssetManager.Instance ??= new EnbW3DAssetManager();
        return saved;
    }
}
