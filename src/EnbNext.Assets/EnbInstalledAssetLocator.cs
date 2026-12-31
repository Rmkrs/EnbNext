namespace EnbNext.Assets;

/// <summary>
/// Locates the installed Earth &amp; Beyond retail data that EnbNext may reuse for
/// local presentation. This is deliberately presentation-only: failure to find
/// the legacy install must never change Net7 protocol/session behavior.
/// </summary>
public static class EnbInstalledAssetLocator
{
    public const string RootEnvironmentVariable = "ENBNEXT_EB_ROOT";

    public static EnbInstalledAssetPaths? TryLocate(
        string? explicitRoot = null,
        string? explicitClientPath = null)
    {
        foreach (string candidate in EnumerateCandidateRoots(explicitRoot, explicitClientPath))
        {
            EnbInstalledAssetPaths? resolved = TryResolveRoot(candidate);
            if (resolved is not null)
                return resolved;
        }

        return null;
    }

    public static EnbInstalledAssetPaths? TryResolveRoot(string rootDirectory)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory))
            return null;

        try
        {
            string root = Path.GetFullPath(rootDirectory.Trim());
            string client = Path.Combine(root, "release", "client.exe");
            string clientData = Path.Combine(root, "Data", "client");
            string clientIni = Path.Combine(clientData, "ini");
            string clientOutput = Path.Combine(clientData, "output");
            string commonData = Path.Combine(root, "Data", "common");
            string basset = Path.Combine(clientIni, "basset.ini");
            string cbasset = Path.Combine(clientIni, "cbasset.ini");
            string effect = Path.Combine(clientIni, "effect.ini");
            string renderStates = Path.Combine(clientIni, "rs.ini");
            string envmaps = Path.Combine(clientIni, "envmaps.ini");
            string spaceCamera = Path.Combine(clientIni, "spacecam.ini");
            string radar = Path.Combine(clientIni, "fc_radar.ini");
            string cockpit = Path.Combine(clientIni, "fc_cpit.ini");
            string fontsys = Path.Combine(clientIni, "fontsys.ini");
            string gutterColor = Path.Combine(clientIni, "gutter_color.ini");
            string metalEquivalentRgbs = Path.Combine(clientIni, "metal_equivalent_rgbs.ini");
            string decalTextures = Path.Combine(commonData, "decal_textures.ini");
            string decalSwatches = Path.Combine(commonData, "decal_swatches.ini");
            string secretDecalTextures = Path.Combine(commonData, "secret_decal_textures.ini");
            string mixFiles = Path.Combine(clientData, "mixfiles");

            if (!EnbNext.Installation.EnbPathCase.FileExists(client) || !EnbNext.Installation.EnbPathCase.FileExists(basset) || !EnbNext.Installation.EnbPathCase.DirectoryExists(mixFiles))
                return null;

            return new EnbInstalledAssetPaths(
                root,
                client,
                clientData,
                clientIni,
                clientOutput,
                commonData,
                basset,
                cbasset,
                effect,
                renderStates,
                envmaps,
                spaceCamera,
                radar,
                cockpit,
                fontsys,
                gutterColor,
                metalEquivalentRgbs,
                decalTextures,
                decalSwatches,
                secretDecalTextures,
                mixFiles);
        }
        catch (Exception ex) when (ex is
            ArgumentException or
            NotSupportedException or
            PathTooLongException or
            System.Security.SecurityException)
        {
            return null;
        }
    }

    private static IEnumerable<string> EnumerateCandidateRoots(string? explicitRoot, string? explicitClientPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot)) yield return explicitRoot;
        if (TryRootFromClientPath(explicitClientPath) is {} explicitClientRoot) yield return explicitClientRoot;
        foreach (string root in EnbNext.Installation.EnbInstallDiscovery.RetailRoots(Environment.GetEnvironmentVariable(RootEnvironmentVariable)))
            yield return root;
    }

    private static string? TryRootFromClientPath(string? clientPath)
    {
        string? normalized = TryNormalize(clientPath);
        if (normalized is null || !EnbNext.Installation.EnbPathCase.FileExists(normalized))
            return null;

        try
        {
            DirectoryInfo? releaseDirectory = Directory.GetParent(normalized);
            return releaseDirectory?.Parent?.FullName;
        }
        catch (Exception ex) when (ex is
            ArgumentException or
            NotSupportedException or
            PathTooLongException or
            System.Security.SecurityException)
        {
            return null;
        }
    }

    private static string? TryNormalize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        try
        {
            return Path.GetFullPath(path.Trim());
        }
        catch (Exception ex) when (ex is
            ArgumentException or
            NotSupportedException or
            PathTooLongException or
            System.Security.SecurityException)
        {
            return null;
        }
    }
}

