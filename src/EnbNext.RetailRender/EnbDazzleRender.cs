using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The dazzle draw: the layer render 0096EB60 (the MainView dazzle pass), Dazzle::Render 0096C890 per queued
/// dazzle and the lens flares 0096A420. Vertices are FVF 0x252 (stride 0x2C): only the position (+0), the diffuse
/// (+0x18) and uv0 (+0x1C) are written, as retail writes them.</summary>
public static class EnbDazzleRender
{
    private const int Stride = 0x2C;
    /// <summary>DAT_00AE7244 (0.0f): the zero components of the corner vectors.</summary>
    private const float Zero = 0f;

    /// <summary>0096EB60(camera): nothing without a camera; the camera apply 00945440; the cached vertex material
    /// released (0x4000); then for every type with a table entry (C07504) whose layer count (vt+0 0096EC00) is not 0 each
    /// queued dazzle (+0x8C chain) drawn by 0096C890 and the type's list cleared (vt+4 0096EC30).</summary>
    public static void RenderLayer(EnbDazzleLayer layer, EnbCameraClass? camera)
    {
        if (camera is null) return;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        camera.Apply(dx8);
        dx8.SetCachedMaterial(null);
        for (uint type = 0; type < EnbDazzleTables.TypeCount; type++)
        {
            if (EnbDazzleTables.Types[type] is null || layer.GetVisibleCount(type) == 0) continue;
            for (var d = layer.Lists[type]; d is not null; d = d.NextOnLayer)
                RenderDazzle(d, camera);
            layer.ClearVisible(type);
        }
    }

