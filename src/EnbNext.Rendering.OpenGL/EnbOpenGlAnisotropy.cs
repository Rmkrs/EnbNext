namespace EnbNext.Rendering.OpenGL;

/// <summary>Whether the card filters by the angle.</summary>
public static class EnbOpenGlAnisotropy
{
    public static bool SupportsAnisotropicFiltering(IReadOnlySet<string> extensions)
    {
        ArgumentNullException.ThrowIfNull(extensions);
        return extensions.Contains("GL_EXT_texture_filter_anisotropic") ||
               extensions.Contains("GL_ARB_texture_filter_anisotropic");
    }
}
