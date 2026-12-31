using System.Buffers.Binary;

namespace EnbNext.RetailRender;

/// <summary>The 0x30-byte light block 0046D900 copies into LandClass +0x198..+0x1C4: +0x00..+0x08 the light colour,
/// +0x0C..+0x14 the light direction, +0x18 the sun angle, +0x1C its half spread, +0x20..+0x28 the ambient colour, +0x2C
/// the byte that turns the lit tables on.</summary>
public record struct EnbLandLightBlock
{
    public float Color0, Color1, Color2;
    public float Direction0, Direction1, Direction2;
    public float Angle, Spread;
    public float Ambient0, Ambient1, Ambient2;
    public bool Lit;
}

public sealed partial class EnbLandClass
{
    // 00AE8734 (65535.0f) and 00AE97FC (pi / 2 as a float).
    private static readonly float Ushort65535 = BitConverter.Int32BitsToSingle(0x477FFF00);
    private static readonly float HalfPi = BitConverter.Int32BitsToSingle(0x3FC90FDB);

    /// <summary>0046D900(block) (thiscall, from its decompile in ms6d1): with a lightmap thread at +0x194 the wait on it
    /// (WaitForSingleObject INFINITE) and +0x194 = 0; the 0x30-byte block into +0x198..+0x1C0 and the byte +0x1C4;
    /// 0046C730; the rect +0x1C8 / +0x1CC = 0 and +0x1D0 / +0x1D4 = the height field size (+0x20); 0046CAE0; 0046D410;
    /// 0046D6B0(+0x1C8, +0x1D0); +0x8C + 1; the byte +0x48 of the texture +0x118[+0x138] = 0; +0x138 ^= 1; +0x137 ^= 1.</summary>
    public void Relight(in EnbLandLightBlock block)
    {
        WaitLightmapThread();
        CopyLightBlock(block);
        BuildSunColours();
        Field1C8[0] = 0;
        Field1C8[1] = 0;
        uint size = HeightField!.Size;
        Field1C8[2] = size;
        Field1C8[3] = size;
        ShadeRect();
        ModulateColorMap();
        UploadRect((int)Field1C8[0], (int)Field1C8[1], (int)Field1C8[2], (int)Field1C8[3]);
        Field8C++;
        Textures118[Field138 ? 1 : 0]!.RecoveryRegistered = false;
        Field138 = !Field138;
        Field137 = !Field137;
    }

    /// <summary>004744C0(block) (thiscall, RET 4), the block's assignment: the eleven dwords into +0x198..+0x1C0 and the
    /// byte +0x2C into +0x1C4 (0046D900 does the same copy inline).</summary>
    public void CopyLightBlock(in EnbLandLightBlock block)
    {
        Field198[0] = block.Color0;
        Field198[1] = block.Color1;
        Field198[2] = block.Color2;
        Field1A4 = block.Direction0;
        Field1A8 = block.Direction1;
        Field1AC = block.Direction2;
        Field1B0 = block.Angle;
        Field1B4 = block.Spread;
        Field1B8 = block.Ambient0;
        Field1BC = block.Ambient1;
        Field1C0 = block.Ambient2;
        Field1C4 = block.Lit;
    }

