using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>A device that records every call it is given.</summary>
internal sealed class RecordingDX8Device : IEnbDX8Device
{
    public readonly List<string> Calls = [];
    public int ResourceManagerDiscardBytes(uint bytes) { Calls.Add($"ResourceManagerDiscardBytes {bytes}"); return 0; }
    /// <summary>Every ramp SetGammaRamp was given, in order.</summary>
    public readonly List<EnbDX8GammaRamp> GammaRamps = [];
    public void SetGammaRamp(uint flags, EnbDX8GammaRamp ramp) { Calls.Add($"SetGammaRamp {flags}"); GammaRamps.Add(ramp); }
    /// <summary>Records the call and copies every level of the source into the destination when both are this device's
    /// textures with the same level sizes (the recording device keeps no pools).</summary>
    public int UpdateTexture(IEnbDX8BaseTexture source, IEnbDX8BaseTexture destination)
    {
        Calls.Add("UpdateTexture");
        if (source is CubeTexture from && destination is CubeTexture to)
        {
            for (int i = 0; i < from.Surfaces.Length; i++) from.Surfaces[i].Bytes.CopyTo(to.Surfaces[i].Bytes, 0);
            return UpdateTextureResult;
        }
        if (source is not Texture s || destination is not Texture d || s.Levels.Length != d.Levels.Length) return unchecked((int)0x8876086C);
        for (int i = 0; i < s.Levels.Length; i++)
        {
            if (s.Levels[i].Length != d.Levels[i].Length) return unchecked((int)0x8876086C);
            s.Levels[i].CopyTo(d.Levels[i], 0);
        }
        return 0;
    }
    /// <summary>What UpdateTexture answers for two cube textures.</summary>
    public int UpdateTextureResult { get; set; }
    /// <summary>What the next CreateCubeTexture calls answer, in order; 0 once empty.</summary>
    public readonly Queue<int> CubeResults = new();
    /// <summary>Every cube texture made, in order.</summary>
    public readonly List<CubeTexture> CubeTextures = [];
    public int CreateCubeTexture(uint edge, uint levels, uint usage, uint format, uint pool, out IEnbDX8CubeTexture? texture)
    {
        Calls.Add($"CreateCubeTexture {edge} {levels} {usage:X} {format:X} {pool}");
        texture = null;
        int hr = CubeResults.Count > 0 ? CubeResults.Dequeue() : 0;
        if (hr < 0) return hr;
        var cube = new CubeTexture((int)edge, (int)levels, format);
        CubeTextures.Add(cube);
        texture = cube;
        return 0;
    }
    /// <summary>A cube texture of one ByteSurface per face level (face * levels + level).</summary>
    internal sealed class CubeTexture(int edge, int levels, uint format) : IEnbDX8CubeTexture
    {
        public readonly ByteSurface[] Surfaces = [.. Enumerable.Range(0, 6 * levels)
            .Select(i => new ByteSurface(Math.Max(1, edge >> i % levels), Math.Max(1, edge >> i % levels), format) { Refs = 0 })];
        public int Refs = 1;
        /// <summary>The face level GetCubeMapSurface refuses (face * 100 + level), or -1.</summary>
        public int RefusedSurface = -1;
        public uint AddRef() => (uint)++Refs;
        public uint Release() => (uint)--Refs;
        public int GetLevelCount() => levels;
        public EnbDX8SurfaceDesc GetLevelDesc(int level) => Surfaces[level].GetDesc();
        public int GetCubeMapSurface(uint face, uint level, out IEnbDX8Surface? surface)
        {
            surface = null;
            if (RefusedSurface == (int)(face * 100 + level)) return unchecked((int)0x8876086C);
            var s = Surfaces[face * levels + level];
            s.AddRef();
            surface = s;
            return 0;
        }
    }
    /// <summary>Every matrix SetTransform was given, in order.</summary>
    public readonly List<Matrix4x4> Transforms = [];
    /// <summary>Every viewport SetViewport was given, in order.</summary>
    public readonly List<EnbDX8Viewport> Viewports = [];
    /// <summary>Every material SetMaterial was given, in order.</summary>
    public readonly List<EnbDX8Material> Materials = [];
    /// <summary>Every light SetLight was given, in order.</summary>
    public readonly List<EnbDX8Light> Lights = [];
    /// <summary>Every CreateTexture request (width, height, levels, usage, format, D3DPOOL), in order.</summary>
    public readonly List<(int Width, int Height, int Levels, uint Usage, uint Format, int Placement)> TextureRequests = [];
    /// <summary>The recorded call that throws instead of returning.</summary>
    public string? FaultOn { get; set; }
    private void Call(string text)
    {
        Calls.Add(text);
        if (text == FaultOn) throw new InvalidOperationException(text);
    }
    public void SetRenderState(uint state, uint value) { RenderStates[state] = value; Call($"SetRenderState {state:X} {value:X}"); }
    /// <summary>The render states as SetRenderState left them; GetRenderState reads them and is not recorded.</summary>
    public readonly uint[] RenderStates = new uint[256];
    public uint GetRenderState(uint state) => RenderStates[state];
    public void SetTextureStageState(int stage, uint type, uint value) => Call($"SetTextureStageState {stage} {type:X} {value:X}");
    public void SetTexture(int stage, IEnbDX8BaseTexture? texture) { BoundTextures[stage] = texture; Call($"SetTexture {stage}"); }
    /// <summary>The texture SetTexture last gave each stage.</summary>
    public readonly IEnbDX8BaseTexture?[] BoundTextures = new IEnbDX8BaseTexture?[8];
    public void SetMaterial(in EnbDX8Material material) { Materials.Add(material); Call("SetMaterial"); }
    public void SetLight(int index, in EnbDX8Light light) { Lights.Add(light); Call($"SetLight {index}"); }
    public void LightEnable(int index, bool enable) => Call($"LightEnable {index} {enable}");
    public void SetTransform(uint state, in Matrix4x4 matrix) { Transforms.Add(matrix); Call($"SetTransform {state:X}"); }
    /// <summary>The last matrix SetTransform was given for the state (identity before any), as a device keeps it.</summary>
    public Matrix4x4 GetTransform(uint state)
    {
        int index = Transforms.Count;
        for (int i = Calls.Count - 1; i >= 0; i--)
        {
            if (!Calls[i].StartsWith("SetTransform ", StringComparison.Ordinal)) continue;
            index--;
            if (Calls[i] == $"SetTransform {state:X}") return Transforms[index];
        }
        return Matrix4x4.Identity;
    }
    public void SetStreamSource(int stream, IEnbDX8VertexBuffer? buffer, int stride) => Call($"SetStreamSource {stream} {stride}");
    public void SetVertexShader(uint fvf) => Call($"SetVertexShader {fvf:X}");
    public void SetIndices(IEnbDX8IndexBuffer? buffer, int baseVertexIndex) => Call($"SetIndices {baseVertexIndex}");
    public void SetVertexShaderConstant(int register, ReadOnlySpan<Vector4> data)
    {
        data.CopyTo(VertexConstants.AsSpan(register));
        Call($"SetVertexShaderConstant {register} {data.Length}");
    }
    /// <summary>The vertex shader constants as SetVertexShaderConstant left them.</summary>
    public readonly Vector4[] VertexConstants = new Vector4[96];
    public void SetRenderTarget(IEnbDX8Surface target, IEnbDX8Surface? depthStencil) => Call("SetRenderTarget");
    public IEnbDX8Surface GetRenderTarget() => new Surface(0x15);
    public void SetPixelShader(uint handle) => Call($"SetPixelShader {handle:X}");
    public void SetPixelShaderConstant(int register, ReadOnlySpan<Vector4> data) => Call($"SetPixelShaderConstant {register} {data.Length}");
    public void DrawIndexedPrimitive(int type, int minIndex, int numVertices, int startIndex, int primitiveCount)
        => Call($"DrawIndexedPrimitive {type} {minIndex} {numVertices} {startIndex} {primitiveCount}");
    public int ValidateDevice() { Call("ValidateDevice"); return 0; }
    /// <summary>The last buffer create (kind "VB" / "IB", length, usage, FVF or format, D3DPOOL) and how many there were.</summary>
    public (string Kind, int Length, uint Usage, uint Format, int Pool) LastBufferCreate;
    public int BufferCreates;
    /// <summary>What the next buffer creates answer, in order; 0 once empty. A failure makes no buffer.</summary>
    public readonly Queue<int> BufferResults = new();
    private Buffer? MakeBuffer(int length, out int hr)
    {
        hr = BufferResults.Count > 0 ? BufferResults.Dequeue() : 0;
        if (hr < 0) return null;
        var b = new Buffer(length);
        Buffers.Add(b);
        return b;
    }
    public int CreateVertexBuffer(int length, uint usage, uint fvf, int pool, out IEnbDX8VertexBuffer? buffer) { BufferCreates++; LastBufferCreate = (("VB", length, usage, fvf, pool)); Call("CreateVertexBuffer"); buffer = MakeBuffer(length, out int hr); return hr; }
    public int CreateIndexBuffer(int length, uint usage, uint format, int pool, out IEnbDX8IndexBuffer? buffer) { BufferCreates++; LastBufferCreate = (("IB", length, usage, format, pool)); Call("CreateIndexBuffer"); buffer = MakeBuffer(length, out int hr); return hr; }
    /// <summary>What the next CreateTexture calls answer, in order; 0 once empty.</summary>
    public readonly Queue<int> TextureResults = new();
    public int CreateTexture(int width, int height, int levels, uint usage, uint format, int pool, out IEnbDX8Texture? texture)
    {
        TextureRequests.Add((width, height, levels, usage, format, pool));
        Call("CreateTexture");
        texture = null;
        int hr = TextureResults.Count > 0 ? TextureResults.Dequeue() : 0;
        if (hr < 0) return hr;
        var t = new Texture(width, height, levels, format);
        Textures.Add(t);
        texture = t;
        return 0;
    }
    /// <summary>Every texture CreateTexture made, in order.</summary>
    public readonly List<Texture> Textures = [];
    /// <summary>Every CreateVertexShader (declaration, function, usage), in order; the handles are 1, 2, ...</summary>
    public readonly List<(uint[] Declaration, byte[] Function, uint Usage)> VertexShaders = [];
    /// <summary>What the next CreateVertexShader calls answer, in order; 0 once empty. A failure gives handle 0.</summary>
    public readonly Queue<int> VertexShaderResults = new();
    public int CreateVertexShader(uint[] declaration, byte[] function, out uint handle, uint usage)
    {
        VertexShaders.Add((declaration, function, usage));
        Call("CreateVertexShader");
        int hr = VertexShaderResults.Count > 0 ? VertexShaderResults.Dequeue() : 0;
        handle = hr < 0 ? 0 : (uint)VertexShaders.Count;
        return hr;
    }
    /// <summary>Every CreatePixelShader function, in order; the handles are 1, 2, ...</summary>
    public readonly List<byte[]> PixelShaders = [];
    public uint CreatePixelShader(byte[] function) { PixelShaders.Add(function); Call("CreatePixelShader"); return (uint)PixelShaders.Count; }
    public void DeletePixelShader(uint handle) => Call($"DeletePixelShader {handle}");
    public void DeleteVertexShader(uint handle) => Call($"DeleteVertexShader {handle}");
    /// <summary>Every buffer CreateVertexBuffer / CreateIndexBuffer made, in order.</summary>
    public readonly List<Buffer> Buffers = [];
    public void SetViewport(in EnbDX8Viewport viewport) { Viewports.Add(viewport); Call("SetViewport"); }
    public void Clear(uint flags, uint color, float z, uint stencil) => Call($"Clear {flags:X} {color:X}");
    /// <summary>The depth-stencil surface's format GetDepthStencilSurface reports (0: no surface).</summary>
    public uint DepthStencilFormat { get; set; } = 0x4B;
    /// <summary>How many times GetDepthStencilSurface was called.</summary>
    public int DepthStencilQueries;
    public IEnbDX8Surface? GetDepthStencilSurface() { DepthStencilQueries++; return DepthStencilFormat == 0 ? null : new Surface(DepthStencilFormat); }
    /// <summary>Every CreateImageSurface request (width, height, D3DFORMAT), in order.</summary>
    public readonly List<(int Width, int Height, uint Format)> ImageSurfaceRequests = [];
    /// <summary>CreateImageSurface gives none.</summary>
    public bool NoImageSurfaces { get; set; }
    public IEnbDX8Surface? CreateImageSurface(int width, int height, uint format)
    {
        if (NoImageSurfaces) return null;
        ImageSurfaceRequests.Add((width, height, format));
        Call("CreateImageSurface");
        return new ByteSurface(width, height, format);
    }
    /// <summary>The surface GetBackBuffer gives (with a reference added), or null.</summary>
    public IEnbDX8Surface? BackBuffer { get; set; }
    public IEnbDX8Surface? GetBackBuffer(int backBuffer, int type)
    {
        Call($"GetBackBuffer {backBuffer} {type}");
        BackBuffer?.AddRef();
        return BackBuffer;
    }
    /// <summary>Records the call and copies the rect's rows (the source format's bytes a pixel) to the point.</summary>
    public int CopyRects(IEnbDX8Surface source, EnbD3DXRect rect, IEnbDX8Surface destination, int x, int y)
    {
        Call($"CopyRects {rect.Left} {rect.Top} {rect.Right} {rect.Bottom} {x} {y}");
        int n = ByteSurface.BytesPerPixel(source.GetDesc().Format);
        var from = source.LockRect(rect, 0x10, out int sp).Span;
        var to = destination.LockRect(new EnbD3DXRect(x, y, x + rect.Right - rect.Left, y + rect.Bottom - rect.Top), 0, out int dp).Span;
        for (int row = 0; row < rect.Bottom - rect.Top; row++)
            from.Slice(row * sp, (rect.Right - rect.Left) * n).CopyTo(to.Slice(row * dp, (rect.Right - rect.Left) * n));
        return 0;
    }
    /// <summary>A lockable surface over its own bytes: R8G8B8 (20) three bytes a pixel; R3G3B2, A8, P8, L8, A4L4 (27,
    /// 28, 41, 0x32, 52) one; the 16-bit formats (23..26, 29, 30, 40, 51) two; else four; the pitch the row's bytes plus
    /// <see cref="PitchPad"/>.</summary>
    internal sealed class ByteSurface(int width, int height, uint format, int pitchPad = 0) : IEnbDX8Surface
    {
        public static int BytesPerPixel(uint format) => format switch
        {
            20 => 3,
            27 or 28 or 41 or 0x32 or 52 => 1,
            23 or 24 or 25 or 26 or 29 or 30 or 40 or 51 => 2,
            _ => 4,
        };
        public readonly int PitchPad = pitchPad;
        public int Pitch => width * BytesPerPixel(format) + PitchPad;
        public readonly byte[] Bytes = new byte[(width * BytesPerPixel(format) + pitchPad) * Math.Max(1, height)];
        public int Locks, Unlocks, Refs = 1;
        public readonly List<uint> LockFlags = [];
        public EnbDX8SurfaceDesc GetDesc() => new() { Format = format, Width = width, Height = height };
        public void Release() => Refs--;
        public void AddRef() => Refs++;
        public Memory<byte> LockRect(EnbD3DXRect? rect, uint flags, out int pitch)
        {
            Locks++;
            LockFlags.Add(flags);
            pitch = Pitch;
            int at = rect is { } r ? r.Top * pitch + r.Left * BytesPerPixel(format) : 0;
            return Bytes.AsMemory(at);
        }
        public void UnlockRect() => Unlocks++;
    }
    internal sealed class Surface(uint format) : IEnbDX8Surface
    {
        public void AddRef() { }
        public Memory<byte> LockRect(EnbD3DXRect? rect, uint flags, out int pitch) => throw new NotSupportedException();
        public void UnlockRect() => throw new NotSupportedException();
        public EnbDX8SurfaceDesc GetDesc() => new() { Format = format };
        public void Release() { }
    }
    public void BeginScene() => Call("BeginScene");
    public void EndScene() => Call("EndScene");
    /// <summary>What Present returns (D3D_OK unless a test scripts a failure).</summary>
    public int PresentResult { get; set; }
    /// <summary>What the next TestCooperativeLevel calls return, in order; 0 once empty.</summary>
    public readonly Queue<int> CooperativeLevels = new();
    /// <summary>Every parameter block Reset was given, in order.</summary>
    public readonly List<EnbDX8PresentParameters> Resets = [];
    public int Present() { Call("Present"); return PresentResult; }
    public int TestCooperativeLevel() { Call("TestCooperativeLevel"); return CooperativeLevels.Count > 0 ? CooperativeLevels.Dequeue() : 0; }
    public int Reset(in EnbDX8PresentParameters parameters) { Call("Reset"); Resets.Add(parameters); return 0; }
    /// <summary>The D3DCAPS8 GetDeviceCaps reports.</summary>
    public EnbD3DCaps8 DeviceCaps { get; set; }
    /// <summary>When set, GetDeviceCaps reports what it gives (a wrapper's caps object, which in the product is filled
    /// from this same call) instead of DeviceCaps.</summary>
    public Func<EnbD3DCaps8>? CapsSource { get; set; }
    public EnbD3DCaps8 GetDeviceCaps() { Call("GetDeviceCaps"); return CapsSource?.Invoke() ?? DeviceCaps; }
    /// <summary>The D3D8 object GetDirect3D gives.</summary>
    public IEnbD3D8? Direct3D { get; set; } = new AllFormatsD3D8();
    /// <summary>A D3D8 object whose CheckDeviceFormat accepts every format.</summary>
    public sealed class AllFormatsD3D8 : IEnbD3D8
    {
        public uint Release() => 0;
        public int GetAdapterIdentifier(uint adapter, uint flags, ref EnbD3DAdapterIdentifier identifier) => 0;
        public bool CheckDeviceFormat(uint adapter, uint deviceType, uint adapterFormat, uint usage, uint resourceType, uint checkFormat) => true;
        public uint GetAdapterDisplayMode(uint adapter) => 22;
        public uint GetAdapterModeCount(uint adapter) => 0;
        public EnbD3DDisplayMode EnumAdapterModes(uint adapter, uint mode) => default;
        public bool CheckDepthStencilMatch(uint adapter, uint deviceType, uint adapterFormat, uint renderTargetFormat, uint depthStencilFormat) => false;
        public int GetDeviceCaps(uint adapter, uint deviceType, out EnbD3DCaps8 caps) { caps = default; return 0; }
        public int CreateDevice(uint adapter, uint deviceType, nint focusWindow, uint behaviorFlags, ref EnbDX8PresentParameters parameters, out IEnbDX8Device? device) { device = null; return unchecked((int)0x8876086A); }
    }
    public IEnbD3D8 GetDirect3D() { Call("GetDirect3D"); return Direct3D ?? throw new InvalidOperationException("no Direct3D set"); }
    /// <summary>The display mode Format GetDisplayMode reports.</summary>
    public uint DisplayModeFormat { get; set; }
    public uint GetDisplayModeFormat() { Call("GetDisplayMode"); return DisplayModeFormat; }

