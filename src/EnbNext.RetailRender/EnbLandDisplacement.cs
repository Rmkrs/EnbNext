using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Assets;

namespace EnbNext.RetailRender;

/// <summary>One 0x28-byte quad of the displacement object's array (+0x04), as 00468920 fills it: the bounds 00468BE0
/// writes (+0x00 the center, +0x0C the extent) and the four vertex indices (+0x18..+0x24).</summary>
public struct EnbLandDisplacementQuad
{
    public Vector3 Center;
    public Vector3 Extent;
    public uint Index0, Index1, Index2, Index3;
}

/// <summary>The terrain's displacement-mapping object: 0x90 bytes, vtable 00AE8974, made by 00466E70 at the end of the
/// LandClass setup 004691D0 into DAT_00BDC0D8 (each setup makes a new one; the previous one is not freed). Its device
/// branch runs only on a Matrox adapter with pixel shader 1.3 and the registry flag set.</summary>
public sealed partial class EnbLandDisplacement
{
    /// <summary>00B71848: the key 00468120 reads under HKLM.</summary>
    public const string RegistryPath = @"Software\Westwood Studios\Earth and Beyond\Render\DMap";

    /// <summary>00B71650: the vs_1_1 text 00467E40 assembles (326 characters and its 0), read at run time from the
    /// installed client.exe and checked by sha256.</summary>
    public const uint ShaderTextVa = 0x00B71650;
    private const int ShaderTextLength = 327;
    private const string ShaderTextSha256 = "e45caf9877613f304add6ea6e4f17889145bebc02c87d60ce760b2e388a31adb";

    /// <summary>00467E40's vertex shader declaration (the locals from ESP+8): D3DVSD_CONST(0, 4) with its 16 dwords,
    /// D3DVSD_STREAM(0), v0 FLOAT3, v3 FLOAT4, v7 FLOAT4, v8 FLOAT2, D3DVSD_END.</summary>
    public static readonly uint[] ShaderDeclaration =
    [
        0x88000000, 0x7FF4614D, 0x7FF86F72, 0x7FF47845, 0x7FD02E31, 0x7FFF0001, 1, 0x11, 0, 0x7FFF0002, 0x7FFE0001, 4, 0,
        0xFFF4614D, 0xFFF86F72, 0xFFF47845, 0xFFD02E31, 0x20000000, 0x40020000, 0x40030003, 0x40030007, 0x40010008, 0xFFFFFFFF,
    ];

    /// <summary>DAT_00BDC0D8.</summary>
    public static EnbLandDisplacement? Current;

    /// <summary>DAT_00C00660 / the call count 00C006AC as the constructor's wrapper reaches them (the destructor
    /// 00466D40 uses the same globals).</summary>
    private readonly EnbDX8Wrapper dx8;

    /// <summary>Set once the scalar deleting destructor freed the object (FreeMemory).</summary>
    public bool Freed { get; private set; }

    /// <summary>00466F10 (called by the LandClass destructor 0046A480 through thunk 00408D0A): with DAT_00BDC0D8 set,
    /// its vt+0(1); then DAT_00BDC0D8 = 0.</summary>
    public static void DestroyCurrent()
    {
        Current?.ScalarDeletingDestructor(1);
        Current = null;
    }

    /// <summary>vt+0 = 00466D40 (thunk 004183A9), the scalar deleting destructor: the vtable 00AE8974; with +0x10 set: +0x30
    /// and +0x34 each released through their IUnknown vt+8 (Release) and zeroed when set, the vertex shader +0x2C deleted
    /// through device vt+0x138 (DeleteVertexShader) with the call count + 1 and zeroed when set, FreeMemory(+4) and +4 = 0;
    /// then FreeMemory(this) when (flags &amp; 1). The buffers +0x24 / +0x28 are not released.</summary>
    public void ScalarDeletingDestructor(byte flags)
    {
        if (Enabled)
        {
            DisplacementTexture?.Release();
            DisplacementTexture = null;
            HeightTexture?.Release();
            HeightTexture = null;
            if (VertexShader != 0)
            {
                dx8.Device.DeleteVertexShader(VertexShader);
                dx8.CountDeviceCall();
                VertexShader = 0;
            }
            Quads = null;
        }
        if ((flags & 1) != 0) Freed = true;
    }

