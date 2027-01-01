using System.Runtime.CompilerServices;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The registry of a test process: nothing is in it and nothing can be made in it, as on a PC where the game's own programs never ran. What a player has chosen with them (the polygons, the detail of the land, the sound) reaches no test.</summary>
internal sealed class EnbTestRegistry : IEnbRegistryHive
{
    public IEnbRegistryKey? Create(string path) => null;
    public IEnbRegistryKey? Open(string path, uint access) => null;

#pragma warning disable CA2255 // it has to run before any test
    [ModuleInitializer]
    internal static void Start() => EnbRegistryClass.LocalMachine = new EnbTestRegistry();
#pragma warning restore CA2255
}
