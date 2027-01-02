using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>Not in the original client: what the Modern UI draws with on the ported client, at the place of its windows in the frame. It draws the elements the windows fill (<see cref="EnbInterfaceTextElement"/>: a picture, a text, a flat colour) where the client before the port drew them, to the pixel, through the wrapper. A picture has a texture of its own on the device, which is written again when the picture was (<see
/// cref="EnbTextureImage.Revision"/>) and goes when nobody has drawn it for a while; a frame without a change makes nothing. Each call to the device costs the processor as much as a hundred corners, so what a window draws is gathered: all with the same texture is one call, where nothing that lies between them in the order touches them, and all of it goes up in one buffer. Nothing of that is kept for the next frame. Small pictures and texts share a few
/// textures, each with a place of its own that it keeps when it changes: to draw from a texture that was just written costs many times what another draw does, and a list that comes in another order writes thirty texts at once.</summary>
internal sealed class EnbOwnSurface : IDisposable
{
    /// <summary>How long a texture stays that is not drawn, in milliseconds.</summary>
    internal const uint KeptFor = 10_000;

    /// <summary>So many elements go to the device at once at most; far below the 5,000 corners of retail's ring.</summary>
    internal const int MostQuads = 512;

    // And below the 5,000 indices of its other ring, which would be made anew for more.
    private const int MostIndices = 4500;

    // The texture of a picture; the picture holds this, and the surface only while there is a texture.
    private sealed class Held(EnbOwnSurface owner)
    {
        public readonly EnbOwnSurface Owner = owner;
        public EnbTextureClass? Texture;
        public int Width, Height, Revision;
        public uint Drawn;
        // What it is the texture of; nobody else is asked for the pixels when it goes to a shared one.
        public EnbTextureImage? Picture;
        // Instead of a texture of its own: its place on one that it shares.
        public Page? Page;
        public Cell Cell;
        // With which of what goes to the device it was drawn last.
        public long Sent = -1;
    }

    // A place on a shared texture, without the edge round it.
    private readonly record struct Cell(int X, int Y, int Width, int Height)
    {
        public int Room => (Width + 2) * (Height + 2);
    }

    // Small pictures and texts, side by side in rows, each with its own edge once more all round it: the filter looks half a pixel over it.
    private sealed class Page(EnbTextureClass texture)
    {
        public readonly EnbTextureClass Texture = texture;
        public int Pictures, Used;
        private int _x, _y, _high;
        private readonly List<Cell> _left = [];

        public bool Take(int width, int height, out Cell cell)
        {
            // One that was left, if not half of it would stay empty; the smallest.
            int best = -1;
            for (int i = 0; i < _left.Count; i++)
            {
                var one = _left[i];
                if (one.Width >= width && one.Height >= height && one.Room <= 2 * (width + 2) * (height + 2) && (best < 0 || one.Room < _left[best].Room)) best = i;
            }

            if (best >= 0)
            {
                cell = _left[best];
                _left[best] = _left[^1];
                _left.RemoveAt(_left.Count - 1);
                return true;
            }

            int x = _x, y = _y, high = _high;
            if (x + width + 2 > PageSize) (x, y, high) = (0, y + high, 0);
            cell = new(x + 1, y + 1, width, height);
            if (y + height + 2 > PageSize) return false;
            (_x, _y, _high) = (x + width + 2, y, Math.Max(high, height + 2));
            return true;
        }

        public void Leave(in Cell cell) => _left.Add(cell);
    }

    /// <summary>How wide and high a shared texture is, how large a picture on it at most, and how many there are at most.</summary>
    internal const int PageSize = 1024, WidestShared = 512, HighestShared = 128, MostPages = 4;

    private readonly List<Page> _pages = [];

    /// <summary>Shared textures there are now.</summary>
    internal int Pages => _pages.Count;

    /// <summary>A place on the screen in pixels, from the top left, and what of the picture lies there (0 to 1).</summary>
    internal readonly record struct Quad(float Left, float Top, float Right, float Bottom, float U0, float V0, float U1, float V1);

    private readonly EnbDX8Wrapper _dx8;
    // Retail's state for its 2D quads (EnbRender2DRenderer, 0096F7C0); and what is added: bits 14 and 15 the source times 1, bits 5 to 7 the target times 1.
    private const uint Over = EnbLandClass.DefaultShader & 0xFFFFA4B7u | 0x184A7u, Adds = Over & ~0xC0E0u | 0x4020u;

    private readonly record struct Corner(float X, float Y, float U, float V, uint Colour);

    // What goes to the device in one call.
    private sealed class Group
    {
        public EnbTextureClass Texture = null!;
        public uint Shader;
        // A texture of the client's that is shown as an icon: it repeats it beside its edge and takes smaller ones of it, and here it does not.
        public bool Icon;
        public readonly List<Corner> Corners = [];
        public readonly List<ushort> Indices = [];
        // The pixels each part lies on, and all of them together.
        public readonly List<(float Left, float Top, float Right, float Bottom)> Places = [];
        public float Left, Top, Right, Bottom;

        public bool Touches(float left, float top, float right, float bottom)
        {
            if (left >= Right || right <= Left || top >= Bottom || bottom <= Top) return false;
            foreach (var at in CollectionsMarshal.AsSpan(Places))
                if (left < at.Right && right > at.Left && top < at.Bottom && bottom > at.Top) return true;
            return false;
        }
    }

    // The first so many wait to be drawn, the first one lowest; the others are there to be used again.
    private readonly List<Group> _groups = [];
    private int _waiting, _corners, _indices;
    private long _sent; // how often what waited has gone
    private uint _refused = unchecked(0u - KeptFor); // when the card had no room for a shared texture
    private readonly List<Held> _held = [];
    private EnbUiSize _size;
    private double _scale;
    private uint _swept;
    // What a model is seen with: straight on, without a light, so that it has the colour its material shines with.
    private EnbCameraClass? _camera;
    private readonly EnbRenderInfoFrame _info = new();
    private readonly EnbMultiListClass<EnbLightClass> _dark = new();

    public EnbOwnSurface(EnbDX8Wrapper dx8) => _dx8 = dx8;

    /// <summary>Textures there are now.</summary>
    internal int Textures => _held.Count;

    public void Dispose()
    {
        foreach (var held in _held) Release(held);
        _held.Clear();
        _camera?.ReleaseRef();
        _camera = null;
        Forget();
    }

    private void Release(Held held)
    {
        held.Texture?.ReleaseRef();
        held.Texture = null;
        LeavePage(held);
    }

    // Its place there stays empty; the last one takes the texture with it.
    private void LeavePage(Held held)
    {
        if (held.Page is not { } page) return;
        if (held.Sent == _sent) Flush(); // it still waits to be drawn from there
        held.Page = null;
        page.Used -= held.Cell.Room;
        page.Leave(held.Cell);
        if (--page.Pictures > 0) return;
        _pages.Remove(page);
        page.Texture.ReleaseRef();
    }

    /// <summary>A frame begins. The size of the screen in the units of the interface, and how many pixels one of them has.</summary>
    public void Begin(EnbUiSize size, double scale)
    {
        (_size, _scale) = (size, scale);
        Forget(); // of a window that failed
    }

    /// <summary>These elements, the first one lowest, where the layout has their part of the interface.</summary>
    public void Draw(List<EnbInterfaceTextElement> elements, EnbUiPlacement placement)
    {
        for (int i = 0; i < elements.Count; i++) Draw(elements[i], placement);
    }

    public void Draw(EnbInterfaceTextElement element, EnbUiPlacement placement)
    {
        if (!element.Shows) return;
        uint colour = Colour(element);
        if (colour >> 24 == 0) return;
        EnbUiRect? clip = element.Clip is { } cut ? placement.Apply(cut, _size) : null;
        if (!Place(placement.Apply(element.Bounds, _size), clip, _scale, element.VerticalScale, out var quad)) return;
        // Nothing of it on the screen: then its texture is not asked for either.
        if (quad.Right <= 0 || quad.Bottom <= 0 || quad.Left >= _dx8.DisplayWidth || quad.Top >= _dx8.DisplayHeight) return;
        var held = HeldOf(element.Texture);
        if (held.Page is not null && held.Page is { } page)
        {
            float x = held.Cell.X, y = held.Cell.Y, width = element.Texture.Width, height = element.Texture.Height;
            Add(page.Texture, Over, false, quad with { U0 = (x + quad.U0 * width) / PageSize, V0 = (y + quad.V0 * height) / PageSize, U1 = (x + quad.U1 * width) / PageSize, V1 = (y + quad.V1 * height) / PageSize }, colour);
            held.Sent = _sent; // behind it: when no more had room, what waited has gone
            return;
        }

        Own(element.Texture, held);
        float wide = (float)element.Texture.Width / held.Width, high = (float)element.Texture.Height / held.Height;
        Add(held.Texture!, Over, false, quad with { U0 = quad.U0 * wide, V0 = quad.V0 * high, U1 = quad.U1 * wide, V1 = quad.V1 * high }, colour);
    }

    private void Add(EnbTextureClass texture, uint shader, bool icon, in Quad quad, uint colour)
    {
        var group = GroupFor(texture, shader, icon, quad.Left, quad.Top, quad.Right, quad.Bottom, 4, 6);
        int first = group.Corners.Count;
        Put(group, quad.Left, quad.Top, quad.U0, quad.V0, colour);
        Put(group, quad.Left, quad.Bottom, quad.U0, quad.V1, colour);
        Put(group, quad.Right, quad.Top, quad.U1, quad.V0, colour);
        Put(group, quad.Right, quad.Bottom, quad.U1, quad.V1, colour);
        foreach (int corner in (ReadOnlySpan<int>)[0, 1, 2, 2, 1, 3]) group.Indices.Add((ushort)(first + corner));
    }

    /// <summary>A frame of the interface: its model has the size already, and here it gets its place.</summary>
    public void Draw(EnbOwnFrame frame, EnbOwnFrameArt art, EnbUiPlacement placement)
    {
        if (frame.Opacity <= 0 || art.Texture is not { } texture || !Place(placement.Apply(frame.Bounds, _size), null, _scale, 1, out var quad)) return;
        art.Place(frame);
        Add(texture, Over, frame, art, in quad);
        if (frame.Shines) Add(texture, Adds, frame, art, in quad); // once more, and its colour is added
    }

    private void Add(EnbTextureClass texture, uint shader, EnbOwnFrame frame, EnbOwnFrameArt art, in Quad quad)
    {
        var triangles = art.Triangles;
        var group = GroupFor(texture, shader, false, quad.Left, quad.Top, quad.Right, quad.Bottom, EnbOwnFrameArt.Corners, triangles.Length);
        int first = group.Corners.Count;
        var uvs = art.UVs;
        uint colour = (uint)Math.Round(frame.Opacity * 255) << 24 | 0xFFFFFF; // the model gives its own white light
        for (int i = 0; i < EnbOwnFrameArt.Corners; i++)
        {
            var at = frame.Places[i];
            Put(group, quad.Left + at.X * (quad.Right - quad.Left), quad.Top + at.Y * (quad.Bottom - quad.Top), uvs[i].X, uvs[i].Y, colour);
        }
        foreach (ushort corner in triangles) group.Indices.Add((ushort)(first + corner));
    }

    /// <summary>The icon of an item or a skill, where and as a picture of Next's own would be.</summary>
    public void Draw(EnbOwnIcon icon, EnbUiPlacement placement)
    {
        if (icon.Texture is not { } texture) return;
        uint colour = Colour(icon.Fill, icon.Brightness, icon.Opacity);
        if (colour >> 24 == 0) return;
        EnbUiRect? clip = icon.Clip is { } cut ? placement.Apply(cut, _size) : null;
        if (!Place(placement.Apply(icon.Bounds, _size), clip, _scale, 1, out var quad)) return;
        if (quad.Right <= 0 || quad.Bottom <= 0 || quad.Left >= _dx8.DisplayWidth || quad.Top >= _dx8.DisplayHeight) return;
        Add(texture, Over, true, in quad, colour);
    }

    /// <summary>A line, cut at the pixels that are wholly in its clip. Its colour is added to what is there, whatever its alpha, as the lines of the maps were drawn before the port.</summary>
    public void Draw(EnbOwnLine line, EnbUiPlacement placement)
    {
        if (line.Fill is not { } fill) return;
        Span<Vector2> corners = stackalloc Vector2[8], cut = stackalloc Vector2[8];
        for (int i = 0; i < 4; i++)
        {
            var at = placement.Apply(new EnbUiRect(line.Corners[i].X, line.Corners[i].Y, 0, 0), _size);
            corners[i] = new((float)(at.X * _scale), (float)(at.Y * _scale));
        }
        var clip = placement.Apply(line.Clip, _size);
        Vector2 low = new((float)Math.Ceiling(clip.X * _scale), (float)Math.Ceiling(clip.Y * _scale)), high = new((float)Math.Floor(clip.Right * _scale), (float)Math.Floor(clip.Bottom * _scale));
        int count = 4;
        for (int edge = 0; edge < 4 && count > 0; edge++)
        {
            int kept = 0;
            // How far a corner is inside of this edge.
            float Inside(Vector2 at) => edge switch { 0 => at.X - low.X, 1 => high.X - at.X, 2 => at.Y - low.Y, _ => high.Y - at.Y };
            for (int i = 0; i < count; i++)
            {
                Vector2 a = corners[i], b = corners[(i + 1) % count];
                float inA = Inside(a), inB = Inside(b);
                if (inA >= 0) cut[kept++] = a;
                if (inA >= 0 != inB >= 0) cut[kept++] = a + (b - a) * (inA / (inA - inB));
            }
            cut[..kept].CopyTo(corners);
            count = kept;
        }
        if (count < 3) return;
        var held = HeldOf(fill);
        Own(fill, held);
        var (least, most) = (corners[0], corners[0]);
        for (int i = 1; i < count; i++) (least, most) = (Vector2.Min(least, corners[i]), Vector2.Max(most, corners[i]));
        var group = GroupFor(held.Texture!, Adds, false, least.X, least.Y, most.X, most.Y, count, (count - 2) * 3);
        float turn = 0;
        for (int i = 0; i < count; i++) turn += corners[i].X * corners[(i + 1) % count].Y - corners[(i + 1) % count].X * corners[i].Y;
        int first = group.Corners.Count;
        // Round it in the same direction as a picture has its corners, or it is seen from behind.
        for (int i = 0; i < count; i++)
        {
            var at = corners[turn < 0 ? i : count - 1 - i];
            Put(group, at.X, at.Y, .5f * fill.Width / held.Width, .5f * fill.Height / held.Height, 0xFFFFFFFF);
        }
        for (int i = 2; i < count; i++)
            foreach (int corner in (ReadOnlySpan<int>)[0, i - 1, i]) group.Indices.Add((ushort)(first + corner));
    }

    /// <summary>The pixels of a place of the interface: its left and its lower edge on whole ones, and as many as it is wide and high, which can be none.</summary>
    internal (int X, int Y, int Width, int Height) PixelsOf(EnbUiRect bounds, EnbUiPlacement placement)
    {
        var r = placement.Apply(bounds, _size);
        int height = (int)Math.Round(r.Height * _scale);
        return ((int)Math.Round(r.X * _scale), (int)Math.Round(r.Bottom * _scale) - height, (int)Math.Round(r.Width * _scale), height);
    }

    // The camera has these pixels, a little inside each edge, for it cuts what is no whole one.
    private void Give(EnbCameraClass camera, int left, int top, int right, int bottom)
    {
        camera.ViewportMin = new((left + 0.25f) / _dx8.DisplayWidth, (top + 0.25f) / _dx8.DisplayHeight);
        camera.ViewportMax = new((right + 0.5f) / _dx8.DisplayWidth, (bottom + 0.5f) / _dx8.DisplayHeight);
        camera.ProjectionValid = false;
    }

    /// <summary>A model of the interface (EnbWorldRenderer.DrawVerbButton): seen straight on, its design as large as its place, before what is behind it.</summary>
    public void Draw(EnbOwnModel model, EnbUiPlacement placement)
    {
        var (x, y, width, height) = PixelsOf(model.Bounds, placement);
        int left = Math.Max(x, 0), top = Math.Max(y, 0), right = Math.Min(x + width, _dx8.DisplayWidth), bottom = Math.Min(y + height, _dx8.DisplayHeight);
        if (right <= left || bottom <= top) return;
        if (model.Art.Flat is { Texture: { } texture } flat && model.Range is null && model.Design == model.Art.Design)
        {
            Add(flat, texture, x, y, width, height, model.Colour);
            if (!model.Lit) return;
            if (model.Art.Lit is not { } bright) return;
            if (bright.Flat is { Texture: { } its } over)
            {
                Add(over, its, x, y, width, height, null);
                return;
            }
        }

        Flush();
        var camera = _camera ??= new() { ProjectionType = 1 };
        Give(camera, left, top, right, bottom);
        var design = model.Design;
        // What one pixel has of the design; the middle of a pixel is on its whole coordinate. The camera stands before the middle of what is seen, for a mesh beside its way is left out.
        double wide = design.Width / width, high = design.Height / height;
        var half = new Vector2((float)((right - left) * wide / 2), (float)((bottom - top) * high / 2));
        camera.SetProjectionBounds(-half, half);
        camera.SetPosition(new((float)(design.X + ((left + right + 1) / 2.0 - x) * wide), -(float)(design.Y + ((top + bottom + 1) / 2.0 - y) * high), model.Art.Front + 10));
        camera.SetClipPlanes(1, model.Art.Front - model.Art.Back + 20);
        uint now = _dx8.TextureClock;
        model.Art.Set(model, now, model.Colour);
        _dx8.SetSceneFogColor(false, Vector3.Zero);
        _dx8.SetSceneAmbient(Vector3.Zero);
        _dx8.SetSceneLights(_dark);
        camera.Apply(_dx8);
        _dx8.Clear(false, true, Vector3.Zero, 1f, 0);
        _info.Construct(camera);
        EnbWW3D.RenderObject(model.Art.Model, ref _info.Info);
        if (!model.Lit || model.Art.Lit is not { } lit) return;
        lit.Set(model, now, null);
        _info.Construct(camera);
        EnbWW3D.RenderObject(lit.Model, ref _info.Info);
    }

    // Its material shines with the colour and takes no light, so that is the colour of its corners; a pixel of the model lies as one of a picture does.
    private void Add(EnbOwnFlat flat, EnbTextureClass texture, int x, int y, int width, int height, Vector3? colour)
    {
        var group = GroupFor(texture, flat.Shader, false, x, y, x + width, y + height, flat.Corners.Length, flat.Triangles.Length);
        int first = group.Corners.Count;
        var shines = colour ?? flat.Colour;
        uint argb = Channel(flat.Opacity) << 24 | Channel(shines.X) << 16 | Channel(shines.Y) << 8 | Channel(shines.Z);
        foreach (var (at, uv) in flat.Corners) Put(group, x + at.X * width, y + at.Y * height, uv.X, uv.Y, argb);
        foreach (ushort corner in flat.Triangles) group.Indices.Add((ushort)(first + corner));
    }

    /// <summary>A scene with its camera. One that is not wholly on the screen is not drawn.</summary>
    public void Draw(EnbOwnView view, EnbUiPlacement placement)
    {
        if (view.Scene is not { } scene || view.Camera is not { } camera) return;
        var (x, y, width, height) = PixelsOf(view.Bounds, placement);
        if (width < 1 || height < 1 || x < 0 || y < 0 || x + width > _dx8.DisplayWidth || y + height > _dx8.DisplayHeight) return;
        Flush();
        Give(camera, x, y, x + width, y + height);
        EnbUiPipScene.Render(scene, camera, view.Polygons);
    }

    /// <summary>What is still to be drawn goes to the device, and textures nobody has drawn for a while go.</summary>
    public void End()
    {
        Flush();
        uint now = _dx8.TextureClock;
        if (now - _swept < KeptFor / 10) return;
        _swept = now;
        for (int i = _held.Count - 1; i >= 0; i--)
        {
            if (now - _held[i].Drawn < KeptFor) continue;
            Release(_held[i]);
            _held[i] = _held[^1];
            _held.RemoveAt(_held.Count - 1);
        }

        Share();
    }

    private static bool IsSmall(EnbTextureImage picture) => picture.Width <= WidestShared && picture.Height <= HighestShared;

    // A place on a shared texture, with some room for the next text (9.99k becomes 10.00k), and the picture there. False: there is none.
    private bool FindPlace(EnbTextureImage picture, Held held)
    {
        int width = Math.Min(picture.Width + 23 & ~15, WidestShared), height = picture.Height;
        Page? page = null;
        Cell cell = default;
        foreach (var one in _pages)
            if (one.Take(width, height, out cell))
            {
                page = one;
                break;
            }

        if (page is null)
        {
            if (_pages.Count == MostPages || _dx8.TextureClock - _refused < KeptFor / 10) return false;
            var made = EnbTextureClass.CreateBlank(_dx8, PageSize, PageSize, 2, 1, 1, false);
            if (made.Surface is null)
            {
                // The card has no room: each gets a small one of its own, and it is asked again in a second.
                made.ReleaseRef();
                _refused = _dx8.TextureClock;
                return false;
            }

            made.AddressU = made.AddressV = 1;
            made.Surface.LockRect(0, out _).Span.Clear();
            made.Surface.UnlockRect(0);
            _pages.Add(page = new(made));
            page.Take(width, height, out cell);
        }

        (held.Page, held.Cell, held.Sent) = (page, cell, -1);
        page.Pictures++;
        page.Used += cell.Room;
        Put(picture, held);
        return true;
    }

    // Only what is written goes to the device.
    private static void Put(EnbTextureImage picture, Held held)
    {
        var (page, cell) = (held.Page!, held.Cell);
        Write(picture, page, cell.X, cell.Y);
        if (page.Texture.Surface is EnbOpenGlDX8Texture own) own.UnlockRect(0, cell.X - 1, cell.Y - 1, picture.Width + 2, picture.Height + 2);
        else page.Texture.Surface!.UnlockRect(0);
        (held.Revision, held.Picture) = (picture.Revision, picture);
    }

    // Those that found no place, when most of what is there is of pictures that have gone: all are put together anew. Between two windows nothing waits to be drawn.
    private void Share()
    {
        int used = 0, without = 0;
        foreach (var page in _pages) used += page.Used;
        foreach (var held in _held) if (held.Page is null && IsSmall(held.Picture!)) without++;
        if (without == 0 || _pages.Count == MostPages && used * 2 >= MostPages * PageSize * PageSize) return;
        if (_pages.Count == MostPages) foreach (var held in _held) LeavePage(held);
        foreach (var held in _held)
        {
            if (held.Page is not null || !IsSmall(held.Picture!) || !FindPlace(held.Picture!, held)) continue;
            held.Texture?.ReleaseRef();
            held.Texture = null;
        }

        _held.RemoveAll(static held => held.Texture is null && held.Page is null); // the card had no room for them
    }

    private static void Write(EnbTextureImage picture, Page page, int left, int top)
    {
        var bits = page.Texture.Surface!.LockRect(0, out int pitch).Span;
        var from = MemoryMarshal.Cast<EnbColor32, uint>(picture.MipLevels[0].PixelsWithoutKeeping().Span);
        int width = picture.Width, height = picture.Height;
        for (int y = -1; y <= height; y++)
        {
            var row = from.Slice(Math.Clamp(y, 0, height - 1) * width, width);
            var to = MemoryMarshal.Cast<byte, uint>(bits.Slice((top + y) * pitch + (left - 1) * 4, (width + 2) * 4));
            for (int x = -1; x <= width; x++)
            {
                uint at = row[Math.Clamp(x, 0, width - 1)];
                to[x + 1] = at & 0xFF00FF00 | (at & 0xFF) << 16 | at >> 16 & 0xFF;
            }
        }
    }

    // Where the next part goes: to what has the same texture already, when nothing that was put there after it touches the part; else over all of it.
    private Group GroupFor(EnbTextureClass texture, uint shader, bool icon, float left, float top, float right, float bottom, int corners, int indices)
    {
        if (_corners + corners > MostQuads * 4 || _indices + indices > MostIndices) Flush();
        _corners += corners;
        _indices += indices;
        Group? group = null;
        for (int i = _waiting - 1; i >= 0 && group is null; i--)
        {
            if (_groups[i].Texture == texture && _groups[i].Shader == shader && _groups[i].Icon == icon) group = _groups[i];
            else if (_groups[i].Touches(left, top, right, bottom)) break;
        }

        if (group is null)
        {
            if (_waiting == _groups.Count) _groups.Add(new());
            group = _groups[_waiting++];
            texture.AddRef();
            (group.Texture, group.Shader, group.Icon) = (texture, shader, icon);
            (group.Left, group.Top, group.Right, group.Bottom) = (left, top, right, bottom);
        }
        else (group.Left, group.Top, group.Right, group.Bottom) = (Math.Min(group.Left, left), Math.Min(group.Top, top), Math.Max(group.Right, right), Math.Max(group.Bottom, bottom));
        group.Places.Add((left, top, right, bottom));
        return group;
    }

    // Direct3D 8 has the middle of a pixel on its whole coordinate, so an edge between two pixels lies half a one before it.
    private void Put(Group group, float x, float y, float u, float v, uint colour)
        => group.Corners.Add(new((x - 0.5f) * 2f / _dx8.DisplayWidth - 1f, 1f - (y - 0.5f) * 2f / _dx8.DisplayHeight, u, v, colour));

    private bool Waits(EnbTextureClass? texture)
    {
        for (int i = 0; i < _waiting; i++) if (_groups[i].Texture == texture) return true;
        return false;
    }

    private void Forget()
    {
        for (int i = 0; i < _waiting; i++)
        {
            var group = _groups[i];
            group.Texture.ReleaseRef();
            group.Texture = null!;
            group.Corners.Clear();
            group.Indices.Clear();
            group.Places.Clear();
        }
        (_waiting, _corners, _indices) = (0, 0, 0);
        _sent++;
    }

    // All that waits. The state is what retail sets for each of its own (EnbRender2DRenderer.Render, 009721E0), once for all of it.
    private void Flush()
    {
        if (_waiting == 0) return;
        try { Send(); }
        finally { Forget(); }
    }

    private void Send()
    {
        var view = (_dx8.Dirty & EnbDX8DirtyMask.ViewIdentity) != 0 ? Matrix4x4.Identity : _dx8.View;
        var projection = _dx8.GetDeviceTransform(3);
        _dx8.Device.SetViewport(new EnbDX8Viewport { X = 0, Y = 0, Width = (uint)_dx8.DisplayWidth, Height = (uint)_dx8.DisplayHeight, MinZ = 0f, MaxZ = 1f });
        var material = EnbVertexMaterialPresets.Get(0);
        _dx8.SetMaterial(material);
        material.ReleaseRef();
        _dx8.SetSceneFogColor(false, Vector3.Zero); // the shader of a model may ask for it
        _dx8.SetWorldIdentity();
        _dx8.SetViewIdentity();
        _dx8.SetTransformCached(3, Matrix4x4.Identity);
        var vb = new EnbDynamicVBAccess(_dx8, 2, 0x252, (ushort)_corners);
        var to = vb.Lock();
        var ib = new EnbDynamicIBAccess(_dx8, 2, (ushort)_indices);
        var order = ib.Lock();
        int corners = 0, indices = 0;
        for (int i = 0; i < _waiting; i++)
        {
            foreach (ushort corner in CollectionsMarshal.AsSpan(_groups[i].Indices)) order[indices++] = (ushort)(corners + corner);
            foreach (ref readonly var corner in CollectionsMarshal.AsSpan(_groups[i].Corners))
            {
                var at = to.Slice(corners++ * EnbDynamicVBAccess.StagingStride, EnbDynamicVBAccess.StagingStride);
                BinaryPrimitives.WriteSingleLittleEndian(at, corner.X);
                BinaryPrimitives.WriteSingleLittleEndian(at[4..], corner.Y);
                BinaryPrimitives.WriteSingleLittleEndian(at[8..], 0f);
                BinaryPrimitives.WriteUInt32LittleEndian(at[0x18..], corner.Colour);
                BinaryPrimitives.WriteSingleLittleEndian(at[0x1C..], corner.U);
                BinaryPrimitives.WriteSingleLittleEndian(at[0x20..], corner.V);
            }
        }
        ib.Unlock();
        vb.Unlock();
        _dx8.SetDynamicVertexBuffer(vb);
        _dx8.SetDynamicIndexBuffer(ib, 0);
        (corners, indices) = (0, 0);
        for (int i = 0; i < _waiting; i++)
        {
            var group = _groups[i];
            _dx8.SetShader(group.Shader);
            if (group.Icon) DrawIcon(group, indices, corners);
            else
            {
                _dx8.SetTexture(0, group.Texture);
                _dx8.DrawTriangleList(indices, group.Indices.Count / 3, corners, group.Corners.Count);
            }
            corners += group.Corners.Count;
            indices += group.Indices.Count;
        }
        _dx8.SetViewTransform(view);
        _dx8.SetTransformCached(3, Matrix4x4.Transpose(projection));
        ib.Retire();
        vb.Retire();
    }

    // Up to its edge and no further, and no smaller ones, for this once: how it is looked at goes to the device with the texture, so it is given anew before and behind.
    private void DrawIcon(Group group, int index, int corner)
    {
        var texture = group.Texture;
        var (across, down, min, mag, mip) = (texture.AddressU, texture.AddressV, texture.MinFilter, texture.MagFilter, texture.MipFilter);
        (texture.AddressU, texture.AddressV, texture.MinFilter, texture.MagFilter, texture.MipFilter) = (1, 1, 3, 3, 0);
        try
        {
            _dx8.SetTexture(0, null);
            _dx8.SetTexture(0, texture);
            _dx8.DrawTriangleList(index, group.Indices.Count / 3, corner, group.Corners.Count);
        }
        finally
        {
            (texture.AddressU, texture.AddressV, texture.MinFilter, texture.MagFilter, texture.MipFilter) = (across, down, min, mag, mip);
            _dx8.SetTexture(0, null);
        }
    }

    private static uint Colour(EnbInterfaceTextElement element) => Colour(element.Fill, element.Brightness, element.Opacity);

    private static uint Colour(EnbRgb? own, float light, float opacity)
    {
        var fill = own ?? new EnbRgb(1, 1, 1);
        return Channel(opacity) << 24 | Channel(light * fill.R) << 16 | Channel(light * fill.G) << 8 | Channel(light * fill.B);
    }

    private static uint Channel(float value) => (uint)(Math.Clamp(value, 0f, 1f) * 255f + 0.5f);

    /// <summary>Where an element lies: its left and its lower edge on whole pixels, as wide and as high as whole pixels say. With a clip its lower edge is where it is (a list that scrolls moves by less than a pixel), and only the pixels that
    /// are wholly in the clip are drawn. The scale works from the middle. False: nothing of it is seen.</summary>
    internal static bool Place(EnbUiRect bounds, EnbUiRect? clip, double scale, float verticalScale, out Quad quad)
    {
        double left = Math.Round(bounds.X * scale), low = Math.Round(bounds.Bottom * scale);
        double width = Math.Max(1, Math.Round(bounds.Width * scale)), height = Math.Max(1, Math.Round(bounds.Height * scale));
        double right = left + width, bottom = clip is null ? low : bounds.Bottom * scale, top = bottom - height;
        // A picture that is made higher is cut at its own height, or a pixel beyond when it does not lie on whole pixels.
        double beyond = bottom == low ? 0 : 1;
        double seenLeft = left, seenRight = right, seenTop = low - height - beyond, seenBottom = low + beyond;
        if (clip is { } cut)
        {
            seenLeft = Math.Max(seenLeft, Math.Ceiling(cut.X * scale));
            seenRight = Math.Min(seenRight, Math.Floor(cut.Right * scale));
            seenTop = Math.Max(seenTop, Math.Ceiling(cut.Y * scale));
            seenBottom = Math.Min(seenBottom, Math.Floor(cut.Bottom * scale));
        }
        double middle = (top + bottom) / 2, half = (bottom - top) / 2 * verticalScale;
        (top, bottom) = (middle - half, middle + half);
        seenTop = Math.Max(seenTop, top);
        seenBottom = Math.Min(seenBottom, bottom);
        quad = default;
        if (seenRight <= seenLeft || seenBottom <= seenTop) return false;
        quad = new((float)seenLeft, (float)seenTop, (float)seenRight, (float)seenBottom,
            (float)((seenLeft - left) / width), (float)((seenTop - top) / (bottom - top)), (float)((seenRight - left) / width), (float)((seenBottom - top) / (bottom - top)));
        return true;
    }

    private Held HeldOf(EnbTextureImage picture)
    {
        if (picture.DeviceTexture is not Held held || held.Owner != this) picture.DeviceTexture = held = new(this);
        if (held.Page is null)
        {
            if (held.Texture is null && IsSmall(picture) && FindPlace(picture, held)) _held.Add(held);
        }
        else if (held.Revision != picture.Revision)
        {
            // Another picture now: it is written over the last one, or gets a larger place, or a texture of its own.
            if (picture.Width <= held.Cell.Width && picture.Height <= held.Cell.Height)
            {
                if (held.Sent == _sent) Flush(); // as it was it still waits to be drawn
                Put(picture, held);
            }
            else
            {
                LeavePage(held);
                if (!IsSmall(picture) || !FindPlace(picture, held)) _held.Remove(held);
            }
        }

        held.Drawn = _dx8.TextureClock;
        return held;
    }

    // A texture of its own, with the picture as it is now.
    private void Own(EnbTextureImage picture, Held held)
    {
        bool fresh = held.Texture is null;
        // Room for the picture in sides that are powers of two; a text that grows keeps its texture while it has room in it.
        if (fresh || held.Width < picture.Width || held.Height < picture.Height)
        {
            int width = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(picture.Width, fresh ? 1 : held.Width)), height = (int)BitOperations.RoundUpToPowerOf2((uint)Math.Max(picture.Height, fresh ? 1 : held.Height));
            var made = EnbTextureClass.CreateBlank(_dx8, width, height, 2, 1, 1, false);
            if (made.Surface is null)
            {
                // The card has no room: the old one stays as it is, and the window that draws hears of it.
                made.ReleaseRef();
                throw new InvalidOperationException($"No texture of {width} x {height}.");
            }
            made.AddressU = made.AddressV = 1;
            // What waits to be drawn may still need the old one, and counts it.
            held.Texture?.ReleaseRef();
            held.Texture = made;
            (held.Width, held.Height) = (width, height);
            if (fresh && held.Page is null) _held.Add(held);
            Write(picture, held);
        }
        else if (held.Revision != picture.Revision)
        {
            // The picture as it was still waits to be drawn.
            if (Waits(held.Texture)) Flush();
            Write(picture, held);
        }
    }

    private void Write(EnbTextureImage picture, Held held)
    {
        (held.Revision, held.Picture) = (picture.Revision, picture);
        Write(picture, held.Texture!, held.Width, held.Height);
    }

    /// <summary>The picture into a texture of this size, from its upper left corner on.</summary>
    internal static void Write(EnbTextureImage picture, EnbTextureClass texture, int wide, int high)
    {
        var surface = texture.Surface!;
        var bits = surface.LockRect(0, out int pitch).Span;
        var from = MemoryMarshal.Cast<EnbColor32, uint>(picture.MipLevels[0].PixelsWithoutKeeping().Span);
        int width = picture.Width, height = picture.Height;
        // Beyond the picture stand its last row and column again: the filter looks half a pixel over the edge.
        int rows = Math.Min(height + 1, high), columns = Math.Min(width + 1, wide);
        for (int y = 0; y < rows; y++)
        {
            var row = from.Slice(Math.Min(y, height - 1) * width, width);
            var to = MemoryMarshal.Cast<byte, uint>(bits.Slice(y * pitch, columns * 4));
            for (int x = 0; x < width; x++) to[x] = row[x] & 0xFF00FF00 | (row[x] & 0xFF) << 16 | row[x] >> 16 & 0xFF;
            if (columns > width) to[width] = to[width - 1];
        }
        surface.UnlockRect(0);
    }
}
