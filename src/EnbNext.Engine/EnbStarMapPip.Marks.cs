using System.Numerics;
using System.Text;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

public sealed unsafe partial class EnbStarMapPip
{
    private EnbOwnMapDrawing? _drawing;

    /// <summary>Next's own, for the tests: what of the player's is in the scene; none without <see cref="EnbSClient.OwnMarks"/>.</summary>
    internal EnbOwnMapDrawing? OwnDrawing => _drawing;

    // In Begin: which of the player's marks there are, and whether the mouse is on one; then it is on no thing of the map.
    private bool LookAtMarks()
    {
        if (_client34.OwnMarks is not { } marks) return false;
        marks.Read();
        Vector2? mouse = null;
        if (IsMouseInside && Gadget38 is { Drags48: false } gadget)
            mouse = new((gadget.Mouse38.X - 0.5f) * Place14.Width24 + Eye68.X, (0.5f - gadget.Mouse38.Y) * Place14.Height28 + Eye68.Y);
        marks.Point(mouse, Scale5C);
        return marks.Hovered is not null;
    }

    // In End.
    private void DrawMarks()
    {
        if (_client34.OwnMarks is { } marks) (_drawing ??= new(Scene08!)).Show(this, marks);
        else DropMarks();
    }

    private void DropMarks()
    {
        _drawing?.Destroy();
        _drawing = null;
    }

    /// <summary>Not in the original client: a click on the map that was no drag; true: it was on something of the player's.</summary>
    public bool TakesOwnClick(in Vector2 point, bool left) => HasBounds50 && _client34.OwnMarks is { } marks && marks.Click(PlaceAt(in point), !left);
}

/// <summary>Not in the original client: the markers, the waypoint, the dark beyond the sector and the line that says where to click, as objects in the scene of the star map.</summary>
internal sealed class EnbOwnMapDrawing(EnbSimpleSceneClass scene)
{
    // The names of the things of the map lie on 1 to 6, its icons on 4 and more; the dark lies below all of them.
    internal const int Dark = 30, Icons = 2, Words = 1;
    internal const float Darkness = .45f;

    private readonly EnbRect3DRenderObj?[] _bands = new EnbRect3DRenderObj?[4];
    private readonly List<EnbOwnMapPicture> _pictures = [];
    private readonly List<EnbInterfaceTextElementRenderObj> _texts = [];
    private readonly Dictionary<EnbTextureImage, EnbTextureClass> _textures = [];
    private (int Version, bool Adding, (Vector2, Vector2)? Extent, Vector3 Eye, float Scale, float Width, float Height) _shown;
    private int _picture, _text;
    // The picture round the camera, as the client's own names have it (EnbStarMapPip.TellBounds): letters beyond it are not drawn, and a new text has those of a screen whose middle is 0.
    private (int Left, int Top, int Right, int Bottom) _edges;

    internal IEnumerable<EnbOwnMapPicture> Pictures => _pictures.Where(p => p.PeekScene() is not null);
    internal IEnumerable<EnbInterfaceTextElementRenderObj> Texts => _texts.Where(t => t.PeekScene() is not null);
    internal IEnumerable<EnbRect3DRenderObj> Bands => _bands.OfType<EnbRect3DRenderObj>().Where(b => b.PeekScene() is not null);

