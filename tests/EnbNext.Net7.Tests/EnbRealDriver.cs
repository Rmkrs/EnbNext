using System.Collections.Concurrent;
using System.Numerics;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using EnbNext.Engine;
using EnbNext.Host.Sdl;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>A test on the graphics card, through the driver and the ANGLE the client ships; skipped, with the reason, where
/// there is no hardware card. The environment variable ENB_REAL_DRIVER_CARD (a card's settings key, "1002-..." or its first
/// characters) picks another card than the one Windows gives the program.</summary>
public sealed class RealDriverFactAttribute : FactAttribute
{
    public RealDriverFactAttribute() => Skip = EnbRealDriver.SkipReason;
}

/// <summary>A comparison with numbers that were measured on an NVIDIA card where another make rounds or filters otherwise: on that make alone.</summary>
public sealed class NvidiaDriverFactAttribute : FactAttribute
{
    public NvidiaDriverFactAttribute() => Skip = EnbRealDriver.SkipReason ?? ((EnbRealDriver.AskedFor ?? WindowsGraphicsAdapters.List()[0]).Key.StartsWith("10DE", StringComparison.OrdinalIgnoreCase) ? null : "The numbers are those of an NVIDIA card.");
}

/// <summary>The theory form of <see cref="RealDriverFactAttribute"/>.</summary>
public sealed class RealDriverTheoryAttribute : TheoryAttribute
{
    public RealDriverTheoryAttribute() => Skip = EnbRealDriver.SkipReason;
}

/// <summary>On the card and with the installed client: the reason of either that is missing.</summary>
public sealed class InstalledRealDriverFactAttribute : FactAttribute
{
    public InstalledRealDriverFactAttribute() => Skip = EnbRealDriver.SkipReason ?? new InstalledRetailFactAttribute(windowsOnly: true).Skip;
}

/// <summary>The theory form of <see cref="InstalledRealDriverFactAttribute"/>.</summary>
public sealed class InstalledRealDriverTheoryAttribute : TheoryAttribute
{
    public InstalledRealDriverTheoryAttribute() => Skip = EnbRealDriver.SkipReason ?? new InstalledRetailFactAttribute(windowsOnly: true).Skip;
}

[CollectionDefinition(Name, DisableParallelization = true)] // its scenes may use the renderer's globals
public sealed class EnbRealDriverCollection : ICollectionFixture<EnbRealDriver>
{
    public const string Name = "EnbRealDriver";
}

/// <summary>One hidden window (never shown, no focus) with the client's own GL context, kept on a thread of its own; every test
/// runs its scene there, on a device of its own, and no GL error may be left behind.</summary>
public sealed class EnbRealDriver : IDisposable
{
    private static readonly Lazy<string?> Missing = new(() => !OperatingSystem.IsWindows() ? "The real-driver tests run on Windows (ANGLE)."
        : WindowsGraphicsAdapters.List().Length == 0 ? "No hardware graphics card." : null);
    public static string? SkipReason => Missing.Value;

    private readonly BlockingCollection<Action> _work = [];
    private readonly Thread _thread;
    private readonly string _programs = Path.Combine(Path.GetTempPath(), "enb-real-driver-" + Guid.NewGuid().ToString("N"));
    private SdlGameWindow? _window;
    private EnbOpenGlDX8Program? _program;
    private Exception? _failure;

    public EnbRealDriver()
    {
        _thread = new Thread(Loop) { IsBackground = true, Name = "real driver" };
        _thread.Start();
    }

    /// <summary>The card asked for by ENB_REAL_DRIVER_CARD; null: the one Windows gives the program.</summary>
    internal static GraphicsAdapter? AskedFor => Environment.GetEnvironmentVariable("ENB_REAL_DRIVER_CARD") is not { Length: > 0 } card ? null
        : WindowsGraphicsAdapters.List().First(a => a.Key.StartsWith(card, StringComparison.OrdinalIgnoreCase));

    /// <summary>The card, the driver and the GL version.</summary>
    public string Description => _window?.ContextDescription ?? "";