    /// <summary>0046DA70(block) (thiscall, the "Land::Update_Lightmap_ManualThread" scope 00B719A8; from its decompile in
    /// ms6d1), the relight spread over frames, LIGHTMAP_CHUNK (+0x13C) squares a call. n = the field size (+0x20). The
    /// lightmap thread +0x194 waited on and cleared. When the byte +0x48 of +0x118[+0x137] is 0 (the previous upload is
    /// done): with the row +0x1DC at n (a pass finished) the pass is closed (+0x8C + 1, the byte +0x48 of +0x118[+0x138] =
    /// 0, +0x138 and +0x137 toggled, +0x1DC = +0x1D8 = 0) and the new block taken (copied inline into +0x198..+0x1C4) with
    /// 0046C730; otherwise the square (+0x1D8, +0x1DC) .. (+0x1D8 + chunk, +0x1DC + chunk) goes through 0046CAE0,
    /// 0046D410 and 0046D6B0 and +0x1D8 advances by the chunk, wrapping to 0 with +0x1DC + chunk at n. When the byte is
    /// set: the wait again, 004744C0(block), 0046C730 and the whole field as 0046D900 does it (rect, shade, modulate,
    /// upload, +0x8C + 1, +0x48 = 0, the toggles). The profiler scope (DAT_00C40488) is not ported.</summary>
    public void UpdateLightmapManual(in EnbLandLightBlock block)
    {
        uint n = HeightField!.Size;
        WaitLightmapThread();
        if (!Textures118[Field137 ? 1 : 0]!.RecoveryRegistered)
        {
            if (Field1C8[5] == n)
            {
                Field8C++;
                Textures118[Field138 ? 1 : 0]!.RecoveryRegistered = false;
                Field138 = !Field138;
                Field137 = !Field137;
                Field1C8[5] = 0;
                Field1C8[4] = 0;
                CopyLightBlock(block);
                BuildSunColours();
            }
            else
            {
                uint chunk = (uint)LightmapChunk;
                Field1C8[0] = Field1C8[4];
                Field1C8[1] = Field1C8[5];
                Field1C8[3] = Field1C8[5] + chunk;
                Field1C8[2] = chunk + Field1C8[4];
                ShadeRect();
                ModulateColorMap();
                UploadRect((int)Field1C8[0], (int)Field1C8[1], (int)Field1C8[2], (int)Field1C8[3]);
                uint x = Field1C8[4] + chunk;
                Field1C8[4] = x;
                if (x == n)
                {
                    Field1C8[4] = 0;
                    Field1C8[5] += chunk;
                }
            }
            return;
        }
        WaitLightmapThread();
        CopyLightBlock(block);
        BuildSunColours();
        Field1C8[0] = 0;
        Field1C8[1] = 0;
        uint size = HeightField.Size;
        Field1C8[2] = size;
        Field1C8[3] = size;
        ShadeRect();
        ModulateColorMap();
        UploadRect((int)Field1C8[0], (int)Field1C8[1], (int)Field1C8[2], (int)Field1C8[3]);
        Field8C++;
        Textures118[Field138 ? 1 : 0]!.RecoveryRegistered = false;
        Field138 = !Field138;
        Field137 = !Field137;
    }

