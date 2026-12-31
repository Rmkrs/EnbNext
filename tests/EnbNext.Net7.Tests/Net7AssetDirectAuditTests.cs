namespace EnbNext.Net7.Tests;

public sealed class Net7AssetDirectAuditTests
{
    private const int GalaxyMapSize = 12_647;
    private const int GalaxyMapFrames = 305;
    private const string GalaxyMapSha256 = "3F2441D7DE271ABF0F3E9D0732E0BE7BEBB4E1F35760A69233219D4F21E98B42";

    [InstalledRetailFact]
    public void InstalledLauncherCDataDecodesEveryIndexedRecord()
    {
        // The container checks in Net7CDataCatalog.Decode are file-format
        // invariants of the installed launcher asset; the current file passes all of them.
        var catalog = EnbNext.Net7.Gameplay.Net7CDataCatalog.Decode(ReadEmbeddedCurrentAsset("cdata.dat"));
        Assert.True(catalog.RecordCount > 0);
    }

    private static byte[] ReadEmbeddedCurrentAsset(string fileName)
    {
        string root = EnbNext.Installation.EnbInstallDiscovery.RequireLauncher();
        return File.ReadAllBytes(Path.Combine(root, fileName == "cdata.dat" ? "bin" : "database", fileName));
    }
}
