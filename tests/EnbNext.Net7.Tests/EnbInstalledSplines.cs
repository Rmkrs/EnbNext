using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The installed splines.wsd in the client's own database, for tests without a client: loaded once and kept.</summary>
internal static unsafe class EnbInstalledSplines
{
    private static EnbSplineDatabase* s_database;

    public static bool FindColour(string name, ref EnbSplineCurve? red, ref EnbSplineCurve? green, ref EnbSplineCurve? blue)
    {
        if (s_database == null)
        {
            Assert.True(EnbInstalledAssetLocator.TryLocate()!.TryResolveRetailLooseResource("splines.wsd", out string file));
            var database = EnbSplineDatabase.New();
            Assert.True(database->LoadFile(new EnbRawFileFactory(Path.GetDirectoryName(file)!), "splines.wsd"u8));
            s_database = database;
        }

        return EnbSplineCurve.LookupRgb(s_database, name, ref red, ref green, ref blue);
    }
}