    /// <summary>+0x04: the quad array 00468920 allocates (0 without the device branch).</summary>
    public EnbLandDisplacementQuad[]? Quads;
    /// <summary>+0x08: the quad count, (+0x14 - 1)^2.</summary>
    public int QuadCount;
    /// <summary>+0x0C: 1.</summary>
    public int Field0C;
    /// <summary>+0x10: DisplacementMappingEnabled, then the device gate's result.</summary>
    public bool Enabled;
    /// <summary>+0x11: 1, cleared when the gate fails.</summary>
    public bool Active;
    /// <summary>+0x12: 0.</summary>
    public bool Field12;
    /// <summary>+0x14: BaseTessellationSize (0x10).</summary>
    public int BaseTessellationSize;
    /// <summary>+0x18: DisplacementMapSize (0x100).</summary>
    public int DisplacementMapSize;
    /// <summary>+0x1C: the land's height field (LandClass +0x90).</summary>
    public EnbLandHeightField? HeightField;
    /// <summary>+0x20: TessellationRate (80000.0f, 0x479C4000).</summary>
    public float TessellationRate;
    /// <summary>+0x24: the 0x34-byte vertex buffer of 00467A50.</summary>
    public IEnbDX8VertexBuffer? VertexBuffer;
    /// <summary>+0x28: the 16-bit index buffer of 00467A50.</summary>
    public IEnbDX8IndexBuffer? IndexBuffer;
    /// <summary>+0x2C: the vertex shader handle of 00467E40.</summary>
    public uint VertexShader;
    /// <summary>+0x30: the 0x102B0001-format texture of the device branch.</summary>
    public IEnbDX8Texture? DisplacementTexture;
    /// <summary>+0x34: the L8 texture of the device branch.</summary>
    public IEnbDX8Texture? HeightTexture;
    /// <summary>+0x38: the index count, (6n - 6)(n - 1).</summary>
    public int IndexCount;
    /// <summary>+0x3C: the vertex count, n * n.</summary>
    public int VertexCount;

    /// <summary>00466E70(heightField, xDetailScale, yDetailScale): AllocateMemory(0x90), 00466BE0 on it, the result into
    /// DAT_00BDC0D8.</summary>
    public static void Create(EnbDX8Wrapper dx8, EnbLandHeightField? heightField, float xDetailScale, float yDetailScale)
        => Current = new EnbLandDisplacement(dx8, heightField, xDetailScale, yDetailScale);

    /// <summary>00466BE0 (from its asm): +4 = 0, +0x10 = 0, +0x11 = 1, +0x12 = 0, +0x1C = the height field, +0x20 =
    /// 80000.0f, +0x30 = +0x34 = 0, vtable 00AE8974; 00468120 reads the registry; +0x10 stays set only when it was set,
    /// the adapter's VendorId (00BFFC40) is 0x102B and the caps' PixelShaderVersion (+0x12C) has 0x100 in its 0xFF00 bits
    /// and 3 in its low byte; +0xC = 1. With +0x10: device vt+0x50 CreateTexture(+0x18, +0x18, 0, 0, 0x102B0001, 0) into
    /// +0x30 (result not looked at) and EnbDX8CallCount + 1; D3DXCreateTexture 008E3FAA(+0x18, +0x18, 0, 0, L8 0x32,
    /// pool 1) into +0x34 (a failure goes to 00921140, which only formats the error text); 004677B0(+0x1C), 00467910,
    /// 00467A50(xDetailScale, yDetailScale), 00467E40. Otherwise +0x11 = 0.</summary>
    private EnbLandDisplacement(EnbDX8Wrapper dx8, EnbLandHeightField? heightField, float xDetailScale, float yDetailScale)
    {
        this.dx8 = dx8;
        Quads = null;
        Enabled = false;
        Active = true;
        Field12 = false;
        HeightField = heightField;
        TessellationRate = 80000f;
        DisplacementTexture = null;
        HeightTexture = null;
        ReadRegistry();
        uint pixelShader = dx8.Caps!.PixelShaderVersion;
        Enabled = Enabled && dx8.AdapterIdentifier.VendorId == 0x102B && (pixelShader & 0xFF00) == 0x100 && (byte)pixelShader == 3;
        Field0C = 1;
        if (!Enabled)
        {
            Active = false;
            return;
        }
        var device = dx8.Device;
        device.CreateTexture(DisplacementMapSize, DisplacementMapSize, 0, 0, 0x102B0001, 0, out var displacementTexture);
        DisplacementTexture = displacementTexture;
        dx8.CountDeviceCall();
        EnbD3DX.CreateTexture(device, (uint)DisplacementMapSize, (uint)DisplacementMapSize, 0, 0, 0x32, 1, out var heightTexture);
        HeightTexture = heightTexture;
        FillHeightTexture(HeightField);
        CopyLevels();
        BuildBuffers(device, xDetailScale, yDetailScale);
        CreateShader(dx8);
    }

