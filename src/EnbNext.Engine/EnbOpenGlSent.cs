using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Rendering.OpenGL;

namespace EnbNext.Engine;

/// <summary>What GL has from the adapter already: a draw gives it only what is another. Most draws of a picture differ in little more
/// than the world matrix, and what is sent again costs the driver as much as what is new. Whatever draws without the adapter ends with
/// <see cref="Forget"/> (EnbOpenGlDX8Device.ResyncGlState), and so does each picture; the next draw then sends everything.</summary>
internal sealed unsafe class EnbOpenGlSent
{
    /// <summary>The fixed-function program's uniforms, each with its place among the kept values.</summary>
    internal enum Uniform { Clip, Pixel, World, View, Projection, Lighting, Lights, Stages, Bump, TexTransform, TexGen, TexGenState, Count }

    private const int Longest = 64; // vectors
    private readonly Vector4[] _values = new Vector4[(int)Uniform.Count * Longest];
    private readonly int[] _lengths = new int[(int)Uniform.Count];

    /// <summary>Does the program have these values? They are what it has from here on.</summary>
    internal bool Has(Uniform uniform, ReadOnlySpan<Vector4> values)
    {
        var kept = _values.AsSpan((int)uniform * Longest, values.Length);
        // As bytes: a value that is no number is not another one each time.
        if (_lengths[(int)uniform] == values.Length && MemoryMarshal.AsBytes(kept).SequenceEqual(MemoryMarshal.AsBytes(values))) return true;
        values.CopyTo(kept);
        _lengths[(int)uniform] = values.Length;
        return false;
    }

    /// <summary>Nothing that the lighting is made of has changed since it was sent.</summary>
    internal bool Lighting { get; set; }

    private const int Unknown = -1, Units = 2 * EnbOpenGlDX8Device.ProgramStages;
    private int _arrayBuffer = Unknown, _elementBuffer = Unknown, _unit = Unknown;
    private readonly int[] _textures = new int[2 * Units];

    internal EnbOpenGlSent() => Forget();

    internal void BindBuffer(EnbGlApi gl, int target, int name)
    {
        ref int bound = ref target == EnbGlConstants.GL_ARRAY_BUFFER ? ref _arrayBuffer : ref _elementBuffer;
        if (bound == name) return;
        bound = name;
        gl.BindBuffer(target, name);
    }

    private const int GlTexture0 = 0x84C0, GlTexture2D = 0x0DE1;

    internal void Activate(EnbGlApi gl, int unit)
    {
        if (_unit == unit) return;
        _unit = unit;
        gl.ActiveTexture(GlTexture0 + unit);
    }

    internal void BindTexture(EnbGlApi gl, int unit, int target, int name)
    {
        ref int bound = ref _textures[2 * unit + (target == GlTexture2D ? 0 : 1)];
        if (bound == name) return;
        bound = name;
        Activate(gl, unit);
        gl.BindTexture(target, name);
    }

    /// <summary>Something was bound on whichever unit is the active one, to be written, or a texture is gone and its name free for another.</summary>
    internal void ForgetTextures() => Array.Fill(_textures, Unknown);

    /// <summary>A buffer is gone: GL has none in its place, and the name is free for another.</summary>
    internal void ForgetBuffers()
    {
        _arrayBuffer = _elementBuffer = Unknown;
        _attributes = default;
    }

    private (int Buffer, uint Fvf, int Stride, int Offset) _attributes;

    /// <summary>Do the vertex attributes read this buffer this way? They do from here on.</summary>
    internal bool HasAttributes(int buffer, uint fvf, int stride, int offset)
    {
        if (_attributes == (buffer, fvf, stride, offset)) return true;
        _attributes = (buffer, fvf, stride, offset);
        return false;
    }

    /// <summary>A vs.1.1 program set them its own way.</summary>
    internal void ForgetAttributes() => _attributes = default;

    /// <summary>GL may have anything.</summary>
    internal void Forget()
    {
        Array.Clear(_lengths);
        Lighting = false;
        ForgetBuffers();
        ForgetTextures();
        _unit = Unknown;
    }
}