    /// <summary>Dazzle::Render 0096C890 (asm 0096C890..0096E25F). The world (00BFFE4C, identity while 0x40000) and the
    /// view (00BFFE8C, identity while 0x80000) caches and the device projection (vt+0x98, call count + 1) saved; the
    /// camera's 00941E60 (Validate_Transform; the translation is not used); the aspect from the display mode 009178F0
    /// (width &gt; height: y scale width / height, else x scale height / width). A dynamic VB (type 2, FVF 0x252, the
    /// lens flare's count * 4 + 8) takes, in order: the dazzle quad (intensity +0x94 &gt; 0), the halo quad (+0x9C neither
    /// 0 nor NaN) and the flares 0096A420 (a lens flare and +0x94 &gt; 0). With nothing to draw the VB is retired. Else
    /// 00924F60(vb); a dynamic IB (type 2, the largest triangle count * 3) of quads (4q, 4q+1, 4q+2, 4q, 4q+2, 4q+3);
    /// the identity world (0x40001) and view (0x80002) and the identity projection (C00630 / C005B0 = 0, vt+0x94); the
    /// halo (base vertex the dazzle's 4, shader C0750C, texture type +8 from +0x18, the dazzle's 00941E60), the dazzle
    /// (base 0, shader C07528, texture type +4 from +0x14) and the flares (base dazzle + halo, shader C07528, the lens
    /// flare's +4 from +0xC), each EnbDX8DrawTriangleList 00925460(0, triangles, 0, the flare count + 4 or 4); the
    /// projection restored (vt+0x94), the world and view caches written back with dirty = (dirty &amp; 0xFFF3FFFF) | 3;
    /// the IB access retired, then the VB access.</summary>
    public static void RenderDazzle(EnbDazzleRenderObjClass d, EnbCameraClass camera)
    {
        var assets = EnbW3DAssetManager.Instance!;
        var dx8 = assets.Dx8!;
        Matrix4x4 savedView = (dx8.Dirty & EnbDX8DirtyMask.ViewIdentity) != 0 ? Matrix4x4.Identity : dx8.View;
        Matrix4x4 savedWorld = (dx8.Dirty & EnbDX8DirtyMask.WorldIdentity) != 0 ? Matrix4x4.Identity : dx8.World;
        Matrix4x4 savedProjection = dx8.GetDeviceTransform(3);
        camera.ValidateTransform();
        // asm 0096D160: FILD width, FILD height; FCOMP width against height; TEST AH,0x41.
        float width = dx8.DisplayWidth, height = dx8.DisplayHeight;
        float aspectX = 1f, aspectY = 1f;
        if (width > height) aspectY = width / height;
        else aspectX = height / width;

        var type = EnbDazzleTables.Types[d.Type]!;
        float haloScaleX = type.HaloScaleX, haloScaleY = type.HaloScaleY;
        float dazzleScaleX = type.DazzleScaleX * d.DazzleScale;
        float dazzleScaleY = type.DazzleScaleY * d.DazzleScale;
        EnbLensflareClass? flare = null;
        int flareVertices = 0;
        if (type.LensflareIndex < EnbDazzleTables.LensflareCount)
        {
            flare = EnbDazzleTables.Lensflares[type.LensflareIndex];
            if (flare is not null) flareVertices = flare.FlareCount << 2;
        }
        var vb = new EnbDynamicVBAccess(dx8, 2, 0x252, (ushort)(short)(flareVertices + 8));
        var dest = vb.Lock();
        float hx = haloScaleX * aspectX;
        float sx = dazzleScaleX * aspectX;
        float hy = haloScaleY * aspectY;
        float sy = dazzleScaleY * aspectY;
        int dazzleCount = 0, haloCount = 0, flareCount = 0, numVertices = 4;
        var p = d.ScreenPosition;
        if (d.Intensity > 0f)
        {
            dazzleCount = 4;
            float i = d.Intensity;
            float b = type.DazzleColor.Z * d.DazzleColorScale.Z;
            float g = type.DazzleColor.Y * d.DazzleColorScale.Y;
            float r = type.DazzleColor.X * d.DazzleColorScale.X;
            r *= i;
            g *= i;
            b *= i;
            uint colour = PackColour(r, g, b);
            float s = d.Size;
            // X = (sx, 0, 0), Y = (0, sy, 0): the corners (X - Y) * S + P, (Y + X) * S + P, P - (X - Y) * S, P - (Y + X) * S.
            float dx = sx - Zero, dy = Zero - sy, dz = Zero - Zero;
            float ex = Zero + sx, ey = sy + Zero, ez = Zero + Zero;
            WriteVertex(dest, 0, dx * s + p.X, s * dy + p.Y, s * dz + p.Z, colour, 0f, 0f);
            WriteVertex(dest, 1, ex * s + p.X, s * ey + p.Y, s * ez + p.Z, colour, 1f, 0f);
            WriteVertex(dest, 2, p.X - dx * s, p.Y - s * dy, p.Z - s * dz, colour, 1f, 1f);
            WriteVertex(dest, 3, p.X - ex * s, p.Y - s * ey, p.Z - s * ez, colour, 0f, 1f);
        }
        float halo = d.HaloIntensity;
        if (!(halo == 0f || float.IsNaN(halo)))
        {
            haloCount = 4;
            float b = type.HaloColor.Z * d.HaloColorScale.Z;
            float g = type.HaloColor.Y * d.HaloColorScale.Y;
            float r = type.HaloColor.X * d.HaloColorScale.X;
            r *= halo;
            g *= halo;
            b *= halo;
            uint colour = PackColour(r, g, b);
            // X = (hx, 0, 0), Y = (0, hy, 0), not scaled by the size: (X - Y) + P, (Y + X) + P, -(X - Y) + P, -(Y + X) + P.
            float dx = hx - Zero, dy = Zero - hy, dz = Zero - Zero;
            float ex = Zero + hx, ey = hy + Zero, ez = Zero + Zero;
            var q = dest[(dazzleCount * Stride)..];
            WriteVertex(q, 0, dx + p.X, dy + p.Y, dz + p.Z, colour, 0f, 0f);
            WriteVertex(q, 1, ex + p.X, ey + p.Y, ez + p.Z, colour, 1f, 0f);
            WriteVertex(q, 2, -dx + p.X, -dy + p.Y, -dz + p.Z, colour, 1f, 1f);
            WriteVertex(q, 3, -ex + p.X, -ey + p.Y, -ez + p.Z, colour, 0f, 1f);
        }
        if (flare is not null && d.Intensity > 0f)
        {
            var at = d.ProjectedPosition;
            RenderLensflare(flare, dest[((dazzleCount + haloCount) * Stride)..], ref flareCount, aspectX, aspectY,
                d.LensflareIntensity * d.Intensity, new Vector3(at.X, at.Y, at.Z));
            numVertices = flareCount + 4;
        }
        vb.Unlock();
        int dazzleTriangles = dazzleCount >> 1, haloTriangles = haloCount >> 1, flareTriangles = flareCount >> 1;
        int most = dazzleTriangles;
        if (haloTriangles > most) most = haloTriangles;
        if (flareTriangles > most) most = flareTriangles;
        if (most == 0)
        {
            vb.Retire();
            return;
        }
        dx8.SetDynamicVertexBuffer(vb);
        var ib = new EnbDynamicIBAccess(dx8, 2, (ushort)(most * 3));
        var indices = ib.Lock();
        for (int quad = 0; quad < most / 2; quad++)
        {
            ushort v = (ushort)(quad * 4);
            var six = indices.Slice(quad * 6, 6);
            six[0] = v;
            six[1] = (ushort)(v + 1);
            six[2] = (ushort)(v + 2);
            six[3] = v;
            six[4] = (ushort)(v + 2);
            six[5] = (ushort)(v + 3);
        }
        ib.Unlock();
        dx8.SetWorldIdentity();
        dx8.SetViewIdentity();
        dx8.SetTransformCached(3, Matrix4x4.Identity);
        if (haloTriangles != 0)
        {
            dx8.SetDynamicIndexBuffer(ib, (ushort)dazzleCount);
            dx8.SetShader(EnbDazzleTables.DazzleShader); // C0750C
            var t = EnbDazzleTables.Types[d.Type]!;
            t.HaloTexture ??= assets.GetTexture(t.HaloTextureName, 0, 0, true);
            dx8.SetTexture(0, t.HaloTexture); // inline in 0096C890, as the two below: it counts the new one and lets the old one go
            d.ValidateTransform(); // 00941E60 on the dazzle; the translation it writes is not read
            dx8.DrawTriangleList(0, haloTriangles, 0, numVertices);
        }
        if (dazzleTriangles != 0)
        {
            dx8.SetDynamicIndexBuffer(ib, 0);
            dx8.SetShader(EnbDazzleTables.HaloShader); // C07528
            var t = EnbDazzleTables.Types[d.Type]!;
            t.DazzleTexture ??= assets.GetTexture(t.DazzleTextureName, 0, 0, true);
            dx8.SetTexture(0, t.DazzleTexture);
            dx8.DrawTriangleList(0, dazzleTriangles, 0, numVertices);
        }
        if (flareTriangles != 0)
        {
            dx8.SetDynamicIndexBuffer(ib, (ushort)(dazzleCount + haloCount));
            dx8.SetShader(EnbDazzleTables.HaloShader); // C07528
            flare!.Texture ??= assets.GetTexture(flare.TextureName, 0, 0, true);
            dx8.SetTexture(0, flare.Texture);
            dx8.DrawTriangleList(0, flareTriangles, 0, numVertices);
        }
        dx8.SetTransformCached(3, Matrix4x4.Transpose(savedProjection));
        dx8.RestoreWorldAndView(savedWorld, savedView);
        ib.Retire();
        vb.Retire();
    }