    /// <summary>0046DDD0(block) (thiscall, RET 4), the relight run on the lightmap thread. n = the field size (+0x20).
    /// When the byte +0x48 of +0x118[+0x137] is set: the wait on +0x194 (INFINITE) and +0x194 = 0, 004744C0(block),
    /// 0046C730, the rect +0x1C8 / +0x1CC = 0 and +0x1D0 / +0x1D4 = n, 0046CAE0, 0046D410, 0046D6B0(+0x1C8, +0x1D0),
    /// +0x8C + 1, the byte +0x48 of +0x118[+0x138] = 0, +0x138 and +0x137 toggled. Otherwise, with the byte +0x1E0 clear
    /// (the compute phase): when +0x194 is 0 the block copied inline into +0x198..+0x1C4, 0046C730, the rect as above and
    /// CreateThread(null, 0, 0040C39C -> 0046D880, this, 0, null) into +0x194; then WaitForSingleObject(+0x194, 0) == 0
    /// (the thread has ended) gives +0x194 = 0 and +0x1E0 = 1. With +0x1E0 set (the upload phase): with the row +0x1DC at
    /// n the pass is closed (+0x8C + 1, +0x48 of +0x118[+0x138] = 0, the toggles, +0x1DC = +0x1D8 = 0, +0x1E0 = 0);
    /// otherwise 0046D6B0((+0x1D8, +0x1DC), (+0x1D8 + chunk, +0x1DC + chunk)) and +0x1D8 advances by the chunk (+0x13C),
    /// wrapping to 0 with +0x1DC + chunk at n. CreateThread is a System.Threading.Thread, WaitForSingleObject a Join
    /// (Join(0) for the zero timeout).</summary>
    public void UpdateLightmap(in EnbLandLightBlock block)
    {
        if (!Field1E0 && LightmapThread is null && _failedLight == block) return;
        if (Textures118[Field137 ? 1 : 0]!.RecoveryRegistered)
        {
            WaitLightmapThread();
            CopyLightBlock(block);
            BuildSunColours();
            Field1C8[0] = 0;
            Field1C8[1] = 0;
            uint size = HeightField!.Size;
            Field1C8[2] = size;
            Field1C8[3] = size;
            ShadeRect();
            ModulateColorMap();
            UploadRect((int)Field1C8[0], (int)Field1C8[1], (int)Field1C8[2], (int)Field1C8[3]);
            Field8C++;
            Textures118[Field138 ? 1 : 0]!.RecoveryRegistered = false;
            Field138 = !Field138;
            Field137 = !Field137;
            return;
        }
        if (!Field1E0)
        {
            if (LightmapThread is null)
            {
                CopyLightBlock(block);
                BuildSunColours();
                Field1C8[0] = 0;
                Field1C8[1] = 0;
                uint size = HeightField!.Size;
                Field1C8[2] = size;
                Field1C8[3] = size;
                var thread = new System.Threading.Thread(LightmapThreadStart) { IsBackground = true, Name = "LandClass lightmap 0046D880" };
                thread.Start(this);
                LightmapThread = thread;
                _threadLight = block;
            }
            if (LightmapThread!.Join(0))
            {
                LightmapThread = null;
                if (_lightmapFault is { } fault)
                {
                    // The land keeps the colours it shows, and is not lit again until the light is another one.
                    _lightmapFault = null;
                    _failedLight = _threadLight;
                    if (!_lightmapFaultTold) EnbNext.Assets.EnbThreadFaults.Tell("the light of a planet's land", fault);
                    _lightmapFaultTold = true;
                    return;
                }
                Field1E0 = true;
            }
            return;
        }
        uint row = Field1C8[5];
        uint n = HeightField!.Size;
        if (row == n)
        {
            Field8C++;
            Textures118[Field138 ? 1 : 0]!.RecoveryRegistered = false;
            Field138 = !Field138;
            Field137 = !Field137;
            Field1C8[5] = 0;
            Field1C8[4] = 0;
            Field1E0 = false;
            return;
        }
        uint x0 = Field1C8[4];
        uint chunk = (uint)LightmapChunk;
        uint x1 = x0 + chunk;
        uint y1 = chunk + row;
        UploadRect((int)x0, (int)row, (int)x1, (int)y1);
        uint x = Field1C8[4] + (uint)LightmapChunk;
        Field1C8[4] = x;
        if (x == n)
        {
            Field1C8[4] = 0;
            Field1C8[5] += (uint)LightmapChunk;
        }
    }

    /// <summary>0046D880(land) (cdecl, the thread procedure behind the thunk 0040C39C): 0046CAE0 then 0046D410 on the
    /// land.</summary>
    public static void LightmapThreadProc(object? land)
    {
        var self = (EnbLandClass)land!;
        self.ShadeRect();
        self.ModulateColorMap();
    }

    // Not retail's: what 0046D880 threw on its thread, where it would end the process. It is read when the thread has been joined.
    private Exception? _lightmapFault;
    private bool _lightmapFaultTold;
    // The light the thread was started with, and the one it failed with: the same would fail again at every call.
    private EnbLandLightBlock _threadLight;
    private EnbLandLightBlock? _failedLight;

    private static void LightmapThreadStart(object? land)
    {
        try { LightmapThreadProc(land); }
        catch (Exception fault) { ((EnbLandClass)land!)._lightmapFault = fault; }
    }

