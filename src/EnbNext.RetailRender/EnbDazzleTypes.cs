using System.Globalization;
using EnbNext.Assets;

namespace EnbNext.RetailRender;

/// <summary>The lens flare (0x28 bytes, made by 0096B700, vtable 00B12398, destructor 0096A310): one entry of the
/// lens-flare table C07514.</summary>
public sealed class EnbLensflareClass
{
    /// <summary>+0x04: the texture, loaded on first draw from +0x0C (0096C890; released by 0096A310).</summary>
    public EnbTextureClass? Texture;
    /// <summary>+0x08: the table index.</summary>
    public uint Id;
    /// <summary>+0x0C: the texture name (TextureName).</summary>
    public string TextureName = "";
    /// <summary>+0x10: the number of flares (FlareCount).</summary>
    public int FlareCount;
    /// <summary>+0x14: one location per flare (FlareLocation%d); null with no flare.</summary>
    public float[]? Locations;
    /// <summary>+0x18: one size per flare (FlareSize%d).</summary>
    public float[]? Sizes;
    /// <summary>+0x1C: three colour components per flare (FlareColor%d).</summary>
    public float[]? Colors;
    /// <summary>+0x20: four uv values per flare (u0, v0, u1, v1; FlareUV%d).</summary>
    public float[]? UVs;
    /// <summary>+0x24: the section name (written by 0096AC30 after the table entry is made).</summary>
    public string Name = "";
}

/// <summary>The dazzle type (0xBC bytes, made by 0096B630 through 0096A6A0, vtable 00B1239C, destructor 0096A900): one
/// entry of the dazzle type table C07504, from one DAZZLE.INI section.</summary>
public sealed class EnbDazzleTypeClass
{
    /// <summary>+0x04: the dazzle texture, loaded on first draw from +0x14 (0096C890).</summary>
    public EnbTextureClass? DazzleTexture;
    /// <summary>+0x08: the halo texture, loaded on first draw from +0x18 (0096C890).</summary>
    public EnbTextureClass? HaloTexture;
    /// <summary>+0x0C: the table index.</summary>
    public uint Id;
    /// <summary>+0x10: UseCameraTranslation != 0.</summary>
    public bool UseCameraTranslation;
    /// <summary>+0x14: DazzleTextureName.</summary>
    public string DazzleTextureName = "";
    /// <summary>+0x18: HaloTextureName.</summary>
    public string HaloTextureName = "";
    /// <summary>+0x1C: LensflareName.</summary>
    public string LensflareName = "";
    /// <summary>+0x20 HaloIntensity, +0x24 HaloIntensityPow, +0x28 HaloScaleX, +0x2C HaloScaleY.</summary>
    public float HaloIntensity, HaloIntensityPow, HaloScaleX, HaloScaleY;
    /// <summary>+0x30 DazzleSizePow, +0x34 DazzleIntensityPow, +0x38 DazzleIntensity, +0x3C DazzleArea, +0x40
    /// DazzleDirectionArea.</summary>
    public float DazzleSizePow, DazzleIntensityPow, DazzleIntensity, DazzleArea, DazzleDirectionArea;
    /// <summary>+0x44..+0x4C: DazzleDirection.</summary>
    public System.Numerics.Vector3 DazzleDirection;
    /// <summary>+0x50..+0x58: DazzleTestColor.</summary>
    public System.Numerics.Vector3 DazzleTestColor;
    /// <summary>+0x5C..+0x64: DazzleColor.</summary>
    public System.Numerics.Vector3 DazzleColor;
    /// <summary>+0x68..+0x70: HaloColor.</summary>
    public System.Numerics.Vector3 HaloColor;
    /// <summary>+0x74 DazzleScaleX, +0x78 DazzleScaleY, +0x7C FadeoutStart, +0x80 FadeoutEnd, +0x84
    /// SizeOptimizationLimit, +0x88 HistoryWeight, +0x8C Radius, +0x90 BlinkPeriod, +0x94 BlinkOnTime.</summary>
    public float DazzleScaleX, DazzleScaleY, FadeoutStart, FadeoutEnd, SizeOptimizationLimit, HistoryWeight, Radius,
        BlinkPeriod, BlinkOnTime;
    /// <summary>+0x98: FadeoutEnd squared.</summary>
    public float FadeoutEndSquared;
    /// <summary>+0x9C: FadeoutStart squared.</summary>
    public float FadeoutStartSquared;
    /// <summary>+0xA0: the section name (written by 0096AC30 after the table entry is made).</summary>
    public string Name = "";
    /// <summary>+0xA4: DazzleTestColor as 0xFF, b, g, r bytes (each __ftol of component * 255.0f).</summary>
    public uint TestColor;
    /// <summary>+0xA8: +0xA4 &amp; 0xF8F8F8F8.</summary>
    public uint TestColorMasked;
    /// <summary>+0xAC: the index of the lens flare whose name (+0x24) equals LensflareName, or 0xFFFFFFFF.</summary>
    public uint LensflareIndex;
    /// <summary>+0xB0: the shader C07528 at construction.</summary>
    public uint HaloShader;
    /// <summary>+0xB4: the shader C0750C at construction.</summary>
    public uint DazzleShader;
    /// <summary>+0xB8: Radius again (the struct's +0x80).</summary>
    public float RadiusCopy;

