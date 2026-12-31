using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOpenGlTextureTransformTests
{
    private static EnbDX8Wrapper Wrapper(EnbOpenGlDX8Device device, uint now)
    {
        var dx8 = new EnbDX8Wrapper(device);
        dx8.SetSyncTime(now);
        return dx8;
    }

    [Fact]
    public void AGridMapperMovesTheUvsToItsCell()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var dx8 = Wrapper(device, 250);
            new EnbGridMapperClass(EnbMapperArgs.FromText("FPS=10\nLog2Width=2"), 0, 0).Apply(dx8, 0);
            // Frame 2 of 16 after 250 ms at 100 ms a frame: column 2, row 0 of the 4 x 4 grid; COUNT2 of (u, v, 1, 0).
            Assert.Equal(new Vector4(0, 0, 2, 0), device.TexGen(0));
            var uv = device.StageTexCoord(0, new Vector2(0.1f, 0.2f), default, default, default);
            Assert.Equal(0.6f, uv.X, 6);
            Assert.Equal(0.2f, uv.Y, 6);
        });

    [Fact]
    public void ARotateMapperTurnsTheUvsAroundItsCentre()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var dx8 = Wrapper(device, 250);
            var rotate = new EnbRotateMapperClass(EnbMapperArgs.FromText("Speed=1\nUCenter=0.5\nVCenter=0.5"), 1, 0);
            rotate.Apply(dx8, 1);
            Assert.Equal(new Vector4(1, 0, 2, 0), device.TexGen(1));
            // A quarter turn (250 ms at 2pi / 1000 per ms): (0.75, 0.5) about (0.5, 0.5) goes to (0.5, 0.75); stage 1
            // reads UV set 1.
            var uv = device.StageTexCoord(1, default, new Vector2(0.75f, 0.5f), default, default);
            Assert.Equal(0.5f, uv.X, 5);
            Assert.Equal(0.75f, uv.Y, 5);
        });

    [Fact]
    public void GeneratedCoordinatesFollowTheTexCoordIndexModes()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            // Camera-space position, COUNT3 | PROJECTED through the identity: (x / z, y / z).
            device.SetTextureStageState(0, 11, 0x20000);
            device.SetTextureStageState(0, 24, 0x103);
            Assert.Equal(new Vector2(0.25f, 0.5f), device.StageTexCoord(0, default, default, new Vector3(2, 4, 8), default));
            // Camera-space normal, no transform: its x and y.
            device.SetTextureStageState(0, 11, 0x10000);
            device.SetTextureStageState(0, 24, 0);
            Assert.Equal(new Vector2(0.6f, 0f), device.StageTexCoord(0, default, default, default, new Vector3(0.6f, 0, -0.8f)));
            // The reflection vector 2 (E.N) N - E: without LOCALVIEWER E = (0, 0, -1).
            device.SetTextureStageState(0, 11, 0x30000);
            device.SetRenderState(0x8E, 0);
            var r = device.StageTexCoord(0, default, default, new Vector3(1, 1, 5), new Vector3(0.6f, 0, -0.8f));
            Assert.Equal(0.96f, r.X, 5);
            Assert.Equal(0f, r.Y, 5);
            // With LOCALVIEWER E is the direction to the eye at the origin: a vertex straight ahead on a facing normal
            // reflects straight back.
            device.SetRenderState(0x8E, 1);
            var back = device.StageTexCoord(0, default, default, new Vector3(0, 0, 5), new Vector3(0, 0, -1));
            Assert.Equal(Vector2.Zero, back);
        });

    [Fact]
    public void TheDrawHandsTheProgramTheStageTransformsAndModes()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((_, gl) =>
        {
            var device = new EnbOpenGlDX8Device(gl, 10, 11, 12, texTransformLocation: 20, texGenLocation: 21, texGenStateLocation: 22);
            var vertices = device.CreateVertexBuffer(3 * 20, 0, 0x102, 1);
            var indices = device.CreateIndexBuffer(6, 0, 101, 1);
            device.SetStreamSource(0, vertices, 20);
            device.SetIndices(indices, 0);
            device.SetVertexShader(0x102);
            device.SetTextureStageState(0, 11, 0x30001);
            device.SetTransform(EnbOpenGlDX8Device.TextureTransform0, Matrix4x4.CreateTranslation(7, 0, 0));
            EnbOpenGlDX8DeviceTests.Calls.Clear();
            device.DrawIndexedPrimitive(4, 0, 3, 0, 1);
            var calls = EnbOpenGlDX8DeviceTests.Calls;
            // The fake records the first matrix's M41 and the first vec4's x.
            Assert.Contains("UniformMatrix4fv 20 7", calls);
            Assert.Contains("Uniform4fv 21 2 1", calls);
            Assert.Contains("Uniform4fv 22 1 0", calls);
        });
}
