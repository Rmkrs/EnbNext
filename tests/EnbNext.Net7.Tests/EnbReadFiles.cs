using System.Text.RegularExpressions;
using EnbNext.Assets;
using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>The files the client reads once and keeps for the process (basset.ini, cbasset.ini three times, avatardef.ini, the metals). A test that puts its own there holds one of these, as a field of its class or for a while, and puts them
/// through it; disposing it gives back exactly what was there when it was made, also that nothing was there: the client reads basset.ini only when there is none. Left there, a list of two assets makes every ship of a client that starts
/// later in the same process the model for what is missing. One inside another goes before it.</summary>
internal sealed class EnbReadFiles : IDisposable
{
    private static EnbReadFiles? s_inner;
    private readonly EnbReadFiles? _outer = s_inner;
    private readonly (EnbRetailIniDocument?, EnbRetailIniDocument?, EnbRetailIniDocument?, EnbRetailIniDocument?, EnbRetailIniDocument?, EnbRetailIniDocument?) _before = All;
    private bool _gone;

    public EnbReadFiles() => s_inner = this;

    private static (EnbRetailIniDocument?, EnbRetailIniDocument?, EnbRetailIniDocument?, EnbRetailIniDocument?, EnbRetailIniDocument?, EnbRetailIniDocument?) All
    {
        get => (EnbBaseAssetRenderObjectFactory.Basset, EnbClientGameObject.CBassetIni, EnbClientGameObject.MountIni, EnbLegoDefinition.Ini, EnbClientAvatarData.AvatarDefIni, EnbShipUtils.MetalIni);
        set => (EnbBaseAssetRenderObjectFactory.Basset, EnbClientGameObject.CBassetIni, EnbClientGameObject.MountIni, EnbLegoDefinition.Ini, EnbClientAvatarData.AvatarDefIni, EnbShipUtils.MetalIni) = value;
    }

    /// <summary>Once; the second time nothing.</summary>
    public void Dispose()
    {
        if (_gone) return;
        if (s_inner != this) throw new InvalidOperationException("One that was made later is still there: it would put back what this one takes away.");
        _gone = true;
        s_inner = _outer;
        All = _before;
        EnbLegoDefinition.Registry.Clear(); // what was read out of the one that goes
    }

    private static T? Held<T>(T? file) where T : class => s_inner is null ? throw new InvalidOperationException("Nobody gives it back: hold an EnbReadFiles.") : file;

    /// <summary>basset.ini.</summary>
    public static EnbRetailIniDocument? Basset { set => EnbBaseAssetRenderObjectFactory.Basset = Held(value); }
    /// <summary>cbasset.ini, for the sizes.</summary>
    public static EnbRetailIniDocument? Radii { set => EnbClientGameObject.CBassetIni = Held(value); }
    /// <summary>cbasset.ini, for what can be mounted.</summary>
    public static EnbRetailIniDocument? Mounts { set => EnbClientGameObject.MountIni = Held(value); }
    /// <summary>cbasset.ini, for the parts of a ship.</summary>
    public static EnbRetailIniDocument? Legos { set => EnbLegoDefinition.Ini = Held(value); }
    /// <summary>avatardef.ini.</summary>
    public static EnbRetailIniDocument? Looks { set => EnbClientAvatarData.AvatarDefIni = Held(value); }
    public static EnbRetailIniDocument? Metals { set => EnbShipUtils.MetalIni = Held(value); }
}