    /// <summary>vt+4 = 0096AA70(intensity, size, halo, camera direction, dazzle direction, direction to the camera,
    /// squared distance), asm 0096AA70..0096AC2C: f = -(dir . camera direction) ((y*y + z*z) + x*x); with
    /// UseCameraTranslation and FadeoutEnd^2 not &gt;= the distance^2, intensity 0 and done. Intensity = clamp01((f - (1 -
    /// DazzleArea)) / DazzleArea), times the same of DazzleDirectionArea over -(dazzle direction . camera direction)
    /// when that area &gt; 0; a positive one gives size = pow(i, DazzleSizePow) and i = pow(i, DazzleIntensityPow)
    /// (_CIpow 00A27C90), else 0 (size untouched). HaloIntensityPow &gt; 1e-4 (00AE7840): halo = pow(f, pow) * halo for f &gt;
    /// 0, else 0. Then intensity *= DazzleIntensity, halo *= HaloIntensity, and with UseCameraTranslation past
    /// FadeoutStart both times 1 - (sqrt(d^2) - FadeoutStart) / (FadeoutEnd - FadeoutStart). A clamp sends NaN and
    /// negatives to 0 (FCOM, C0), values above 1 to 1.</summary>
    public void ComputeIntensities(ref float intensity, ref float size, ref float halo, System.Numerics.Vector3 cameraDir,
        System.Numerics.Vector3 dazzleDir, System.Numerics.Vector3 dir, float distanceSquared)
    {
        float f = -(dir.Y * cameraDir.Y + dir.Z * cameraDir.Z + cameraDir.X * dir.X);
        intensity = f;
        if (UseCameraTranslation && !(FadeoutEndSquared >= distanceSquared))
        {
            intensity = 0f;
            return;
        }
        float c1 = Clamp01((f - (1f - DazzleArea)) / DazzleArea);
        intensity = c1;
        if (DazzleDirectionArea > 0f)
        {
            float g = -(dazzleDir.Y * cameraDir.Y + dazzleDir.Z * cameraDir.Z + cameraDir.X * dazzleDir.X);
            float c2 = Clamp01((g - (1f - DazzleDirectionArea)) / DazzleDirectionArea);
            intensity = c1 * c2;
        }
        if (intensity > 0f)
        {
            // 0096AB7E..0096AB98: FLD i, FLD +0x30, CALL _CIpow 00A27C90, FSTP size; FLD i, FLD +0x34, CALL, FSTP i.
            size = EnbX87.CrtPow(intensity, DazzleSizePow);
            intensity = EnbX87.CrtPow(intensity, DazzleIntensityPow);
        }
        else
        {
            intensity = 0f;
        }
        if (HaloIntensityPow > 1e-4f)
            halo = f > 0f ? EnbX87.CrtPow(f, HaloIntensityPow) * halo : 0f; // 0096ABC7..0096ABD5: CALL 00A27C90, FMUL [halo]
        intensity = DazzleIntensity * intensity;
        halo = HaloIntensity * halo;
        if (UseCameraTranslation && !(FadeoutStartSquared >= distanceSquared))
        {
            float fade = 1f - (MathF.Sqrt(distanceSquared) - FadeoutStart) / (FadeoutEnd - FadeoutStart);
            intensity = fade * intensity;
            halo = fade * halo;
        }
    }

