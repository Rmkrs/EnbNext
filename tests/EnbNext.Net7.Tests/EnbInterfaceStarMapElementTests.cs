using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>StarMapObjectPresentationUpdateMapTransform 007BEAD0 with 007BF630 (the "m_pc" diameter) and 007BC2E0 (the
/// icon's scene).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceStarMapElementTests : IDisposable
{
    private readonly EnbW3DAssetManager? _savedAssets = EnbW3DAssetManager.Instance;
    private readonly EnbRetailReport.DiagnosticQueue? _savedManager = EnbRetailReport.DiagnosticManager;

    public EnbInterfaceStarMapElementTests() => EnbStarMapObjectPresentation.PcGlyphDiameterCache = 0f;

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _savedAssets;
        EnbRetailReport.DiagnosticManager = _savedManager;
        EnbStarMapObjectPresentation.PcGlyphDiameterCache = 0f;
    }

    private sealed class Glyph(float radius) : EnbRenderObjClass
    {
        public readonly List<EnbMatrix3D> Transforms = [];
        public override int GetClassId() => 1;
        public override EnbRenderObjClass Clone() => new Glyph(radius);
        public override int GetNumBones() => 0;
        public override void GetObjectSphere(ref EnbSphereClass sphere)
        {
            sphere.Center = Vector3.Zero;
            sphere.Radius = radius;
        }
        public override void SetTransform(in EnbMatrix3D m)
        {
            Transforms.Add(m);
            base.SetTransform(in m);
        }
    }

    private sealed class Assets(float? radius) : EnbW3DAssetManager
    {
        public readonly List<string> Names = [];
        public override EnbRenderObjClass? CreateRenderObj(ReadOnlySpan<char> nameText)
        {
            string name = nameText.ToString();
            Names.Add(name);
            return radius is { } r ? new Glyph(r) : null;
        }
    }

    private sealed class Presentation : EnbStarMapObjectPresentation
    {
        public override EnbClientGameObject? GetGameObject() => null;
    }

    private sealed class Element() : EnbStarMapIconElementRenderObj(2, 4)
    {
        public readonly List<EnbMatrix3D> Transforms = [];
        public override void SetTransform(in EnbMatrix3D m)
        {
            Transforms.Add(m);
            base.SetTransform(in m);
        }
    }

    private static (Presentation P, Glyph Icon, Element E, EnbSimpleSceneClass Scene, Assets A) Make(float glyphRadius = 3f)
    {
        var assets = new Assets(glyphRadius);
        EnbW3DAssetManager.Instance = assets;
        var scene = new EnbSimpleSceneClass();
        var icon = new Glyph(1f);
        icon.AddToScene(scene);
        var element = new Element();
        var texture = new EnbTextureClass(new EnbDX8Wrapper(new RecordingDX8Device()), "m.tga", 0, 0, false);
        var p = new Presentation { IconRenderObject = icon, Element = element, Texture = texture, Scale30 = 1f, Field34 = -1f };
        return (p, icon, element, scene, assets);
    }

    [Fact]
    public void AShownElementJoinsTheIconSceneAndIsRebuiltToTheScale()
    {
        var (p, icon, e, scene, assets) = Make();
        const float angle = 0.5f;
        p.UpdateMapTransform(new Vector3(10f, 20f, 30f), new Vector2(7f, 8f), angle, 4f, false);

        Assert.Equal(["m_pc"], assets.Names);
        Assert.Equal(6f, EnbStarMapObjectPresentation.PcGlyphDiameterCache);
        Assert.Equal(7f, p.MapPositionX);
        Assert.Equal(8f, p.MapPositionY);
        // The icon gets the unrotated local.
        var t = Assert.Single(icon.Transforms);
        Assert.Equal(1f, t.M11);
        Assert.Equal(0f, t.M12);
        Assert.Equal(new Vector3(10f, 20f, 30f), new Vector3(t.M14, t.M24, t.M34));
        Assert.Same(scene, e.PeekScene());
        Assert.Equal(4f, p.Field34);
        Assert.Equal(0, e.FieldE4);
        var pos = e.Model!.Positions!;
        Assert.Equal(new Vector3(-4f, -4f, 0f), pos[0]);
        Assert.Equal(new Vector3(4f, -4f, 0f), pos[1]);
        Assert.Equal(new Vector3(-4f, 4f, 0f), pos[2]);
        Assert.Equal(new Vector3(4f, 4f, 0f), pos[3]);
        var uv = EnbInterfaceElementGameHelpers.GetUVArray(e.Model!.Material!, 0, false)!;
        Assert.Equal([new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f)], uv.AsSpan(0, 4));
        // The element's local rotated afterwards (rotateIcon clear), each FMUL rounded to a float.
        var r = Assert.Single(e.Transforms);
        double c = Math.Cos(angle), s = Math.Sin(angle);
        Assert.Equal((float)(0f * s) + (float)(c * 1f), r.M11);
        Assert.Equal((float)(0f * c) - (float)(s * 1f), r.M12);
        Assert.Equal((float)(1f * s) + (float)(0f * c), r.M21);
        Assert.Equal((float)(1f * c) - (float)(s * 0f), r.M22);
        Assert.Equal(30f, r.M34);
    }

    [Fact]
    public void RotateIconPutsTheRotationOnBothAndTheSameScaleDoesNotRebuild()
    {
        var (p, icon, e, _, assets) = Make();
        const float angle = 1.25f;
        p.UpdateMapTransform(Vector3.Zero, Vector2.Zero, angle, 5f, true);
        var model = e.Model;
        p.UpdateMapTransform(Vector3.Zero, Vector2.Zero, angle, 5f, true);

        Assert.Single(assets.Names);
        Assert.True(model == e.Model);
        var t = icon.Transforms[^1];
        float sin = (float)Math.Sin(angle);
        Assert.Equal((float)Math.Cos(angle), t.M11);
        Assert.Equal(0f - sin, t.M12);
        Assert.Equal(sin, t.M21);
        Assert.Equal(e.Transforms[^1], t);
    }

    [Fact]
    public void TooSmallOrFlaggedTakesTheElementOutOfItsScene()
    {
        var (p, _, e, scene, _) = Make();
        p.UpdateMapTransform(Vector3.Zero, Vector2.Zero, 0f, 4f, false);
        Assert.Same(scene, e.PeekScene());
        // 2 * (3 * 1) = 6 is not above the diameter 6.
        p.UpdateMapTransform(Vector3.Zero, new Vector2(1f, 2f), 0f, 3f, false);
        Assert.Null(e.PeekScene());
        Assert.Equal(2f, p.MapPositionY);
        Assert.Single(e.Transforms);

        p.UpdateMapTransform(Vector3.Zero, Vector2.Zero, 0f, 4f, false);
        Assert.Same(scene, e.PeekScene());
        p.Field38 = 1;
        p.UpdateMapTransform(Vector3.Zero, Vector2.Zero, 0f, 40f, false);
        Assert.Null(e.PeekScene());
    }

    [Fact]
    public void AMissingGlyphReportsAndGivesZeroWithoutCaching()
    {
        EnbW3DAssetManager.Instance = new Assets(null);
        Assert.Equal(0f, EnbStarMapObjectPresentation.PcGlyphDiameter());
        Assert.Equal(0f, EnbStarMapObjectPresentation.PcGlyphDiameterCache);
        EnbW3DAssetManager.Instance = new Assets(2.5f);
        Assert.Equal(5f, EnbStarMapObjectPresentation.PcGlyphDiameter());
        EnbW3DAssetManager.Instance = new Assets(9f);
        Assert.Equal(5f, EnbStarMapObjectPresentation.PcGlyphDiameter());
    }

    [Fact]
    public void NoIconGivesNoScene()
    {
        var p = new Presentation();
        Assert.Null(p.IconScene());
        Assert.Throws<NullReferenceException>(() => p.UpdateMapTransform(Vector3.Zero, Vector2.Zero, 0f, 1f, false));
    }
}