    /// <summary>004677B0(heightField) (from its asm): +0x34 level 0's desc (vt+0x38); scale = (float)field +0x20 /
    /// width (FILD, FIDIV, FSTP float); level 0 locked (vt+0x40, flags 0); each row y and column x (width then height
    /// of the desc) gets the low byte of 00466140(ftol((float)x * scale), ftol((float)y * scale)) at pitch * y + x;
    /// unlocked (vt+0x44); then D3DXFilterTexture 008E4435(+0x34, no palette, level 0, filter 5).</summary>
    private void FillHeightTexture(EnbLandHeightField? field)
    {
        var texture = HeightTexture!;
        var desc = texture.GetLevelDesc(0);
        float scale = (float)(int)field!.Size / (float)desc.Width;
        var bits = texture.LockRect(0, out int pitch).Span;
        uint height = (uint)desc.Height, width = (uint)desc.Width;
        for (uint y = 0; y < height; y++)
        {
            uint row = (uint)(long)((float)y * scale);
            for (uint x = 0; x < width; x++)
            {
                uint column = (uint)(long)((float)x * scale);
                bits[(int)((uint)pitch * y + x)] = field.LowByteAt(column, row);
            }
        }
        texture.UnlockRect(0);
        EnbD3DXSurface.FilterTexture(texture, null, 0, 5);
    }

    /// <summary>00467910 (from its asm): for each level of +0x34 (vt+0x34): its desc (vt+0x38), +0x34 then +0x30 locked
    /// at the level (vt+0x40, flags 0), the desc's width x height bytes copied row by row at each pitch, +0x30 then
    /// +0x34 unlocked (vt+0x44).</summary>
    private void CopyLevels()
    {
        var source = HeightTexture!;
        var target = DisplacementTexture!;
        int levels = source.GetLevelCount();
        for (int level = 0; level < levels; level++)
        {
            var desc = source.GetLevelDesc(level);
            var from = source.LockRect(level, out int fromPitch).Span;
            var to = target.LockRect(level, out int toPitch).Span;
            for (uint y = 0; y < (uint)desc.Height; y++)
                for (uint x = 0; x < (uint)desc.Width; x++)
                    to[(int)((uint)toPitch * y + x)] = from[(int)((uint)fromPitch * y + x)];
            target.UnlockRect(level);
            source.UnlockRect(level);
        }
    }