    private static float Clamp01(float q) => !(q >= 0f) ? 0f : q > 1f ? 1f : q;

    /// <summary>0096A6A0 over the INI struct 0096AC30 fills (index, UseCameraTranslation, the three names, then the
    /// floats in the struct's order); the lens-flare table must already be loaded.</summary>
    public EnbDazzleTypeClass(in EnbDazzleTypeInit p)
    {
        DazzleTexture = null;
        HaloTexture = null;
        Id = p.Id;
        UseCameraTranslation = p.UseCameraTranslation;
        DazzleTextureName = p.DazzleTextureName;
        HaloTextureName = p.HaloTextureName;
        LensflareName = p.LensflareName;
        HaloIntensity = p.HaloIntensity;
        HaloIntensityPow = p.HaloIntensityPow;
        HaloScaleX = p.HaloScaleX;
        HaloScaleY = p.HaloScaleY;
        DazzleSizePow = p.DazzleSizePow;
        DazzleIntensityPow = p.DazzleIntensityPow;
        DazzleIntensity = p.DazzleIntensity;
        DazzleArea = p.DazzleArea;
        DazzleDirectionArea = p.DazzleDirectionArea;
        DazzleDirection = p.DazzleDirection;
        DazzleTestColor = p.DazzleTestColor;
        DazzleColor = p.DazzleColor;
        HaloColor = p.HaloColor;
        DazzleScaleX = p.DazzleScaleX;
        DazzleScaleY = p.DazzleScaleY;
        FadeoutStart = p.FadeoutStart;
        FadeoutEnd = p.FadeoutEnd;
        SizeOptimizationLimit = p.SizeOptimizationLimit;
        HistoryWeight = p.HistoryWeight;
        Radius = p.Radius;
        BlinkPeriod = p.BlinkPeriod;
        BlinkOnTime = p.BlinkOnTime;
        Name = "";
        // The first lens flare whose +0x24 name equals LensflareName (strcmp), by table order; else -1.
        LensflareIndex = 0xFFFFFFFF;
        for (uint i = 0; i < EnbDazzleTables.LensflareCount; i++)
        {
            var flare = EnbDazzleTables.Lensflares[i];
            if (flare is not null && string.CompareOrdinal(flare.Name, LensflareName) == 0)
            {
                LensflareIndex = i;
                break;
            }
        }
        HaloShader = EnbDazzleTables.HaloShader;
        DazzleShader = EnbDazzleTables.DazzleShader;
        RadiusCopy = p.Radius;
        FadeoutEndSquared = FadeoutEnd * FadeoutEnd;
        FadeoutStartSquared = FadeoutStart * FadeoutStart;
        // asm 0096A89D..0096A8E7: b = ftol(+0x58 * 255.0f) | 0xFFFFFF00, shifted, | ftol(+0x54 * 255), shifted,
        // | ftol(+0x50 * 255).
        uint packed = (uint)EnbX87.Ftol(DazzleTestColor.Z * 255f) | 0xFFFFFF00u;
        packed <<= 8;
        packed |= (uint)EnbX87.Ftol(DazzleTestColor.Y * 255f);
        packed <<= 8;
        packed |= (uint)EnbX87.Ftol(DazzleTestColor.X * 255f);
        TestColor = packed;
        TestColorMasked = packed & 0xF8F8F8F8;
    }
}

/// <summary>The stack struct 0096AC30 fills for one dazzle section before 0096B630 (its +0x00 .. +0x88).</summary>
public struct EnbDazzleTypeInit
{
    public uint Id;
    public bool UseCameraTranslation;
    public string DazzleTextureName, HaloTextureName, LensflareName;
    public float HaloIntensity, HaloIntensityPow, HaloScaleX, HaloScaleY, DazzleSizePow, DazzleIntensityPow,
        DazzleIntensity, DazzleArea, DazzleDirectionArea;
    public System.Numerics.Vector3 DazzleDirection, DazzleTestColor, DazzleColor, HaloColor;
    public float DazzleScaleX, DazzleScaleY, FadeoutStart, FadeoutEnd, SizeOptimizationLimit, HistoryWeight, Radius,
        BlinkPeriod, BlinkOnTime;
}

