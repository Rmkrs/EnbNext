namespace EnbNext.Net7.Tests;

/// <summary>Tests that open the OpenAL device run alone: its current context is process-wide, so two audio owners
/// on test threads would switch it under each other.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class OpenAlDeviceCollection { public const string Name = "OpenAL device"; }