    internal sealed class Buffer(int length) : IEnbDX8VertexBuffer, IEnbDX8IndexBuffer
    {
        private readonly byte[] _bytes = new byte[length];
        public byte[] Bytes => _bytes;
        /// <summary>Every Lock (offset, size, flags), in order, and the Unlock count.</summary>
        public readonly List<(int Offset, int Size, uint Flags)> Locks = [];
        public int Unlocks;
        /// <summary>What Lock and Unlock answer (D3D_OK unless a test scripts a failure); a failed lock gives no bits.</summary>
        public int LockResult { get; set; }
        public int UnlockResult { get; set; }
        public int Lock(int offset, int size, out Span<byte> bits, uint flags)
        {
            Locks.Add((offset, size, flags));
            bits = LockResult < 0 ? default : _bytes.AsSpan(offset, size == 0 ? _bytes.Length - offset : size);
            return LockResult;
        }
        /// <summary>The locked bits, for a test that reads the buffer.</summary>
        public Span<byte> Lock(int offset, int size, uint flags)
        {
            Assert.Equal(0, Lock(offset, size, out var bits, flags));
            return bits;
        }
        public int Unlock() { Unlocks++; return UnlockResult; }
        /// <summary>The references: 1 at the create.</summary>
        public int Refs { get; private set; } = 1;
        public uint Release() => (uint)--Refs;
    }
    /// <summary>A texture with one 4-byte-a-pixel array per level (levels 0 = the full chain), pitch width * 4.</summary>
    internal sealed class Texture : IEnbDX8Texture
    {
        private readonly int _width, _height;
        private readonly uint _format;
        public readonly byte[][] Levels;

