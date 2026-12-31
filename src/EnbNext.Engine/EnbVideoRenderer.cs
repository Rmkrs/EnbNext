using EnbNext.Assets;
using GlInterface = EnbNext.Rendering.OpenGL.EnbGlApi;
using GlConsts = EnbNext.Rendering.OpenGL.EnbGlConstants;

namespace EnbNext.Engine;

internal interface IEnbVideoFont : IDisposable
{
    (EnbTextureImage Texture, int MeasuredWidth) Build(string? text, uint color);
}

internal sealed class EnbVideoRenderer(Func<IEnbVideoFont> createFont)
{
    internal event Action? FrameRequested;
    private sealed record State(EnbRetailVideoFrame? Frame, EnbRetailVideoSubtitle? Subtitle);
    private State _state = new(null, null);
    private readonly List<EnbOpenGlFilmPicture> _renderers = [];
    private readonly EnbOpenGlFilmPicture _textRenderer = new();
    private IEnbVideoFont? _font;
    private EnbRetailVideoSubtitle? _builtSubtitle;
    private EnbTextureImage? _subtitle;
    private int _maximumTexture;
    private System.Numerics.Vector4 _textBounds;
    private byte[]? _source;
    private ulong _sourceRevision;
    // A tile of whole movie rows has no pixels of its own: it is uploaded from the decoder's picture. Only a movie
    // wider than the texture limit keeps a padded copy per tile.
    private (EnbRetailVideoTile Tile, byte[]? Pixels)[] _tiles = [];
    // The movie's size and texture limit the tiles were made for; a new frame of the same movie is written into them.
    private (int Width, int Height, int Maximum) _tileLayout;
    internal int FramesDrawn { get; private set; }
    internal int LastGlError { get; private set; }
    internal string? Failure { get; private set; }
    internal string? SubtitleFailure { get; private set; }
    internal int TextureCount => _renderers.Count;

    // An unchanged frame and subtitle keep the published state (the screen publishes on every poll).
    internal void SetFrame(EnbRetailVideoFrame? frame, EnbRetailVideoSubtitle? subtitle)
    {
        var state = Volatile.Read(ref _state);
        if (!ReferenceEquals(state.Frame, frame) || !ReferenceEquals(state.Subtitle, subtitle)) Volatile.Write(ref _state, new(frame, subtitle));
        FrameRequested?.Invoke();
    }
    internal void InitializeGl(GlInterface gl)
    {
        Failure = null; // one of the context before
        _textRenderer.Initialize(gl);
        gl.GetIntegerv(0x0d33, out _maximumTexture);
    }
    internal void RenderGl(GlInterface gl, int fb, int width, int height)
    {
        try
        {
            using var frameQueue = EnbOpenGlFrameQueue.Enter(gl);
            gl.BindFramebuffer(GlConsts.GL_FRAMEBUFFER, fb); gl.Viewport(0, 0, width, height);
            gl.ClearColor(0, 0, 0, 1); gl.Clear(GlConsts.GL_COLOR_BUFFER_BIT);
            var state = Volatile.Read(ref _state);
            if (state.Frame is { Rgb565: { } pixels } frame)
            {
                bool upload = !ReferenceEquals(_source, pixels) || _sourceRevision != frame.PixelRevision;
                if (upload)
                {
                    var layout = (frame.Width, frame.Height, _maximumTexture);
                    if (_tiles.Length == 0 || _tileLayout != layout)
                    {
                        var tiles = EnbRetailVideoTiles.Create(frame.Width, frame.Height, _maximumTexture, _maximumTexture);
                        bool rows = true;
                        for (int i = 0; i < tiles.Count; i++) rows &= tiles[i].X == 0 && tiles[i].Width == frame.Width;
                        _tiles = new (EnbRetailVideoTile, byte[]?)[tiles.Count];
                        for (int i = 0; i < tiles.Count; i++)
                            _tiles[i] = (tiles[i], rows ? null : new byte[checked(tiles[i].TextureWidth * tiles[i].TextureHeight * 2)]);
                        _tileLayout = layout;
                    }
                    _source = pixels; _sourceRevision = frame.PixelRevision;
                    while (_renderers.Count < _tiles.Length) { var renderer = new EnbOpenGlFilmPicture(); renderer.Initialize(gl); _renderers.Add(renderer); }
                    while (_renderers.Count > _tiles.Length) { _renderers[^1].Deinitialize(gl); _renderers.RemoveAt(_renderers.Count - 1); }
                }
                // Decoders write later pictures into the buffers they published before: the revision tells a new
                // picture in a buffer read earlier, and an upload or copy holds the buffer so a decoder cannot write it meanwhile.
                for (int i = 0; i < _tiles.Length; i++)
                {
                    var (tile, copy) = _tiles[i]; var renderer = _renderers[i];
                    if (copy is null)
                    {
                        if (upload || renderer.VideoTextureMissing)
                            lock (pixels) renderer.RenderVideoRows(gl, fb, width, height, pixels, frame.Width, tile, upload: true);
                        else renderer.RenderVideoRows(gl, fb, width, height, pixels, frame.Width, tile, upload: false);
                        continue;
                    }
                    if (upload) lock (pixels) EnbRetailVideoTiles.CopyRgb565(tile, pixels, frame.Width, copy);
                    renderer.RenderVideoTile(gl, fb, width, height, copy, tile, upload);
                }
                FramesDrawn++;
            }
            else
            {
                foreach (var renderer in _renderers) renderer.Deinitialize(gl);
                _renderers.Clear(); _tiles = []; _source = null;
            }
            if (!ReferenceEquals(_builtSubtitle, state.Subtitle))
            {
                _builtSubtitle = state.Subtitle; _subtitle = null;
                if (state.Subtitle is { } subtitle)
                {
                    try
                    {
                        _font ??= createFont();
                        int measured;
                        (_subtitle, measured) = _font.Build(subtitle.Text, subtitle.Color);
                        if (_subtitle.Width > _maximumTexture || _subtitle.Height > _maximumTexture)
                            throw new InvalidDataException("Subtitle exceeds the GPU texture limit.");
                        int x = subtitle.Alignment == 0 ? 0 : subtitle.Alignment == 1 ? width - measured : (width - measured) / 2;
                        int y = height / 16 * subtitle.Row;
                        // A17160 builds once; 970F70 stores normalized vertices.
                        // Retain this placement through resize and GPU recreation.
                        _textBounds = new(x / (float)width, y / (float)height,
                            (x + _subtitle.Width) / (float)width, (y + _subtitle.Height) / (float)height);
                    }
                    catch (Exception ex) when (ex is IOException or InvalidDataException or OverflowException)
                    { SubtitleFailure = ex.Message; _subtitle = null; }
                }
            }
            if (_subtitle is { } shown)
                _textRenderer.RenderVideoSubtitle(gl, fb, width, height, shown, _textBounds);
            LastGlError = gl.GetError();
            if (LastGlError != 0) Failure = "Video OpenGL error " + LastGlError;
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or InvalidOperationException or OverflowException)
        { Failure = ex.ToString(); }
    }
    internal void ContextLost() => ReleaseGpuContext(null);
    internal void DeinitializeGl(GlInterface gl) => ReleaseGpuContext(gl);
    private void ReleaseGpuContext(GlInterface? gl)
    {
        foreach (var renderer in _renderers) renderer.Deinitialize(gl);
        _renderers.Clear(); _textRenderer.Deinitialize(gl); _tiles = []; _source = null;
        _font?.Dispose(); _font = null;
    }
}