/// <summary>The dazzle globals: the type table C07504 (count C07510), the lens-flare table C07514 (count C07524) and the
/// four shaders (static initializers 00969FB0 / 00969FC0 / 00969FD0 / 00969FE0 set each to 0x8441B; 0096B5D0 sets
/// their bits), loaded from DAZZLE.INI by 0096AC30 at WW3D init (00917660).</summary>
public static class EnbDazzleTables
{
    /// <summary>C07504: the dazzle types, by index.</summary>
    public static EnbDazzleTypeClass?[] Types = [];
    /// <summary>C07510: the type table length.</summary>
    public static uint TypeCount;
    /// <summary>C07514: the lens flares, by index.</summary>
    public static EnbLensflareClass?[] Lensflares = [];
    /// <summary>C07524: the lens-flare table length.</summary>
    public static uint LensflareCount;
    /// <summary>C07528: the shader of the dazzle and flare draws.</summary>
    public static uint HaloShader = 0x8441B;
    /// <summary>C0750C: the shader of the halo draw.</summary>
    public static uint DazzleShader = 0x8441B;
    /// <summary>C07508.</summary>
    public static uint Shader08 = 0x8441B;
    /// <summary>C074F4.</summary>
    public static uint ShaderF4 = 0x8441B;

    /// <summary>The state before any load (the static initializers; empty tables).</summary>
    public static void Reset()
    {
        Types = [];
        TypeCount = 0;
        Lensflares = [];
        LensflareCount = 0;
        HaloShader = DazzleShader = Shader08 = ShaderF4 = 0x8441B;
    }

    /// <summary>0096B910, at the end of WW3D (00917730): every type and every lens flare with its textures (0096A900, 0096A310); the shaders stay.</summary>
    public static void Free()
    {
        foreach (var type in Types)
        {
            if (type is null) continue;
            type.DazzleTexture?.ReleaseRef();
            type.HaloTexture?.ReleaseRef();
            type.DazzleTexture = type.HaloTexture = null;
        }

        Types = [];
        TypeCount = 0;
        foreach (var flare in Lensflares)
        {
            if (flare is null) continue;
            flare.Texture?.ReleaseRef();
            flare.Texture = null;
        }

        Lensflares = [];
        LensflareCount = 0;
    }

    /// <summary>0096B5D0.</summary>
    public static void InitShaders()
    {
        HaloShader = (HaloShader & 0xFFF76437) | 0x14427;
        DazzleShader = (DazzleShader & 0xFFF76433) | 0x14423;
        Shader08 = (Shader08 & 0xFFF66417) | 0x4400;
        ShaderF4 = (ShaderF4 & 0xFFF66497) | 0x4480;
    }

    /// <summary>00917660's DAZZLE.INI step (00BB9640): the file from the factory (vt+4), read when available, the INI
    /// document (009C7DA0) given to 0096AC30, the file given back (vt+8).</summary>
    public static void Load(IEnbFileFactory factory)
    {
        if (factory.GetFile("DAZZLE.INI") is not { } file) return;
        string? text = null;
        if (file.IsAvailable(0) && file.Open(1) != 0)
        {
            using var bytes = new MemoryStream();
            var buffer = new byte[4096];
            int read;
            while ((read = file.Read(buffer)) > 0) bytes.Write(buffer, 0, read);
            file.Close();
            text = System.Text.Encoding.Latin1.GetString(bytes.ToArray());
        }
        InitFromIni(text is null ? null : EnbRetailIniDocument.ParseRetail(text));
        factory.ReturnFile(file);
    }

