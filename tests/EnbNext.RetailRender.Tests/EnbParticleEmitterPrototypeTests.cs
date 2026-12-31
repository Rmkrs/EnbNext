using System.Buffers.Binary;
using System.Numerics;
using EnbNext.Assets;
using Xunit.Abstractions;

namespace EnbNext.RetailRender.Tests;

/// <summary>The emitter prototype route: the loader 00B10918 (00917450), the prototype 00B10A60 and
/// Create_From_Definition 0097D910.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbParticleEmitterPrototypeTests(ITestOutputHelper output)
{
    private static EnbParticleEmitterDefinition Sample()
    {
        var d = new EnbParticleEmitterDefinition();
        d.SetName("spark");
        d.SetLifetime(2f);
        d.SetEmissionRate(4f);
        d.SetMaxEmissions(7.75f);
        d.SetVelocity(new Vector3(1f, 2f, 3f));
        d.SetAcceleration(new Vector3(0f, 0f, -2f));
        d.SetBurstSize(3);
        d.SetOutwardVelocity(0.5f);
        d.SetVelocityInherit(0.25f);
        d.SetValue1E0(BitConverter.SingleToUInt32Bits(0.5f));
        d.SetFlag1E4(1);
        d.SetCreationVolume(new EnbSolidSphereRandomizer(2f));
        d.SetVelocityRandomizer(new EnbSolidSphereRandomizer(1f));
        d.Color.Start = new Vector3(1f, 0.5f, 0.25f);
        d.Opacity.Start = 0.75f;
        d.Size.Start = 1.5f;
        return d;
    }

    [Fact]
    public void CreateFromDefinitionBuildsTheEmitterFromTheDefinitionValues()
    {
        bool saved = EnbMeshModelClass.AssetManagerCollapse;
        try
        {
            EnbMeshModelClass.AssetManagerCollapse = false;
            var d = Sample();
            var e = EnbParticleEmitterClass.CreateFromDefinition(d);
            var milli = BitConverter.UInt32BitsToSingle(0x3A83126F);
            Assert.Equal("spark", e.GetName());
            Assert.Equal(250, e.EmitRate);
            Assert.Equal(3, e.BurstSize);
            Assert.Equal(7, e.MaxParticles);
            Assert.Equal(500, e.InitialRemain);
            Assert.Equal(new Vector3(1f * milli, 2f * milli, 3f * milli), e.BaseVel);
            Assert.Equal(0.5f * milli, e.OutwardVel);
            Assert.Equal(0.25f, e.VelInheritFactor);
            Assert.True(e.BufferFollowsTransform);
            Assert.NotSame(d.CreationVolume, e.PosRand);
            Assert.Equal(1f * milli, ((EnbSolidSphereRandomizer)e.VelRand!).Radius);
            Assert.Equal(1f, ((EnbSolidSphereRandomizer)d.VelocityRandomizer!).Radius);
            var b = e.Buffer!;
            Assert.Equal(2000u, b.MaxAge);
            Assert.Equal(new Vector3(1f, 0.5f, 0.25f), b.ColorKeyFrameValues[0]);
            Assert.Equal(EnbW3DUtil.ConvertShader(d.Data.AsSpan(0x1B0, 0x10), 0x8441B), b.GetShader());
            // Back through 0097EDE0.
            var back = e.ToDefinition();
            Assert.Equal(d.Name, back.Name);
            Assert.Equal(d.Lifetime, back.Lifetime);
            Assert.Equal(d.EmissionRate, back.EmissionRate);
            Assert.Equal(7f, back.MaxEmissions);
            Assert.Equal(d.BurstSize, back.BurstSize);
            Assert.Equal(d.Color.Start, back.Color.Start);
            Assert.Equal(d.Opacity.Start, back.Opacity.Start);
            Assert.Equal(d.Size.Start, back.Size.Start);
        }
        finally { EnbMeshModelClass.AssetManagerCollapse = saved; }
    }

    [Fact]
    public void TheLoaderWrapsALoadedDefinitionAndRefusesAFailedOne()
    {
        Assert.Equal(0x500u, EnbParticleEmitterPrototypeLoader.Instance.ChunkType());
        var loader = new EnbChunkLoadClass(new ByteFile(EnbParticleEmitterDefinitionLoadTests.Emitter()));
        Assert.True(loader.OpenChunk());
        var prototype = Assert.IsType<EnbParticleEmitterPrototype>(EnbParticleEmitterPrototypeLoader.Instance.Load(loader));
        Assert.Equal("fx_trail", prototype.GetName());
        Assert.Equal(0xF, prototype.GetClassId());
        byte[] empty = new byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(empty, 0x500);
        var bad = new EnbChunkLoadClass(new ByteFile(empty));
        Assert.True(bad.OpenChunk());
        Assert.Null(EnbParticleEmitterPrototypeLoader.Instance.Load(bad));
    }

    /// <summary>Every installed 0x500 chunk the loader takes creates an emitter whose 0097EDE0 definition gives the
    /// loaded name, modes, burst, start values and line properties back. None of them meets a bound the port has and retail has not; the
    /// greatest numbers are printed.</summary>
    [InstalledRetailFact]
    public void EveryInstalledEmitterPrototypeCreates()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
        var saved = EnbW3DAssetManager.Instance;
        var savedReports = EnbRetailReport.DiagnosticManager;
        var told = new List<string>();
        string at = "";
        EnbRetailReport.DiagnosticManager = (_, _, _, _, _, argument) => told.Add(at + ": " + (argument.Text is { } text ? System.Text.Encoding.ASCII.GetString(text) : ""));
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager
        {
            FileFactory = new EnbRetailFileFactory(resolver),
            Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() },
        };
        try
        {
            int created = 0, refused = 0, burst = 0, start = 0, particles = 0;
            float rate = 0f;
            var refusedNames = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var location in catalog.AllResources)
            {
                if (!location.Name.EndsWith(".w3d", StringComparison.OrdinalIgnoreCase) || !seen.Add(location.Name)) continue;
                if (!catalog.TryReadResource(location, out byte[] bytes)) continue;
                at = location.Name;
                for (int o = 0; o + 8 <= bytes.Length;)
                {
                    uint type = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o));
                    int size = (int)(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(o + 4)) & 0x7FFFFFFF);
                    if (size > bytes.Length - o - 8) break;
                    if (type == 0x500)
                    {
                        var loader = new EnbChunkLoadClass(new ByteFile(bytes[o..(o + 8 + size)]));
                        Assert.True(loader.OpenChunk());
                        if (EnbParticleEmitterPrototypeLoader.Instance.Load(loader) is not EnbParticleEmitterPrototype prototype)
                        {
                            refused++;
                            refusedNames.Add(location.Name);
                            o += 8 + size;
                            continue;
                        }
                        var d = prototype.Definition!;
                        var e = Assert.IsType<EnbParticleEmitterClass>(prototype.Create());
                        var back = e.ToDefinition();
                        string where = location.Name + " " + d.Name;
                        Assert.True(d.Name == back.Name, where);
                        Assert.True(d.RenderMode == back.RenderMode && d.FrameMode == back.FrameMode, where);
                        Assert.True((d.BurstSize == 0 ? 1u : d.BurstSize) == back.BurstSize, where);
                        Assert.True(d.Flag1E4 == back.Flag1E4, where);
                        Assert.True(d.Color.Start == back.Color.Start && d.Opacity.Start == back.Opacity.Start, where);
                        if (d.RenderMode == 2)
                            Assert.True(d.LineTextureTileFactor == back.LineTextureTileFactor, where);
                        created++;
                        burst = Math.Max(burst, e.BurstSize);
                        start = Math.Max(start, e.InitialRemain);
                        particles = Math.Max(particles, e.Buffer!.MaxNum);
                        rate = Math.Max(rate, d.EmissionRate);
                    }
                    o += 8 + size;
                }
            }
            output.WriteLine($"created {created}, refused {refused}; the greatest: rate {rate} a second, burst {burst}, start {start} ms, {particles} particles");
            Assert.DoesNotContain(told, t => t.Contains(": an emitter", StringComparison.Ordinal) || t.Contains("an emission rate", StringComparison.Ordinal));
            // nebspew_p01.w3d: its rotation chunk 0x50A says one key and ends before it (0x18 bytes, 0x20 needed). 00915D80 answers a short key with 2 and the definition is dropped,
            // so retail does not have this emitter either.
            Assert.Equal(["nebspew_p01.w3d"], refusedNames);
            Assert.Equal((1000f, 375, 100000), (rate, burst, start));
            Assert.True(created > 1000);
        }
        finally
        {
            EnbW3DAssetManager.Instance = saved;
            EnbRetailReport.DiagnosticManager = savedReports;
        }
    }
}
