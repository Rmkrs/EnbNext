namespace EnbNext.RetailRender;

/// <summary>The HLOD prototype loader (vtable 00B13214; the retail global 00C0B748, set by the static initializer
/// 0098ABE0, fifth in the asset manager's loader list).</summary>
public sealed class EnbHLodLoader : IEnbPrototypeLoader
{
    /// <summary>The global 00C0B748.</summary>
    public static readonly EnbHLodLoader Instance = new();

    /// <summary>vt+0 Chunk_Type 0098AC00: 0x700 (W3D_CHUNK_HLOD).</summary>
    public uint ChunkType() => 0x700;

    /// <summary>vt+4 Load 0098AC20: a new definition (0x24: names / levels 0, +0x10 the additional-models entry with
    /// FLT_MAX, +0x20 0) loads (0098B5D0); 0 -> a new prototype (0xC: vtable 00B1321C, chain 0, the definition); else the
    /// definition is freed and null.</summary>
    public EnbPrototypeClass? Load(EnbChunkLoadClass loader)
    {
        var def = new EnbHLodDefinition();
        if (def.LoadW3D(loader) != 0)
        {
            def.Object20?.ReleaseRef();
            def.Object20 = null;
            return null;
        }
        return new EnbHLodPrototype(def);
    }
}

/// <summary>The HLOD prototype (0xC bytes {vtable 00B1321C, +4 chain, +8 definition}); its destructor 0098AD30 frees
/// the definition.</summary>
public sealed class EnbHLodPrototype : EnbPrototypeClass
{
    /// <summary>0098AC20's construction: no chain, the loaded definition.</summary>
    public EnbHLodPrototype(EnbHLodDefinition definition) => Definition = definition;

    /// <summary>+8.</summary>
    public EnbHLodDefinition Definition { get; }

    /// <summary>vt+4 = 0098AD10: the definition's name (+0).</summary>
    public override string? GetName() => Definition.Name;
    /// <summary>vt+8 = 0098AD20: 0x19.</summary>
    public override int GetClassId() => 0x19;
    /// <summary>vt+0xC = 0098ADE0: a new HLOD (0x130) built by 0098C420 from the definition.</summary>
    public override EnbRenderObjClass Create() => new EnbHLodClass(Definition, EnbW3DAssetManager.Instance!);

    /// <summary>The destructor 0098AD30: the definition's name (+0) and second string (+4) freed, its models array
    /// (+0xC) destroyed (00909500 with 0098BA10) and freed, +8 = 0; the object at +0x20 released (its count at +0x14
    /// of the pointer, vt+0 through +0x10 at 0), +0x20 = 0; 0098BA70 on +0x10; the definition freed. The strings and
    /// arrays are managed memory here; the release is the observable step.</summary>
    public override void Destroy()
    {
        Definition.Object20?.ReleaseRef();
        Definition.Object20 = null;
    }
}
