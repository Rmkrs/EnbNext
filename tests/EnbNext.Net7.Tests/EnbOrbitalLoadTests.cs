using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOrbitalLoadTests
{
    private sealed class Client(bool installed = false) : IEnbOrbitalClient
    {
        public bool FindColour(string name, ref EnbSplineCurve? red, ref EnbSplineCurve? green, ref EnbSplineCurve? blue) => installed && EnbInstalledSplines.FindColour(name, ref red, ref green, ref blue);
        public EnbRenderStateListStore? Definitions => null;
        public bool OverbrightOnCreate => false;
    }

    private sealed class View(IEnbSceneClass? scene, int sector) : IEnbOrbitalViewInterface
    {
        public IEnbSceneClass? GetScene() => scene;
        public int GetSectorNumber() => sector;
    }

    /// <summary>NULLOBJECT for each id: 006F51D0's null object, whose Class_ID is not 0 and which has no sub-objects, so
    /// 00496AE0 / 00940FE0 walk nothing.</summary>
    private static EnbRetailIniDocument Basset(params int[] ids)
        => EnbRetailIniDocument.Parse(string.Concat(ids.Select(id => $"[BASE-{id}]\nNULLOBJECT=1\n")));

    [Fact]
    public void ConstructorResetsAndFillsTheHaltonSamples()
    {
        var scene = new EnbSimpleSceneClass();
        var manager = new EnbOrbitalManager(new Client(), new View(scene, 1060), Basset());
        Assert.Equal(1f, manager.DominantDirectionZ);
        Assert.Equal(1f, manager.MinDistance);
        Assert.Equal(1f, manager.MaxDistance);
        for (int i = 0; i < 5; i++)
        {
            Assert.Equal(0.5f, manager.Picker[i * 3]);
            Assert.Equal(0.5f, manager.Picker[i * 3 + 1]);
            Assert.Equal(0f, manager.Picker[i * 3 + 2]);
        }
        // 009D3D40 from index 0: (0, 0), (0.5, 1/3), (0.25, 2/3), (0.75, 1/9).
        Assert.Equal(0f, manager.Samples[0]);
        Assert.Equal(0f, manager.Samples[1]);
        Assert.Equal(0.5f, manager.Samples[2]);
        Assert.Equal(1f / 3f, manager.Samples[3]);
        Assert.Equal(0.25f, manager.Samples[4]);
        Assert.Equal(0.75f, manager.Samples[6]);
    }

    [Fact]
    public void OrbitalLoadReadsItsKeysAndComputesTheLightRadius()
    {
        var ini = EnbRetailIniDocument.Parse("[ORBITAL000]\nOBJECT=7\nSTARTANGLE=0.5;\nRX=0.25\nRZ=0.125\nDISTANCE=2000\nORBITSPERHOUR=3\nPHASEPERHOUR=4\nFORCE_VISIBLE=TRUE\n");
        var orbital = EnbOrbitalObject.Load(ini, "ORBITAL000", Basset(7), new Client())!;
        Assert.IsType<EnbNullRenderObjClass>(orbital.RenderObject);
        Assert.Equal(0.5f, orbital.StartAngle);
        Assert.Equal(0.25f, orbital.Rx);
        Assert.Equal(0.125f, orbital.Rz);
        Assert.Equal(2000f, orbital.Distance);
        Assert.Equal(3f, orbital.OrbitsPerHour);
        Assert.Equal(4f, orbital.PhasePerHour);
        Assert.False(orbital.EmitsLight);
        Assert.Equal(0.05f, orbital.LightRadius);
        Assert.True(orbital.RenderObject!.IsForceVisible());
        Assert.Null(EnbOrbitalObject.Load(ini, "ORBITAL001", Basset(7), new Client()));

        var emitting = EnbRetailIniDocument.Parse("[ORBITAL000]\nOBJECT=7\nDISTANCE=1000\nEMITS_LIGHT=TRUE\n");
        var sun = EnbOrbitalObject.Load(emitting, "ORBITAL000", Basset(7), new Client())!;
        Assert.True(sun.EmitsLight);
        Assert.Null(sun.LightIntensityR);
        float radius = sun.RenderObject!.GetBoundingSphere().Radius;
        Assert.Equal((float)Math.Atan2(radius / 1000f, 1.0), sun.LightRadius);
    }

    [Fact]
    public void InstanceLocalMarksMaterialsClonesArraysAndClearsModelBits()
    {
        var model = new EnbMeshModelClass();
        model.Positions = [new(1, 2, 3)];
        model.Normals = [new(0, 0, 1)];
        model.Bits = (EnbMeshModelBits)0xA00;
        var material = new EnbVertexMaterialClass();
        model.MaterialInfo.VertexMaterials.Add(material);
        var mesh = new EnbMeshClass { Model = model };
        // The old array stays for the look below.
        var positions = model.Positions;
        positions.AddRef();
        uint next = EnbRenderObjectInstanceLocal.NextMaterialInstanceId;
        material.Dirty = false;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(mesh, true);
        Assert.True(material.Dirty);
        Assert.Equal(next, material.Reserved64);
        Assert.Equal(next + 1, EnbRenderObjectInstanceLocal.NextMaterialInstanceId);
        Assert.True(positions != model.Positions);
        Assert.Equal(1, positions.RefCount);
        positions.ReleaseRef();
        Assert.Equal([new(1, 2, 3)], model.Positions.ToArray());
        Assert.Equal(1, model.RefCount);
        EnbRenderObjectInstanceLocal.SetModelBits(mesh, 0x200, false);
        EnbRenderObjectInstanceLocal.SetModelBits(mesh, 0x800, false);
        Assert.Equal(0u, (uint)model.Bits & 0xA00u);
        model.AddRef();
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(mesh, true);
        Assert.NotSame(model, mesh.Model);
        Assert.Equal(1, model.RefCount);
        Assert.Equal(1, mesh.Model!.RefCount);
    }

    [Fact]
    [Xunit.Trait("Category", "Heavy")]
    public void InstalledSectorLoadsItsOrbitalsCurvesAndLights()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        Assert.True(paths.TryResolveRetailLooseResource("orbital1060.ini", out string orbitalPath));
        var ini = EnbRetailIniDocument.Load(orbitalPath);
        var scene = new EnbSimpleSceneClass();
        var manager = new EnbOrbitalManager(new Client(installed: true), new View(scene, 1060), Basset(28, 174));
        manager.LoadIni(new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, null)), ini);
        Assert.Equal(2, manager.Orbitals.Count);
        Assert.Equal(660000f, manager.Orbitals[0].Distance);
        Assert.Equal(650000f, manager.Orbitals[1].Distance);
        Assert.True(manager.Orbitals[0].EmitsLight);
        Assert.NotNull(manager.Orbitals[0].LightIntensityB);
        Assert.NotNull(manager.Orbitals[0].SkyIntensityB);
        Assert.False(manager.Orbitals[1].EmitsLight);
        Assert.NotNull(manager.LightColorB);
        Assert.NotNull(manager.SkyColorB);
        Assert.NotNull(manager.SkyEmissiveCurveB);
        float r0 = manager.Orbitals[0].RenderObject!.GetBoundingSphere().Radius;
        float r1 = manager.Orbitals[1].RenderObject!.GetBoundingSphere().Radius;
        Assert.Equal(MathF.Max(MathF.Min(MathF.Min(660000f - r0, 650000f - r1), float.MaxValue), 1f), manager.MinDistance);
        Assert.Equal(MathF.Max(r0 + 660000f, r1 + 650000f), manager.MaxDistance);
        manager.SkyEmissiveCurveR!.Evaluate(0f, out float emissive);
        Assert.Equal(emissive, manager.SkyEmissiveR);
        Assert.True(paths.TryResolveRetailLooseResource("light_sector1060.ini", out string lightPath));
        var lights = EnbRetailIniDocument.Load(lightPath);
        Assert.Equal(EnbRetailIni.GetFloat(lights, "LIGHTS", "KEYR", 0f), manager.LightColors[0]);
        Assert.Equal(EnbRetailIni.GetFloat(lights, "LIGHTS", "AMBIENTI", 0f), manager.LightColors[19]);
        Assert.Equal(EnbRetailIni.GetFloat(lights, "LIGHTS", "RCAMERAZ", 0f), manager.LightDirections[11]);
        Assert.Equal(EnbRetailIni.GetFloat(lights, "PICKER", "PAX", 0.5f), manager.Picker[12]);

        manager.Release();
        Assert.Empty(manager.Orbitals);
        Assert.Null(manager.View);
    }

    /// <summary>The installed sun of sector 1060 (BASE-28, sun01.w3d): two meshes made from its mesh prototype share the
    /// prototype's model; 00496AE0 on one (00940300 -> 00958440) gives it a model of its own with the geometry shared,
    /// its own material info, and the description's vertex materials those of the new info. The same file's 0x700 chunk
    /// gives the HLOD prototype SUN01, which creates an HLodClass holding that mesh.</summary>
    [Fact]
    [Xunit.Trait("Category", "Heavy")]
    public void InstalledSunMeshIsMadeInstanceLocal()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
        var saved = EnbW3DAssetManager.Instance;
        var dx8 = new EnbDX8Wrapper(new EnbRetailStaticMeshesTests.CapsOnlyDevice());
        dx8.Caps = new EnbDX8Caps(new EnbRetailStaticMeshesTests.NoD3D8(), dx8, 0, default);
        var assets = new EnbW3DAssetManager { FileFactory = new EnbRetailFileFactory(resolver), AutoLoad = true, Dx8 = dx8 };
        EnbW3DAssetManager.Instance = assets;
        try
        {
            Assert.True(assets.Load3DAssets("sun01.w3d"));
            // sun01.w3d holds a mesh, the HLOD SUN01 and a 0x900 dazzle chunk: 0091C2C0's dazzle loader makes the third prototype.
            Assert.Equal(3, assets.Prototypes.Count);
            Assert.Single(assets.Prototypes.Items().OfType<EnbDazzlePrototype>());
            string name = Assert.Single(assets.Prototypes.Items().OfType<EnbMeshPrototype>()).GetName()!;
            var sun = Assert.IsType<EnbHLodClass>(assets.CreateRenderObj("SUN01"));
            Assert.Contains(Enumerable.Range(0, sun.GetNumSubObjects()), i => sun.GetSubObject(i)!.GetName() == name);
            var a = Assert.IsType<EnbMeshClass>(assets.CreateRenderObj(name));
            var b = Assert.IsType<EnbMeshClass>(assets.CreateRenderObj(name));
            var shared = a.Model!;
            Assert.Same(shared, b.Model);
            int before = shared.RefCount;
            Assert.True(before > 1);
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(a, true);
            var own = a.Model!;
            Assert.NotSame(shared, own);
            Assert.Equal(before - 1, shared.RefCount);
            Assert.Equal(1, own.RefCount);
            Assert.Equal(1, CountUniqueMeshes(a));
            Assert.True(shared.PolygonIndices == own.PolygonIndices);
            Assert.Equal(shared.Positions.ToArray(), own.Positions.ToArray());
            Assert.True(shared.Positions != own.Positions);
            Assert.Equal(shared.CurrentMaterial.PassCount, own.CurrentMaterial.PassCount);
            Assert.Equal(shared.MaterialInfo.VertexMaterials.Count, own.MaterialInfo.VertexMaterials.Count);
            Assert.Equal(shared.MaterialInfo.Textures.Items(), own.MaterialInfo.Textures.Items());
            for (int p = 0; p < own.CurrentMaterial.PassCount; p++)
            {
                Assert.Equal(shared.CurrentMaterial.Shaders[p], own.CurrentMaterial.Shaders[p]);
                if (own.CurrentMaterial.VertexMaterials[p] is { } vm)
                {
                    Assert.Contains(vm, own.MaterialInfo.VertexMaterials.Items());
                    Assert.DoesNotContain(vm, shared.MaterialInfo.VertexMaterials.Items());
                }
                Assert.Same(shared.CurrentMaterial.Textures[p * 2], own.CurrentMaterial.Textures[p * 2]);
            }
        }
        finally
        {
            EnbW3DAssetManager.Instance = saved;
        }
    }

    /// <summary>Every mesh below obj holds a model of its own (count 1 after 00940300).</summary>
    private static int CountUniqueMeshes(EnbRenderObjClass obj)
    {
        if (obj.GetClassId() == 0)
        {
            Assert.Equal(1, ((EnbMeshClass)obj).Model!.RefCount);
            return 1;
        }
        int n = 0;
        for (int i = 0; i < obj.GetNumSubObjects(); i++)
        {
            var sub = obj.GetSubObject(i);
            if (sub is null) continue;
            n += CountUniqueMeshes(sub);
            sub.ReleaseRef();
        }
        return n;
    }
}
