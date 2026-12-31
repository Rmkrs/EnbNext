using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a decal is drawn with (0x44 bytes in retail): for each pass two textures, a shader and a vertex material, all counted. A field or a local of its owner,
/// never copied with '=': <see cref="Assign"/> counts, <see cref="Release"/> lets go.</summary>
public struct EnbDecalMaterial
{
    [InlineArray(8)]
    public struct TextureSlots { private EnbTextureClass? _first; }
    [InlineArray(4)]
    public struct ShaderSlots { private uint _first; }
    [InlineArray(4)]
    public struct MaterialSlots { private EnbVertexMaterialClass? _first; }

    public int PassCount;               // +0x00
    public TextureSlots Textures;       // +0x04: pass * 2 + stage
    public ShaderSlots Shaders;         // +0x24
    public MaterialSlots Materials;     // +0x34

    /// <summary>operator = (0075DA20): each new one is counted before the old one goes.</summary>
    public void Assign(in EnbDecalMaterial from)
    {
        PassCount = from.PassCount;
        for (int i = 0; i < 8; i++) SetTexture(i, from.Textures[i]);
        for (int i = 0; i < 4; i++) Shaders[i] = from.Shaders[i];
        for (int i = 0; i < 4; i++) SetMaterial(i, from.Materials[i]);
    }

    public void SetTexture(int slot, EnbTextureClass? texture)
    {
        texture?.AddRef();
        Textures[slot]?.ReleaseRef();
        Textures[slot] = texture;
    }

    public void SetMaterial(int pass, EnbVertexMaterialClass? material)
    {
        material?.AddRef();
        Materials[pass]?.ReleaseRef();
        Materials[pass] = material;
    }

    /// <summary>The destructor.</summary>
    public void Release()
    {
        for (int i = 0; i < 4; i++) SetMaterial(i, null);
        for (int i = 0; i < 8; i++) SetTexture(i, null);
    }
}

/// <summary>The decals a ship can wear (decal.cpp, sclient +0x1334, made by 00741180): the textures of decal_textures.ini, the secret ones of
/// secret_decal_textures.ini, whose numbers begin at 1000, and the swatches of decal_swatches.ini, whole materials, with the numbers -1, -2 and so on.
/// All are loaded at the start of the client.</summary>
public sealed class EnbDecalDefinitionManager
{
    private const uint File = 0x00B9AFCC, Zero = 0x00B6E944, Category = 0x00B9AF0C, NoText = 0x00BDA908;
    /// <summary>The number of the first secret texture.</summary>
    public const int FirstSecret = 1000;
    private static readonly float s_step = BitConverter.UInt32BitsToSingle(0x3B800000);     // 00B03CAC: 1 / 256

    private readonly EnbStdVector<EnbTextureClass?> _textures = new(), _secret = new();     // +0x00, +0x10
    private readonly EnbStdVector<EnbDecalMaterial> _swatches = new();                      // +0x20
    private EnbDecalMaterial _plain;                                                        // +0x30: what a texture goes into
    private EnbDecalMaterial _nothing;                                                      // +0x74: a place without a decal

    /// <summary>DecalDefinitionManagerLoadFiles 0075BE00 (decompile; raw of its shaders and materials). A swatch that is not there, or no mesh, is reported and keeps
    /// its number with the plain material.</summary>
    public EnbDecalDefinitionManager(EnbW3DAssetManager assets, IEnbFileFactory files)
    {
        _plain.PassCount = 1;
        _plain.Shaders[0] = EnbSphereRenderObjClass.PresetShaderC01190 & ~0x200u | 0x100;
        _plain.Materials[0] = new EnbVertexMaterialClass { Dirty = true, Lighting = true };
        _nothing.PassCount = 1;
        _nothing.Shaders[0] = EnbLandClass.PresetShaderC01140 & ~0x10018u;
        _nothing.Materials[0] = new EnbVertexMaterialClass();
        using EnbIniClass textures = new(), swatches = new(), secret = new();
        textures.LoadFile(files, "decal_textures.ini");
        swatches.LoadFile(files, "decal_swatches.ini");
        secret.LoadFile(files, "secret_decal_textures.ini");
        LoadTextures(_textures, textures, assets);
        LoadTextures(_secret, secret, assets);
        LoadSwatches(swatches, assets);
    }

    public int TextureCount => _textures.Count;
    public int SecretCount => _secret.Count;

    /// <summary>0061DF40(out, number) (RET 8): one of the textures, counted. (One there is not is none; retail reads on.)</summary>
    public EnbTextureClass? GetTexture(int number)
    {
        if ((uint)number >= (uint)_textures.Count) return null;
        var texture = _textures[number];
        texture?.AddRef();
        return texture;
    }

    public int SwatchCount => _swatches.Count;

    // "Decal0000", "Decal0001", ... to the first that is missing; a texture repeats in neither direction.
    private static void LoadTextures(EnbStdVector<EnbTextureClass?> into, EnbIniClass ini, EnbW3DAssetManager assets)
    {
        for (int i = 0; ; i++)
        {
            byte[] section = Encoding.ASCII.GetBytes($"Decal{i:D4}");
            if (ini.FindSection(section) == null) return;
            var texture = TextureFromIni(ini, section, assets);
            if (texture != null) texture.AddressU = texture.AddressV = 1;
            into.PushBack(texture);
        }
    }