    internal void Show(EnbStarMapPip pip, EnbNextMapMarks marks)
    {
        ref readonly var at = ref pip.Place14;
        var eye = pip.Eye68;
        EnbPixelGrid.Snap(ref eye.X, ref eye.Y);
        float scale = pip.Scale5C, wide = at.Width24 * .5f, high = at.Height28 * .5f;
        var now = (marks.Version, marks.IsAdding, marks.Extent, eye, scale, at.Width24, at.Height28);
        if (now == _shown) return;
        _shown = now;
        ShowDark(marks.Extent, eye, scale, wide, high);
        _edges = ((int)(eye.X - wide), (int)(high + eye.Y), (int)(wide + eye.X), (int)(eye.Y - high));
        (_picture, _text) = (0, 0);
        foreach (var mark in marks.All)
        {
            float x = mark.Place.X * scale, y = mark.Place.Y * scale;
            EnbPixelGrid.Snap(ref x, ref y);
            const float r = EnbNextMapMarks.Radius;
            if (Math.Abs(x - eye.X) > wide + r || Math.Abs(y - eye.Y) > high + r) continue;
            bool hovered = marks.Hovered == mark.Id;
            var colour = EnbNextMapMarks.ColourOf(in mark, hovered);
            Picture(EnbNextMapMarks.PictureOf(in mark, hovered)).Place(x, y, 2 * r, 2 * r);
            Say(mark.Name, colour, x, y + r, true);
            if (hovered && mark.Under.Length > 0) Say(mark.Under, new(1, 1, 1), x, y - r - 1, false);
        }

        if (marks.IsAdding) Say(EnbNextMapMarks.Hint, new(1, .95f, .3f), eye.X, eye.Y + high - 4, false);
        for (int i = _picture; i < _pictures.Count; i++) if (_pictures[i].PeekScene() is not null) _pictures[i].RemoveFromScene();
        for (int i = _text; i < _texts.Count; i++) if (_texts[i].PeekScene() is not null) _texts[i].RemoveFromScene();
    }

    private void ShowDark((Vector2 Least, Vector2 Most)? extent, Vector3 eye, float scale, float wide, float high)
    {
        float left = eye.X - wide, right = eye.X + wide, low = eye.Y - high, top = eye.Y + high;
        float x0 = left, x1 = right, y0 = low, y1 = top;
        if (extent is { } sector)
            (x0, x1, y0, y1) = (Math.Clamp(sector.Least.X * scale, left, right), Math.Clamp(sector.Most.X * scale, left, right), Math.Clamp(sector.Least.Y * scale, low, top), Math.Clamp(sector.Most.Y * scale, low, top));
        Band(0, left, top, right, y1);
        Band(1, left, y0, right, low);
        Band(2, left, y1, x0, y0);
        Band(3, x1, y1, right, y0);
    }

    private void Band(int index, float left, float top, float right, float bottom)
    {
        if (right - left < .01f || top - bottom < .01f)
        {
            if (_bands[index]?.PeekScene() is not null) _bands[index]!.RemoveFromScene();
            return;
        }

        if (_bands[index] is not { } band)
        {
            band = _bands[index] = new(new Vector4(0, 0, 0, Darkness), new Vector4(0, 0, 1, 1));
            band.SetStaticSortLevel(Dark);
        }

        var place = EnbMatrix3D.Identity;
        (place.M11, place.M22, place.M14, place.M24) = (right - left, top - bottom, left, top);
        band.SetTransform(in place);
        if (band.PeekScene() is null) band.AddToScene(scene);
    }

    private EnbOwnMapPicture Picture(EnbTextureImage image)
    {
        if (_picture == _pictures.Count)
        {
            var made = new EnbOwnMapPicture();
            made.SetStaticSortLevel(Icons);
            _pictures.Add(made);
        }

        if (!_textures.TryGetValue(image, out var texture)) _textures[image] = texture = EnbOwnMapPicture.TextureOf(image);
        var picture = _pictures[_picture++];
        picture.Show(texture, 0, 0, (float)image.Width / texture.Width, (float)image.Height / texture.Height);
        picture.Image = image;
        if (picture.PeekScene() is null) picture.AddToScene(scene);
        return picture;
    }

