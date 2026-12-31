using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The text of a hit in the installed letters: it goes into the scene twice (006EF660) and out once, and what was made for it goes with it.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbAttachedTextEffectTests
{
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData("VictimDamageNormal", "57")]
    [InlineData("VictimCriticalDamageHeader", "Critical!")]
    [InlineData("VictimEMPHeader", "EMP")]
    public void A_hit_that_was_shown_leaves_nothing(string style, string words) => EnbInstalledInterfaceRig.With(rig =>
    {
        var heap = EnbRetailHeap.GetGlobalMemoryAllocator();
        var scene = new EnbSimpleSceneClass();
        var camera = new EnbCameraClass();
        var at = EnbMatrix3D.Identity;
        at.M34 = 10f; // so that the text is in the picture
        camera.SetTransform(in at);
        List<(long Blocks, int Handles)> left = [];
        for (int i = 0; i < 15; i++)
        {
            var own = Own();
            var before = (Blocks: heap->GetUsedBlocks(), Handles: EnbManagedHandles.Live);
            var text = new EnbInterfaceTextElementRenderObj(System.Text.Encoding.ASCII.GetBytes(style + "\0"), null, System.Text.Encoding.ASCII.GetBytes(words + "\0"));
            text.SetReferenceResolution(320f, 240f);
            var effect = new EnbAttachedTextEffect(null, 1, 1000, 2000, 0, text, new Vector2(0f, 0.1f), Vector3.Zero);
            text.ReleaseRef();
            effect.SetScene(scene);
            effect.SetCamera(camera);
            effect.Activate();
            Assert.Equal(2, text.RefCount); // the effect and the scene
            for (int frame = 0; frame < 5; frame++)
            {
                rig.Pass(50);
                effect.Update();
                EnbWW3D.BeginRender(true, true, Vector3.Zero, null);
                EnbWW3D.RenderScene(scene, camera, false, false, Vector3.Zero);
                EnbWW3D.EndRender(false);
            }
            Assert.False(text.IsHidden());
            Assert.True(Own() != own, "nothing was made for it");
            effect.Deactivate();
            Assert.True(scene.RenderList.IsEmpty);
            effect.Delete();
            Assert.True(text.Freed);
            if (i > 0) Assert.Equal(own, Own()); // the first picture makes the buffers of the device
            left.Add(((long)heap->GetUsedBlocks() - before.Blocks, EnbManagedHandles.Live - before.Handles));
        }
        // Other tests use the heap at the same time, so the middle one of many rounds counts.
        Assert.Equal((0L, 0), (left.Select(l => l.Blocks).Order().ElementAt(7), left.Select(l => l.Handles).Order().ElementAt(7)));
        scene.ReleaseRef();

        // What its model, its material and its letters are made of, exact for this thread.
        static (int Materials, int Native, int Surfaces, int Texts) Own() => (EnbMaterialBlocks.LiveOfThread, EnbNativeBlock.LiveOfThread, EnbSurfaceClass.LiveOfThread, EnbRuntimeHeap.LiveOfThread);
    });
}
