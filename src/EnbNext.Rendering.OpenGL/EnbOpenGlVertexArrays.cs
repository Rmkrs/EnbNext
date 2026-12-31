namespace EnbNext.Rendering.OpenGL;

/// <summary>Whether the context draws only with a vertex array.</summary>
internal static class EnbOpenGlVertexArrays
{
    public static bool RequiresVertexArray(GlVersion version)
        => version.Type == GlProfileType.OpenGL &&
           !version.IsCompatibilityProfile &&
           version.Major >= 3;
}
