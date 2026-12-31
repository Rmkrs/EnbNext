using System.Runtime.CompilerServices;

[assembly: Xunit.TestFramework("EnbNext.Net7.Tests.EnbTestRun", "EnbNext.RetailRender.Tests")]

namespace EnbNext.RetailRender.Tests;

/// <summary>Before the first test: the folder of the game is a copy (<see cref="Net7.Tests.EnbTestInstallation"/>).</summary>
internal static class EnbTestInstallationStart
{
#pragma warning disable CA2255 // it has to run before any test, and before the attributes ask whether the game is there
    [ModuleInitializer]
    internal static void Start() => Net7.Tests.EnbTestInstallation.Use();
#pragma warning restore CA2255
}