    /// <summary>0096AC30(ini): with a document that has sections (009C8F20): 0096B5D0; every entry of
    /// "Lensflares_List" in order is a lens-flare section (IniGetString, 0x50 buffer) read into 0096B700 under the
    /// entry's position: TextureName, FlareCount, then per flare i (from 1) FlareLocation%d (0.0), FlareSize%d (1.0),
    /// FlareColor%d ((1,1,1), "%f,%f,%f") and FlareUV%d ((0,0,1,1), 0096A110); the new entry's +0x24 = the section
    /// name. Then every entry of "Dazzles_List" is a dazzle section read into 0096B630 under its position, the new
    /// type's +0xA0 = the section name.</summary>
    public static void InitFromIni(EnbRetailIniDocument? ini)
    {
        if (ini is null || ini.SectionCount == 0) return;
        InitShaders();
        for (uint index = 0; ListEntry(ini, "Lensflares_List", index) is { } entry; index++)
        {
            string section = IniGetString(entry);
            string texture = GetString(ini, section, "TextureName", "");
            int count = GetInt(ini, section, "FlareCount", 0);
            float[]? locations = null, sizes = null, colors = null, uvs = null;
            if (count != 0)
            {
                // AllocateMemory(count * 4 / 4 / 0xC / 0x10); only a positive count fills them.
                int n = Math.Max(count, 0);
                locations = new float[n];
                sizes = new float[n];
                colors = new float[n * 3];
                uvs = new float[n * 4];
                for (int i = 0; i < count; i++)
                {
                    string number = (i + 1).ToString(CultureInfo.InvariantCulture);
                    locations[i] = GetFloat(ini, section, "FlareLocation" + number, 0f);
                    sizes[i] = GetFloat(ini, section, "FlareSize" + number, 1f);
                    var color = GetVector3(ini, section, "FlareColor" + number, new(1f, 1f, 1f));
                    colors[i * 3] = color.X;
                    colors[i * 3 + 1] = color.Y;
                    colors[i * 3 + 2] = color.Z;
                    GetUvRect(ini, section, "FlareUV" + number, [0f, 0f, 1f, 1f], uvs.AsSpan(i * 4, 4));
                }
            }
            AddLensflare(index, texture, count, locations, sizes, colors, uvs);
            Lensflares[index]!.Name = section;
        }
        for (uint index = 0; ListEntry(ini, "Dazzles_List", index) is { } entry; index++)
        {
            string section = IniGetString(entry);
            var p = new EnbDazzleTypeInit
            {
                DazzleTextureName = GetString(ini, section, "DazzleTextureName", ""),
                HaloTextureName = GetString(ini, section, "HaloTextureName", ""),
                HaloIntensity = GetFloat(ini, section, "HaloIntensity", 0.95f),
                HaloIntensityPow = GetFloat(ini, section, "HaloIntensityPow", 0f),
                HaloScaleX = GetFloat(ini, section, "HaloScaleX", 2f),
                HaloScaleY = GetFloat(ini, section, "HaloScaleY", 2f),
                DazzleArea = GetFloat(ini, section, "DazzleArea", 0.05f),
                DazzleDirectionArea = GetFloat(ini, section, "DazzleDirectionArea", 0.5f),
                DazzleIntensity = GetFloat(ini, section, "DazzleIntensity", 0.9f),
                DazzleIntensityPow = GetFloat(ini, section, "DazzleIntensityPow", 0.9f),
                DazzleSizePow = GetFloat(ini, section, "DazzleSizePow", 0.9f),
                DazzleScaleX = GetFloat(ini, section, "DazzleScaleX", 100f),
                DazzleScaleY = GetFloat(ini, section, "DazzleScaleY", 25f),
                FadeoutStart = GetFloat(ini, section, "FadeoutStart", 25f),
                FadeoutEnd = GetFloat(ini, section, "FadeoutEnd", 50f),
                SizeOptimizationLimit = GetFloat(ini, section, "SizeOptimizationLimit", 0.05f),
                HistoryWeight = GetFloat(ini, section, "HistoryWeight", 0.5f),
            };
            p.UseCameraTranslation = GetInt(ini, section, "UseCameraTranslation", 1) != 0;
            p.LensflareName = GetString(ini, section, "LensflareName", "");
            p.Id = index;
            p.DazzleDirection = GetVector3(ini, section, "DazzleDirection", new(0f, 0f, 0f));
            p.DazzleTestColor = GetVector3(ini, section, "DazzleTestColor", new(1f, 1f, 1f));
            p.DazzleColor = GetVector3(ini, section, "DazzleColor", new(1f, 1f, 1f));
            p.HaloColor = GetVector3(ini, section, "HaloColor", new(1f, 1f, 1f));
            p.Radius = GetFloat(ini, section, "Radius", 1f);
            p.BlinkPeriod = GetFloat(ini, section, "BlinkPeriod", 0f);
            p.BlinkOnTime = GetFloat(ini, section, "BlinkOnTime", 0f);
            AddType(p);
            Types[index]!.Name = section;
        }
    }

