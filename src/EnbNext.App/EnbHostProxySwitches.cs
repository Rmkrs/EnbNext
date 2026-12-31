using EnbNext.Net7;

namespace EnbNext.App;

/// <summary>The two switches of the launcher for the way to the server, /POPT (the server leaves out what the client knows already) and /EXREORDER (it sends the sector in another order), are on, as in the launcher. Each has an argument that
/// switches it off, for a login that fails because of one of them; it is in no options and nothing keeps it.</summary>
internal static class EnbHostProxySwitches
{
    private static readonly (string Argument, string Name, Net7FeatureFlags Flag)[] s_all = [("--no-popt", "/POPT", Net7FeatureFlags.UdpPacketOptimisation), ("--no-exreorder", "/EXREORDER", Net7FeatureFlags.SectorCaching)];

    /// <summary>Takes them from the arguments; the rest go on to the login.</summary>
    /// <returns>What is off.</returns>
    public static Net7FeatureFlags Take(ref string[] args, Action<string> log)
    {
        var off = Net7FeatureFlags.None;
        foreach (var (argument, name, flag) in s_all)
        {
            if (!args.Any(a => a.Equals(argument, StringComparison.OrdinalIgnoreCase))) continue;
            args = [.. args.Where(a => !a.Equals(argument, StringComparison.OrdinalIgnoreCase))];
            off |= flag;
            log("The way to the server: " + name + " is off (" + argument + ").");
        }

        return off;
    }

    /// <summary>For the other clients of a group, which this one starts.</summary>
    public static IEnumerable<string> Arguments(Net7FeatureFlags off) => s_all.Where(x => (off & x.Flag) != 0).Select(static x => x.Argument);

    public static Net7ServerOptions Without(Net7ServerOptions server, Net7FeatureFlags off) => off == Net7FeatureFlags.None ? server : server with { ProxyFeatures = server.ProxyFeatures & ~off };
}
