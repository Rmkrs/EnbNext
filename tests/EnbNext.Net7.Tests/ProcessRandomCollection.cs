namespace EnbNext.Net7.Tests;

/// <summary>Tests that reseed the process-wide retail random sources (mapper, camera) and compare the values drawn
/// from them. Any parallel test that draws from the same source moves the sequence, so xUnit runs this collection on
/// its own after the parallel collections.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ProcessRandomCollection
{
    public const string Name = "Process-wide retail random sequence";
}
