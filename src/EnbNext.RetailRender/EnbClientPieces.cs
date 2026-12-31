namespace EnbNext.RetailRender;

/// <summary>Every piece that the port reads out of the installed client.exe (<see cref="EnbClientImage.Read"/>), in one list: an update that brings another client.exe asks it before that file takes the place of the old one. EnbClientPiecesTests holds the list against who reads.</summary>
public static class EnbClientPieces
{
    /// <summary>The whole file that was traced.</summary>
    public const string TracedSha256 = "249f852496f341c00361be95b66e7c0becc2c39e7cba026f9227e38b602651c4";

    /// <summary>Only to be read.</summary>
    public static ReadOnlySpan<(uint Va, int Length, string Sha256, string What)> All => s_all;

    private static readonly (uint Va, int Length, string Sha256, string What)[] s_all =
    [
        (0x00AE7270, 112, "944cc711b4e43b13dd3f55534a27a5bd27c5909e970d0eca14bd139a98f0fabe", "the hashtable primes"),
        (0x00AE8BC0, 3072, "6fab6e5f8936a0f8e6cb0f54c76cd52da704b8891f7011c8ea3157a9413fd472", "the normal table"),
        (0x00AFF270, 112, "944cc711b4e43b13dd3f55534a27a5bd27c5909e970d0eca14bd139a98f0fabe", "the hashtable primes"),
        (0x00B03DC4, 112, "944cc711b4e43b13dd3f55534a27a5bd27c5909e970d0eca14bd139a98f0fabe", "the hashtable primes"),
        (0x00B71650, 327, "e45caf9877613f304add6ea6e4f17889145bebc02c87d60ce760b2e388a31adb", "the shader text"),
        (0x00B757F8, 52, "e4a348c54079b0cc3e234badaa0ae0945c19968f49304f1053e1fb17f7e9b530", "the letter-group strings"),
        (0x00B9D668, 5, "ca036320fcacd80ce2c7e40073cece79d62daf866afa2880033a152402505181", "the talk thresholds"),
        (0x00B9DAB8, 280, "bb46dbf29ac6c5ab43f6d64a7ee5232a6dc3158e77ae84c961b5c6389c00cbeb", "the letter-group table"),
        (0x00B9DC08, 120, "0ac15bf2919a996a4956ef0d4fa5a8408f732786dafb824dc9426c43d97d73ae", "the letter-group strings"),
        (0x00BB76B8, 1204, "df7a105a775f6ec3998b96cb76a5e726634a31c4152a9f1743ff6ee04b87d53f", "the D3DX format table"),
        (0x00BB7B70, 1944, "668417fde68110b5c00aeb6e195ca93e2b197bef68c733518bbf0cda0143a1ca", "the assembler grammar"),
        (0x00BB8308, 256, "bc2a0662dcc0fe1ed22293c8219dd0301fea4d41999b8b35cb69b714863ce7c2", "the D3DX dither tables"),
        (0x00BB8428, 40, "7262ea901a6d167f523d167564749ce1fb126eafc761ccb7e06a69ebef730d0c", "the DXTn compressor tables"),
        (0x00BBBAFC, 7331, "dbe35ad5ecde1d4f33087c7d1506942a8e7a7bc2e8bd150c0b0c039f41d57346", "the runs of 009AF1E0"),
        (0x00BBD7A0, 29324, "2f276beae2834ea38d986168c24fe7475f27ef07691f6335361c93ca91b01ef6", "the colours of 009AF1E0"),
        (0x00BCFE52, 774, "cda06c8240eb9574896ce8fb70d288b58a32e197d614ffdb9a1c4498599a755f", "the CRT ctype table"),
        (0x00BD0158, 4, "c245aff91259378234ae88c46d0e6a690a75034a5fc42bd61f2e3d03c9158b33", "the CRT decimal point"),
        (0x00BD2FD0, 764, "e6d525a83064d6dd4d87a5e1ca141dc88c1c1bd338a96062f7311bcb33c4196b", "the CRT float tables"),
    ];

    /// <summary>The first piece that this file does not have as the port needs it, in words; null: it has them all.</summary>
    public static string? Missing(string clientExecutablePath)
    {
        foreach (var (va, length, sha, what) in All)
            try { EnbClientImage.Read(clientExecutablePath, va, length, sha, what); }
            catch (InvalidDataException) { return $"{what} at 0x{va:X8}"; }
        return null;
    }
}
