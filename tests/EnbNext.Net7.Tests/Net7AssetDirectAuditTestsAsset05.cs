namespace EnbNext.Net7.Tests;

public sealed class Net7AssetDirectAuditTestsAsset05
{
    [Fact]
    public void Asset05IntegratedModeDoesNotRecreateLcHttpCertificateOrTouchCompatibility()
    {
        string production = AllProductionSource();

        foreach (string legacyLocalCompatibility in new[]
        {
            "HttpListener",
            "TcpListener",
            "X509Certificate",
            "X509Store",
            "StoreName.Root",
            "certificate.html",
            "touchsession.jsp",
            "sectorserver.cgi",
            "NewPlayer.cgi",
            "subsxml/subsxml.jsp",
            "InternetOpenUrlA",
            "UseLocalCert",
            "LKeyUrl",
            "local.net-7.org",
            "localhost.net-7.org",
            "/LC",
            "/SSL:",
        })
        {
            Assert.DoesNotContain(legacyLocalCompatibility, production, StringComparison.OrdinalIgnoreCase);
        }

        // Two files may speak TLS, and only as a client: the ticket of the login, which is encrypted as retail's own
        // client gets it, and the radio of the music player. They take no certificate by a rule of their own.
        const string ticket = "src/EnbNext.Net7/Retail/EnbSecureTicketFetch.cs", radio = "src/EnbNext.App/NextRadio.cs";
        string[] secure = Directory.EnumerateFiles(Path.Combine(FindRepoRoot(), "src"), "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Where(path => File.ReadAllText(path) is var text && (text.Contains("SslStream", StringComparison.OrdinalIgnoreCase)
                || text.Contains("TrustForTests", StringComparison.Ordinal)))
            .Select(path => Path.GetRelativePath(FindRepoRoot(), path).Replace('\\', '/'))
            .ToArray();
        Assert.Equal([radio, ticket], secure.Order(StringComparer.Ordinal));
        foreach (string accepts in new[] { "AuthenticateAsServer", "CertificateValidation", "ValidationCallback", "ChainPolicy", "TrustForTests =", "AllowNameMismatch", "ServicePointManager" })
            foreach (string file in secure) Assert.DoesNotContain(accepts, Source(file), StringComparison.OrdinalIgnoreCase);

        string repo = FindRepoRoot();
        string[] legacyCertificateArtifacts = Directory
            .EnumerateFiles(Path.Combine(repo, "src"), "*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".cer", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".crt", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".pem", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Assert.Empty(legacyCertificateArtifacts);
    }

    private static string AllProductionSource()
    {
        string repo = FindRepoRoot();
        return string.Join(
            "\n",
            Directory.EnumerateFiles(Path.Combine(repo, "src"), "*.cs", SearchOption.AllDirectories)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(File.ReadAllText));
    }

    private static string Source(string relativePath)
    {
        string repo = FindRepoRoot();
        return File.ReadAllText(Path.Combine(repo, relativePath.Replace('/', Path.DirectorySeparatorChar)))
            .Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "EnbNext.slnx")))
                return current.FullName;
            current = current.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate the EnbNext repository root.");
    }
}
