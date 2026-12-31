using System.Text;
using System.Text.RegularExpressions;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The Engine's startup loads DAZZLE.INI where RunClient 00526DE0 does (005270AD, after WW3D init 00917660's
/// steps, before the static-sort admission 005270E2): the EnbRetailStaticMeshes init. The installed types are then there
/// before any live HLOD reaches a dazzle, and a walled dazzle renders with MainView's dazzle layer active without
/// throwing.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbLiveDazzleTypesTests
{
    [InstalledRetailFact(windowsOnly: true)]
    public void StartupLoadsTheInstalledDazzleTypesAndALiveDazzleRenders()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            EnbDazzleTables.Reset();
            var savedLayer = EnbDazzleLayer.Active;
            var paths = EnbInstalledAssetLocator.TryLocate()!;
            var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
            var files = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog));
            using var host = new EnbRetailStaticMeshes(files, device);
            try
            {
                // The installed DAZZLE.INI's Dazzles_List entries, each a type with its section name.
                var file = files.GetFile("DAZZLE.INI")!;
                Assert.NotEqual(0, file.Open(1));
                using var bytes = new MemoryStream();
                var buffer = new byte[4096];
                int read;
                while ((read = file.Read(buffer)) > 0) bytes.Write(buffer, 0, read);
                file.Close();
                files.ReturnFile(file);
                string text = Encoding.Latin1.GetString(bytes.ToArray());
                var list = Regex.Match(text, @"\[Dazzles_List\]([^\[]*)", RegexOptions.IgnoreCase).Groups[1].Value;
                var names = Regex.Matches(list, @"^\s*[^;=\s][^=]*=\s*([^\r\n;]+?)\s*$", RegexOptions.Multiline)
                    .Select(m => m.Groups[1].Value).ToArray();
                Assert.NotEmpty(names);
                Assert.Equal((uint)names.Length, (uint)EnbDazzleTables.TypeCount);
                for (int i = 0; i < names.Length; i++) Assert.Equal(names[i], EnbDazzleTables.Types[i]!.Name);

                // A walled dazzle of the first type, as a live HLOD's member reaches it in MainView's frame: rendered with
                // the layer active, it renders without throwing (with no types it indexed an empty table).
                var layer = new EnbDazzleLayer();
                EnbDazzleLayer.SetActive(layer);
                var dazzle = new EnbDazzleRenderObjClass(0) { Intensity = 1f };
                dazzle.SetTransform(EnbMatrix3D.Identity);
                var ri52_74 = new EnbRenderInfoClass(new EnbCameraClass());
                var exception = Record.Exception(() => dazzle.Render(ref ri52_74));
                Assert.Null(exception);
            }
            finally
            {
                EnbDazzleLayer.SetActive(savedLayer);
                EnbDazzleTables.Reset();
            }
        });
}