    /// <summary>0082EF70(ini, section) (decompile): the texture "File", which repeats unless "TextureWrap" says no.</summary>
    private static EnbTextureClass? TextureFromIni(EnbIniClass ini, ReadOnlySpan<byte> section, EnbW3DAssetManager assets)
    {
        Span<byte> name = stackalloc byte[0x32];
        int length = ini.GetString(section, "File"u8, "default.tga"u8, name);
        bool wrap = ini.GetBool(section, "TextureWrap"u8, true);
        var texture = assets.GetTexture(Encoding.Latin1.GetString(name[..length]), 0, 0, true);
        if (!wrap && texture != null) texture.AddressU = texture.AddressV = 1;
        return texture;
    }

    // "Decal00", "Decal01", ...: the materials of a mesh of that name.
    private void LoadSwatches(EnbIniClass ini, EnbW3DAssetManager assets)
    {
        Span<byte> buffer = stackalloc byte[0xFB];
        for (int i = 0; ; i++)
        {
            byte[] section = Encoding.ASCII.GetBytes($"Decal{i:D2}");
            if (ini.FindSection(section) == null) return;
            EnbDecalMaterial swatch = default;
            swatch.Assign(in _plain);
            int length = ini.GetString(section, "Swatch"u8, ""u8, buffer);
            if (length == 0) Report(0x90, 0x00B9AE78, (uint)i);
            else ReadSwatch(ref swatch, Encoding.Latin1.GetString(buffer[..length]), i, assets);
            _swatches.PushBack(swatch);     // with its counts
        }
    }

    private static void ReadSwatch(ref EnbDecalMaterial swatch, string name, int number, EnbW3DAssetManager assets)
    {
        var obj = assets.CreateRenderObj(name);
        if (obj == null)
        {
            assets.Load3DAssets(name + ".w3d");
            obj = assets.CreateRenderObj(name);
        }
        if (obj == null)
        {
            Report(0x8B, 0x00B9AEC4, (uint)number);
            return;
        }
        if (obj.GetClassId() == 0 && obj is EnbMeshClass { Model: { } model })
        {
            var material = model.CurrentMaterial;
            swatch.PassCount = material.PassCount;
            for (int pass = 0; pass < swatch.PassCount; pass++)
            {
                swatch.SetTexture(pass * 2, material.Textures[pass * 2]);
                swatch.SetTexture(pass * 2 + 1, material.Textures[pass * 2 + 1]);
                swatch.Shaders[pass] = material.Shaders[pass];
                swatch.SetMaterial(pass, material.VertexMaterials[pass]);
            }
        }
        else
        {
            Report(0x84, 0x00B9AF14, (uint)number);
        }
        obj.ReleaseRef();
    }

    private static void Report(int line, uint text, uint number)
    {
        EnbRetailReport.ReportAssertionFailure(Zero, File, line);
        EnbRetailReport.LogErrorMessage(Category, NoText, File, line + 1, text, number);
    }

    /// <summary>What a place without a decal is drawn with: no colour, no depth.</summary>
    public ref readonly EnbDecalMaterial Nothing => ref _nothing;

    /// <summary>0075CB10(number, colour, material): the swatch as it is, or the plain material with the texture. A colour that is not white (by more than a step of 256, or no
    /// number) gets a material of its own. A number there is not is reported and changes nothing; retail reads one past its secret textures.</summary>
    public void Fill(int number, Vector4 colour, ref EnbDecalMaterial material)
    {
        if (number >= FirstSecret)
        {
            if (number - FirstSecret >= _secret.Count)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B9B004, File, 0x9F);
                return;
            }
        }
        else if (number >= _textures.Count || number < -_swatches.Count)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9B044, File, 0x9D);
            return;
        }
        if (number < 0)
        {
            material.Assign(in _swatches.AsSpan()[-1 - number]);
            return;
        }
        material.Assign(in _plain);
        material.SetTexture(0, number >= FirstSecret ? _secret[number - FirstSecret] : _textures[number]);
        if (White(colour.X) && White(colour.Y) && White(colour.Z) && White(colour.W)) return;
        var own = new EnbVertexMaterialClass();
        own.Assign(material.Materials[0]!);
        material.SetMaterial(0, own);
        own.ReleaseRef();
        own.SetAmbient(new Vector3(colour.X, colour.Y, colour.Z));
        own.SetDiffuse(new Vector3(colour.X, colour.Y, colour.Z));
        own.SetOpacity(colour.W);
    }

    private static bool White(float value) => MathF.Abs(1f - value) <= s_step;

    /// <summary>The destructor (in 00741BB0): all of it is let go.</summary>
    public void Destroy()
    {
        foreach (ref var swatch in _swatches.AsWritableSpan()) swatch.Release();
        _swatches.Tidy();
        foreach (var texture in _secret.AsSpan()) texture?.ReleaseRef();
        _secret.Tidy();
        foreach (var texture in _textures.AsSpan()) texture?.ReleaseRef();
        _textures.Tidy();
        _nothing.Release();
        _plain.Release();
    }
}
