using System.Collections.Immutable;
using System.Numerics;

namespace EnbNext.Engine;

/// <summary>A thing of a sector as a saved route keeps it. The server has given a nav the same number and the same place each time; the place finds it when the number is another one day.</summary>
public sealed record EnbRoutePoint(uint Id, string Name, Vector3 Position);

/// <summary>Not in the original client: a warp route the player has saved.</summary>
/// <param name="From">The gate, station or planet at its first point; null: there is none in the sector.</param>
/// <param name="To">The same at its last point.</param>
public sealed record EnbSavedRoute(Guid Id, uint Sector, string Name, EnbRoutePoint? From, EnbRoutePoint? To, List<EnbRoutePoint> Points)
{
    /// <summary>It leads from one place to another. Any other, a round of the mines for one, is flown by the player alone.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool LeadsSomewhere => From is { } from && To is { } to && !EnbNextSavedRoutes.IsSame(from, to);
}

/// <summary>Not in the original client: the saved routes of all sectors, which all characters share; the last one saved is the last one here. Who keeps them in a file hears of each change.</summary>
public sealed class EnbRouteBook
{
    public const int LongestName = 60;

    public ImmutableList<EnbSavedRoute> Routes { get; private set; } = [];

    /// <summary>One more with each change, also when another client's were read.</summary>
    public int Version { get; private set; }

    public Action? Changed { get; set; }

    /// <summary>Reads what another client of the player's has saved since.</summary>
    public Action? Look { get; set; }

    /// <summary>What stands in the file. One that says nothing is left out.</summary>
    public void Load(IEnumerable<EnbSavedRoute?>? routes)
    {
        Routes = (routes ?? []).OfType<EnbSavedRoute>().Where(static r => r.Id != default && r.Sector != 0 && r.Points is { Count: > 0 } points && !points.Contains(null!)).Select(static r => r with { Name = Clean(r.Name), Points = [.. r.Points.Select(static p => p with { Name = p.Name ?? "" })] }).ToImmutableList();
        Version++;
    }

    public void Add(EnbSavedRoute route) => Set(Routes.Add(route with { Name = Clean(route.Name) }));

    public void Rename(Guid id, string name)
    {
        int at = Routes.FindIndex(r => r.Id == id);
        if (at >= 0 && Clean(name) is var clean && clean != Routes[at].Name) Set(Routes.SetItem(at, Routes[at] with { Name = clean }));
    }

    public void Remove(Guid id)
    {
        if (Routes.FindIndex(r => r.Id == id) is >= 0 and var at) Set(Routes.RemoveAt(at));
    }

    private void Set(ImmutableList<EnbSavedRoute> routes)
    {
        Routes = routes;
        Version++;
        Changed?.Invoke();
    }

    private static string Clean(string? name) => string.IsNullOrWhiteSpace(name) ? "Route" : name.Trim() is var clean && clean.Length > LongestName ? clean[..LongestName].TrimEnd() : clean;
}
