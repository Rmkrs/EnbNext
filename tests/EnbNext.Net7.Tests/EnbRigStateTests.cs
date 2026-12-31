using System.Reflection;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;
using Xunit.Abstractions;

namespace EnbNext.Net7.Tests;

/// <summary>The rigs of the tests make the client without <see cref="EnbClientStart"/>: what it sets has to stand behind a rig's start as well, or the difference is named here with its reason.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbRigStateTests(ITestOutputHelper output)
{
    // Every plain value (numbers, switches, texts), and of all else whether it is there.
    private static string? Plain(object? value, Type type) => value switch
    {
        null => "null",
        Pointer p => Pointer.Unbox(p) == null ? "null" : "there",
        string or bool or char or Enum or decimal => value.ToString(),
        float f => BitConverter.SingleToInt32Bits(f).ToString("X8") + " " + f,
        double d => BitConverter.DoubleToInt64Bits(d).ToString("X16") + " " + d,
        nint or nuint => (nint)Convert.ToInt64(value.ToString()) == 0 ? "null" : "there",
        IConvertible => value.ToString(),
        ValueType when !type.FullName!.StartsWith("EnbNext", StringComparison.Ordinal) => value.ToString(),
        ValueType => null,
        _ => "there",
    };

    private static void Read(SortedDictionary<string, string> into, string name, object? value, Type type, int depth)
    {
        if (Plain(value, type) is { } plain)
        {
            into[name] = plain;
            return;
        }

        if (depth == 0 || type.IsByRefLike) return;
        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)) Read(into, name + "." + field.Name, field.GetValue(value), field.FieldType, depth - 1);
    }

    private static SortedDictionary<string, string> State()
    {
        var all = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var type in new[] { typeof(EnbWW3D).Assembly, typeof(EnbClientStart).Assembly }.SelectMany(static a => a.GetTypes()))
        {
            if (type.ContainsGenericParameters || type.Name.Contains('<')) continue;
            foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                // What can never be another value, and the compiler's own.
                if (field.IsLiteral || field.IsInitOnly && !field.FieldType.IsPointer || field.Name.Contains('<') && !field.Name.EndsWith(">k__BackingField", StringComparison.Ordinal) || field.IsDefined(typeof(ThreadStaticAttribute))) continue;
                try { Read(all, type.Name + "." + field.Name, field.GetValue(null), field.FieldType, 3); }
                catch (TargetInvocationException) { }
                catch (TypeInitializationException) { }
            }
        }

        var assets = EnbW3DAssetManager.Instance!;
        foreach (var (name, made) in new (string, object)[] { ("assets", assets), ("dx8", assets.Dx8!), ("caps", assets.Dx8!.Caps!), ("meshes", EnbWW3D.MeshRenderer!) })
            for (var type = made.GetType(); type is not null && type != typeof(object); type = type.BaseType)
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)) Read(all, name + "." + field.Name, field.GetValue(made), field.FieldType, 3);
        return all;
    }

    /// <summary>What a rig has not, and why.</summary>
    private static readonly (string Name, string Why)[] Without =
    [
        ("EnbBuffDatabase.s_loaded", "read when somebody asks; the start asks"),
        ("EnbStarbaseLights.s_ini", "the lights of the stations: read when a room asks; the start reads them"),
        ("EnbGameFiles.s_factory", "the tests that play give their own files"),
        ("EnbInputHandlers.Host", "a rig has a mouse and keys of its own"),
        ("EnbWin32Mouse.Instance", "a rig has a mouse and keys of its own"),
        ("EnbKernel.<Instance>k__BackingField", "no turns: the test does what it wants to see"),
        ("EnbRenderObjClass.BoneIsMissing", "a rig tells which bones were asked for in vain; only the tests listen"),
        ("EnbWindowMessages.Head", "no window"),
        ("EnbWindowMessages.Tail", "no window"),
        ("EnbMiles.Device", "no sound"),
        ("EnbWWAudio.Engine", "no sound"),
        ("EnbSpeechChannels.<Current>k__BackingField", "no sound"),
    ];

    /// <summary>What the picture of the start left behind, counters, and the sounds' own numbers out of the installed file: they may differ.</summary>
    private static readonly string[] Passing =
    [
        "EnbAABTreeCullNodeClass.FreeCount", "EnbBridgeMeshPoolNode.FreeCount", "EnbFontTextTexture.TexturesMade", "EnbMeshClass.NextUniqueId", "EnbMultiListNodePool.<FreeCount>k__BackingField", "EnbPredictiveLodOptimizer.TotalCost", "EnbWW3D.FrameCount",
        "EnbSoundSceneObj.s_nextId", "EnbSoundSceneObj.s_table", "EnbSoundDefinition.DefaultMaxInstances", "EnbSoundDefinition.DefaultPriority", "EnbSoundDefinition.DefaultVolume", "EnbSoundDefinition.DefaultDialogVolume", "EnbSoundDefinition.DefaultDropOffRadius",
        "EnbSoundDefinition.DefaultMaxVolumeRadius", "assets.<GreatestMakeDepth>k__BackingField", "assets.TextureTable", "dx8.<C0067C>k__BackingField", "dx8.<C00680>k__BackingField", "dx8.<C00684>k__BackingField", "dx8.<C0068C>k__BackingField", "dx8.<C00690>k__BackingField",
        "dx8.<C00694>k__BackingField", "dx8.<C00698>k__BackingField", "dx8.<CallCount>k__BackingField", "dx8.<Dirty>k__BackingField", "dx8.<DrawnPolygons>k__BackingField", "dx8.<DrawnVertices>k__BackingField", "dx8.<LastStatisticsTexture>k__BackingField",
        "dx8.<SceneAmbient>k__BackingField", "dx8.<Shader>k__BackingField", "dx8.<TextureApplies>k__BackingField", "dx8.<TextureApplyChanges>k__BackingField", "dx8.<VertexShaderHandle>k__BackingField", "dx8.<View>k__BackingField", "dx8.PresentedFrames",
        "dx8.TextureSerial", "dx8._appliedShader", "dx8._appliedView", "dx8._appliedWorld",
    ];

    private static bool Is(string value, string name) => value == name || value.StartsWith(name + ".", StringComparison.Ordinal);

    [InstalledRetailFact(windowsOnly: true)]
    public void ARigStandsWhereTheStartOfTheClientStands()
    {
        SortedDictionary<string, string> rig = [], client = [];
        // As if a test before this one had read them.
        using var read = new EnbReadFiles();
        EnbReadFiles.Radii = EnbReadFiles.Mounts = EnbRetailIniDocument.Parse("");
        // These two a rig leaves as they are, for a test puts its own there before it, and the client's start begins without them: so nobody has read them here.
        EnbReadFiles.Basset = EnbReadFiles.Looks = null;
        for (int round = 0; round < 2; round++) // the first time tables are read that stay
        {
            EnbInstalledInterfaceRig.With(_ => rig = State());
            var host = new EnbClientStartTests.Host();
            EnbClientStartTests.Alone(host, () =>
            {
                var start = new EnbClientStart(host);
                try
                {
                    start.Start();
                    client = State();
                }
                finally { start.End(); }
            });
        }

        Assert.True(client.Count > 500, client.Count.ToString());
        var differ = client.Keys.Union(rig.Keys).Where(k => client.GetValueOrDefault(k) != rig.GetValueOrDefault(k)).ToArray();
        output.WriteLine($"{client.Count} values, {differ.Length} differ");
        string unnamed = string.Join('\n', differ.Where(static k => !Without.Any(n => Is(k, n.Name)) && !Passing.Any(n => Is(k, n))).Select(k => $"{k}: client {client.GetValueOrDefault(k)}, rig {rig.GetValueOrDefault(k)}"));
        Assert.True(unnamed.Length == 0, unnamed);
        // A reason that has nothing left to explain goes.
        string idle = string.Join(", ", Without.Where(n => !differ.Any(k => Is(k, n.Name))).Select(static n => n.Name));
        Assert.True(idle.Length == 0, idle);
    }

    /// <summary>A line that a test left active keeps the keys repeating; which tests ran before depends on how all of them are shared out.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AKeyRepeatThatWasLeftIsNotInARig()
    {
        int repeats = EnbInputHandlers.KeyRepeatCount;
        try
        {
            EnbInputHandlers.KeyRepeatCount = 3;
            EnbInstalledInterfaceRig.With(static _ => Assert.Equal(0, EnbInputHandlers.KeyRepeatCount));
            Assert.Equal(3, EnbInputHandlers.KeyRepeatCount);
        }
        finally { EnbInputHandlers.KeyRepeatCount = repeats; }
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void ARigGivesTheSettingsBack()
    {
        var (levels, fix) = (EnbMeshModelClass.ShaderSortLevels, EnbMeshModelClass.PriGradientFix);
        try
        {
            foreach (bool on in new[] { false, true })
            {
                (EnbMeshModelClass.ShaderSortLevels, EnbMeshModelClass.PriGradientFix) = (on, on);
                EnbInstalledInterfaceRig.With(static _ => Assert.Equal((true, false), (EnbMeshModelClass.ShaderSortLevels, EnbMeshModelClass.PriGradientFix)));
                Assert.Equal((on, on), (EnbMeshModelClass.ShaderSortLevels, EnbMeshModelClass.PriGradientFix));
            }
        }
        finally { (EnbMeshModelClass.ShaderSortLevels, EnbMeshModelClass.PriGradientFix) = (levels, fix); }
    }
}
