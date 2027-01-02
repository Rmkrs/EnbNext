using EnbNext.Rendering;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Engine;

/// <summary>Next's own, around one frame of <see cref="EnbMainView"/>: the scene goes somewhere else first and comes to the window changed. Retail has no such thing; a view without one draws as retail does.</summary>
public interface IEnbScenePicture
{
    /// <summary>Before the frame's WW3DBeginRender.</summary>
    void Begin();
    /// <summary>The world is drawn; what follows (0050D520) is the interface.</summary>
    void SceneDrawn();
    /// <summary>Behind the frame, also when it ended with a fault.</summary>
    void End();
}

/// <summary>The better graphics of Next (<see cref="EnbEnhancedGraphicsOptions"/>, off at first) under the ported client: bloom, high dynamic range, supersampling and anisotropic filtering. <para>With one of the first three on, the frame is
/// drawn into a picture of its own size (24-bit depth), the world twice as wide and high into another before that with supersampling. Behind the world the large one is brought down, colour and depth, then the tone mapping and the bloom; the
/// interface is drawn over that, as sharp as ever; the end brings the colours to the window. Anisotropic filtering needs no picture: the device sharpens the textures of the world.</para> <para>Off, no call reaches GL, nothing is made and what
/// was made is gone. When anything of it fails it is off until the client ends, told once, and the frame is drawn plain.</para></summary>
public sealed class EnbNextScenePicture(EnbGlApi context, EnbOpenGlDX8Device device) : IEnbScenePicture
{
    private EnbGlApi gl = context;
    internal EnbGlApi Context => gl;
    private const int Framebuffer = 0x8D40, CurrentProgram = 0x8B8D, CurrentVertexArray = 0x85B5;
    private readonly EnbOpenGlScannerFramebuffer _picture = new();
    private readonly EnbOpenGlLargePicture _large = new();
    private readonly EnbOpenGlBloom _bloom = new();
    private int _window, _frame, _target, _width, _height;
    private bool _made, _begun, _world, _off;
    private string? _failed;

    /// <summary>What the player chose; a change holds from the next frame on.</summary>
    public EnbEnhancedGraphicsOptions Options { get; set; } = EnbEnhancedGraphicsOptions.Default;

    /// <summary>Why it was switched off for this session, or null.</summary>
    public string? Failure { get; private set; }

    /// <summary>Hears that once.</summary>
    public Action<string>? Told { get; set; }

    /// <summary>Whether there is anything of it on the card.</summary>
    internal bool IsMade => _made;
    internal (int Width, int Height) Size => (_width, _height);
    internal bool HasBloom => _bloom.IsAllocated;

    public void Begin()
    {
        End(); // a frame before that did not come to its end
        if (_off) return;
        var options = Options;
        device.SceneAnisotropy = options.AnisotropicFilteringActive ? Math.Min(16, gl.MaximumSupportedAnisotropy) : 0;
        _world = device.SceneAnisotropy != 0;
        (_width, _height) = device.BackBufferSize;
        if (!(options.BloomActive || options.HdrActive || options.SupersamplingActive) || _width <= 0 || _height <= 0)
        {
            Release();
            return;
        }
        _window = gl.DrawFramebuffer;
        _made = _begun = _world = true;
        string? first = null, second = null;
        try
        {
            // What was made for one that is off now goes; a failure of it is asked anew when it is on again.
            if (!options.BloomActive && !options.HdrActive) _bloom.Reset(gl);
            _frame = _target = _bloom.BeginScene(gl, _picture, _window, _width, _height, options.HdrActive, out first);
            _target = _large.Begin(gl, _target, _width, _height, options.SupersamplingActive, out second);
        }
        catch (Exception e)
        {
            // No picture at all: the frame goes to the window, as without all this.
            _failed = e.Message;
            SwitchOff();
            return;
        }
        _failed = first ?? second; // this frame has the rest of it, the next one nothing
        device.HighRange = gl.HighDynamicRange;
        // The frame of a planet does not clear the colours (0050E6E0): what is not drawn over is black here.
        gl.ColorMask(true, true, true, true);
        gl.ClearColor(0f, 0f, 0f, 0f);
        gl.Clear(EnbGlConstants.GL_COLOR_BUFFER_BIT);
        device.ResyncGlState();
    }

    public void SceneDrawn()
    {
        if (!_world) return;
        _world = false;
        device.SceneAnisotropy = 0;
        device.HighRange = false;
        if (!_begun) return;
        gl.GetIntegerv(CurrentProgram, out int program);
        gl.GetIntegerv(CurrentVertexArray, out int array);
        gl.ColorMask(true, true, true, true);
        try
        {
            _target = _large.Complete(gl, _target);
            if (_bloom.CompleteScene(gl, _target, _width, _height, Options.BloomActive, Options.BloomPart) is { } failure) _failed = failure;
        }
        catch (Exception e)
        {
            _failed = e.Message;
            gl.HighDynamicRange = false;
            gl.BindFramebuffer(Framebuffer, _target = _frame);
        }
        gl.UseProgram(program);
        gl.BindVertexArray(array);
        device.ResyncGlState();
    }

    public void End()
    {
        SceneDrawn();
        if (!_begun) return;
        _begun = false;
        _picture.End(gl, _window, 0, 0);
        if (_failed is not null) SwitchOff();
    }

    // Until the client ends: what failed once is not tried anew in each frame.
    private void SwitchOff()
    {
        _off = true;
        for (int i = 0; i < 8 && gl.GetError() != 0; i++) { }
        device.SceneAnisotropy = 0;
        device.HighRange = gl.HighDynamicRange = false;
        Release();
        gl.BindFramebuffer(Framebuffer, _window);
        device.ResyncGlState();
        Failure = "Better graphics are off: " + _failed;
        Told?.Invoke(Failure);
    }

    /// <summary>Another context comes in place of this one (the device was lost, or the player chose another card). When it is lost already nothing is asked of it: its names went with it.</summary>
    public void LeaveCard(bool lost)
    {
        if (!lost)
        {
            Release();
            return;
        }
        _made = _begun = _world = false;
        _bloom.Reset(null);
        _large.Deinitialize(null);
        _picture.Deinitialize(null);
    }

    /// <summary>The other context is there. What failed on the one before is tried again: it can have been the loss itself, or that card.</summary>
    public void OnCard(EnbGlApi next)
    {
        LeaveCard(true);
        gl = next;
        _off = false;
        _failed = Failure = null;
    }

    /// <summary>What is on the card goes: the player switched it off, or the device ends.</summary>
    public void Release()
    {
        if (!_made) return;
        _made = _begun = false;
        _bloom.Reset(gl);
        _large.Deinitialize(gl);
        _picture.Deinitialize(gl);
    }
}
