using EnbNext.Engine;

namespace EnbNext.Net7.Tests;

/// <summary>Lets the shared text surface DAT_00BE67C8 go, which lives on the retail heap: a test that only forgot it would keep
/// its block and the device under it.</summary>
internal static class EnbSharedTextSurface
{
    public static void Drop()
    {
        if (!EnbFontTextTexture.SharedSurface.IsNull) EnbFontTextTexture.SharedSurface.ReleaseRef();
        EnbFontTextTexture.SharedSurface = default;
    }
}