    private void Loop()
    {
        if (SkipReason is null)
            try
            {
                // The compiled programs go to a folder of this run, not to the player's store.
                Directory.CreateDirectory(_programs);
                typeof(AngleProgramCache).GetField("directory", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, _programs);
                _window = new SdlGameWindow("EnbNext test", 640, 480, hidden: true, AskedFor?.Luid);
                _program = EnbOpenGlDX8Program.Create(_window.Gl);
            }
            catch (Exception e) { _failure = e; }
        // The queue of a window must be read, also of a hidden one.
        while (!_work.IsCompleted)
        {
            if (_work.TryTake(out var work, 20)) work();
            if (_window is { } window) while (window.Poll(out _)) { }
        }
        _window?.Dispose();
        typeof(AngleProgramCache).GetField("directory", BindingFlags.NonPublic | BindingFlags.Static)!.SetValue(null, null);
        try { Directory.Delete(_programs, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    /// <summary>Runs the scene on the window's thread.</summary>
    internal void Run(Action<EnbRealScene> scene) => OnWindow(window =>
    {
        var s = new EnbRealScene(window, _program!);
        scene(s);
        s.CheckErrors("the end of the scene");
    });

    /// <summary>For a test that gives the window another device: the tests after it draw on that one.</summary>
    internal void OnWindow(Action<SdlGameWindow> work)
    {
        ExceptionDispatchInfo? failure = null;
        var done = new ManualResetEventSlim(); // not disposed: work that is over its limit still sets it
        _work.Add(() =>
        {
            try
            {
                if (_failure is not null) ExceptionDispatchInfo.Capture(_failure).Throw();
                var gl = _window!.Gl;
                // A screen that starts its GL side installs its sounds for the whole process (0043E8D0); the tests after it find what was there.
                var (hook, create, load) = (EnbAnimationEventTable.Hook, EnbRslSoundSystem.Create, EnbRslSoundSystem.LoadAudioResource);
                try { work(_window); }
                finally
                {
                    (EnbAnimationEventTable.Hook, EnbRslSoundSystem.Create, EnbRslSoundSystem.LoadAudioResource) = (hook, create, load);
                    if (!ReferenceEquals(gl, _window.Gl)) _program = EnbOpenGlDX8Program.Create(_window.Gl);
                }
            }
            catch (Exception e) { failure = ExceptionDispatchInfo.Capture(e); while (_window?.Gl.GetError() is not (null or 0)) { } }
            finally { done.Set(); }
        });
        // A call that never comes back out of the driver ends the test, not the run.
        if (!done.Wait(Limit)) throw new TimeoutException($"The scene did not end within {Limit.TotalSeconds:0} s on {Description}.");
        failure?.Throw();
    }

    // The longest scene takes some seconds; the first one also waits for the window and its programs.
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(3);

    /// <summary>For a scene: hands the frame to the window, which stays hidden.</summary>
    internal void Swap() => _window!.Swap();

    public void Dispose()
    {
        _work.CompleteAdding();
        if (_thread.Join(Limit)) _work.Dispose(); // a thread that hangs in the driver ends with the process
    }
}

/// <summary>A vertex as the tests write it; the FVF says which parts go into the buffer.</summary>
internal readonly record struct RealVertex(float X, float Y, float Z, uint Diffuse = 0xFFFFFFFF, uint Specular = 0, float U = 0, float V = 0)
{
    public Vector3 Normal { get; init; }
    public float Rhw { get; init; } = 1f;
    public float U1 { get; init; }
    public float V1 { get; init; }
}

/// <summary>One scene on the real driver: a new device with D3D8's states set, the whole back buffer black at depth 1.</summary>
internal sealed unsafe class EnbRealScene
{
    public const uint Xyz = 0x002, Xyzrhw = 0x004, Normal = 0x010, Diffuse = 0x040, Specular = 0x080, Tex1 = 0x100, Tex2 = 0x200;
    public const uint Plain = Xyz | Diffuse | Specular | Tex1;
    public readonly EnbGlApi Gl;
    public readonly EnbOpenGlDX8Device Device;
    public readonly int Width, Height;
    private readonly EnbOpenGlDX8Program _program;

    public EnbRealScene(SdlGameWindow window, EnbOpenGlDX8Program program)
    {
        Gl = window.Gl;
        _program = program;
        (Width, Height) = (window.PixelWidth, window.PixelHeight);
        Gl.BindFramebuffer(0x8D40, 0);
        Gl.FrontFace(0x0901);
        Gl.UseProgram(program.Program);
        Device = program.CreateDevice();
        Device.Reset(new EnbDX8PresentParameters { BackBufferWidth = (uint)Width, BackBufferHeight = (uint)Height });
        foreach (var (state, value) in new (uint, uint)[] { (0x7, 1), (0xE, 1), (0xF, 0), (0x13, 2), (0x14, 1), (0x16, 1), (0x17, 4), (0x18, 0), (0x19, 8), (0x1B, 0),
            (0x1C, 0), (0x1D, 0), (0x2F, 0), (0x34, 0), (0x35, 1), (0x36, 1), (0x37, 1), (0x38, 8), (0x39, 0), (0x3A, 0xFFFFFFFF), (0x3B, 0xFFFFFFFF),
            (0x89, 0), (0xA8, 0xF) }) Device.SetRenderState(state, value);
        // As 0094CA30 leaves it: MAXANISOTROPY 2 whatever the filters are.
        for (int stage = 0; stage < 2; stage++) Device.SetTextureStageState(stage, 21, 2);
        // The vertex's colour, no texture.
        Stage(0, 2, 0, 0, 2, 0, 0);
        Device.SetViewport(new EnbDX8Viewport { Width = (uint)Width, Height = (uint)Height, MaxZ = 1f });
        Device.Clear(7, 0, 1f, 0);
        CheckErrors("the start of the scene");
    }

    public void CheckErrors(string where)
    {
        int error = Gl.GetError();
        Assert.True(error == 0, $"GL error 0x{error:X} at {where}");
    }

    public void State(uint state, uint value) => Device.SetRenderState(state, value);
    public void State(uint state, float value) => Device.SetRenderState(state, BitConverter.SingleToUInt32Bits(value));

    /// <summary>COLOROP, COLORARG1, COLORARG2, ALPHAOP, ALPHAARG1, ALPHAARG2 of a stage.</summary>
    public void Stage(int stage, uint colorOp, uint colorArg1, uint colorArg2, uint alphaOp, uint alphaArg1, uint alphaArg2)
    {
        uint[] values = [colorOp, colorArg1, colorArg2, alphaOp, alphaArg1, alphaArg2];
        for (int i = 0; i < 6; i++) Device.SetTextureStageState(stage, (uint)i + 1, values[i]);
    }

    /// <summary>Shows the texture of stage 0 as it is, colour and alpha.</summary>
    public void ShowTexture(IEnbDX8BaseTexture texture)
    {
        Device.SetTexture(0, texture);
        Stage(0, 2, 2, 0, 2, 2, 0);
    }

    /// <summary>The size a screen coordinate is measured against (the bound target's).</summary>
    public (int Width, int Height) Target { get; set; }
    private (int Width, int Height) TargetSize => Target.Width == 0 ? (Width, Height) : Target;

    /// <summary>D3D8: x and y in target pixels to the clip position that lands there, for identity matrices.</summary>
    public RealVertex At(float px, float py, float z, uint diffuse = 0xFFFFFFFF, uint specular = 0, float u = 0, float v = 0)
        => new(2f * px / TargetSize.Width - 1f, 1f - 2f * py / TargetSize.Height, z, diffuse, specular, u, v);

    /// <summary>A rect from (x0, y0) to (x1, y1) in target pixels, its texture from (0, 0) to (1, 1).</summary>
    public void Rect(float x0, float y0, float x1, float y1, float z, uint diffuse = 0xFFFFFFFF, uint specular = 0, float u0 = 0, float v0 = 0, float u1 = 1, float v1 = 1)
        => Quad(Plain, At(x0, y0, z, diffuse, specular, u0, v0), At(x1, y0, z, diffuse, specular, u1, v0),
            At(x0, y1, z, diffuse, specular, u0, v1), At(x1, y1, z, diffuse, specular, u1, v1));

    /// <summary>The same rect of transformed vertices.</summary>
    public void TransformedRect(float x0, float y0, float x1, float y1, float z, uint diffuse = 0xFFFFFFFF, uint specular = 0, float rhw = 1f)
    {
        RealVertex T(float x, float y, float u, float v) => new(x, y, z, diffuse, specular, u, v) { Rhw = rhw };
        Quad(Xyzrhw | Diffuse | Specular | Tex1, T(x0, y0, 0, 0), T(x1, y0, 1, 0), T(x0, y1, 0, 1), T(x1, y1, 1, 1));
    }

    /// <summary>Two triangles over the corners top left, top right, bottom left, bottom right, clockwise on the screen.</summary>
    public void Quad(uint fvf, RealVertex a, RealVertex b, RealVertex c, RealVertex d) => Draw(fvf, [a, b, c, d], [0, 1, 2, 2, 1, 3]);

    public static byte[] Pack(uint fvf, ReadOnlySpan<RealVertex> vertices)
    {
        var bytes = new List<byte>();
        void F(float f) => bytes.AddRange(BitConverter.GetBytes(f));
        foreach (var v in vertices)
        {
            F(v.X); F(v.Y); F(v.Z);
            if ((fvf & 0xE) == Xyzrhw) F(v.Rhw);
            if ((fvf & Normal) != 0) { F(v.Normal.X); F(v.Normal.Y); F(v.Normal.Z); }
            if ((fvf & Diffuse) != 0) bytes.AddRange(BitConverter.GetBytes(v.Diffuse));
            if ((fvf & Specular) != 0) bytes.AddRange(BitConverter.GetBytes(v.Specular));
            if ((fvf & 0xF00) >= Tex1) { F(v.U); F(v.V); }
            if ((fvf & 0xF00) >= Tex2) { F(v.U1); F(v.V1); }
        }
        return [.. bytes];
    }

    public void Draw(uint fvf, RealVertex[] vertices, ushort[] indices, int type = 4, int primitives = -1, int baseVertex = 0, int start = 0)
    {
        Device.SetVertexShader(fvf);
        DrawBytes(Pack(fvf, vertices), vertices.Length, indices, type, primitives < 0 ? indices.Length / 3 : primitives, baseVertex, start);
    }

    /// <summary>Vertices as bytes, with the vertex shader that is set.</summary>
    public void DrawBytes(byte[] bytes, int count, ushort[] indices, int type, int primitives, int baseVertex = 0, int start = 0)
    {
        var vb = Device.CreateVertexBuffer(bytes.Length, 0, 0, 0);
        bytes.CopyTo(vb.Lock(0, 0, 0));
        vb.Unlock();
        var ib = Device.CreateIndexBuffer(indices.Length * 2, 0, 101, 0);
        MemoryMarshal.AsBytes<ushort>(indices).CopyTo(ib.Lock(0, 0, 0));
        ib.Unlock();
        Device.SetStreamSource(0, vb, bytes.Length / count);
        Device.SetIndices(ib, baseVertex);
        CheckErrors("the buffers");
        Device.DrawIndexedPrimitive(type, 0, count, start, primitives);
        CheckErrors("the draw");
        Device.SetStreamSource(0, null, 0);
        Device.SetIndices(null, 0);
        vb.Release();
        ib.Release();
    }

    /// <summary>The window's pixels as A8R8G8B8 by D3D's row and column, read with glReadPixels alone: GL's rows go up.</summary>
    public Picture Window()
    {
        var rgba = new byte[Width * Height * 4];
        fixed (byte* p = rgba) Gl.ReadPixels(0, 0, Width, Height, 0x1908, 0x1401, p);
        CheckErrors("glReadPixels");
        var pixels = new uint[Width * Height];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
            {
                int at = ((Height - 1 - y) * Width + x) * 4;
                pixels[y * Width + x] = (uint)(rgba[at + 3] << 24 | rgba[at] << 16 | rgba[at + 1] << 8 | rgba[at + 2]);
            }
        return new Picture(Width, Height, pixels);
    }

    /// <summary>A surface's pixels through CopyRects.</summary>
    public Picture Copy(IEnbDX8Surface source, int x, int y, int width, int height, uint format)
    {
        var image = Device.CreateImageSurface(width, height, format)!;
        Assert.Equal(0, Device.CopyRects(source, new EnbD3DXRect(x, y, x + width, y + height), image, 0, 0));
        CheckErrors("CopyRects");
        var bits = MemoryMarshal.Cast<byte, uint>(image.LockRect(null, 0, out int pitch).Span);
        Assert.Equal(width * 4, pitch);
        return new Picture(width, height, bits[..(width * height)].ToArray());
    }

    /// <summary>A 2D texture with its levels' bytes.</summary>
    public IEnbDX8Texture Texture(int width, int height, uint format, params byte[][] levels)
    {
        Assert.Equal(0, Device.CreateTexture(width, height, levels.Length, 0, format, 1, out var texture));
        for (int level = 0; level < levels.Length; level++)
        {
            var bits = texture!.LockRect(level, out _).Span;
            Assert.Equal(levels[level].Length, bits.Length);
            levels[level].CopyTo(bits);
            texture.UnlockRect(level);
        }
        CheckErrors("the texture");
        return texture!;
    }

    public static byte[] Words(params uint[] texels) => MemoryMarshal.AsBytes<uint>(texels).ToArray();
    public static byte[] Halves(params ushort[] texels) => MemoryMarshal.AsBytes<ushort>(texels).ToArray();

    /// <summary>A render-target texture, bound with the depth texture or none.</summary>
    public IEnbDX8Texture BindTarget(int width, int height, uint format = EnbOpenGlDX8Texture.A8R8G8B8, uint depthFormat = 0)
    {
        Assert.Equal(0, Device.CreateTexture(width, height, 1, 1, format, 0, out var texture));
        IEnbDX8Texture? depth = null;
        if (depthFormat != 0) Assert.Equal(0, Device.CreateTexture(width, height, 1, 2, depthFormat, 0, out depth));
        Device.SetRenderTarget(texture!.GetSurfaceLevel(0), depth?.GetSurfaceLevel(0));
        Assert.Equal(0x8CD5, Gl.CheckFramebufferStatus(0x8D40));
        CheckErrors("the target");
        Target = (width, height);
        Device.Clear(depth is null ? 1u : depthFormat == 0x4B ? 7u : 3u, 0, 1f, 0);
        return texture;
    }

    public void BindWindow()
    {
        Device.SetRenderTarget(Device.GetBackBuffer(0, 0)!, null);
        Target = default;
        Device.SetViewport(new EnbDX8Viewport { Width = (uint)Width, Height = (uint)Height, MaxZ = 1f });
        CheckErrors("the way back to the window");
    }

    public Vector4[] Pixel()
    {
        var pixel = new Vector4[EnbOpenGlDX8Program.PixelStateVectors];
        Device.PixelState(pixel);
        return pixel;
    }
}

/// <summary>Pixels as A8R8G8B8, D3D's rows.</summary>
internal sealed class Picture(int width, int height, uint[] pixels)
{
    public int Width => width;
    public int Height => height;
    public uint this[int x, int y] => pixels[y * width + x];

    /// <summary>Every channel within the tolerance.</summary>
    public void Is(uint expected, int x, int y, string what, int tolerance = 1)
        => Assert.True(Near(expected, this[x, y], tolerance), $"{what}: pixel ({x}, {y}) is {this[x, y]:X8}, D3D8 gives {expected:X8}");

    public static bool Near(uint a, uint b, int tolerance)
    {
        for (int shift = 0; shift < 32; shift += 8)
            if (Math.Abs((int)(a >> shift & 0xFF) - (int)(b >> shift & 0xFF)) > tolerance) return false;
        return true;
    }

    /// <summary>The rect is one colour and what lies around it, up to the margin, another.</summary>
    public void OnlyRect(int x0, int y0, int x1, int y1, uint inside, uint outside, string what, int margin = 4)
    {
        for (int y = Math.Max(0, y0 - margin); y < Math.Min(height, y1 + margin); y++)
            for (int x = Math.Max(0, x0 - margin); x < Math.Min(width, x1 + margin); x++)
                Is(x >= x0 && x < x1 && y >= y0 && y < y1 ? inside : outside, x, y, what);
    }

    public static uint Pack(Vector4 rgba)
    {
        static uint B(float f) => (uint)MathF.Round(Math.Clamp(f, 0f, 1f) * 255f);
        return B(rgba.W) << 24 | B(rgba.X) << 16 | B(rgba.Y) << 8 | B(rgba.Z);
    }

    public static Vector4 Unpack(uint argb) => new((argb >> 16 & 0xFF) / 255f, (argb >> 8 & 0xFF) / 255f, (argb & 0xFF) / 255f, (argb >> 24) / 255f);
}
