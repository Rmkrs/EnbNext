using System.Numerics;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The models of the interface, by the same names.</summary>
internal static class NextModernModels
{
    public static readonly string[] Pieces = ["BAR00", "BAR01", "BAR02", "HULL_BAR0", "HULL_BAR1", "SHIELD_BAR0", "SHIELD_BAR1", "REACTOR_BAR0", "REACTOR_BAR1", "WARP", "WARP_ON", "THROTTLE", "THROTTLE_ON", "REVERSE", "REVERSE_ON"];
    public static readonly string[] Whole = ["itemon", "if_targ", "item_timer", "item_dark", "item_noammo", "item_noskill", "itemon01", "vb_follow", "vb_loot"];

    public static IEnumerable<EnbTextureClass> Textures(EnbRenderObjClass model)
    {
        if (model is EnbMeshClass { Model: { } data })
        {
            for (int pass = 0; pass < data.CurrentMaterial.PassCount; pass++)
                for (int stage = 0; stage < 2; stage++)
                    if (data.CurrentMaterial.GetTexture(0, pass, stage) is { } texture) yield return texture;
            yield break;
        }
        for (int i = 0; i < model.GetNumSubObjects(); i++)
        {
            var part = model.GetSubObject(i)!;
            foreach (var texture in Textures(part)) yield return texture;
            part.ReleaseRef();
        }
    }
}

/// <summary>The same models drawn by the earlier renderer and by the ported one, on the graphics card.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
[NextFixed]
public sealed class NextModernPicturesDriverTests(EnbRealDriver driver)
{
    /// <summary>With the other pictures of its window a flat model is the same, bright, dark and in its own colour, as with a camera of its own, which it has when it is turned (here by nothing).</summary>
    [InstalledRealDriverFact]
    public void AFlatModelIsTheSameWithoutACamera() => driver.Run(s =>
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var files = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!), readOnly: true);
        using var host = new EnbRetailStaticMeshes(files, s.Device);
        host.CreateDevice(new EnbOpenGlD3D8(s.Gl, s.Device), s.Width, s.Height, EnbMissingTexture.Load(paths.ClientExecutablePath));
        host.Assets.AutoLoad = true;
        using var surface = new EnbOwnSurface(host.Dx8);
        foreach (var (file, part) in new[] { ("tsi04a", "FRAME00"), ("tsi01a_short", "BTTN_0_00") })
        {
            var art = EnbOwnModelArt.Load(file, part)!;
            Assert.NotNull(art.Flat);
            foreach (var texture in NextModernModels.Textures(art.Model).Concat(NextModernModels.Textures(art.Lit!.Model))) texture.LoadForeground();
            Picture Draw(bool camera)
            {
                EnbWW3D.BeginRender(true, true, new Vector3(0.2f, 0.4f, 0.6f), null);
                surface.Begin(new(s.Width, s.Height), 1);
                for (int i = 0; i < 4; i++)
                {
                    var model = new EnbOwnModel().Show(art, new(20.4 + i * 90, 30, 80, 60));
                    if (i == 1) model.Colour = EnbOwnModel.Dim;
                    if (i == 2) model.Lit = true;
                    if (i == 3) model.Colour = new(1, .5f, 0);
                    if (camera) model.Range = (0, 0);
                    surface.Draw(model, EnbUiPlacement.Identity);
                }
                surface.End();
                EnbWW3D.EndRender(false);
                return s.Window();
            }
            var (alone, here) = (Draw(true), Draw(false));
            int wrong = 0, drawn = 0;
            for (int y = 0; y < s.Height; y++)
                for (int x = 0; x < s.Width; x++)
                {
                    if ((alone[x, y] | 0xFF000000) != 0xFF336699) drawn++;
                    if (!Picture.Near(alone[x, y] | 0xFF000000, here[x, y] | 0xFF000000, 1)) wrong++;
                }
            Assert.True(wrong == 0 && drawn > 200, file + ": " + wrong + " pixels of " + drawn + " are others");
            art.Release();
        }
    });

}

