using System.Buffers.Binary;

namespace EnbNext.RetailRender;

/// <summary>The two tables 009AF1E0 builds the missing texture from, read at run time out of the installed client.exe
/// (retail data, never part of the product): the run lengths 00BBBAFC (a byte per run, the run writes byte + 1 pixels)
/// and the colours 00BBD7A0 (a dword per run, A8R8G8B8). Each raw range is checked against its sha256 from the
/// trace.</summary>
public sealed class EnbMissingTexture
{
    /// <summary>DAT_00BBBAEC: the width, 128.</summary>
    public const int Width = 128;
    /// <summary>DAT_00BBBAF0: the height, 128.</summary>
    public const int Height = 128;
    /// <summary>DAT_00BBBAF8: the number of runs, 7331.</summary>
    public const int RunCount = 7331;

    /// <summary>VA of the run-length table.</summary>
    public const uint RunLengthsVa = 0x00BBBAFC;
    /// <summary>VA of the colour table.</summary>
    public const uint ColoursVa = 0x00BBD7A0;
    private const string RunLengthsSha256 = "dbe35ad5ecde1d4f33087c7d1506942a8e7a7bc2e8bd150c0b0c039f41d57346";
    private const string ColoursSha256 = "2f276beae2834ea38d986168c24fe7475f27ef07691f6335361c93ca91b01ef6";

    /// <summary>00BBBAFC: RunCount bytes.</summary>
    public byte[] RunLengths { get; }
    /// <summary>00BBD7A0: RunCount A8R8G8B8 dwords.</summary>
    public uint[] Colours { get; }

    private EnbMissingTexture(byte[] runLengths, uint[] colours) { RunLengths = runLengths; Colours = colours; }

    /// <summary>Reads both tables from the client executable: a range no section holds, or one whose sha256 differs,
    /// throws naming the executable (EnbClientImage).</summary>
    public static EnbMissingTexture Load(string clientExecutablePath)
    {
        var runs = EnbClientImage.Read(clientExecutablePath, RunLengthsVa, RunCount, RunLengthsSha256, "the runs of 009AF1E0");
        var colourBytes = EnbClientImage.Read(clientExecutablePath, ColoursVa, RunCount * 4, ColoursSha256, "the colours of 009AF1E0");
        var colours = new uint[RunCount];
        for (int k = 0; k < RunCount; k++) colours[k] = BinaryPrimitives.ReadUInt32LittleEndian(colourBytes.AsSpan(k * 4));
        return new EnbMissingTexture(runs, colours);
    }
}
