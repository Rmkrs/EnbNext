namespace EnbNext.RetailRender;

/// <summary>WW3D's decal system with pools of a fixed size (vtable 00B12F24 over DecalSystemClass 00B12EF4, 0x14 bytes). A decal's id is its pool (the high word) and
/// its place there; each place has the list of the meshes the decal went onto. The next decal of the same place takes the old one off those meshes first. Retail
/// makes all lists with the system (0x18 bytes each); here a place gets its list with its first decal, for every game object has a system and only a damaged ship
/// uses it.</summary>
public sealed class EnbMultiFixedPoolDecalSystem : IEnbDecalSystem
{
    // +0xC, +0x10: the pools, each {the lists, their number}.
    private readonly EnbMultiListClass<EnbMeshClass>?[][] _pools;

    /// <summary>+4: the pool of the next decal.</summary>
    public int Pool;
    /// <summary>+8: its place in the pool.</summary>
    public int Slot;

    /// <summary>00981520(number of pools, their sizes)</summary>
    public EnbMultiFixedPoolDecalSystem(params ReadOnlySpan<int> sizes)
    {
        _pools = new EnbMultiListClass<EnbMeshClass>?[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++) _pools[i] = new EnbMultiListClass<EnbMeshClass>?[sizes[i]];
    }

    /// <summary>+0xC [pool] +4: how many decals the pool holds.</summary>
    public int SizeOf(int pool) => _pools[pool].Length;

    /// <summary>Whether the mesh has the decal of that place.</summary>
    public bool Holds(int pool, int slot, EnbMeshClass mesh) => _pools[pool][slot]?.Contains(mesh) ?? false;

    /// <summary>vt+0x10 = 006F2C90: the id of the next decal.</summary>
    public uint GenerateDecalId() => (uint)(Pool << 16) | (ushort)Slot;

    /// <summary>vt+4 = 00981A40: the old decal of the place goes, and there is a generator (0xF8 bytes) for the new one.</summary>
    public EnbDecalGeneratorClass LockGenerator()
    {
        Remove(Pool, Slot);
        return new EnbDecalGeneratorClass(GenerateDecalId(), this);
    }

    /// <summary>vt+8 = 00981BB0: what the place holds goes once more, then it takes over the meshes of the generator, the last one first, and the
    /// generator is destroyed.</summary>
    public void UnlockGenerator(EnbDecalGeneratorClass generator)
    {
        int pool = (int)(generator.DecalId >> 16), slot = (int)(generator.DecalId & 0xFFFF);
        Remove(pool, slot);
        if (!generator.MeshList.IsEmpty)
        {
            var list = _pools[pool][slot] ??= new EnbMultiListClass<EnbMeshClass>();
            for (var node = generator.MeshList.Sentinel.Next!; node != generator.MeshList.Sentinel; node = node.Next!) list.AddHead((EnbMeshClass)node.Object!);
        }
        generator.Destroy();
    }

    /// <summary>vt+0xC = 00981CC0: a decal mesh goes; its mesh is on the place's list no more.</summary>
    public void DecalRemoved(uint decalId, EnbDecalMeshClass mesh)
    {
        if (mesh.Parent is { } parent) _pools[decalId >> 16][decalId & 0xFFFF]?.Remove(parent);
    }

    /// <summary>00981D20: the decal of one place off all its meshes.</summary>
    public void Remove(int pool, int slot)
    {
        if (_pools[pool][slot] is not { } list) return;
        uint id = (uint)(pool << 16) | (ushort)slot;
        for (var node = list.Sentinel.Next!; node != list.Sentinel; node = node.Next!) ((EnbMeshClass)node.Object!).DeleteDecal(id);
        while (!list.IsEmpty) list.PopFirst();
    }

    /// <summary>00981DA0: all decals of a pool.</summary>
    public void RemoveAll(int pool)
    {
        for (int i = 0; i < _pools[pool].Length; i++) Remove(pool, i);
    }

    /// <summary>The destructor 009819C0: the lists let their meshes go; the decals on them stay.</summary>
    public void Destroy()
    {
        foreach (var pool in _pools)
            foreach (var list in pool)
                while (list is { IsEmpty: false }) list.PopFirst();
    }
}
