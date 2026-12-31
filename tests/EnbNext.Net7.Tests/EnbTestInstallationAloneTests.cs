using EnbNext.Assets;
using EnbNext.Installation;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>A process whose copy of the game is not whole has no game at all: nobody goes on to look for the player's. It runs alone, for the others need the copy.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbTestInstallationAloneTests
{
    [InstalledRetailFact]
    public void Without_its_copy_there_is_no_game()
    {
        string root = EnbTestInstallation.Root!, real = EnbTestInstallation.Real!, client = Path.Combine(root, "release", "client.exe");
        string? variable = Environment.GetEnvironmentVariable(EnbInstalledAssetLocator.RootEnvironmentVariable);
        Environment.SetEnvironmentVariable(EnbInstalledAssetLocator.RootEnvironmentVariable, real);
        try
        {
            Assert.Equal([root], EnbInstallDiscovery.RetailRoots(real));
            Assert.Empty(EnbInstallDiscovery.DetectRetailRoots());
            Assert.Equal(root, EnbInstalledAssetLocator.TryLocate()!.RootDirectory, ignoreCase: true);
            File.Move(client, client + ".away");
            try { Assert.Null(EnbInstalledAssetLocator.TryLocate()); }
            finally { File.Move(client + ".away", client); }
            string output = Path.Combine(root, "Data", "client", "output");
            Directory.Move(output, output + "-away");
            try { Assert.Equal(root, EnbInstalledAssetLocator.TryLocate()!.RootDirectory, ignoreCase: true); } // it is made when something is written
            finally { Directory.Move(output + "-away", output); }
        }
        finally { Environment.SetEnvironmentVariable(EnbInstalledAssetLocator.RootEnvironmentVariable, variable); }
    }
}