/// <summary>The game's own pictures and models in Next's windows on the ported client.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernImagesTests : IDisposable
{
    public void Dispose() => EnbOwnInterface.CloseAll();

    private sealed class Mouse : EnbMouseHandler
    {
        public override void Destroy() { }
        public override void GetPosition(out float x, out float y) => (x, y) = (2, 2);
        public override void SetPosition(float x, float y) { }
    }

    private sealed class Window(EnbOwnDesk desk, Action<Window> build) : EnbOwnWindow(desk)
    {
        public override string Name => "Pictures";
        protected override void Build() => build(this);
        public EnbOwnIcon Icons(EnbTextureClass texture, EnbUiRect bounds) => Icon(texture, bounds);
        public EnbOwnModel Models(EnbOwnModelArt art, EnbUiRect bounds, EnbUiRect? design = null) => Model(art, bounds, design);
        public EnbOwnView Scenes(EnbSimpleSceneClass scene, EnbCameraClass camera, EnbUiRect bounds, float polygons = 100) => SceneView(scene, camera, bounds, polygons);
        public void Pictures(EnbUiRect bounds) => Picture(EnbTextureImage.WhiteTexel, bounds);
    }

    private static void With(Action<EnbInstalledInterfaceRig, EnbOwnDesk> body) => EnbInstalledInterfaceRig.With(rig =>
    {
        var mouse = EnbInputHandlers.Mouse;
        Exception? fault = null;
        EnbOwnInterface.Failed = (_, e) => fault = e;
        EnbInputHandlers.Mouse = new Mouse();
        using (var desk = new EnbOwnDesk(rig.Assets.Dx8!)) body(rig, desk);
        EnbInputHandlers.Mouse = mouse;
        EnbOwnInterface.Failed = null;
        Assert.Null(fault);
    });

    private static void Frame(EnbInstalledInterfaceRig rig)
    {
        rig.Pass(16);
        EnbWW3D.BeginRender(true, true, Vector3.Zero, null);
        EnbOwnInterface.Draw(null!);
        EnbWW3D.EndRender(false);
    }

    /// <summary>The boxes of thirty slots with a picture in each are two calls to the device: a model that is one flat picture needs no camera of its own.</summary>
    [InstalledRetailFact]
    public void TheBoxesOfSlotsAreDrawnTogether() => With((rig, desk) =>
    {
        var box = desk.Models["tsi04a", "FRAME00"]!;
        Assert.NotNull(box.Flat);
        Assert.Null(desk.Models["item_noskill"]!.Flat); // it has a second picture, which moves
        Action<EnbOwnModel> how = static _ => { };
        EnbUiRect? part = null;
        var window = new Window(desk, w =>
        {
            for (int i = 0; i < 30; i++)
            {
                EnbUiRect at = new(i % 10 * 40, i / 10 * 40, 36, 36);
                how(w.Models(box, at, part));
                w.Pictures(new(at.X + 4, at.Y + 4, 8, 8));
            }
        });
        int Draws()
        {
            window.Dirty();
            rig.Pass(16);
            EnbWW3D.BeginRender(true, true, Vector3.Zero, null); // each picture counts anew
            long before = desk.Dx8.C00698;
            EnbOwnInterface.Draw(null!);
            int draws = (int)(desk.Dx8.C00698 - before);
            EnbWW3D.EndRender(false);
            return draws;
        }

        int nothing = Draws();
        Assert.True(window.Open());
        Assert.Equal(2, Draws() - nothing);
        // Dark ones go with the others; the light over one is one more.
        how = static m => m.Colour = EnbOwnModel.Dim;
        Assert.Equal(2, Draws() - nothing);
        how = static m => m.Lit = true;
        Assert.Equal(3, Draws() - nothing);
        // Only a part of it, or one that is turned, needs its camera.
        how = static _ => { };
        part = box.Design with { Width = box.Design.Width / 2 };
        Assert.True(Draws() - nothing >= 30);
        part = null;
        how = static m => m.Range = (0, 1f);
        Assert.True(Draws() - nothing >= 30);
    });

    /// <summary>A person or a ship is drawn by a window of Next's own, over its frame, and not by the list of the client's windows.</summary>
    [InstalledRetailFact]
    public void ASceneHasItsPartOfTheScreen() => With((rig, desk) =>
    {
        var scene = new EnbSimpleSceneClass();
        var camera = new EnbCameraClass();
        EnbUiRect at = new(100, 50, 64, 48);
        var window = new Window(desk, w => w.Scenes(scene, camera, at));
        Assert.True(window.Open());
        Frame(rig);
        (int, int, int, int) Part()
        {
            var dx8 = desk.Dx8;
            return ((int)(camera.ViewportMin.X * dx8.DisplayWidth), (int)(camera.ViewportMin.Y * dx8.DisplayHeight), (int)((camera.ViewportMax.X - camera.ViewportMin.X) * dx8.DisplayWidth), (int)((camera.ViewportMax.Y - camera.ViewportMin.Y) * dx8.DisplayHeight));
        }
        Assert.Equal((100, 50, 64, 48), Part());
        // One that is not wholly on the screen is not drawn: the camera has what it had.
        foreach (var beside in new EnbUiRect[] { new(-1, 50, 64, 48), new(100, -1, 64, 48), new(desk.Size.Width - 63, 50, 64, 48), new(100, desk.Size.Height - 47, 64, 48), new(100, 50, .4, 48), new(100, 50, 64, .4) })
        {
            at = beside;
            window.Dirty();
            Frame(rig);
            Assert.Equal((100, 50, 64, 48), Part());
        }
        at = new(desk.Size.Width - 64, desk.Size.Height - 48, 64, 48);
        window.Dirty();
        Frame(rig);
        Assert.Equal(((int)desk.Size.Width - 64, (int)desk.Size.Height - 48, 64, 48), Part());
        scene.ReleaseRef();
        camera.ReleaseRef();
    });

    /// <summary>006DC7C0: a ship that nothing else draws, as in a station, begins without any polygon; the picture raises its level, within what it may have, and leaves the ship where it stands in the world.</summary>
    [InstalledRetailFact]
    public void AShipThatIsOnlyInAWindowHasItsLevelAndKeepsItsPlace() => With((rig, desk) =>
    {
        int Level(float polygons)
        {
            var scene = new EnbSimpleSceneClass();
            var camera = new EnbCameraClass();
            var ship = rig.Assets.CreateRenderObj("PVS06")!;
            var proxy = new EnbProxyRenderObj(false);
            proxy.SetWrapped(ship);
            proxy.AddToScene(scene);
            var eye = EnbMatrix3D.Identity;
            eye.M34 = ship.GetBoundingSphere().Radius * 2f;
            camera.SetTransform(in eye);
            camera.SetClipPlanes(1f, 10000f);
            Assert.True(ship.GetLodCount() > 1);
            ship.SetLodLevel(0);
            var place = EnbMatrix3D.Identity;
            (place.M14, place.M24, place.M34) = (500f, 600f, 700f);
            ship.SetTransform(in place);
            var window = new Window(desk, w => w.Scenes(scene, camera, new(100, 50, 64, 48), polygons));
            Assert.True(window.Open());
            Frame(rig);
            Assert.True(proxy.IsReallyVisible());
            ship.ValidateTransform();
            Assert.Equal(place, ship.Transform);
            int level = ship.GetLodLevel();
            window.Close();
            proxy.RemoveFromScene();
            proxy.ReleaseRef();
            Assert.Equal(1, ship.RefCount);
            ship.ReleaseRef();
            scene.ReleaseRef();
            camera.ReleaseRef();
            return level;
        }
        int most = Level(100000f);
        Assert.True(most > 0, "level " + most);
        Assert.True(Level(1f) < most);
    });

    // The models of the interface that a file names: the effects on a ship and the symbols of a group.
    private static IEnumerable<string> Named()
    {
        using var ini = new EnbIniClass();
        Assert.True(ini.LoadFile(EnbClientGameObject.Files!, "buffdef.ini"));
        var files = new List<string>();
        for (int i = 0; ini.FindSection(System.Text.Encoding.ASCII.GetBytes("BUFF-" + i)) is { } section; i++)
            if (EnbIniClass.FindEntry(section, "BuffAsset"u8) is { } file) files.Add(System.Text.Encoding.Latin1.GetString(file.Value));
        return files.Where(static f => f.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase);
    }

    [InstalledRetailFact]
    public void AModelLiesInItsPlaneAsToday() => With((rig, desk) =>
    {
        int looked = 0;
        void Same(string file, string? part)
        {
            var art = desk.Models[file, part];
            Assert.True(art is not null, file + " " + part);
            NextFixed.Is(art!.Design.X, art.Design.Y, art.Design.Width, art.Design.Height);
            looked++;
        }
        foreach (string piece in NextModernModels.Pieces) Same("tsi01a", piece);
        foreach (string piece in new[] { "HULL_BAR1", "PREV_TARGET", "LEFT", "NEXT_TARGET", "RIGHT" }) Same("tsi08a", piece);
        foreach (string file in NextModernModels.Whole) Same(file, null);
        foreach (string file in Named()) if (desk.Models[file] is not null) Same(file, null);
        Assert.True(looked > 60, looked + " models");
        Assert.Same(desk.Models["itemon"], desk.Models["itemon"]);
        Assert.Null(desk.Models["there_is_none"]);
        Assert.Null(desk.Models["there_is_none"]);
        Assert.Null(desk.Models["tsi01a", "THERE_IS_NONE"]);
    });

    [InstalledRetailFact]
    public void AnIconIsCountedWhileItIsShown() => With((rig, desk) =>
    {
        var one = EnbW3DAssetManager.Instance!.GetTexture("if_circle.tga", 1, 0, true)!;
        var other = EnbW3DAssetManager.Instance.GetTexture("if_targ.tga", 1, 0, true)!;
        (int, int) before = (one.RefCount, other.RefCount), sides = (one.AddressU, one.MipFilter);
        EnbTextureClass[] shown = [one, one, other];
        var window = new Window(desk, w => { for (int i = 0; i < shown.Length; i++) w.Icons(shown[i], new(10 + i * 40, 10, 32, 32)); });
        Assert.True(window.Open());
        Frame(rig);
        Assert.Equal((before.Item1 + 2, before.Item2 + 1), (one.RefCount, other.RefCount));
        Assert.Equal(sides, (one.AddressU, one.MipFilter)); // the client's own way with it is as it was
        Assert.Equal([one, one, other], window.Elements.Cast<EnbOwnIcon>().Select(i => i.Texture));
        shown = [other];
        window.Dirty();
        Frame(rig);
        Assert.Equal((before.Item1, before.Item2 + 1), (one.RefCount, other.RefCount));
        window.Close();
        Assert.Equal(before, (one.RefCount, other.RefCount));
        Assert.True(window.Open());
        Frame(rig);
        Assert.Equal((before.Item1, before.Item2 + 1), (one.RefCount, other.RefCount));
        desk.Dispose(); // the client ends with the window open
        Assert.Equal(before, (one.RefCount, other.RefCount));
        one.ReleaseRef();
        other.ReleaseRef();
    });

    [InstalledRetailFact]
    public void QuietFramesMakeNothingAndNothingIsLeft() => With((rig, desk) =>
    {
        var icon = EnbW3DAssetManager.Instance!.GetTexture("if_circle.tga", 1, 0, true)!;
        var scene = new EnbSimpleSceneClass();
        var camera = new EnbCameraClass();
        var person = EnbW3DAssetManager.Instance.CreateRenderObj("vb_loot")!;
        person.AddToScene(scene);
        camera.SetPosition(new(0, 0, 40));
        void Build(Window w)
        {
            int n = 0, k = 0;
            EnbUiRect Next() => new(10 + n % 12 * 50, 10 + n++ / 12 * 50, 42, 40);
            foreach (string piece in NextModernModels.Pieces)
            {
                var part = w.Models(w.Desk.Models["tsi01a", piece]!, Next());
                (part.Filled, part.Runs, part.Lit) = (k % 3 == 0 ? .4f : null, k % 2 == 0, k++ % 4 == 0);
                w.Pictures(Next());
            }
            foreach (string file in NextModernModels.Whole)
            {
                var whole = w.Models(w.Desk.Models[file]!, Next());
                (whole.Colour, whole.Lit, whole.Runs, whole.Since, whole.Range) = (k++ % 2 == 0 ? EnbOwnModel.Dim : null, k % 2 == 0, true, 500, file == "if_targ" ? (3, .7f) : null);
                w.Icons(icon, Next());
            }
            w.Scenes(scene, camera, Next());
        }
        var window = new Window(desk, Build);
        Assert.True(window.Open());
        for (int i = 0; i < 30; i++) Frame(rig);
        Assert.Equal((NextModernModels.Pieces.Length + NextModernModels.Whole.Length, NextModernModels.Whole.Length, 1), (window.Elements.OfType<EnbOwnModel>().Count(), window.Elements.OfType<EnbOwnIcon>().Count(), window.Elements.OfType<EnbOwnView>().Count()));
        EnbAllocations.None(300, () => Frame(rig));
        window.Close();

        (long Blocks, int Icon, int Scene) before = default;
        for (int i = 0; i < 100; i++)
        {
            using (var own = new EnbOwnDesk(rig.Assets.Dx8!))
            {
                var one = new Window(own, Build);
                Assert.True(one.Open());
                Frame(rig);
                Assert.Equal(NextModernModels.Whole.Length, one.Elements.OfType<EnbOwnIcon>().Count(e => e.Texture == icon));
                if (i % 2 == 0) one.Close();
            }
            Frame(rig);
            if (i == 9) before = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), icon.RefCount, scene.RefCount);
        }
        var after = (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks(), icon.RefCount, scene.RefCount);
        Assert.True(after.Item1 <= before.Blocks, $"{before.Blocks} blocks, then {after.Item1}");
        Assert.Equal((before.Icon, before.Scene), (after.Item2, after.Item3));
        person.ReleaseRef();
        scene.ReleaseRef();
        camera.ReleaseRef();
        icon.ReleaseRef();
    });
}
