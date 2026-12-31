using System.Reflection;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>EnbParticleBufferClass.LiveCount is a static: every test class that constructs a particle buffer or emitter
/// (a newobj of either constructor anywhere in its IL, its lambdas and local functions included) must be in the
/// RetailRenderStatics collection, which runs alone.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbParticleTestCollectionCheck
{
    private static readonly Type[] Watched = { typeof(EnbParticleBufferClass), typeof(EnbParticleEmitterClass) };

    [Fact]
    public void EveryTestClassThatMakesParticleBuffersIsInTheStaticsCollection()
    {
        var assembly = typeof(EnbParticleTestCollectionCheck).Assembly;
        var makers = new HashSet<Type>();
        foreach (var type in assembly.GetTypes())
        {
            var outer = type;
            while (outer.DeclaringType is { } d) outer = d;
            const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            var methods = type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all));
            foreach (var method in methods)
                if (MakesParticles(method)) makers.Add(outer);
        }
        Assert.Contains(typeof(EnbParticleBufferTests), makers);
        var outside = makers
            .Where(t => !t.GetCustomAttributesData().Any(a => a.AttributeType == typeof(CollectionAttribute)
                && a.ConstructorArguments.Count == 1 && (string?)a.ConstructorArguments[0].Value == "RetailRenderStatics"))
            .Select(t => t.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.Empty(outside);
    }

    private static bool MakesParticles(MethodBase method)
    {
        byte[]? il;
        try { il = method.GetMethodBody()?.GetILAsByteArray(); }
        catch (Exception) { return false; }
        if (il is null) return false;
        for (int i = 0; i + 4 < il.Length; i++)
        {
            if (il[i] != 0x73) continue; // newobj
            int token = BitConverter.ToInt32(il, i + 1);
            if ((token >> 24) is not (0x06 or 0x0A)) continue;
            MethodBase? target;
            try { target = method.Module.ResolveMethod(token, method.DeclaringType?.GetGenericArguments(), method.IsGenericMethod ? method.GetGenericArguments() : null); }
            catch (Exception) { continue; }
            if (target is ConstructorInfo && Watched.Contains(target.DeclaringType)) return true;
        }
        return false;
    }
}