    // In the middle over x, with its lower or its upper edge at y.
    private void Say(string words, EnbRgb colour, float x, float y, bool above)
    {
        if (_text == _texts.Count)
        {
            var made = new EnbInterfaceTextElementRenderObj("RADAR_NAME\0"u8, null, default);
            made.SetStaticSortLevel(Words);
            _texts.Add(made);
        }

        var text = _texts[_text++];
        Span<byte> letters = stackalloc byte[0x100];
        int length = Encoding.Latin1.GetBytes(words.AsSpan(0, Math.Min(words.Length, letters.Length - 1)), letters);
        letters[length] = 0;
        text.SetTextWidgetText(letters[..(length + 1)], 0);
        text.Colour494 = new(colour.R, colour.G, colour.B, text.Colour494.W);
        text.Colour4A4 = text.Colour494;
        var box = default(EnbAABoxClass);
        text.GetObjectBox(ref box);
        // Its place is on whole pixels, as those of the client's own names are, or letters lose a line.
        x -= box.Center.X;
        y = (above ? y + box.Extent.Y : y - box.Extent.Y) - box.Center.Y;
        EnbPixelGrid.Snap(ref x, ref y);
        text.SetPosition(new(x, y, 0f));
        text.SetScreenBounds(_edges.Left, _edges.Top, _edges.Right, _edges.Bottom);
        if (text.PeekScene() is null) text.AddToScene(scene);
    }

    internal void Destroy()
    {
        foreach (var part in _bands.OfType<EnbRenderObjClass>().Concat(_pictures).Concat(_texts))
        {
            if (part.PeekScene() is not null) part.RemoveFromScene();
            part.ReleaseRef();
        }

        Array.Clear(_bands);
        _pictures.Clear();
        _texts.Clear();
        foreach (var texture in _textures.Values) texture.ReleaseRef();
        _textures.Clear();
    }
}

/// <summary>Not in the original client: a picture, or a part of one, as an object in a scene of the interface; built as the pictures of the star map are (EnbStarMapObjectPresentation).</summary>
internal sealed class EnbOwnMapPicture : EnbInterfaceElementRenderObj
{
    private (EnbTextureClass? Texture, float U0, float V0, float U1, float V1) _shown;

    public EnbOwnMapPicture() : base(2, 4) => Bits |= EnbRenderObjBits.ForceVisible;

    internal EnbTextureClass? Texture => _shown.Texture;

    /// <summary>The picture of Next's own its texture was made of; none: it is the client's.</summary>
    internal EnbTextureImage? Image { get; set; }

    internal static EnbTextureClass TextureOf(EnbTextureImage image)
    {
        int width = (int)BitOperations.RoundUpToPowerOf2((uint)image.Width), height = (int)BitOperations.RoundUpToPowerOf2((uint)image.Height);
        var texture = EnbTextureClass.CreateBlank(EnbW3DAssetManager.Instance!.Dx8!, width, height, 2, 1, 1, false);
        texture.AddressU = texture.AddressV = 1;
        if (texture.Surface is not null) EnbOwnSurface.Write(image, texture, width, height);
        return texture;
    }

    /// <summary>What of the texture is seen, from its upper left corner on.</summary>
    public void Show(EnbTextureClass texture, float u0, float v0, float u1, float v1)
    {
        if (_shown == (texture, u0, v0, u1, v1)) return;
        _shown = (texture, u0, v0, u1, v1);
        Rebuild(2, 4);
        SetTextureSlot(texture, false, 0);
        EnbInterfaceElementGameHelpers.SetModelShader(Model, EnbTexturedQuadFactory.PresetShaderC01180, 0);
        FieldE4 = FieldEC = 0;
        Corner(-.5f, -.5f, u0, v1);
        Corner(.5f, -.5f, u1, v1);
        Corner(-.5f, .5f, u0, v0);
        Corner(.5f, .5f, u1, v0);
        FieldE4 = 0;
    }

    private void Corner(float x, float y, float u, float v)
    {
        SetNextVertexPosition(x, y, 0f);
        EnbInterfaceElementGameHelpers.SetNextVertexUV(this, u, v, 0);
        AppendVertex();
    }

    /// <summary>Its middle and its size.</summary>
    public void Place(float x, float y, float width, float height)
    {
        var place = EnbMatrix3D.Identity;
        (place.M11, place.M22, place.M14, place.M24) = (width, height, x, y);
        SetTransform(in place);
    }

    public override bool CastRay(ref EnbRayCollisionTest test) => false;
}