    /// <summary>0096B700: 0096B5D0; the table grown to index + 1 when too short (old entries kept, new ones null); an
    /// entry already there deleted (vt+0(1)); a new 0x28 lens flare: +4 = null, +8 = index, +0xC = the texture name,
    /// +0x10 = count and, when count != 0, copies of the four arrays; +0x24 empty.</summary>
    public static void AddLensflare(uint index, string textureName, int count, float[]? locations, float[]? sizes,
        float[]? colors, float[]? uvs)
    {
        InitShaders();
        if (LensflareCount <= index)
        {
            var grown = new EnbLensflareClass?[index + 1];
            Array.Copy(Lensflares, grown, LensflareCount);
            Lensflares = grown;
            LensflareCount = index + 1;
        }
        Lensflares[index] = null;
        var flare = new EnbLensflareClass { Id = index, TextureName = textureName, FlareCount = count };
        if (count != 0)
        {
            flare.Locations = (float[])locations!.Clone();
            flare.Sizes = (float[])sizes!.Clone();
            flare.Colors = (float[])colors!.Clone();
            flare.UVs = (float[])uvs!.Clone();
        }
        Lensflares[index] = flare;
    }

    /// <summary>0096B630: 0096B5D0; the table grown to index + 1 when too short; an entry already there deleted; a new
    /// 0xBC type (0096A6A0) at the index.</summary>
    public static void AddType(in EnbDazzleTypeInit p)
    {
        InitShaders();
        if (TypeCount <= p.Id)
        {
            var grown = new EnbDazzleTypeClass?[p.Id + 1];
            Array.Copy(Types, grown, TypeCount);
            Types = grown;
            TypeCount = p.Id + 1;
        }
        Types[p.Id] = null;
        Types[p.Id] = new EnbDazzleTypeClass(p);
    }

    // 009C9140(list, index), whose count is 009C8F30: retail walks the section's entries from the first to the index-th each time; the document has them in a table. The value
    // goes through a 0x50-byte buffer.
    private static string? ListEntry(EnbRetailIniDocument ini, string list, uint index)
    {
        return ini.TryGetEntry(list, (int)index, out _, out string value) ? value : null;
    }

    // IniGetString 009CAEA0 with the default "" and a 0x50-byte buffer: strncpy, the last byte zeroed, then the ASCII
    // white space trimmed in place (009DB030).
    private static string IniGetString(string value)
    {
        int end = value.IndexOf('\0');
        if (end >= 0) value = value[..end];
        if (value.Length > 0x4F) value = value[..0x4F];
        return TrimAscii(value);
    }

    private static string TrimAscii(string value) => value.Trim(' ', '\t', '\n', '\v', '\f', '\r');

    private static bool TryValue(EnbRetailIniDocument ini, string section, string key, out string value)
    {
        value = "";
        if (section.Length == 0 || !ini.TryGetSection(section, out var values)) return false;
        if (!values.TryGetValue(key, out string? raw)) return false;
        value = raw;
        return true;
    }

    // 009CB020(ini, string, section, key, default): the entry's value when there is one, else the default.
    private static string GetString(EnbRetailIniDocument ini, string section, string key, string fallback)
        => TryValue(ini, section, key, out string value) ? value : fallback;

    // ConfigGetInteger 009CA1C0.
    private static int GetInt(EnbRetailIniDocument ini, string section, string key, int fallback)
    {
        if (section.Length == 0 || !ini.TryGetSection(section, out var values)) return fallback;
        return EnbRetailIniDocument.ReadCurrentRetailInteger(values, key, fallback);
    }

