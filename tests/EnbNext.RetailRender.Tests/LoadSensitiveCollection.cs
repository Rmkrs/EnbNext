namespace EnbNext.RetailRender.Tests;

/// <summary>Tests with exact allocation counts, as in EnbNext.Net7.Tests: right, but not steady while the rest of the project
/// runs beside them, so xUnit runs this collection alone, after the parallel ones.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class LoadSensitiveCollection
{
    public const string Name = "Load-sensitive timing and allocation";
}
