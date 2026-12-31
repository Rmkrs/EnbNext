using System.Runtime.CompilerServices;
using EnbNext.Assets;
using Xunit.Abstractions;

namespace EnbNext.RetailRender.Tests;

/// <summary>The game's asset manager ENBAssetManager (0048B070): Create_Render_Obj 0048B0F0 runs Post_Process 0048E9D0
/// on what the base made, and with no hardware T&amp;L (caps +0xDC 0) a "plt" name runs 0048E620, which removes the
/// sub-objects whose meshes carry a "plt_at" / "plt3505" / "plt9601" / "plt9703" texture.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbGameAssetManagerTests(ITestOutputHelper output)
{
    private sealed class Holder(string name, params EnbRenderObjClass[] subs) : EnbRenderObjClass
    {
        public readonly List<EnbRenderObjClass> Removed = [];
        public override string? GetName() => name;
        public override int GetNumSubObjects() => subs.Length;
        public override EnbRenderObjClass? GetSubObject(int index) { subs[index].AddRef(); return subs[index]; }
        public override int RemoveSubObject(EnbRenderObjClass obj) { Removed.Add(obj); return 1; }
        public override EnbRenderObjClass Clone() => new Holder(name, subs);
        public override int GetClassId() => 0x1B;
    }

    private sealed class Prototype(string name, Func<EnbRenderObjClass> make) : EnbPrototypeClass
    {
        public override string? GetName() => name;
        public override int GetClassId() => 0x1B;
        public override EnbRenderObjClass Create() => make();
        public override void Destroy() { }
    }

    private static EnbTextureClass Texture(string name)
    {
        var texture = (EnbTextureClass)RuntimeHelpers.GetUninitializedObject(typeof(EnbTextureClass));
        texture.Name = name;
        return texture;
    }

    private static EnbMeshClass Mesh(int slot, string? textureName)
    {
        var model = new EnbMeshModelClass();
        model.CurrentMaterial.PassCount = 2;
        if (textureName is not null) model.CurrentMaterial.Textures.Store(slot, Texture(textureName));
        return new EnbMeshClass { Model = model };
    }

    private static EnbGameAssetManager Manager(bool hardwareTnL)
    {
        var caps = TestCaps.Make();
        caps.HardwareTnL = hardwareTnL;
        return new EnbGameAssetManager { Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = caps } };
    }

    [Fact]
    public void Post_Process_sets_collision_type_0x10_on_opaque_meshes_without_bits_6()
    {
        var plain = Mesh(0, null);
        var translucent = Mesh(0, null);
        translucent.Bits |= EnbRenderObjBits.Translucent;
        var typed = Mesh(0, null);
        typed.SetCollisionType(2);
        uint typedBits = (uint)typed.Bits & 0xFF;
        uint translucentBits = (uint)translucent.Bits & 0xFF;
        EnbGameAssetManager.PostProcess(new Holder("h", plain, translucent, typed));
        Assert.Equal(0x11, plain.GetCollisionType());
        Assert.Equal(translucentBits, (uint)translucent.GetCollisionType());
        Assert.Equal(typedBits, (uint)typed.GetCollisionType());
        Assert.Equal(1, plain.RefCount);
    }

    [Fact]
    public void A_plt_name_without_hardware_TnL_removes_the_planet_texture_meshes()
    {
        var at = Mesh(1, "PLT_AT01.tga");      // lowered before the compare
        var p3505 = Mesh(2, "plt3505b.tga");
        var cloud = Mesh(0, "plt_cloud.tga");
        var bare = Mesh(0, null);
        Holder? made = null;
        var assets = Manager(hardwareTnL: false);
        assets.AddPrototype(new Prototype("plt01", () => made = new Holder("plt01", at, p3505, cloud, bare)));
        var result = assets.CreateRenderObj("plt01");
        Assert.Same(made, result);
        Assert.Equal([at, p3505], made!.Removed);
        Assert.Equal(0x11, cloud.GetCollisionType()); // Post_Process ran first

        made = null;
        var tnl = Manager(hardwareTnL: true);
        tnl.AddPrototype(new Prototype("plt01", () => made = new Holder("plt01", at, p3505, cloud, bare)));
        tnl.CreateRenderObj("plt01");
        Assert.Empty(made!.Removed);

        made = null;
        var upper = Manager(hardwareTnL: false);
        upper.AddPrototype(new Prototype("PLT01", () => made = new Holder("PLT01", at, p3505, cloud, bare)));
        upper.CreateRenderObj("PLT01"); // _strnicmp 00A3EE70 folds the case
        Assert.Equal([at, p3505], made!.Removed);
    }

    [Fact]
    public void The_plt_test_is_strnicmp_00A3EE70_over_3_bytes()
    {
        Assert.Equal(0, EnbGameAssetManager.Strnicmp("plt", "plt"u8));
        Assert.Equal(0, EnbGameAssetManager.Strnicmp("PlT_x", "plt"u8));
        Assert.Equal(-1, EnbGameAssetManager.Strnicmp("pl", "plt"u8));   // the name's 0 ends the loop: 0 < 't'
        Assert.Equal(1, EnbGameAssetManager.Strnicmp("plu", "plt"u8));
        Assert.Equal(-1, EnbGameAssetManager.Strnicmp("pl[", "plt"u8));  // '[' 0x5B is not folded: 0x5B < 't'
        Assert.Equal(0, EnbGameAssetManager.Strnicmp("anything", ReadOnlySpan<byte>.Empty));
    }

    [Fact]
    public void A_missing_name_returns_null_without_post_processing()
        => Assert.Null(Manager(hardwareTnL: false).CreateRenderObj("NOSUCH"));

    private static IEnumerable<EnbMeshClass> Meshes(EnbRenderObjClass obj)
    {
        if (obj is EnbMeshClass mesh) { yield return mesh; yield break; }
        for (int i = 0; i < obj.GetNumSubObjects(); i++)
        {
            var sub = obj.GetSubObject(i)!;
            foreach (var m in Meshes(sub)) yield return m;
            sub.ReleaseRef();
        }
    }

    [InstalledRetailFact]
    public void An_installed_model_is_post_processed()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
        var saved = EnbW3DAssetManager.Instance;
        try
        {
            var plain = new EnbW3DAssetManager { FileFactory = new EnbRetailFileFactory(resolver), AutoLoad = true, Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };
            EnbW3DAssetManager.Instance = plain;
            var before = Meshes(plain.CreateRenderObj("GST05")!).ToArray();
            var game = new EnbGameAssetManager { FileFactory = new EnbRetailFileFactory(resolver), AutoLoad = true, Dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make() } };
            EnbW3DAssetManager.Instance = game;
            var after = Meshes(game.CreateRenderObj("GST05")!).ToArray();
            Assert.Equal(before.Length, after.Length);
            Assert.NotEmpty(after);
            int built = 0, typed = 0;
            for (int i = 0; i < after.Length; i++)
            {
                var m = after[i].Model!;
                if (after[i].GetNumPolys() > 0x1E && (m.Bits & EnbMeshModelBits.Skin) == 0)
                {
                    Assert.NotNull(m.AABTree);
                    if (before[i].Model!.AABTree is null) built++;
                }
                if (!before[i].IsTranslucent() && (before[i].GetCollisionType() & 6) == 0)
                {
                    Assert.Equal(0x11, after[i].GetCollisionType());
                    typed++;
                }
                else Assert.Equal(before[i].GetCollisionType(), after[i].GetCollisionType());
            }
            output.WriteLine($"meshes {after.Length}, trees built {built}, collision type set {typed}");
            Assert.True(built + typed > 0);
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }
}