[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbReadFilesTests
{
    private const string Names = @"(?:EnbBaseAssetRenderObjectFactory\.Basset|EnbClientGameObject\.(?:CBassetIni|MountIni)|EnbLegoDefinition\.Ini|EnbClientAvatarData\.AvatarDefIni|EnbShipUtils\.MetalIni)";

    // Alone, as one of several in brackets, when there is none, or by its address.
    private static bool Sets(string text) => Regex.IsMatch(text, Names + @"\s*(?:\?\?)?=(?![=>])") || Regex.IsMatch(text, @"(?m)^\s*\([^()=;]*" + Names + @"[^()=;]*\)\s*=(?![=>])") || Regex.IsMatch(text, @"\b(?:ref|out)\s+" + Names);

    [Fact]
    public void NobodyElsePutsAFileOfTheClientsThere()
    {
        static string Here([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.GetDirectoryName(here)!;
        string[] files = [.. Directory.EnumerateFiles(Path.GetDirectoryName(Here())!, "*.cs", SearchOption.AllDirectories).Where(static f => !Regex.IsMatch(f, @"[\\/](?:bin|obj)[\\/]"))];
        Assert.Contains(files, static f => Path.GetFileName(f) == "EnbTestJets.cs");
        Assert.Equal(["EnbReadFiles.cs"], files.Where(static f => Sets(File.ReadAllText(f))).Select(static f => Path.GetFileName(f)));
        Assert.True(Sets("EnbLegoDefinition.Ini = EnbRetailIniDocument.Parse(\"\");") && Sets("  (EnbTutorialManager.Current, EnbShipUtils.MetalIni) = (a, b);") && Sets("EnbBaseAssetRenderObjectFactory.Basset ??= b;") && Sets("Read(out EnbClientGameObject.MountIni);"));
        Assert.False(Sets("var a = EnbLegoDefinition.Ini;") || Sets("if (EnbLegoDefinition.Ini == a) { }") || Sets("var (a, b) = (EnbLegoDefinition.Ini, EnbShipUtils.MetalIni);") || Sets("EnbReadFiles.Basset = a;"));
    }

    /// <summary>Those on the base of the effects too, whatever they put there themselves.</summary>
    [Fact]
    public void AClassOnTheBaseOfTheEffectsGivesThemBack()
    {
        using var outer = new EnbReadFiles();
        var there = EnbRetailIniDocument.Parse("");
        Put(there);
        var classes = typeof(EnbEffectPacketTestBase).Assembly.GetTypes().Where(static t => !t.IsAbstract && t.IsSubclassOf(typeof(EnbEffectPacketTestBase)) && t.GetConstructor([]) is not null).ToArray();
        Assert.Contains(typeof(EnbClientLegoTests), classes);
        foreach (var one in classes)
        {
            ((IDisposable)Activator.CreateInstance(one)!).Dispose();
            Assert.All(There, left => Assert.True(left == there, one.Name));
        }
    }

    private static void Put(EnbRetailIniDocument? to) => EnbReadFiles.Basset = EnbReadFiles.Radii = EnbReadFiles.Mounts = EnbReadFiles.Legos = EnbReadFiles.Looks = EnbReadFiles.Metals = to;
    private static EnbRetailIniDocument?[] There => [EnbBaseAssetRenderObjectFactory.Basset, EnbClientGameObject.CBassetIni, EnbClientGameObject.MountIni, EnbLegoDefinition.Ini, EnbClientAvatarData.AvatarDefIni, EnbShipUtils.MetalIni];

    [Fact]
    public void WhatWasThereComesBack()
    {
        var was = There;
        var (first, second) = (EnbRetailIniDocument.Parse(""), EnbRetailIniDocument.Parse(""));
        using (new EnbReadFiles())
        {
            Put(null);
            using (new EnbReadFiles())
            {
                Put(first);
                using (EnbTestJets.Make())
                {
                    Assert.NotSame(first, EnbBaseAssetRenderObjectFactory.Basset);
                    Put(second);
                }
                Assert.All(There, one => Assert.Same(first, one));
            }
            Assert.All(There, Assert.Null);
        }
        Assert.Equal(was, There);
    }

    [Fact]
    public void TheLaterOneGoesFirst()
    {
        var was = There;
        var first = new EnbReadFiles();
        Put(null);
        var second = new EnbReadFiles();
        var its = EnbRetailIniDocument.Parse("");
        Put(its);
        Assert.Throws<InvalidOperationException>(first.Dispose);
        Assert.All(There, one => Assert.Same(its, one));
        second.Dispose();
        second.Dispose();
        Assert.All(There, Assert.Null);
        first.Dispose();
        Assert.Equal(was, There);
        first.Dispose();
        Assert.Equal(was, There);
    }

    /// <summary>Alone in the process, as the other classes of this collection hold theirs only while they run.</summary>
    [Fact]
    public void WithoutOneNothingIsPutThere()
    {
        var was = There;
        Assert.Throws<InvalidOperationException>(static () => EnbReadFiles.Basset = null);
        Assert.Throws<InvalidOperationException>(static () => EnbReadFiles.Radii = null);
        Assert.Throws<InvalidOperationException>(static () => EnbReadFiles.Mounts = null);
        Assert.Throws<InvalidOperationException>(static () => EnbReadFiles.Legos = null);
        Assert.Throws<InvalidOperationException>(static () => EnbReadFiles.Looks = null);
        Assert.Throws<InvalidOperationException>(static () => EnbReadFiles.Metals = null);
        Assert.Equal(was, There);
    }
}
