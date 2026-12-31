using System.Numerics;
using System.Text;
using EnbNext.Assets;

namespace EnbNext.Net7.Tests;

public sealed class EnbInstalledAssetTests
{
    [Fact]
    public void ExplicitRetailRootResolvesClientBassetAndMixFilesWithoutRegistryState()
    {
        string root = CreateTemporaryDirectory();
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "release"));
            Directory.CreateDirectory(Path.Combine(root, "Data", "client", "ini"));
            Directory.CreateDirectory(Path.Combine(root, "Data", "client", "mixfiles"));
            File.WriteAllBytes(Path.Combine(root, "release", "client.exe"), [0x4D, 0x5A]);
            File.WriteAllText(Path.Combine(root, "Data", "client", "ini", "basset.ini"), "[BASE-378]\nFILE=BACK_blue.W3D\nNAME=BACK_blue\n");
            File.WriteAllText(Path.Combine(root, "Data", "client", "ini", "cbasset.ini"), "[BASE-175]\nRadius=71259.5625\nRadiusAdjust=-36000.0000\n");

            EnbInstalledAssetPaths paths = EnbInstalledAssetLocator.TryResolveRoot(root)
                ?? throw new Xunit.Sdk.XunitException("Synthetic retail root was not resolved.");

            Assert.Equal(Path.GetFullPath(root), paths.RootDirectory);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "release", "client.exe"), paths.ClientExecutablePath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client"), paths.ClientDataDirectory);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client", "ini"), paths.ClientIniDirectory);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client", "output"), paths.ClientOutputDirectory);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "common"), paths.CommonDataDirectory);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client", "ini", "basset.ini"), paths.BassetIniPath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client", "ini", "cbasset.ini"), paths.CbassetIniPath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client", "ini", "effect.ini"), paths.EffectIniPath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client", "ini", "rs.ini"), paths.RsIniPath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client", "ini", "envmaps.ini"), paths.EnvironmentMapsIniPath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client", "ini", "spacecam.ini"), paths.SpaceCameraIniPath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client", "ini", "fc_radar.ini"), paths.RadarIniPath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client", "ini", "fc_cpit.ini"), paths.CockpitIniPath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client", "ini", "fontsys.ini"), paths.FontSystemIniPath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client", "ini", "gutter_color.ini"), paths.GutterColorIniPath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client", "ini", "metal_equivalent_rgbs.ini"), paths.MetalEquivalentRgbsIniPath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "common", "decal_textures.ini"), paths.DecalTexturesIniPath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "common", "decal_swatches.ini"), paths.DecalSwatchesIniPath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "common", "secret_decal_textures.ini"), paths.SecretDecalTexturesIniPath);
            Assert.Equal(Path.Combine(Path.GetFullPath(root), "Data", "client", "mixfiles"), paths.MixFilesDirectory);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }


    [Fact]
    public void DdsDxt1DecoderReadsTopMipPixelsWithoutPlatformImageDependencies()
    {
        byte[] dds = BuildSingleBlockDxt1(0xF800, 0x0000, 0u);

        Assert.True(EnbDdsTexture.TryDecodeDxt1(dds, out EnbDdsTexture texture));
        Assert.Equal(4, texture.Width);
        Assert.Equal(4, texture.Height);

        EnbColor32 color = texture.SampleBilinearWrap(0.5f, 0.5f);
        Assert.InRange(color.R, (byte)248, byte.MaxValue);
        Assert.InRange(color.G, (byte)0, (byte)8);
        Assert.InRange(color.B, (byte)0, (byte)8);
        Assert.Equal(byte.MaxValue, color.A);
    }


    private static byte[] BuildSingleBlockDxt1(ushort color0, ushort color1, uint indices)
    {
        byte[] bytes = new byte[136];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0, 4), 0x20534444u);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4, 4), 124u);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8, 4), 0x0008_1007u);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12, 4), 4u);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16, 4), 4u);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(20, 4), 8u);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(76, 4), 32u);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(80, 4), 4u);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(84, 4), 0x31545844u);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(108, 4), 0x1000u);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(128, 2), color0);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(130, 2), color1);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(132, 4), indices);
        return bytes;
    }

    private static byte[] UInt32Payload(params uint[] values)
    {
        byte[] bytes = new byte[values.Length * 4];
        for (int index = 0; index < values.Length; index++)
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(index * 4, 4), values[index]);
        return bytes;
    }

    private static byte[] Vector2Payload(IEnumerable<Vector2> values)
    {
        Vector2[] snapshot = values.ToArray();
        byte[] bytes = new byte[snapshot.Length * 8];
        for (int index = 0; index < snapshot.Length; index++)
        {
            WriteSingle(bytes.AsSpan((index * 8) + 0, 4), snapshot[index].X);
            WriteSingle(bytes.AsSpan((index * 8) + 4, 4), snapshot[index].Y);
        }
        return bytes;
    }

    private static byte[] Vector3Payload(IEnumerable<Vector3> values)
    {
        Vector3[] snapshot = values.ToArray();
        byte[] bytes = new byte[snapshot.Length * 12];
        for (int index = 0; index < snapshot.Length; index++)
        {
            WriteSingle(bytes.AsSpan((index * 12) + 0, 4), snapshot[index].X);
            WriteSingle(bytes.AsSpan((index * 12) + 4, 4), snapshot[index].Y);
            WriteSingle(bytes.AsSpan((index * 12) + 8, 4), snapshot[index].Z);
        }
        return bytes;
    }

    private static void WriteSingle(Span<byte> destination, float value)
        => System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(
            destination,
            BitConverter.SingleToInt32Bits(value));

    private static void WriteSingleEntryMix1(string path, string resourceName, byte[] payload)
    {
        byte[] nameBytes = Encoding.ASCII.GetBytes(resourceName + "\0");
        if (nameBytes.Length > byte.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(resourceName));

        const uint headerLength = 16;
        uint dataOffset = headerLength;
        uint directoryOffset = checked(dataOffset + (uint)payload.Length);
        uint filenameTableOffset = checked(directoryOffset + 4 + 12);

        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        writer.Write(0x3158494Du);
        writer.Write(directoryOffset);
        writer.Write(filenameTableOffset);
        writer.Write(0u);
        writer.Write(payload);

        writer.Write(1u);
        writer.Write(0x12345678u);
        writer.Write(dataOffset);
        writer.Write((uint)payload.Length);

        writer.Write(1u);
        writer.Write((byte)nameBytes.Length);
        writer.Write(nameBytes);
    }


    private static byte[] LeafChunk(uint type, byte[] payload)
        => Chunk(type, payload, container: false);

    private static byte[] ContainerChunk(uint type, params byte[][] children)
        => Chunk(type, children.SelectMany(static child => child).ToArray(), container: true);

    private static byte[] Chunk(uint type, byte[] payload, bool container)
    {
        byte[] bytes = new byte[8 + payload.Length];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0, 4), type);
        uint size = checked((uint)payload.Length) | (container ? 0x8000_0000u : 0u);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4, 4), size);
        payload.CopyTo(bytes, 8);
        return bytes;
    }

    private static string CreateTemporaryDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), "EnbNext-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
