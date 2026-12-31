using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender;

/// <summary>The 0x404-byte set on 00979180's stack: +0 texture 0, +0x100 texture 1, +0x200 the vertex material and +0x300 the
/// shader of each combination, 64 of each, and +0x400 the count.</summary>
public struct EnbTextureCombinationSet
{
    [InlineArray(64)]
    private struct References
    {
        private object? _first;
    }

    [InlineArray(64)]
    private struct Words
    {
        private uint _first;
    }

    private References _texture0;
    private References _texture1;
    private References _materials;
    private Words _shaders;
    /// <summary>+0x400.</summary>
    public int Count;

    /// <summary>009794C0(textures, vertex material, shader): false when an entry has the same two textures, a vertex material
    /// with the same checksum (the new one's is brought up to date first; none counts as 0) and the same shader; else it is
    /// stored behind the last one: true. Retail does not test the count: the 65th combination of a pass is written over the
    /// next column, and its shader over the count itself. Here that write is out of range.</summary>
    public bool Add(object? texture0, object? texture1, object? vertexMaterial, uint shader)
    {
        for (int i = 0; i < Count; i++)
        {
            if (!ReferenceEquals(texture0, _texture0[i]) || !ReferenceEquals(texture1, _texture1[i])) continue;
            int checksum = EnbFVFContainer.Checksum(vertexMaterial);
            if (checksum == EnbFVFContainer.Checksum(_materials[i]) && shader == _shaders[i]) return false;
        }
        _texture0[Count] = texture0;
        _texture1[Count] = texture1;
        _materials[Count] = vertexMaterial;
        _shaders[Count] = shader;
        Count++;
        return true;
    }
}