        public Texture(int width = 1, int height = 1, int levels = 1, uint format = 21)
        {
            _width = width; _height = height; _format = format;
            if (levels == 0) { levels = 1; for (int s = Math.Max(width, height); s > 1; s >>= 1) levels++; }
            Levels = [.. Enumerable.Range(0, levels).Select(l => new byte[Math.Max(1, width >> l) * Math.Max(1, height >> l) * 4])];
        }

        public int Refs = 1;
        public uint AddRef() => (uint)++Refs;
        public uint Release() => (uint)--Refs;
        public Span<byte> LockRect(int level) => Levels[level];
        public int Locks, Unlocks;
        /// <summary>AddRef minus Release over this texture's level surfaces.</summary>
        public int SurfaceRefs;
        public void UnlockRect(int level) => Unlocks++;
        public int GetLevelCount() => Levels.Length;
        public EnbDX8SurfaceDesc GetLevelDesc(int level)
            => new() { Format = _format, Width = Math.Max(1, _width >> level), Height = Math.Max(1, _height >> level) };
        public Memory<byte> LockRect(int level, out int pitch)
        {
            Locks++;
            pitch = Math.Max(1, _width >> level) * 4;
            return Levels[level];
        }
        /// <summary>The level's surface over the same bytes and pitch (one byte a pixel for L8 0x32, else four).</summary>
        public IEnbDX8Surface GetSurfaceLevel(int level) { SurfaceRefs++; return new LevelSurface(this, level); }
        public int Pitch(int level) => Math.Max(1, _width >> level) * 4;
        private sealed class LevelSurface(Texture owner, int level) : IEnbDX8Surface
        {
            public EnbDX8SurfaceDesc GetDesc() => owner.GetLevelDesc(level);
            public void Release() => owner.SurfaceRefs--;
            public void AddRef() => owner.SurfaceRefs++;
            public Memory<byte> LockRect(EnbD3DXRect? rect, uint flags, out int pitch)
            {
                pitch = owner.Pitch(level);
                int bpp = owner._format == 0x32 ? 1 : 4;
                int at = rect is { } r ? r.Top * pitch + r.Left * bpp : 0;
                return owner.Levels[level].AsMemory(at);
            }
            public void UnlockRect() { }
        }
    }
}
