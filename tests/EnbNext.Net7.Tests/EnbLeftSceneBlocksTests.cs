using EnbNext.Assets;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>A mesh model and a 2D core have blocks on the retail heap, which no garbage collector frees. So whoever lets one go has to release it:
/// here meshes, effects and files are made and left, and every block and every counted reference is back.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbLeftSceneBlocksTests
{
    private sealed class Proto(string name, Func<EnbRenderObjClass> make) : EnbPrototypeClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0x19;
        public override EnbRenderObjClass Create() => make();
        public override void Destroy() { }
    }

    // What the influence object's 0x137 asset has to be: a model with a member that has a vertex material.
    private static EnbRenderObjClass Nebula() => Nebula(new EnbVertexMaterialClass());

    private static EnbRenderObjClass Nebula(EnbVertexMaterialClass material)
    {
        var model = new EnbMeshModelClass
        {
            Name = "NEBFX", VertexCount = 3, PolygonCount = 1, PolygonIndices = [0, 1, 2],
            Positions = [new(0f, 0f, 0f), new(1f, 0f, 0f), new(0f, 1f, 1f)],
            Normals = [new(1f, 0f, 0f), new(1f, 0f, 0f), new(1f, 0f, 0f)],
        };
        model.CurrentMaterial.UVSetIndex[0] = -1;
        model.MaterialInfo.VertexMaterials.Add(material);      // which takes the reference it was made with
        var mesh = new EnbMeshClass { Model = model };
        var holder = new EnbHLodClass("NEBFX", [mesh], 1);
        mesh.ReleaseRef();
        return holder;
    }

    private static EnbTextStyleLoadFiles Installed() => new EnbTextStyleLoadFiles()
        .Add("basset.ini", "[BASE-10]\nFILE=box.w3d\nNAME=BOX.BOX\n[BASE-11]\nNULLOBJECT=1\n[BASE-12]\nRSLID=5\n")
        .Add("orbital0001.ini", "[ORBITALS]\nNUM_ORBITALS=1\n[ORBITAL000]\nOBJECT=10\nDISTANCE=2000\n")
        .Add("orbital0002.ini", "[ORBITALS]\nNUM_ORBITALS=1\n[ORBITAL000]\nOBJECT=99\nDISTANCE=1000\nEMITS_LIGHT=TRUE\n")
        .AddBytes("box.w3d", EnbRetailStaticMeshesTests.BoxFile());

    private static void WithHost(Action<EnbRetailStaticMeshes> body)
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var saved = EnbW3DAssetManager.Instance;
            var ini = new EnbReadFiles();
            var report = EnbClientGameObject.ReportFailIfTriggered;
            EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
            EnbClientGameObject.ReportFailIfTriggered = null;
            var host = new EnbRetailStaticMeshes(Installed(), device);
            try
            {
                host.Dx8.Caps = EnbMainViewOptionsApplyTests.Dx8().Caps;
                host.Assets.AddPrototype(new Proto("missing", Nebula));
                body(host);
            }
            finally
            {
                host.Dx8.Caps = null;
                host.Dispose();
                EnbW3DAssetManager.Instance = saved;
                ini.Dispose();
                EnbClientGameObject.ReportFailIfTriggered = report;
            }
        });

    // The recording device with a font, as the text elements need them, and the game's asset manager over the same files.
    private static void WithText(Action<EnbDX8Wrapper> body)
    {
        var (assets, styles, renderer) = (EnbW3DAssetManager.Instance, EnbTextStyleManager.Instance, EnbWW3D.MeshRenderer);
        var (ini, report) = (new EnbReadFiles(), EnbClientGameObject.ReportFailIfTriggered);
        EnbReadFiles.Radii = EnbRetailIniDocument.Parse("");
        EnbClientGameObject.ReportFailIfTriggered = null;
        EnbSharedTextSurface.Drop();
        try
        {
            var dx8 = EnbTextStyleLoadFiles.Display(800, 600);
            var device = (EnbNext.RetailRender.Tests.RecordingDX8Device)dx8.Device;
            device.DeviceCaps = device.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256, TextureCaps = 0x4000 };
            dx8.Caps!.DeviceCaps = dx8.Caps.DeviceCaps with { MaxTextureWidth = 256, MaxTextureHeight = 256, TextureCaps = 0x4000 };
            var manager = EnbTextStyleLoadFiles.Manager(EnbTextStyleLoadFiles.Minimal(), 800, 600);
            var game = new EnbGameAssetManager { Dx8 = dx8, FileFactory = Installed().AddBytes("strip.tga", Strip()) };
            EnbW3DAssetManager.Instance = game;
            game.AddPrototype(new Proto("missing", Nebula));
            EnbWW3D.MeshRenderer = new EnbMeshRenderer(dx8);
            EnbTextStyleManager.Instance = manager;
            manager.Fonts[0].Name.AssignCString("space6\0"u8);
            manager.Fonts[0].Scale = 0.5f;
            manager.Fonts[0].Font = new EnbInterfaceFont("strip.tga", 2, 1f);
            body(dx8);
        }
        finally
        {
            EnbSharedTextSurface.Drop();
            EnbWW3D.MeshRenderer = renderer;
            EnbTextStyleManager.Instance = styles;
            EnbW3DAssetManager.Instance = assets;
            ini.Dispose();
            EnbClientGameObject.ReportFailIfTriggered = report;
        }
    }

    // A font strip of 64 x 4: letters where the pixels are white.
    private static byte[] Strip()
    {
        var bytes = new byte[18 + 64 * 4 * 4];
        (bytes[2], bytes[12], bytes[14], bytes[16], bytes[17]) = (2, 64, 4, 32, 0x28);
        for (int y = 0; y < 4; y++)
            foreach (int x in (int[])[1, 2, 5, 8, 9, 10])
                bytes.AsSpan(18 + (y * 64 + x) * 4, 4).Fill(0xFF);
        return bytes;
    }

    private static (int Blocks, int Handles) Held() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live);

    private static void SameAfter100(Action cycle)
    {
        // The first round fills what is made once (the prototype of box.w3d, the shared documents).
        cycle();
        var before = Held();
        for (int i = 0; i < 100; i++) cycle();
        Assert.Equal(before, Held());
    }

    // A vertex material without a mapper has no block of its own, so its count is what shows a reference that stays.
    [Fact]
    public void TheNebulaColourLeavesNoReferenceToTheMaterial()
    {
        var material = new EnbVertexMaterialClass();
        var obj = Nebula(material);
        int refs = material.RefCount;
        EnbInfluenceRoom.ApplyNebulaMaterial(obj, System.Numerics.Vector3.One);
        Assert.Equal(refs, material.RefCount);
        obj.ReleaseRef();
    }

    // 006EAC50 (class 3, a line) and 006EC950 (class 12, a jet) want an asset of their own class; a mesh is let go.
    [Theory]
    [InlineData("LineEffect", 0x546)]
    [InlineData("ParticleJetEffect", 0x6AC)]
    public void AnEffectOnAnAssetOfAnotherClassLeavesNothing(string type, int line)
        => WithText(dx8 =>
        {
            var (basset, files, ini) = (new EnbReadFiles(), EnbEffectFactory.FileFactory, EnbEffectFactory.EffectDefinitionIni);
            var logs = new List<int>();
            using var heard = EnbTestReports.Hear(EnbTestReports.Effects, (l, _) => logs.Add(l));
            try
            {
                EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-10]\nFILE=box.w3d\nNAME=BOX.BOX\n");
                EnbEffectFactory.EffectDefinitionIni = default;
                EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles($"[EFFECT-9]\nEffectClass={type}\nBaseAssetID=10\nDuration=1\n");
                void Try() => Assert.Null(EnbEffectFactory.CreateEffectFromDefinition(9, 7, 0, 1000, null, 1f, [0f, 0f, 0f], 1f, -1, false));
                SameAfter100(Try);
                // A mesh has no block of its own; one that stays holds the model of the asset.
                var mesh = Assert.IsType<EnbMeshClass>(EnbW3DAssetManager.Instance!.CreateRenderObj("BOX.BOX"));
                int refs = mesh.Model!.RefCount;
                Try();
                Assert.Equal(refs, mesh.Model.RefCount);
                mesh.ReleaseRef();
                Assert.Equal(line, logs[0]);
            }
            finally
            {
                basset.Dispose();
                (EnbEffectFactory.FileFactory, EnbEffectFactory.EffectDefinitionIni) = (files, ini);
            }
        });

    [Theory]
    [InlineData(0x28)] // the triangles
    [InlineData(0x2C)] // the vertices
    public void AMeshWithADamagedCountIsRefused(int at)
    {
        var before = Held();
        foreach (uint count in (uint[])[0x40000001, 0x10000000, 0x80000000, 0xFFFFFFFF])
        {
            var file = EnbRetailStaticMeshesTests.BoxFile();
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(16 + at), count);
            WithHost(host =>
            {
                ((EnbTextStyleLoadFiles)host.Assets.FileFactory!).AddBytes("damaged.w3d", file);
                Assert.Null(host.Create("BOX.DAMAGED", "damaged.w3d", out _));
                // Not even under its own name: nothing of it was kept.
                Assert.False(host.Assets.RenderObjExists("BOX.BOX"));
            });
        }
        Assert.Equal(before, Held());
    }

    [Fact]
    public void AnArrayWhoseBytesDoNotFitIsNotMade()
    {
        var before = Held();
        Assert.Throws<OverflowException>(() => EnbShareBuffer<System.Numerics.Vector3>.MakeZeroed(0x40000001));
        Assert.Throws<OverflowException>(() => EnbShareBuffer<uint>.Make(-1));
        Assert.Throws<OverflowException>(() => EnbShareBuffer<System.Numerics.Vector2>.MakeHashed(0x20000001));
        Assert.Throws<OverflowException>(() => new EnbRefPointerArray<EnbTextureClass>(0x40000001));
        Assert.Equal(before, Held());
    }

    [Fact]
    public void TheEndOfTheClientFreesThePrototypes()
    {
        int blocks = EnbMaterialBlocks.LiveOfThread, handles = EnbManagedHandles.Live;
        for (int i = 0; i < 3; i++)
            WithHost(host =>
            {
                host.Create("BOX.BOX", "box.w3d", out _)!.ReleaseRef();
                Assert.True(EnbMaterialBlocks.LiveOfThread > blocks);
            });
        Assert.Equal((blocks, handles), Held());
    }

    [Fact]
    public void AMeshThatDoesNotLoadIsReleased()
    {
        var before = Held();
        // The header chunk (0x1F) under an id no mesh begins with: 009BAA00 refuses the file.
        var file = EnbRetailStaticMeshesTests.BoxFile();
        file[8] = 0x1E;
        WithHost(host =>
        {
            ((EnbTextStyleLoadFiles)host.Assets.FileFactory!).AddBytes("short.w3d", file);
            Assert.Null(host.Create("BOX.SHORT", "short.w3d", out _));
        });
        Assert.Equal(before, Held());
    }
}
