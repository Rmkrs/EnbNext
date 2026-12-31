namespace EnbNext.App;

/// <summary>What Chromium does by itself beside showing a page: it looks for newer parts of itself, for trials, for lists of bad sites, it reports how sites are reached and what broke. None of it is for the game, so it is switched off, and the
/// browser asks only for what the player opens and what that page asks for. Nothing of it changes how a page works: scripts, cookies, storage and signing in stay as they were. (chrome-launcher)</summary>
internal static class EnbCefSwitches
{
    internal static readonly string[] All =
    [
        "disable-background-networking",            // updates of extensions, lists of bad sites, a newer version, translation, numbers of use
        "disable-component-update",
        "disable-domain-reliability",               // reports how Google's sites are reached
        "disable-field-trial-config",
        "disable-client-side-phishing-detection",
        "disable-sync",
        "disable-default-apps",
        "disable-extensions",
        "disable-component-extensions-with-background-pages",
        "metrics-recording-only",                   // numbers of use are not sent
        "disable-breakpad",                         // nor what broke
        "no-pings",
        "disable-features=OptimizationHints,MediaRouter,DialMediaRouteProvider,Translate,AutofillServerCommunication,CertificateTransparencyComponentUpdater",
    ];

    /// <summary>On Linux only. Chromium asks the keyring of the desktop for the key of its cookies, and no page loads before that has answered: where the player has to open it first (KDE's wallet), none loads at all. No password is
    /// kept by the browser, and who may read the folder of its pages is the player alone, so it takes the key that it has without one.</summary>
    internal const string OwnKey = "password-store=basic";

    /// <summary>One in a line, as enb_cef_initialize takes them.</summary>
    internal static string Lines => LinesFor(OperatingSystem.IsLinux());

    internal static string LinesFor(bool linux) => string.Join('\n', linux ? [.. All, OwnKey] : All);
}