    /// <summary>00467A50(xDetailScale, yDetailScale) (from its asm), n = +0x14: +0x38 = (6n - 6)(n - 1), +0x3C = n * n;
    /// device vt+0x60 CreateIndexBuffer(+0x38 * 2, 0x308, INDEX16 0x65, pool 0) into +0x28, locked whole (vt+0x2C) and
    /// filled per row r and column c from 1 with the 16-bit indices ((r-1)n + c, rn + c - 1, (r-1)n + c - 1, rn + c, rn
    /// + c - 1, (r-1)n + c), unlocked; device vt+0x5C CreateVertexBuffer(+0x3C * 0x34, 0x308, FVF 0, pool 0) into
    /// +0x24, locked whole; d = (float)n - 1.0f; per row y: v = y / d, per column x: u = x / d, the 13 floats (u - 0.5,
    /// v - 0.5, 0, 0, 0, 1, 0, u, v, 1, 1, u * xDetailScale, v * yDetailScale), all in float; unlocked; the quad array
    /// freed, then 00468920. No result of the device or buffer calls is tested.</summary>
    private void BuildBuffers(IEnbDX8Device device, float xDetailScale, float yDetailScale)
    {
        uint n = (uint)BaseTessellationSize;
        IndexCount = (int)((n * 6 - 6) * (n - 1));
        VertexCount = (int)(n * n);
        device.CreateIndexBuffer(IndexCount * 2, 0x308, 0x65, 0, out IndexBuffer);
        IndexBuffer!.Lock(0, IndexCount * 2, out var indexBits, 0);
        var indices = MemoryMarshal.Cast<byte, ushort>(indexBits);
        int at = 0;
        ushort n16 = (ushort)n;
        for (uint r = 1; r < n; r++)
        {
            for (uint c = 1; c < n; c++)
            {
                ushort r16 = (ushort)r, c16 = (ushort)c;
                indices[at++] = (ushort)((ushort)(r16 - 1) * n16 + c16);
                indices[at++] = (ushort)(c16 + r16 * n16 - 1);
                indices[at++] = (ushort)(c16 + (ushort)(r16 - 1) * n16 - 1);
                indices[at++] = (ushort)(r16 * n16 + c16);
                indices[at++] = (ushort)(c16 + r16 * n16 - 1);
                indices[at++] = (ushort)((ushort)(r16 - 1) * n16 + c16);
            }
        }
        IndexBuffer.Unlock();

        device.CreateVertexBuffer(VertexCount * 0x34, 0x308, 0, 0, out VertexBuffer);
        VertexBuffer!.Lock(0, VertexCount * 0x34, out var vertexBits, 0);
        var vertices = MemoryMarshal.Cast<byte, float>(vertexBits);
        float d = (float)(long)n - 1.0f;
        int o = 0;
        for (uint y = 0; y < n; y++)
        {
            float v = (float)(long)y / d;
            float vCentered = v - 0.5f;
            float vDetail = v * yDetailScale;
            for (uint x = 0; x < n; x++)
            {
                float u = (float)(long)x / d;
                vertices[o + 0] = u - 0.5f;
                vertices[o + 1] = vCentered;
                vertices[o + 2] = 0f;
                vertices[o + 3] = 0f;
                vertices[o + 4] = 0f;
                vertices[o + 5] = 1f;
                vertices[o + 6] = 0f;
                vertices[o + 7] = u;
                vertices[o + 8] = v;
                vertices[o + 9] = 1f;
                vertices[o + 10] = 1f;
                vertices[o + 11] = u * xDetailScale;
                vertices[o + 12] = vDetail;
                o += 13;
            }
        }
        VertexBuffer.Unlock();
        Quads = null;
        BuildQuads();
    }

    /// <summary>00468920 (from its asm), n = +0x14: the quad array freed, +0x08 = (n - 1)^2 and an array of that many
    /// 0x28-byte quads; per row r and column c from 1 the indices ((r-1)n + c - 1, rn + c - 1, (r-1)n + c, rn + c), each
    /// 16-bit; the vertex buffer locked whole (vt+0x2C); per quad its four corners' positions (+0, +4, +8 of each
    /// 0x34-byte vertex) as points 0..3 and the same with z + 1.0f (00AE7240) as points 4..7, then 00468BE0(quad,
    /// points); unlocked.</summary>
    private void BuildQuads()
    {
        uint n = (uint)BaseTessellationSize;
        QuadCount = (int)((n - 1) * (n - 1));
        var quads = new EnbLandDisplacementQuad[Math.Max(0, QuadCount)];
        Quads = quads;
        int k = 0;
        ushort n16 = (ushort)n;
        for (uint r = 1; r < n; r++)
        {
            for (uint c = 1; c < n; c++)
            {
                ushort r16 = (ushort)r;
                quads[k].Index0 = (uint)(ushort)((ushort)(n16 * (ushort)(r16 - 1)) + c - 1);
                quads[k].Index1 = (uint)(ushort)((ushort)(n16 * r16) + c - 1);
                quads[k].Index2 = (uint)(ushort)((ushort)(n16 * (ushort)(r16 - 1)) + c);
                quads[k].Index3 = (uint)(ushort)((ushort)(n16 * r16) + c);
                k++;
            }
        }
        VertexBuffer!.Lock(0, VertexCount * 0x34, out var bits, 0);
        var vertices = MemoryMarshal.Cast<byte, float>(bits);
        Span<Vector3> points = stackalloc Vector3[8];
        for (int q = 0; q < QuadCount; q++)
        {
            for (int corner = 0; corner < 4; corner++)
            {
                uint index = corner switch { 0 => quads[q].Index0, 1 => quads[q].Index1, 2 => quads[q].Index2, _ => quads[q].Index3 };
                int v = (int)index * 13;
                float x = vertices[v], y = vertices[v + 1], z = vertices[v + 2];
                points[corner] = new Vector3(x, y, z);
                points[corner + 4] = new Vector3(x, y, z + 1.0f);
            }
            Bounds(ref quads[q], points);
        }
        VertexBuffer.Unlock();
    }