    // 009CA770(ini, section, key, default): a missing or empty value gives the default; otherwise sscanf "%f" into the
    // default's slot (no match keeps the default), then times 0.01f (00AE72F8) when the text holds '%'.
    internal static float GetFloat(EnbRetailIniDocument ini, string section, string key, float fallback)
    {
        if (!TryValue(ini, section, key, out string raw) || raw.Length == 0) return fallback;
        int at = 0;
        float value = ScanFloat(raw, ref at, out float parsed) ? parsed : fallback;
        return raw.Contains('%') ? value * 0.01f : value;
    }

    // 009CBDE0(ini, out, section, key, default): the value (or "" when there is none) cut to 63 characters and
    // trimmed; an empty text gives the default; otherwise sscanf "%f,%f,%f" (00B726A8) into three stack slots. A slot
    // the scan does not reach keeps what the call left there (EnbCRC.ScanSlots: the section's CRC, the key's CRC, the
    // default's address word).
    private static System.Numerics.Vector3 GetVector3(EnbRetailIniDocument ini, string section, string key,
        System.Numerics.Vector3 fallback)
    {
        string text = TryValue(ini, section, key, out string raw) ? raw : "";
        int end = text.IndexOf('\0');
        if (end >= 0) text = text[..end];
        if (text.Length > 63) text = text[..63];
        text = TrimAscii(text);
        if (text.Length == 0) return fallback;
        Span<float> v = stackalloc float[3];
        EnbCRC.ScanSlots(section, key, v);
        ScanList(text, v);
        return new(v[0], v[1], v[2]);
    }

    // 0096A110(ini, out, section, key, default): the entry's value (009C8FD0, value +0x10) scanned with
    // "%f,%f,%f,%f" (00BBB550); exactly four numbers are kept, anything else gives the default.
    private static void GetUvRect(EnbRetailIniDocument ini, string section, string key, ReadOnlySpan<float> fallback,
        Span<float> result)
    {
        Span<float> v = stackalloc float[4];
        if (TryValue(ini, section, key, out string raw) && ScanList(raw, v) == 4)
        {
            v.CopyTo(result);
            return;
        }
        fallback.CopyTo(result);
    }

    // sscanf with "%f,%f,...": each %f skips white space and takes the longest float prefix; each ',' must be the next
    // character. Returns the count of numbers assigned.
    internal static int ScanList(string text, Span<float> values)
    {
        int at = 0;
        for (int i = 0; i < values.Length; i++)
        {
            if (i > 0)
            {
                if (at >= text.Length || text[at] != ',') return i;
                at++;
            }
            if (!ScanFloat(text, ref at, out float value)) return i;
            values[i] = value;
        }
        return values.Length;
    }

    // atof 00A278F6 with its double result stored as float (FSTP float): the longest float prefix after white space,
    // 0.0 without one.
    public static float Atof(string text)
    {
        int at = 0;
        return ScanFloat(text, ref at, out float value) ? value : 0f;
    }

    // sscanf "%f": leading white space, then the longest decimal float prefix (sign, digits, '.', exponent); the double
    // the CRT converts is stored as float.
    internal static bool ScanFloat(string text, ref int at, out float value)
    {
        value = 0;
        int i = at;
        while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
        int start = i;
        if (i < text.Length && text[i] is '+' or '-') i++;
        int digits = 0;
        while (i < text.Length && char.IsAsciiDigit(text[i])) { i++; digits++; }
        if (i < text.Length && text[i] == '.')
        {
            i++;
            while (i < text.Length && char.IsAsciiDigit(text[i])) { i++; digits++; }
        }
        if (digits == 0) return false;
        int mantissaEnd = i;
        if (i < text.Length && text[i] is 'e' or 'E')
        {
            int j = i + 1;
            if (j < text.Length && text[j] is '+' or '-') j++;
            int exponentDigits = 0;
            while (j < text.Length && char.IsAsciiDigit(text[j])) { j++; exponentDigits++; }
            if (exponentDigits > 0) mantissaEnd = j;
        }
        value = (float)double.Parse(text.AsSpan(start, mantissaEnd - start), NumberStyles.Float,
            CultureInfo.InvariantCulture);
        at = mantissaEnd;
        return true;
    }
}
