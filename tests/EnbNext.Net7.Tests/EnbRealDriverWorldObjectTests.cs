using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>A world object of the game scene on the graphics card, through WW3DBeginRender and WW3DRenderScene: it is drawn, and
/// culled, where it is and not where it was made, also after a second and a third move.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class EnbRealDriverWorldObjectTests(EnbRealDriver driver)
{
    private sealed class ModelState(EnbRenderObjClass model) : EnbRenderStateClass(null, 99, -1, 0)
    {
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => throw new NotSupportedException();
        public override void Activate(EnbRslRenderObjClass host) { }
        public override EnbRenderObjClass GetRenderObj() => model;
    }

    // The file's triangle (in its YZ plane, corners (-1, -1), (1, -1), (0, 1)) facing the camera, rolled by an angle about the view.
    private static EnbMatrix3D Facing(float x, float y, float z, float roll)
    {
        float c = MathF.Cos(roll), s = MathF.Sin(roll);
        return new EnbMatrix3D { M12 = c, M13 = -s, M14 = x, M22 = s, M23 = c, M24 = y, M31 = 1, M34 = z };
    }

    /// <summary>0x08: in the dynamic culling system; 0x18: in the static one; 0: not culled by a system.</summary>
    [InstalledRealDriverTheory]
    [InlineData((byte)0x08)]
    [InlineData((byte)0x18)]
    [InlineData((byte)0x00)]
    public void A_moved_and_turned_object_is_drawn_and_culled_where_it_is(byte flags)
    {
        driver.Run(s =>
        {
            using var host = new EnbRetailStaticMeshes(new EnbRetailStaticMeshesTests.Files("box.w3d", EnbRetailStaticMeshesTests.BoxFile()), s.Device);
            host.CreateDevice(new EnbOpenGlD3D8(s.Gl, s.Device), s.Width, s.Height, EnbMissingTexture.Load(EnbInstalledAssetLocator.TryLocate()!.ClientExecutablePath));
            var mesh = host.Create("BOX.BOX", "box.w3d", out string? diagnostic) ?? throw new InvalidOperationException(diagnostic);
            var obj = new EnbRslRenderObjClass(flags) { CurrentState = new ModelState(mesh) };
            obj.SetModel(mesh);
            var scene = new EnbGameScene(true) { Ambient = Vector3.One };
            // Made behind the camera.
            obj.SetTransform(Facing(0, 0, 50, 0));
            scene.AddRenderObject(obj);
            var camera = new EnbCameraClass();

            // Whether the pixel of a point of the world shows the mesh (anything but the clear's green).
            Func<float, float, float, bool> Frame()
            {
                EnbWW3D.BeginRender(true, true, new Vector3(0f, 1f, 0f), null);
                EnbWW3D.RenderScene(scene, camera, false, false, Vector3.Zero);
                EnbWW3D.EndRender(false);
                s.CheckErrors("the frame");
                var p = s.Window();
                return (x, y, z) => (p[(int)((x / -z / camera.ViewPlaneMax.X + 1f) * 0.5f * s.Width),
                    (int)((1f - y / -z / camera.ViewPlaneMax.Y) * 0.5f * s.Height)] & 0xFFFFFF) != 0x00FF00;
            }
            bool Nothing()
            {
                Frame();
                var p = s.Window();
                for (int y = 0; y < s.Height; y += 2) for (int x = 0; x < s.Width; x += 2) if ((p[x, y] & 0xFFFFFF) != 0x00FF00) return false;
                return true;
            }

            Assert.True(Nothing());

            // First move, upright: the base's corners below, the tip above.
            obj.SetTransform(Facing(2, 1, -10, 0));
            var drawn = Frame();
            Assert.True(drawn(2, 1, -10) && drawn(2.7f, 0.1f, -10) && drawn(1.3f, 0.1f, -10) && drawn(2, 1.8f, -10));
            Assert.False(drawn(2.7f, 1.9f, -10) || drawn(1.3f, 1.9f, -10) || drawn(0, 0, -10));

            // Second move, turned by half a turn: the base is above now, and the first place is empty.
            obj.SetTransform(Facing(-3, -2, -12, MathF.PI));
            drawn = Frame();
            Assert.True(drawn(-3, -2, -12) && drawn(-2.3f, -1.1f, -12) && drawn(-3.7f, -1.1f, -12) && drawn(-3, -2.8f, -12));
            Assert.False(drawn(-2.3f, -2.9f, -12) || drawn(-3.7f, -2.9f, -12) || drawn(2, 1, -10));

            // The position alone (vt+0x54), a quarter of the old turn kept.
            obj.SetPosition(new Vector3(1, -1, -9));
            drawn = Frame();
            Assert.True(drawn(1, -1, -9) && drawn(1.7f, -0.1f, -9) && drawn(1, -1.8f, -9));
            Assert.False(drawn(1.7f, -1.9f, -9) || drawn(-3, -2, -12));

            // Out of the view again.
            obj.SetTransform(Facing(200, 0, -10, 0));
            Assert.True(Nothing());
            if (flags != 0)
            {
                // The system answers for the new place: the box's centre moved with the object.
                Assert.Equal(200f, obj.CullObject!.CullBox.Center.X, 1e-3f);
                Assert.NotNull(obj.CullObject.CullLink?.System);
            }
            scene.RemoveRenderObject(obj);
        });
    }
}