    /// <summary>00468BE0(quad, points) (from its asm): min / max of the 8 points per axis starting from point 0
    /// (a minimum taken only when strictly greater, FCOM C0|C3; a maximum taken when not greater or equal, FCOM C0, so
    /// an unordered point is taken); center = (max - min) * 0.5f + min, extent = |center - min|, each in float.</summary>
    public static void Bounds(ref EnbLandDisplacementQuad quad, ReadOnlySpan<Vector3> points)
    {
        float minX = points[0].X, maxX = minX, minY = points[0].Y, maxY = minY, minZ = points[0].Z, maxZ = minZ;
        for (int i = 1; i < 8; i++)
        {
            var p = points[i];
            if (minX > p.X) minX = p.X;
            if (!(maxX >= p.X)) maxX = p.X;
            if (minY > p.Y) minY = p.Y;
            if (!(maxY >= p.Y)) maxY = p.Y;
            if (minZ > p.Z) minZ = p.Z;
            if (!(maxZ >= p.Z)) maxZ = p.Z;
        }
        float cx = (maxX - minX) * 0.5f + minX;
        float cy = (maxY - minY) * 0.5f + minY;
        float cz = (maxZ - minZ) * 0.5f + minZ;
        quad.Center = new Vector3(cx, cy, cz);
        quad.Extent = new Vector3(MathF.Abs(cx - minX), MathF.Abs(cy - minY), MathF.Abs(cz - minZ));
    }

    /// <summary>00467E40 (from its asm): D3DXAssembleShader 008E89DB(00B71650, strlen, flags 0, no constants, &amp;shader,
    /// &amp;errors); a failure sends the errors' text to OutputDebugStringA; device vt+0x12C CreateVertexShader(the
    /// declaration, the shader's tokens, &amp;+0x2C, usage 0); the shader buffer released (the errors buffer is not).
    /// Nothing tests the result: a failed assembly leaves the slot 0, and the GetBufferPointer call through it faults
    /// as retail's does.</summary>
    private void CreateShader(EnbDX8Wrapper dx8)
    {
        var modules = dx8.SystemModules!;
        byte[] text = ShaderText;
        var shader = new EnbD3DXBufferSlot();
        var errors = new EnbD3DXBufferSlot();
        int hr = EnbD3DXAssemble.AssembleShader(modules, text, text.Length, 0, null, shader, errors);
        if (hr != 0 && errors.Value?.GetBufferPointer() is { } message)
            System.Diagnostics.Debug.Write(System.Text.Encoding.Latin1.GetString(message).TrimEnd('\0'));
        var function = shader.Value!.GetBufferPointer()!;
        dx8.Device.CreateVertexShader(ShaderDeclaration, function, out uint handle, 0);
        VertexShader = handle;
        shader.Value!.Release();
    }

    private static byte[]? s_shaderText;

    /// <summary>The 326 characters at 00B71650 of the installed client.exe (without the 0).</summary>
    public static byte[] ShaderText => LazyInitializer.EnsureInitialized(ref s_shaderText, static () => LoadShaderText(
        EnbInstalledAssetLocator.TryLocate()?.ClientExecutablePath
        ?? throw new InvalidOperationException("00467E40: no installed client.exe to read the shader text 00B71650 from")));

    private static byte[] LoadShaderText(string clientExecutablePath)
        => EnbClientImage.Read(clientExecutablePath, ShaderTextVa, ShaderTextLength, ShaderTextSha256, "the shader text")[..^1];

    /// <summary>00468120: the registry wrapper over RegistryPath with create (009D1580); not open: +0x10 = 1, +0x14 =
    /// 0x10, +0x18 = 0x100, +0x20 = 80000.0f; open: +0x10 = DisplacementMappingEnabled (1) != 0, +0x14 =
    /// BaseTessellationSize (0x10), +0x18 = DisplacementMapSize (0x100), +0x20 = (float)TessellationRate (80000) (009D16A0
    /// each); then the wrapper's destructor 009D1680.</summary>
    private void ReadRegistry()
    {
        var registry = new EnbRegistryClass(RegistryPath, true);
        if (!registry.IsValid)
        {
            Enabled = true;
            BaseTessellationSize = 0x10;
            DisplacementMapSize = 0x100;
            TessellationRate = 80000f;
        }
        else
        {
            Enabled = registry.GetInt("DisplacementMappingEnabled", 1) != 0;
            BaseTessellationSize = registry.GetInt("BaseTessellationSize", 0x10);
            DisplacementMapSize = registry.GetInt("DisplacementMapSize", 0x100);
            TessellationRate = registry.GetInt("TessellationRate", 80000);
        }
        registry.Close();
    }
}
