using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace EnbNext.RetailRender.Tests;

/// <summary>Inside the wall a retail container is retail's own, never one of the class library, and nothing is walked through an interface of it, which
/// puts the enumerator on the GC heap. Whatever the code uses, as a field, a local, a base or a call, the assembly has to name; so the check reads the
/// names in the assembly and not the source.</summary>
public sealed class EnbWallNoBclCollectionTests
{
    // What is no container: how two values are compared; and one section of an INI document, which the document outside the wall
    // (EnbRetailIniDocument) hands out to be asked for a key. Walking it would name IEnumerable or IEnumerator, and they are refused.
    private static readonly string[] Allowed =
    [
        "System.Collections.Generic.EqualityComparer`1", "System.Collections.Generic.IEqualityComparer`1",
        "System.Collections.Generic.IReadOnlyDictionary`2",
    ];

    internal static List<string> CollectionsNamedIn(string assemblyFile)
    {
        using var file = new PEReader(File.OpenRead(assemblyFile));
        var metadata = file.GetMetadataReader();
        var found = new List<string>();
        foreach (var handle in metadata.TypeReferences)
        {
            var type = metadata.GetTypeReference(handle);
            // A nested type (an enumerator) names the type it is in.
            while (type.ResolutionScope.Kind == HandleKind.TypeReference) type = metadata.GetTypeReference((TypeReferenceHandle)type.ResolutionScope);
            string space = metadata.GetString(type.Namespace), name = space + "." + metadata.GetString(type.Name);
            bool container = space == "System.Collections" || space.StartsWith("System.Collections.", StringComparison.Ordinal) || space == "System.Linq"
                || name == "System.Runtime.CompilerServices.ConditionalWeakTable`2";
            if (container && !Allowed.Contains(name) && !found.Contains(name)) found.Add(name);
        }
        return found;
    }

    [Fact]
    public void TheWallHoldsNoCollectionOfTheClassLibrary() => Assert.Empty(CollectionsNamedIn(typeof(EnbMeshClass).Assembly.Location));

    /// <summary>The check sees them where they are: this project uses them.</summary>
    [Fact]
    public void TheCheckFindsThem()
    {
        var found = CollectionsNamedIn(typeof(EnbWallNoBclCollectionTests).Assembly.Location);
        Assert.Contains("System.Collections.Generic.List`1", found);
        Assert.Contains("System.Collections.Generic.Dictionary`2", found);
        Assert.Contains("System.Collections.Generic.IEnumerable`1", found);
        Assert.Contains("System.Linq.Enumerable", found);
    }
}
