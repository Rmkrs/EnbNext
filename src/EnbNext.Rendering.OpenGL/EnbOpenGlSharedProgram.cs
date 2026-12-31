namespace EnbNext.Rendering.OpenGL;

/// <summary>One compiled program, shared by every one of a context that draws pictures with the same shader source.</summary>
internal sealed class EnbOpenGlSharedProgram(GlInterface gl, string vertex, string fragment, int program)
{
    private static readonly List<EnbOpenGlSharedProgram> Programs = [];
    public readonly int Program = program;
    public int Users;
    private readonly GlInterface _gl = gl;
    private readonly string _vertex = vertex, _fragment = fragment;

    public static EnbOpenGlSharedProgram? Find(GlInterface gl, string vertex, string fragment)
    {
        lock (Programs)
            return Programs.Find(p => ReferenceEquals(p._gl, gl) && p._vertex == vertex && p._fragment == fragment);
    }

    public static EnbOpenGlSharedProgram Add(GlInterface gl, string vertex, string fragment, int program)
    {
        var shared = new EnbOpenGlSharedProgram(gl, vertex, fragment, program);
        lock (Programs) Programs.Add(shared);
        return shared;
    }

    /// <summary>One user lets go of it; true when that was the last, who deletes it. A lost context (no GL) has already retired the program, so it is forgotten for every user.</summary>
    public bool Release(GlInterface? gl)
    {
        lock (Programs)
        {
            if (gl is null) { Programs.Remove(this); return false; }
            if (--Users > 0) return false;
            Programs.Remove(this);
            return true;
        }
    }
}
