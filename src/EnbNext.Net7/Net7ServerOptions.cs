namespace EnbNext.Net7;

/// <summary>
/// Direct Net7 endpoints plus current-binary retry contracts and explicitly named
/// clean-client fail-closed policies. Values marked as safety policy are not server
/// protocol facts and must not be treated as such.
/// </summary>
public sealed record Net7ServerOptions
{
    // Current endpoint roles. Host is an EnbNext product default; ports are
    // current server topology. Keeping the distinction explicit prevents a DNS
    // default from acquiring protocol authority.
    public const string DefaultHost = "sunrise.net-7.org";
    public const int CurrentMasterControlUdpPort = 3806;
    public const int CurrentMasterHandoffUdpPort = 3808;

    public string Host { get; init; } = DefaultHost;
    public int MasterControlUdpPort { get; init; } = CurrentMasterControlUdpPort;
    public int MasterHandoffUdpPort { get; init; } = CurrentMasterHandoffUdpPort;
    /// <summary>The ticket of the login over TLS, and the client's own line to the global server.</summary>
    public int TicketTcpPort { get; init; } = Retail.EnbSecureTicketFetch.Port;
    public int GlobalTcpPort { get; init; } = Retail.EnbGlobalServerLink.Port;

    /// <summary>The switches the ported proxy part (Retail/EnbProxy) starts with: /POPT and /EXREORDER, as the launcher starts
    /// Net7Proxy.</summary>
    public Net7FeatureFlags ProxyFeatures { get; init; } = Net7FeatureFlags.UdpPacketOptimisation | Net7FeatureFlags.SectorCaching;
}

[Flags]
public enum Net7FeatureFlags : byte
{
    None = 0,
    UdpPacketOptimisation = 0x01,
    SpMode = 0x02,
    SectorCaching = 0x04,
}