    // The +0x194 wait of 0046D900 / 0046DA70: WaitForSingleObject(INFINITE), then +0x194 = 0.
    private void WaitLightmapThread()
    {
        if (LightmapThread is { } thread)
        {
            thread.Join();
            LightmapThread = null;
            _lightmapFault = null; // who waits here makes all of it again
        }
    }

    /// <summary>0046C730 (fastcall): +0xE00 = the ambient +0x1B8 / +0x1BC / +0x1C0 packed (alpha 0). With +0x1C4 set: K =
    /// 65535.0f / (pi / 2) (00AE8734 FDIV 00AE97FC); +0xE04 = +0x1A4 &lt; 0 (unordered too); lo = +0x1B0 - +0x1B4 and hi
    /// = +0x1B0 + +0x1B4, each clamped to [0, pi / 2] (below 0 or unordered: 0, above: pi / 2); +0xDFC = __ftol(lo * K)
    /// and +0xDFE = __ftol(hi * K) (the low words); +0xE08 = 1.0 (double 00AE9AA0) / (c + c) with c = ceil(K * +0x1B4)
    /// (00A27827). Then for each of the 0x100 +0x1FC entries (x, y, z): d = (x * +0x1A4 + z * +0x1AC) + +0x1A8 * y; d
    /// above 0: (d * +0x198, d * +0x19C, d * +0x1A0) packed into +0xE0C[i], else 0 packed. The pack is the inline one
    /// (FLDCW with 0xC00 set): each component times 255.0f, chopped by FISTP, a &lt;&lt; 24 | r &lt;&lt; 16 | g &lt;&lt;
    /// 8 | b. Every step at 24-bit precision.</summary>
    public void BuildSunColours()
    {
        FieldE00 = PackChop(Field1B8, Field1BC, Field1C0);
        if (!Field1C4) return;
        float k = Ushort65535 / HalfPi;
        float v = Field1B0;
        FieldE04 = !(Field1A4 >= 0f);
        float lo = ClampAngle(v - Field1B4);
        float hi = ClampAngle(v + Field1B4);
        FieldDFC = (ushort)EnbX87.Ftol(lo * k);
        FieldDFE = (ushort)EnbX87.Ftol(hi * k);
        float spread = k * Field1B4;
        double c = EnbX87.CrtCeil(spread);
        FieldE08 = (float)(1.0 / (c + c));
        for (int i = 0; i < 0x100; i++)
        {
            float x = Field1FC[i * 3], y = Field1FC[i * 3 + 1], z = Field1FC[i * 3 + 2];
            float d = x * Field1A4 + z * Field1AC;
            d += Field1A8 * y;
            float r = 0f, g = 0f, b = 0f;
            if (d > 0f)
            {
                r = d * Field198[0];
                g = d * Field198[1];
                b = d * Field198[2];
            }
            FieldE0C[i] = PackChop(r, g, b);
        }
    }

    private static float ClampAngle(float x)
    {
        if (!(x >= 0f)) return 0f;
        return x > HalfPi ? HalfPi : x;
    }

    // The inline pack of 0046C730 (alpha 0.0f): FISTP under the chop control word of each component times 255.0f.
    private static uint PackChop(float r, float g, float b)
        => (uint)(Fistp(0f * 255f) << 24 | Fistp(r * 255f) << 16 | Fistp(g * 255f) << 8 | Fistp(b * 255f));

    // FISTP dword with chop: out of range or NaN gives the integer indefinite 0x80000000.
    private static int Fistp(float x) => float.IsNaN(x) || x >= 2147483648f || x < -2147483648f ? int.MinValue : (int)x;

