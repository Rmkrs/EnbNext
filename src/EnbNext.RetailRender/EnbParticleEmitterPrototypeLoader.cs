namespace EnbNext.RetailRender;

/// <summary>The particle emitter prototype loader (vtable 00B10918; the retail global 00BFAE1C, which the game registers
/// after the asset manager is made, 00442AC0 at 00442E5C). (the vtable, 009142F0, 00917450 and the prototype's
/// slots).</summary>
public sealed class EnbParticleEmitterPrototypeLoader : IEnbPrototypeLoader
{
    /// <summary>The global 00BFAE1C.</summary>
    public static readonly EnbParticleEmitterPrototypeLoader Instance = new();

    /// <summary>vt+0 Chunk_Type 009142F0: 0x500 (W3D_CHUNK_EMITTER).</summary>
    public uint ChunkType() => 0x500;

    /// <summary>vt+4 Load 00917450(loader): AllocateMemory(0x2DC) and the definition constructor 00914310 (a failed
    /// allocation gives null); its Load (vt+4): 0 wraps it in a new 0xC prototype (vtable 00B10A60, +4 chain 0, +8 the
    /// definition); any other result destroys the definition (vt+0 with 1) and gives null.</summary>
    public EnbPrototypeClass? Load(EnbChunkLoadClass loader)
    {
        var definition = new EnbParticleEmitterDefinition();
        if (definition.Load(loader) == 0) return new EnbParticleEmitterPrototype(definition);
        definition.ScalarDeletingDestructor(1);
        return null;
    }
}

/// <summary>The particle emitter prototype (0xC bytes {vtable 00B10A60, +4 chain, +8 the definition}).</summary>
public sealed class EnbParticleEmitterPrototype(EnbParticleEmitterDefinition definition) : EnbPrototypeClass
{
    /// <summary>+8: the emitter definition (owned).</summary>
    public EnbParticleEmitterDefinition? Definition = definition;

    /// <summary>vt+4 = 009174C0: the definition's name (+4).</summary>
    public override string? GetName() => Definition!.Name;
    /// <summary>vt+8 = 009174D0: 0xF.</summary>
    public override int GetClassId() => 0xF;
    /// <summary>vt+0xC = 00917440: Create_From_Definition 0097D910(+8).</summary>
    public override EnbRenderObjClass Create() => EnbParticleEmitterClass.CreateFromDefinition(Definition!);

    /// <summary>The destructor 009174F0: the definition, when set, destroyed through its vt+0 (1); the base vtable
    /// 00AEA5B4 written back.</summary>
    public override void Destroy()
    {
        Definition?.ScalarDeletingDestructor(1);
    }
}