public sealed record EnbInstalledAssetPaths(
    string RootDirectory,
    string ClientExecutablePath,
    string ClientDataDirectory,
    string ClientIniDirectory,
    string ClientOutputDirectory,
    string CommonDataDirectory,
    string BassetIniPath,
    string CbassetIniPath,
    string EffectIniPath,
    string RsIniPath,
    string EnvironmentMapsIniPath,
    string SpaceCameraIniPath,
    string RadarIniPath,
    string CockpitIniPath,
    string FontSystemIniPath,
    string GutterColorIniPath,
    string MetalEquivalentRgbsIniPath,
    string DecalTexturesIniPath,
    string DecalSwatchesIniPath,
    string SecretDecalTexturesIniPath,
    string MixFilesDirectory)
{

    // The search path is made once per installation (the record's own fields are its value, so it is kept beside it).
    private sealed record LooseDirectories(string Executable, string Root, string Data, string Ini, string Common,
        string Output, string[] Directories);
    private static LooseDirectories? s_looseDirectories;

    private string[] LooseResourceDirectories()
    {
        var kept = Volatile.Read(ref s_looseDirectories);
        if (kept is not null && kept.Executable == ClientExecutablePath && kept.Root == RootDirectory &&
            kept.Data == ClientDataDirectory && kept.Ini == ClientIniDirectory && kept.Common == CommonDataDirectory &&
            kept.Output == ClientOutputDirectory)
            return kept.Directories;
        var directories = MakeLooseResourceDirectories().ToArray();
        Volatile.Write(ref s_looseDirectories, new(ClientExecutablePath, RootDirectory, ClientDataDirectory,
            ClientIniDirectory, CommonDataDirectory, ClientOutputDirectory, directories));
        return directories;
    }

    private IEnumerable<string> MakeLooseResourceDirectories()
    {
        string clientDirectory = Path.GetDirectoryName(ClientExecutablePath)
            ?? Path.Combine(RootDirectory, "release");

        yield return clientDirectory;
        yield return Path.Combine(ClientDataDirectory, "art");
        yield return Path.Combine(ClientDataDirectory, "avatar");
        yield return Path.Combine(ClientDataDirectory, "Font");
        yield return Path.Combine(ClientDataDirectory, "htmldocs");
        yield return ClientIniDirectory;
        yield return Path.Combine(ClientDataDirectory, "movie");
        yield return Path.Combine(ClientDataDirectory, "sound");
        yield return Path.Combine(ClientDataDirectory, "sound", "talktree", "eng");
        yield return CommonDataDirectory;
        yield return Path.Combine(CommonDataDirectory, "heightfields");
        yield return ClientDataDirectory;
        yield return ClientOutputDirectory;
    }

    /// <summary>
    /// Resolves a loose retail resource exactly by the current client search-path
    /// precedence. An existing earlier candidate wins even if its contents are bad;
    /// parsing is the consumer's responsibility, matching the retail file factory.
    /// </summary>
    public bool TryResolveRetailLooseResource(string logicalResourceName, out string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(logicalResourceName);
        foreach (string directory in LooseResourceDirectories())
        {
            string candidate = Path.Combine(directory, logicalResourceName);
            if (!EnbNext.Installation.EnbPathCase.FileExists(candidate))
                continue;

            path = candidate;
            return true;
        }

        path = string.Empty;
        return false;
    }
}
