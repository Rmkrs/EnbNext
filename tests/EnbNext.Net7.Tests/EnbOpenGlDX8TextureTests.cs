using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOpenGlDX8TextureTests
{
    private static List<string> Calls => EnbOpenGlDX8DeviceTests.Calls;

    [Theory]
    [InlineData(EnbOpenGlDX8Texture.A8R8G8B8, 16, 64)]
    [InlineData(EnbOpenGlDX8Texture.R5G6B5, 16, 32)]
    [InlineData(EnbOpenGlDX8Texture.A4R4G4B4, 16, 32)]
    [InlineData(EnbOpenGlDX8Texture.L8, 16, 16)]
    [InlineData(EnbOpenGlDX8Texture.A8L8, 16, 32)]
    [InlineData(EnbOpenGlDX8Texture.Dxt1, 16, 32)]
    [InlineData(EnbOpenGlDX8Texture.Dxt5, 16, 64)]
    public void CreateLaysOutLevelsWithD3DPitch(uint format, int width, int pitch)
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var texture = device.MakeTexture(width, 8, 0, 0, format, 1);
            Assert.Equal(5, texture.GetLevelCount());
            var bytes = texture.LockRect(0, out int p);
            Assert.Equal(pitch, p);
            Assert.Equal(pitch * EnbOpenGlDX8Texture.Rows(format, 8), bytes.Length);
            Assert.Equal(1, texture.LevelWidth(4));
            texture.LockRect(4, out int last);
            Assert.True(last > 0);
        });

    [Fact]
    public void AnUnknownFormatThrows()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            foreach (uint format in new uint[] { 0x4C4C4C4C, EnbOpenGlDX8Texture.R8G8B8 })
            {
                Assert.Equal(EnbNext.RetailRender.EnbD3DX.InvalidCall, device.CreateTexture(4, 4, 1, 0, format, 1, out _));
                Assert.Equal(EnbNext.RetailRender.EnbD3DX.InvalidCall, device.CreateCubeTexture(4, 1, 0, format, 1, out _));
            }
        });

    [Fact]
    public void UnlockUploadsTheBytesAsTheyAre()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var texture = device.MakeTexture(2, 1, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1);
            var bytes = texture.LockRect(0, out _);
            byte[] bgra = [10, 20, 30, 40, 50, 60, 70, 80];
            bgra.CopyTo(bytes);
            Calls.Clear();
            texture.UnlockRect(0);
            Assert.Equal([$"BindTexture DE1 {texture.Name}", "TexImage2D 0 1908 2 1 1908 1401"], Calls);
            Assert.Equal(bgra, EnbOpenGlDX8DeviceTests.LastPixels); // the swizzle gives red and blue their places (EnbTextureUploadTests)
        });

    [Fact]
    public void DxtUploadsCompressed()
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var texture = device.MakeTexture(8, 8, 1, 0, EnbOpenGlDX8Texture.Dxt1, 1);
            Calls.Clear();
            texture.UnlockRect(0);
            Assert.Contains("CompressedTexImage2D 0 83F1 8 8 32", Calls);
            var dxt3 = device.MakeTexture(4, 4, 1, 0, EnbOpenGlDX8Texture.Dxt2, 1);
            dxt3.UnlockRect(0);
            Assert.Contains("CompressedTexImage2D 0 83F2 4 4 16", Calls);
        });

    /// <summary>A driver with all of them under one name, and one like ANGLE's with a name for each.</summary>
    [Theory]
    [InlineData("", 0)]
    [InlineData(EnbOpenGlD3D8.S3tcExtension, 0b11111)]
    [InlineData(EnbOpenGlD3D8.Dxt1Extension, 0b00001)]
    [InlineData(EnbOpenGlD3D8.Dxt3Extension, 0b00110)]
    [InlineData("GL_EXT_other " + EnbOpenGlD3D8.Dxt5Extension, 0b11000)]
    [InlineData(EnbOpenGlD3D8.Dxt1Extension + " " + EnbOpenGlD3D8.Dxt3Extension + " " + EnbOpenGlD3D8.Dxt5Extension, 0b11111)]
    public void TheDxtFormatsAreOfferedThatTheDriverHas(string names, int offered)
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, _) =>
        {
            uint[] formats = [EnbOpenGlDX8Texture.Dxt1, EnbOpenGlDX8Texture.Dxt2, EnbOpenGlDX8Texture.Dxt3, EnbOpenGlDX8Texture.Dxt4, EnbOpenGlDX8Texture.Dxt5];
            var d3d = device.GetDirect3D();
            int told = 0;
            var before = EnbOpenGlD3D8.CompressedMissing;
            EnbOpenGlD3D8.CompressedMissing = () => told++;
            try
            {
                for (int round = 0; round < 2; round++)
                    for (int i = 0; i < formats.Length; i++) Assert.Equal((offered >> i & 1) != 0, d3d.CheckDeviceFormat(0, 1, 22, 0, 3, formats[i]));
            }
            finally { EnbOpenGlD3D8.CompressedMissing = before; }
            Assert.Equal(offered == 0b11111 ? 0 : 1, told);
        }, glStrings: names);

    [Fact]
    public void SixteenBitFormatsExpandToEightBits()
    {
        static byte[] Rgba(uint format, byte[] pixel) { var rgba = new byte[4]; EnbOpenGlDX8Texture.RowToRgba8(format, pixel, rgba); return rgba; }
        // R5G6B5 0xF81F: r 31, g 0, b 31; A4R4G4B4 0x8F0F: a 8, r 15, g 0, b 15; A1R5G5B5 0x8000 | g 31.
        Assert.Equal(new byte[] { 255, 0, 255, 255 }, Rgba(EnbOpenGlDX8Texture.R5G6B5, [0x1F, 0xF8]));
        Assert.Equal(new byte[] { 255, 0, 255, 136 }, Rgba(EnbOpenGlDX8Texture.A4R4G4B4, [0x0F, 0x8F]));
        Assert.Equal(new byte[] { 0, 255, 0, 255 }, Rgba(EnbOpenGlDX8Texture.A1R5G5B5, [0xE0, 0x83]));
        Assert.Equal(new byte[] { 0, 255, 0, 0 }, Rgba(EnbOpenGlDX8Texture.A1R5G5B5, [0xE0, 0x03]));
        Assert.Equal(new byte[] { 0, 0, 0, 77 }, Rgba(EnbOpenGlDX8Texture.A8, [77]));
    }

    [Fact]
    public void TheDrawBindsStageTexturesWithTheirSamplerStates()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, _) =>
        {
            var texture = device.MakeTexture(4, 4, 3, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1);
            device.SetTexture(0, texture);
            Assert.Same(texture, device.StageTexture(0));
            device.SetTextureStageState(0, 16, 2);   // MAGFILTER LINEAR
            device.SetTextureStageState(0, 17, 2);   // MINFILTER LINEAR
            device.SetTextureStageState(0, 18, 2);   // MIPFILTER LINEAR
            device.SetTextureStageState(0, 13, 3);   // ADDRESSU CLAMP
            device.SetTextureStageState(0, 21, 4);   // MAXANISOTROPY
            EnbOpenGlDX8DeviceTests.ListDraw(device);
            Assert.Contains("ActiveTexture 84C0", Calls);
            Assert.Contains($"BindTexture DE1 {texture.Name}", Calls);
            Assert.Contains("TexParameteri 2800 2601", Calls);
            Assert.Contains("TexParameteri 2801 2703", Calls);
            Assert.Contains("TexParameteri 2802 812F", Calls);
            Assert.Contains("TexParameteri 2803 2901", Calls);
            Assert.Contains("TexParameteri 813D 2", Calls);
            Assert.Contains("TexParameterf 84FE 1", Calls); // it counts with the ANISOTROPIC filter only
            Assert.Contains("Uniform4fv 15 4 4", Calls);
            device.SetTextureStageState(0, 17, 3);   // MINFILTER ANISOTROPIC
            EnbOpenGlDX8DeviceTests.ListDraw(device);
            Assert.Contains("TexParameterf 84FE 4", Calls);
            device.SetTexture(0, null);
            EnbOpenGlDX8DeviceTests.ListDraw(device);
            Assert.DoesNotContain(Calls, c => c.StartsWith("ActiveTexture", StringComparison.Ordinal));
        }, stagesLocation: 15, glStrings: "GL_EXT_texture_filter_anisotropic");
}
