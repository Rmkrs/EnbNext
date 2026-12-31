namespace EnbNext.RetailRender.Tests;

/// <summary>SurfaceClass from a file.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbSurfaceFromFileTests
{
    /// <summary>0094D610: the reference 00925F80 made is the object's own.</summary>
    [Fact]
    public void A_surface_from_a_file_holds_the_only_reference_of_its_pixels()
        => EnbTextureLoadTests.WithFiles((dx8, device, factory) =>
        {
            factory.Files["a.tga"] = new ByteFile(EnbTextureLoadTests.Tga(4, 4, 32));
            var surface = EnbSurfaceClass.FromFile(dx8, factory, "a.tga");
            var pixels = (RecordingDX8Device.ByteSurface)surface.D3DSurface!;
            Assert.Equal((1, 1), (surface.RefCount, pixels.Refs));
            surface.ReleaseRef();
            Assert.Equal(0, pixels.Refs);
            return 0;
        });
}
