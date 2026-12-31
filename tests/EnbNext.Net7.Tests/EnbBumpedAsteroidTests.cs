using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The asteroids as14 to as16 are the installed models with a bump texture (primary gradient 3, BUMPENVMAP). With the op in the caps retail asks for that texture as V8U8 (0094CCC0), and such a one is never read
/// from a .dds (0094B3D0 takes its compression away); the packages have ast1403 as a .dds alone. The thumbnails give the size of it, so the texture is made and nothing is copied into it: slopes of 0. What the player
/// sees is the picture of the surroundings of the second stage as it is.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class EnbBumpedAsteroidTests(EnbRealDriver driver)
{
    private static IEnumerable<EnbMeshClass> Meshes(EnbRenderObjClass model)
    {
        if (model is EnbMeshClass { Model: not null } mesh) yield return mesh;
        for (int i = 0; i < model.GetNumSubObjects(); i++)
        {
            var part = model.GetSubObject(i);
            part?.ReleaseRef();
            if (part is null) continue;
            foreach (var found in Meshes(part)) yield return found;
        }
    }

    [InstalledRealDriverTheory]
    [InlineData("as14a")]
    [InlineData("as15a")]
    [InlineData("as16a")]
    public void The_bump_texture_is_made_as_one_and_stays_flat(string file) => driver.Run(s =>
    {
        var savedFront = EnbThumbnailManager.Front;
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var files = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!), readOnly: true);
        using var host = new EnbRetailStaticMeshes(files, s.Device);
        try
        {
            host.CreateDevice(new EnbOpenGlD3D8(s.Gl, s.Device), s.Width, s.Height, EnbMissingTexture.Load(paths.ClientExecutablePath));
            host.Assets.AutoLoad = true;
            // What the .th6 of the package says of the file; the test reads none, for the client would write them.
            EnbThumbnailManager.Front = name => name.Equals("ast1403.tga", StringComparison.OrdinalIgnoreCase) ? new EnbThumbnailRecord { SourceWidth = 128, SourceHeight = 128, MipCount = 6, Format = 0x14 } : null;
            Assert.True(host.Dx8.Caps!.BumpEnvMap);
            Assert.True(host.Dx8.Caps.TextureFormats[0x11]);
            var model = EnbW3DAssetManager.Instance!.CreateRenderObj(file)!;
            var mappers = new List<EnbBumpEnvironmentMapperClass>();
            foreach (var mesh in Meshes(model))
            {
                var how = mesh.Model!.CurrentMaterial;
                for (int pass = 0; pass < how.PassCount; pass++)
                    for (int stage = 0; stage < 2; stage++)
                    {
                        if (how.GetTexture(0, pass, stage) is not { } texture) continue;
                        texture.LoadForeground();
                        if (stage != 0 || (how.GetShader(0, pass) >> 10 & 7) != 3) continue;
                        mappers.Add(Assert.IsType<EnbBumpEnvironmentMapperClass>(how.GetVertexMaterial(0, pass)?.Mappers[0]));
                        var levels = Assert.IsType<EnbOpenGlDX8Texture>(texture.Surface);
                        Assert.Equal((EnbOpenGlDX8Texture.V8U8, 128, 1), (levels.Format, levels.Width, levels.LevelCount));
                        Assert.True(levels.LockRect(0).IndexOfAnyExcept((byte)0) < 0);
                    }
            }
            Assert.NotEmpty(mappers);
            var sphere = model.GetBoundingSphere();
            var camera = new EnbCameraClass();
            camera.SetPosition(sphere.Center + new Vector3(0, 0, sphere.Radius * 2.5f));
            camera.SetClipPlanes(sphere.Radius * 0.1f, sphere.Radius * 10);
            static void Best(EnbRenderObjClass part)
            {
                part.SetLodLevel(part.GetLodCount() - 1);
                part.Bits |= EnbRenderObjBits.NoLodPrepare;
                for (int i = 0; i < part.GetNumSubObjects(); i++)
                    if (part.GetSubObject(i) is { } sub)
                    {
                        Best(sub);
                        sub.ReleaseRef();
                    }
            }
            Best(model);
            var scene = new EnbSimpleSceneClass { Ambient = new Vector3(0.6f) };
            scene.AddRenderObject(model);
            host.Dx8.SetSyncTime(5000);
            Picture Draw()
            {
                EnbWW3D.BeginRender(true, true, new Vector3(0, 0, 0.5f), null);
                EnbWW3D.RenderScene(scene, camera, false, false, Vector3.Zero);
                EnbWW3D.EndRender(false);
                s.CheckErrors(file);
                return s.Window();
            }
            Draw();
            var with = Draw();
            int drawn = 0;
            var colours = new HashSet<uint>();
            for (int y = 0; y < s.Height; y++)
                for (int x = 0; x < s.Width; x++)
                {
                    if (Picture.Near(with[x, y] | 0xFF000000, 0xFF000080, 2)) continue;
                    drawn++;
                    colours.Add(with[x, y]);
                }
            Assert.True(drawn > 2000, $"{drawn} pixels drawn");
            Assert.True(colours.Count > 200, $"{colours.Count} colours"); // the surroundings, not the one colour of the vertices
            scene.RemoveAllRenderObjects();
            model.ReleaseRef();
        }
        finally
        {
            EnbThumbnailManager.Front = savedFront;
        }
    });
}
