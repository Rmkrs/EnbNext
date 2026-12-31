namespace EnbNext.RetailRender;

/// <summary>MaterialPassClass (0x38, vtable 00B10DAC; constructor 0092E620): +4 the reference count, +8..+0x24 the eight
/// stage textures, +0x28 the shader, +0x2C the vertex material, +0x30 a byte (1 from the constructor), +0x34 the projector
/// (0). Only the constructor and the setters the RSL effect pass uses.</summary>
public sealed class EnbMaterialPassClass : EnbRefCountClass
{
    /// <summary>+8..+0x24: the stage textures.</summary>
    public readonly EnbTextureClass?[] Textures = new EnbTextureClass?[8];
    /// <summary>+0x28: the shader bits.</summary>
    public uint Shader;
    /// <summary>+0x2C: the vertex material.</summary>
    public EnbVertexMaterialClass? Material;
    /// <summary>+0x30 (1 from the constructor).</summary>
    public bool Byte30;
    /// <summary>+0x34: the address of the projecting TexProjectClass's box (its +0x8C); 0 from the constructor. The pass
    /// draw 0093F620 reads the box's basis, centre (+0x24) and extent (+0x30).</summary>
    public EnbOBBoxSlot? Projector;

    /// <summary>EnbMaterialPassApplyCachedState 0092E720: the vertex material (+0x2C) to the wrapper's cache when
    /// it differs (referenced, the cached one released, dirty 0x4000); the shader (+0x28) when 00BBB034 is set or it
    /// differs (dirty 0x8000); each stage below caps +0x124 its texture (+8 + stage * 4) the same way (0x40 &lt;&lt; stage).</summary>
    public void ApplyCachedState(EnbDX8Wrapper dx8)
    {
        dx8.SetMaterial(Material);
        dx8.SetShader(Shader);
        for (int stage = 0; stage < dx8.Caps!.MaxTextureStages; stage++) dx8.SetTexture(stage, Textures[stage]);
    }

    /// <summary>0092E620: +4 = 1, +0x28 = 0, +0x30 = 1, +0x2C = 0, +0x34 = 0, the eight textures 0.</summary>
    public EnbMaterialPassClass()
    {
        Shader = 0;
        Byte30 = true;
        Material = null;
        Projector = null;
        for (int i = 0; i < 8; i++) Textures[i] = null;
    }

    /// <summary>0092E800(texture, stage): the new one referenced, the old one at the stage released, then stored.</summary>
    public void SetTexture(EnbTextureClass? texture, int stage)
    {
        texture?.AddRef();
        Textures[stage]?.ReleaseRef();
        Textures[stage] = texture;
    }

    /// <summary>0092E890(stage): the stage texture (+8 + stage * 4), its reference count + 1 when set.</summary>
    public EnbTextureClass? GetTexture(int stage)
    {
        var texture = Textures[stage];
        texture?.AddRef();
        return texture;
    }

    /// <summary>0092E8C0: the vertex material (+0x2C), its reference count + 1 when set.</summary>
    public EnbVertexMaterialClass? GetMaterial()
    {
        Material?.AddRef();
        return Material;
    }

    /// <summary>0092E860(material): the new one referenced, the old one released, then +0x2C.</summary>
    public void SetMaterial(EnbVertexMaterialClass? material)
    {
        material?.AddRef();
        Material?.ReleaseRef();
        Material = material;
    }

    /// <summary>vt+4 0092E650, in its order: each of the eight stage textures (+0x08..+0x24) released when set and
    /// cleared; the vertex material (+0x2C) released when set and cleared.</summary>
    protected override void Destruct()
    {
        for (int i = 0; i < 8; i++)
        {
            Textures[i]?.ReleaseRef();
            Textures[i] = null;
        }
        Material?.ReleaseRef();
        Material = null;
    }

    /// <summary>0092E840(shader): +0x28 = shader, then 0093B3C0 on it (the fog bits for the blend).</summary>
    public void SetShader(uint shader)
    {
        Shader = shader;
        Shader = EnbMeshModelClass.FogShader(Shader);
    }
}
