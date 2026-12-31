using System.Reflection;
using System.Runtime.CompilerServices;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>A vector whose elements hold no reference to a managed object has its block on the retail heap (EnbHeapDynamicVector, EnbHeapSimpleDynVec,
/// EnbHeapVector). The same check as EnbHeapVectorBlockTests has for the renderer, for the engine.</summary>
public sealed class EnbManagedVectorFieldTests
{
    [Fact]
    public void NoManagedVectorOfTheEngineHoldsPlainData()
    {
        var managed = new HashSet<Type> { typeof(EnbDynamicVectorClass<>), typeof(EnbSimpleDynVecClass<>), typeof(EnbStdVector<>) };
        var plain = typeof(EnbManagedVectorFieldTests).GetMethod(nameof(IsPlain), BindingFlags.Static | BindingFlags.NonPublic)!;
        var found = new List<string>();
        int seen = 0;
        foreach (var type in typeof(EnbMainView).Assembly.GetTypes())
        {
            if (type.ContainsGenericParameters) continue;
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                var t = field.FieldType.IsArray ? field.FieldType.GetElementType()! : field.FieldType;
                if (!t.IsGenericType || !managed.Contains(t.GetGenericTypeDefinition())) continue;
                seen++;
                if ((bool)plain.MakeGenericMethod(t.GetGenericArguments()[0]).Invoke(null, null)!) found.Add(type.Name + "." + field.Name);
            }
        }
        Assert.Empty(found);
        Assert.InRange(seen, 10, int.MaxValue);
    }

    private static bool IsPlain<T>() => !RuntimeHelpers.IsReferenceOrContainsReferences<T>();
}