    /// <summary>0046CAE0 (fastcall) over the rect x = +0x1C8 .. +0x1D0, y = +0x1CC .. +0x1D4
    /// (unsigned), i = +0x90 size * y + x, p = the 4 bytes of +0x120C[i]. Without +0x1C4: p = +0xE00, then p[2] = (+0x1F0[i]
    /// * p[2]) &gt;&gt; 8, p[1] = (p[1] * +0x1F4[i]) &gt;&gt; 8, p[0] = (p[0] * +0x1F8[i]) &gt;&gt; 8. With it, v = the word
    /// +0x1E8[i] (+0xE04 set) or +0x1EC[i]: v below +0xDFC: p = +0xE0C[+0x1E4[i]], each channel plus the sun share
    /// ((+0x1F0[i] * E02) &gt;&gt; 8 for p[2], +0x1F4 with E01 for p[1], +0x1F8 with E00 for p[0], the bytes of +0xE00) clamped
    /// at 0xFF, p[3] = 0xFF; v below +0xDFE: p = +0xE0C[+0x1E4[i]], t = (float)(+0xDFE - v) * +0xE08, each channel
    /// __ftol(share + p[c] * t) clamped at 0xFF (unsigned), p[3] = 0xFF; else p = +0xE00 modulated as without +0x1C4 and
    /// p[3] = 0xFF.</summary>
    public void ShadeRect()
    {
        var pixels = Field120C!;
        if (!Field1C4)
        {
            for (uint y = Field1C8[1]; y < Field1C8[3]; y++)
                for (uint x = Field1C8[0]; x < Field1C8[2]; x++)
                {
                    int i = (int)(HeightField!.Size * y + x);
                    ModulateSun(pixels, i);
                }
            return;
        }
        ushort lo = FieldDFC, hi = FieldDFE;
        float scale = FieldE08;
        var marks = FieldE04 ? Field1E8! : Field1EC!;
        byte sunB = (byte)FieldE00, sunG = (byte)(FieldE00 >> 8), sunR = (byte)(FieldE00 >> 16);
        for (uint y = Field1C8[1]; y < Field1C8[3]; y++)
            for (uint x = Field1C8[0]; x < Field1C8[2]; x++)
            {
                int i = (int)(HeightField!.Size * y + x);
                int p = i * 4;
                ushort v = BinaryPrimitives.ReadUInt16LittleEndian(marks.AsSpan(i * 2));
                if (v < lo)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(pixels.AsSpan(p), FieldE0C[Field1E4![i]]);
                    uint r = (uint)(((Field1F0![i] * sunR) >> 8) & 0xFF) + pixels[p + 2];
                    uint g = (uint)(((Field1F4![i] * sunG) >> 8) & 0xFF) + pixels[p + 1];
                    uint b = (uint)(((Field1F8![i] * sunB) >> 8) & 0xFF) + pixels[p];
                    if (r > 0xFF) r = 0xFF;
                    if (g > 0xFF) g = 0xFF;
                    if (b > 0xFF) b = 0xFF;
                    pixels[p] = (byte)b;
                    pixels[p + 1] = (byte)g;
                    pixels[p + 2] = (byte)r;
                    pixels[p + 3] = 0xFF;
                }
                else if (v < hi)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(pixels.AsSpan(p), FieldE0C[Field1E4![i]]);
                    float t = (float)(hi - v) * scale;
                    int shareR = (Field1F0![i] * sunR >> 8) & 0xFF;
                    uint r = (uint)EnbX87.Ftol(shareR + pixels[p + 2] * t);
                    int shareG = (Field1F4![i] * sunG >> 8) & 0xFF;
                    uint g = (uint)EnbX87.Ftol(shareG + pixels[p + 1] * t);
                    int shareB = (Field1F8![i] * sunB >> 8) & 0xFF;
                    uint b = (uint)EnbX87.Ftol(shareB + pixels[p] * t);
                    if (r > 0xFF) r = 0xFF;
                    if (g > 0xFF) g = 0xFF;
                    if (b > 0xFF) b = 0xFF;
                    pixels[p] = (byte)b;
                    pixels[p + 2] = (byte)r;
                    pixels[p + 1] = (byte)g;
                    pixels[p + 3] = 0xFF;
                }
                else
                {
                    ModulateSun(pixels, i);
                    pixels[p + 3] = 0xFF;
                }
            }
    }

    // +0x120C[i] = +0xE00, its three colour bytes scaled by the colour bytes +0x1F0 / +0x1F4 / +0x1F8 of the sample.
    private void ModulateSun(byte[] pixels, int i)
    {
        int p = i * 4;
        BinaryPrimitives.WriteUInt32LittleEndian(pixels.AsSpan(p), FieldE00);
        pixels[p + 2] = (byte)((Field1F0![i] * pixels[p + 2]) >> 8);
        pixels[p + 1] = (byte)((pixels[p + 1] * Field1F4![i]) >> 8);
        pixels[p] = (byte)((pixels[p] * Field1F8![i]) >> 8);
    }

    /// <summary>0046D410 (fastcall) over the rect of 0046CAE0, i = size * y + x: without alpha bytes (+0x1214 null) each
    /// byte c of 0..2 of +0x120C[i] = (rgb[3i + c] * p[c]) &gt;&gt; 8 (rgb = +0x1210); with them p[c] = ((p[c] + alpha[i])
    /// * rgb[3i + c]) &gt;&gt; 8 clamped at 0xFF. p[3] is left.</summary>
    public void ModulateColorMap()
    {
        var pixels = Field120C!;
        var rgb = ColorMapRgb!;
        var alpha = ColorMapAlpha;
        uint size = HeightField!.Size;
        for (uint y = Field1C8[1]; y < Field1C8[3]; y++)
            for (uint x = Field1C8[0]; x < Field1C8[2]; x++)
            {
                int i = (int)(size * y + x);
                for (int c = 0; c < 3; c++)
                {
                    int value = alpha is null
                        ? (rgb[i * 3 + c] * pixels[i * 4 + c]) >> 8
                        : ((pixels[i * 4 + c] + alpha[i]) * rgb[i * 3 + c]) >> 8;
                    pixels[i * 4 + c] = (byte)(value > 0xFF ? 0xFF : value);
                }
            }
    }

    /// <summary>0046D6B0(min, max) (thiscall, RET 8): s = 0094BB50(+0x120, level 0); on a 16-bit display (+0x134) +0x120C packed in place
    /// to A4R4G4B4 over the rect (y = min.y .. max.y, x = min.x .. max.x, signed; i = size * y + x): the word at 2i = (b3 &amp; 0xF0)
    /// &lt;&lt; 8 | (b2 &amp; 0xF0) &lt;&lt; 4 | (b1 &amp; 0xF0) | b0 &gt;&gt; 4 of the bytes at 4i; then 0094DA30 on s (min, max,
    /// +0x120C), 00926110(+0x120, +0x118[+0x138]), and s released.</summary>
    public void UploadRect(int minX, int minY, int maxX, int maxY)
    {
        var surface = Texture120!.GetSurfaceLevel(0);
        var pixels = Field120C!;
        if (SixteenBitDisplay)
        {
            int size = (int)HeightField!.Size;
            for (int y = minY; y < maxY; y++)
                for (int x = minX; x < maxX; x++)
                {
                    int i = size * y + x;
                    byte b0 = pixels[i * 4], b1 = pixels[i * 4 + 1], b2 = pixels[i * 4 + 2], b3 = pixels[i * 4 + 3];
                    ushort word = (ushort)((b3 & 0xF0) << 8 | (b2 & 0xF0) << 4 | (b1 & 0xF0) | b0 >> 4);
                    BinaryPrimitives.WriteUInt16LittleEndian(pixels.AsSpan(i * 2), word);
                }
        }
        (surface!).CopyRect(minX, minY, maxX, maxY, pixels);
        Texture120.Dx8.UpdateTexture(Texture120, Textures118[Field138 ? 1 : 0]!);
        surface.ReleaseRef();
    }
}
