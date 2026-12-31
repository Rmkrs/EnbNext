using EnbNext.Assets;

namespace EnbNext.Engine;

/// <summary>The ends of a bar, out of the picture of the bar in the cockpit.</summary>
internal static class EnbBarStops
{
    /// <summary>The two stops out of the picture of that bar, whose corners have these places on it.</summary>
    internal static (EnbTextureImage Left, EnbTextureImage Right)? CutStops(EnbTextureImage texture, ReadOnlySpan<System.Numerics.Vector2> corners)
    {
        var uv = corners.ToArray(); if (uv.Length == 0) return null;
        int u0 = (int)Math.Round(uv.Min(c => c.X) * texture.Width), u1 = (int)Math.Round(uv.Max(c => c.X) * texture.Width);
        int v0 = (int)Math.Floor(uv.Min(c => c.Y) * texture.Height), v1 = (int)Math.Ceiling(uv.Max(c => c.Y) * texture.Height);
        u0 = Math.Clamp(u0, 0, texture.Width - 1); u1 = Math.Clamp(u1, u0 + 1, texture.Width); v0 = Math.Clamp(v0, 0, texture.Height - 1); v1 = Math.Clamp(v1, v0 + 1, texture.Height);
        int width = texture.Width;
        int Lum(int x, int y) { var c = texture.Pixels.Span[y * width + x]; return c.A < 40 ? 0 : (c.R + c.G + c.B) / 3; }
        // Lit rows: where the column just inside the left end is bright.
        int probe = Math.Min(u0 + 3, u1 - 1), top = -1, bottom = -1;
        for (int y = v0; y < v1; y++) if (Lum(probe, y) >= 90) { if (top < 0) top = y; bottom = y; }
        if (top < 0) return null;
        int middle = (top + bottom) / 2;
        // Skip any transparent texel columns at the region's edges, then take each stop up to the channel's dark interior.
        while (u0 < u1 && Lum(u0, middle) < 40) u0++;
        while (u1 > u0 && Lum(u1 - 1, middle) < 40) u1--;
        int leftEnd = u0; while (leftEnd < u1 && Lum(leftEnd, middle) >= 40) leftEnd++;
        int rightStart = u1; while (rightStart > leftEnd && Lum(rightStart - 1, middle) >= 40) rightStart--;
        if (leftEnd <= u0 || rightStart >= u1) return null;
        return (Crop(u0, leftEnd), Crop(rightStart, u1));

        EnbTextureImage Crop(int x0, int x1) => EnbTextureImage.CreateRuntimeArgb8(texture.Pixels.Span, width, x0, top, x1, bottom + 1);
    }
}
