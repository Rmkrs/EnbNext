using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The GL bodies of CreateCubeTexture (device +0x58), GetCubeMapSurface (+0x3C), the cube side of
/// UpdateTexture (device +0x74) and the textures' AddRef / Release.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOpenGlDX8CubeTextureTests
{
    private const int InvalidCall = unchecked((int)0x8876086C);
    private static List<string> Calls => EnbOpenGlDX8DeviceTests.Calls;

    private static EnbOpenGlDX8CubeTexture Create(EnbOpenGlDX8Device device, uint edge, uint levels, uint format, uint pool)
    {
        Assert.Equal(0, device.CreateCubeTexture(edge, levels, 0, format, pool, out var texture));
        return (EnbOpenGlDX8CubeTexture)texture!;
    }

    [Fact]
    public void Each_face_level_has_its_own_bytes_and_uploads_to_its_gl_face()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var cube = Create(device, 4, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1);
            Assert.Equal(3, cube.GetLevelCount());
            var desc = cube.GetLevelDesc(1);
            Assert.Equal((21u, 1u, 1u, 16u, 2, 2), (desc.Format, desc.Type, desc.Placement, desc.Size, desc.Width, desc.Height));
            for (uint face = 0; face < 6; face++)
            {
                Assert.Equal(0, cube.GetCubeMapSurface(face, 2, out var surface));
                var bytes = surface!.LockRect(null, 0, out int pitch);
                Assert.Equal((4, 4), (pitch, bytes.Length));
                new byte[] { 1, 2, 3, (byte)(10 + face) }.CopyTo(bytes);
                Calls.Clear();
                surface.UnlockRect();
                Assert.Equal([$"BindTexture 8513 {cube.Name}", "TexImage2D 2 1908 1 1 1908 1401", "TexSubImage2D 2 0 0 1 1 1908 1401"], Calls);
                Assert.Equal(0x8515 + (int)face, EnbOpenGlDX8DeviceTests.LastTexImageTarget);
                Assert.Equal(new byte[] { 3, 2, 1, (byte)(10 + face) }, EnbOpenGlDX8DeviceTests.LastPixels); // R, G, B, A: a cube map has no swizzle
                surface.Release();
            }
            Assert.Equal(0, cube.GetCubeMapSurface(0, 0, out var top));
            Assert.Equal(64 - 16 - 8, top!.LockRect(new EnbD3DXRect(2, 1, 4, 2), 0, out _).Length);
            Assert.Equal(InvalidCall, cube.GetCubeMapSurface(6, 0, out _));
            Assert.Equal(InvalidCall, cube.GetCubeMapSurface(0, 3, out var none));
            Assert.Null(none);
        });

    [Fact]
    public void Dxt_faces_upload_compressed()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var cube = Create(device, 8, 1, EnbOpenGlDX8Texture.Dxt1, 1);
            Assert.Equal(0, cube.GetCubeMapSurface(5, 0, out var surface));
            Assert.Equal(32, surface!.LockRect(null, 0, out int pitch).Length);
            Assert.Equal(16, pitch);
            surface.UnlockRect();
            Assert.Contains("CompressedTexImage2D 0 83F1 8 8 32", Calls);
            Assert.Equal(0x851A, EnbOpenGlDX8DeviceTests.LastTexImageTarget);
        });

    [Fact]
    public void Update_texture_copies_a_system_memory_cube_into_a_default_one()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var system = Create(device, 2, 2, EnbOpenGlDX8Texture.A8R8G8B8, 2);
            var target = Create(device, 2, 2, EnbOpenGlDX8Texture.A8R8G8B8, 0);
            Assert.Equal(0, system.Name);
            system.GetCubeMapSurface(4, 1, out var from);
            from!.LockRect(null, 0, out _).Span.Fill(9);
            Calls.Clear();
            from.UnlockRect();
            Assert.Empty(Calls);
            Assert.Equal(0, device.UpdateTexture(system, target));
            Assert.Equal(12, Calls.Count(c => c.StartsWith("TexImage2D", StringComparison.Ordinal)));
            target.GetCubeMapSurface(4, 1, out var to);
            Assert.Equal([9, 9, 9, 9], to!.LockRect(null, 0x10, out _).ToArray());

            Assert.Equal(InvalidCall, device.UpdateTexture(target, system));
            Assert.Equal(InvalidCall, device.UpdateTexture(system, Create(device, 2, 1, EnbOpenGlDX8Texture.A8R8G8B8, 0)));
            Assert.Equal(InvalidCall, device.UpdateTexture(system, device.MakeTexture(2, 2, 2, 0, EnbOpenGlDX8Texture.A8R8G8B8, 0)));
        });

    [Fact]
    public void The_draw_binds_a_cube_texture_on_its_own_unit()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var cube = Create(device, 4, 3, EnbOpenGlDX8Texture.A8R8G8B8, 1);
            device.SetTexture(0, cube);
            Assert.Same(cube, device.StageTexture(0));
            device.SetTextureStageState(0, 16, 2);
            device.SetTextureStageState(0, 17, 2);
            device.SetTextureStageState(0, 18, 2);
            EnbOpenGlDX8DeviceTests.ListDraw(device);
            Assert.Contains("ActiveTexture 84C2", Calls);
            Assert.Contains($"BindTexture 8513 {cube.Name}", Calls);
            Assert.Contains("TexParameteri 2801 2703", Calls);
            Assert.Contains("TexParameteri 813D 2", Calls);
        }, stagesLocation: 15);

    [Fact]
    public void What_the_adapter_cannot_make_is_an_invalid_call()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            foreach (var (edge, levels, usage, format, pool) in new (uint, uint, uint, uint, uint)[]
                { (0, 1, 0, 21, 1), (8192, 1, 0, 21, 1), (4, 4, 0, 21, 1), (4, 1, 1, 21, 1), (4, 1, 0, 0x34, 1), (4, 1, 0, 21, 3) })
            {
                Assert.Equal(InvalidCall, device.CreateCubeTexture(edge, levels, usage, format, pool, out var texture));
                Assert.Null(texture);
            }
        });

    [Fact]
    public void The_last_release_deletes_the_gl_texture()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var cube = Create(device, 1, 1, EnbOpenGlDX8Texture.A8R8G8B8, 1);
            int name = cube.Name;
            // A surface's references are its texture's, as in D3D8.
            cube.GetCubeMapSurface(0, 0, out var surface);
            Assert.Equal(1u, cube.Release());
            Assert.DoesNotContain($"DeleteTexture {name}", Calls);
            surface!.Release();
            Assert.Contains($"DeleteTexture {name}", Calls);

            var flat = device.MakeTexture(1, 1, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1);
            Assert.Equal(2u, flat.AddRef());
            Assert.Equal(1u, flat.Release());
            Assert.DoesNotContain($"DeleteTexture {flat.Name}", Calls);
            Assert.Equal(0u, flat.Release());
            Assert.Contains($"DeleteTexture {flat.Name}", Calls);
        });
}
