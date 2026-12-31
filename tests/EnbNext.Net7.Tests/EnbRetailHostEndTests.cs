using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>A host that ends gives back the textures and buffers of what was drawn (0097AB00 in 00921DA0), and the rig of the windows its fonts. Thousands of tests with a host of their own kept 2.5 GB that way until the process ended, and a client that goes over
/// to another graphics card all of the old one's.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbRetailHostEndTests
{
    [InstalledRetailFact(windowsOnly: true)]
    public void NothingOfWhatWasDrawnIsLeft()
    {
        EnbMeshRenderer renderer = null!;
        EnbInterfaceFont[] fonts = [];
        EnbOpenGlDX8Texture missing = null!;
        EnbInstalledInterfaceRig.With(rig =>
        {
            renderer = EnbWW3D.MeshRenderer!;
            fonts = [.. EnbTextStyleManager.Instance!.Fonts.Where(f => f.Font is not null).Select(f => f.Font!)];
            missing = (EnbOpenGlDX8Texture)rig.Assets.Dx8!.MissingTexture!;
            var scene = new EnbSimpleSceneClass();
            var camera = new EnbCameraClass();
            var model = rig.Assets.CreateRenderObj("TSI12B")!;
            var place = camera.Transform;
            (place.M14, place.M24, place.M34) = (0f, 0f, 2000f);
            camera.SetTransform(place);
            camera.SetClipPlanes(1f, 100000f);
            scene.AddRenderObject(model);
            Assert.Equal(0, EnbWW3D.BeginRender(true, true, Vector3.Zero, null));
            EnbWW3D.RenderScene(scene, camera, true, true, Vector3.Zero);
            EnbWW3D.EndRender(true);
            scene.RemoveRenderObject(model);
            model.ReleaseRef();
            scene.ReleaseRef();
            camera.ReleaseRef();
            Assert.True(renderer.FvfGroups.Count > 0 && renderer.RegisteredModels.First is not null, "Nothing was drawn.");
            Assert.NotEmpty(fonts);
            Assert.True(missing.AddRef() > 1);
            missing.Release();
        });
        Assert.Equal(0, renderer.FvfGroups.Count);
        Assert.Null(renderer.RegisteredModels.First);
        unsafe { Assert.True(EnbHeapMultiList.PopFirst(renderer.PendingTextureCategoryDeletes) == null); }
        Assert.Null(renderer.PendingFVFContainerDeletes.First);
        Assert.All(fonts, font => Assert.True(font.Freed));
        Assert.Equal(1u, missing.AddRef()); // nobody had one any more
    }
}