    /// <summary>0096A420(vertices, count, x scale, y scale, intensity, position): len = sqrt(x^2 + y^2) + 1.0 (double
    /// 00AE9AA0); per flare A = location * x, B = location * y, s = len * size, C = s * x scale, D = s * y scale; the
    /// colour intensity * FlareColor, each component above 1.0 clamped (TEST AH,0x41), packed under chop; the corners
    /// (C + A, B - D) uv (u0, v0), (C + A, D + B) uv (u1, v0), (A - C, D + B) uv (u1, v1), (A - C, B - D) uv (u0, v1), z
    /// the position's z; count + 4 per flare.</summary>
    public static void RenderLensflare(EnbLensflareClass flare, Span<byte> dest, ref int count, float scaleX, float scaleY,
        float intensity, Vector3 position)
    {
        float z = position.Z;
        float xx = position.X * position.X;
        float yy = position.Y * position.Y;
        float len = MathF.Sqrt(xx + yy) + 1f;
        for (int i = 0; i < flare.FlareCount; i++)
        {
            float location = flare.Locations![i];
            float a = location * position.X;
            float b = location * position.Y;
            float s = len * flare.Sizes![i];
            float c = s * scaleX;
            float dd = s * scaleY;
            var colours = flare.Colors!;
            float cb = intensity * colours[i * 3 + 2];
            float cg = intensity * colours[i * 3 + 1];
            float cr = intensity * colours[i * 3];
            uint colour = PackColour(cr, cg, cb);
            var uv = flare.UVs!;
            float u0 = uv[i * 4], v0 = uv[i * 4 + 1], u1 = uv[i * 4 + 2], v1 = uv[i * 4 + 3];
            float right = c + a, bottom = b - dd, top = dd + b, left = a - c;
            var q = dest[(i * 4 * Stride)..];
            WriteVertex(q, 0, right, bottom, z, colour, u0, v0);
            WriteVertex(q, 1, right, top, z, colour, u1, v0);
            WriteVertex(q, 2, left, top, z, colour, u1, v1);
            WriteVertex(q, 3, left, bottom, z, colour, u0, v1);
            count += 4;
        }
    }

    /// <summary>The inline colour pack of 0096C890 / 0096A420: each component above 1.0 (00AE7240) set to 1.0, then
    /// under FLDCW chop (0xC00) alpha 1.0, r, g, b times 255.0 stored by FISTP and packed as a &lt;&lt; 24 | r &lt;&lt; 16 | g
    /// &lt;&lt; 8 | b, unmasked.</summary>
    public static uint PackColour(float r, float g, float b)
    {
        if (r > 1f) r = 1f;
        if (g > 1f) g = 1f;
        if (b > 1f) b = 1f;
        return (uint)(EnbHslAdjust.Chop255(1f) << 24 | EnbHslAdjust.Chop255(r) << 16 | EnbHslAdjust.Chop255(g) << 8
            | EnbHslAdjust.Chop255(b));
    }

    private static void WriteVertex(Span<byte> dest, int index, float x, float y, float z, uint colour, float u, float v)
    {
        var at = dest.Slice(index * Stride, Stride);
        BinaryPrimitives.WriteSingleLittleEndian(at, x);
        BinaryPrimitives.WriteSingleLittleEndian(at[4..], y);
        BinaryPrimitives.WriteSingleLittleEndian(at[8..], z);
        BinaryPrimitives.WriteUInt32LittleEndian(at[0x18..], colour);
        BinaryPrimitives.WriteSingleLittleEndian(at[0x1C..], u);
        BinaryPrimitives.WriteSingleLittleEndian(at[0x20..], v);
    }
}
