using System.Numerics;
using System.Runtime.InteropServices;

namespace EnbNext.RetailRender;

public sealed partial class EnbLandDisplacement
{
    /// <summary>+0x40..+0x7F: the four side planes 00468240 writes (normal, distance), a point inside being below 0.</summary>
    public readonly Vector4[] Planes = new Vector4[4];
    /// <summary>+0x80..+0x8F: the device's fog start and fog end, their difference, and a dword nothing here writes; shader
    /// constant 10.</summary>
    public Vector4 Fog;

    // 00BDC0C8: shader constant 11.
    private static readonly Vector4 s_constant11 = new(0f, 1f, 0.5f, 2f);

    /// <summary>00466F60(rinfo) (thiscall, RET 4): nothing without +0x11. The land drawn by the displacement hardware, straight
    /// on the device, with no call counted. S = the field's scales times its size; the device's projection P and world (its view
    /// is read too, but the camera's view V replaces it); 009254A0; M = transpose(S * V * P), flipped view V * F with F = diag(1,
    /// 1, -1, 1) set; the constants 6..9 = M; the fog color, start and end read back, constant 10 = +0x80, 11 = (0, 1, 0.5, 2);
    /// with +0x0C the planes 00468240; the tessellation factors 00468D50; constant 4 = (the rate, 0, 32, a dword 1), 5 = (1, 0,
    /// 0, 0); stage 4 linear in all three filters and clamped both ways, the displacement texture, the shader, wireframe with
    /// +0x12, the buffers, S as the world, the indexed draw; then the fill mode, V and the old world set again.</summary>
    public void Render(ref EnbRenderInfoClass rinfo)
    {
        if (!Active) return;
        var device = dx8.Device;
        var field = HeightField!;
        float size = (float)field.Size;
        var scale = Matrix4x4.CreateScale(field.ScaleX * size, field.ScaleY * size, field.ScaleZ * size);
        var projection = device.GetTransform(3);
        device.GetTransform(2);
        var world = device.GetTransform(0x100);
        dx8.ApplyDirtyState();
        var view = EnbTextureCategory.ToD3D(rinfo.Camera.GetViewMatrix());
        var flip = Matrix4x4.Identity;
        flip.M33 = -1f;
        var m = Matrix4x4.Transpose(EnbD3DXMath.MatrixMultiply(EnbD3DXMath.MatrixMultiply(scale, view), projection));
        device.SetTransform(2, EnbD3DXMath.MatrixMultiply(view, flip));
        device.SetVertexShaderConstant(6, MemoryMarshal.Cast<Matrix4x4, Vector4>(new ReadOnlySpan<Matrix4x4>(in m)));
        device.GetRenderState(0x1C);
        Fog.X = BitConverter.UInt32BitsToSingle(device.GetRenderState(0x24));
        Fog.Y = BitConverter.UInt32BitsToSingle(device.GetRenderState(0x25));
        Fog.Z = Fog.Y - Fog.X;
        device.SetVertexShaderConstant(0xA, new ReadOnlySpan<Vector4>(in Fog));
        device.SetVertexShaderConstant(0xB, new ReadOnlySpan<Vector4>(in s_constant11));
        if (Field0C != 0) UpdatePlanes(scale);
        UpdateTessellation();
        var constant = new Vector4(TessellationRate, 0f, 32f, BitConverter.Int32BitsToSingle(1));
        device.SetVertexShaderConstant(4, new ReadOnlySpan<Vector4>(in constant));
        constant = new Vector4(1f, 0f, 0f, 0f);
        device.SetVertexShaderConstant(5, new ReadOnlySpan<Vector4>(in constant));
        device.SetTextureStageState(4, 0x10, 2);
        device.SetTextureStageState(4, 0x11, 2);
        device.SetTextureStageState(4, 0x12, 2);
        device.SetTextureStageState(4, 0xD, 1);
        device.SetTextureStageState(4, 0xE, 1);
        device.SetTexture(4, DisplacementTexture);
        device.SetVertexShader(VertexShader);
        if (Field12) device.SetRenderState(8, 2);
        device.SetStreamSource(0, VertexBuffer, 0x34);
        device.SetIndices(IndexBuffer, 0);
        device.SetTransform(0x100, scale);
        device.DrawIndexedPrimitive(4, 0, VertexCount, 0, IndexCount / 3);
        if (Field12) device.SetRenderState(8, 3);
        device.SetTransform(2, view);
        device.SetTransform(0x100, world);
    }

    /// <summary>00468240(camera, world) (thiscall, RET 8; the camera is not read): M = transpose(world * (V * F) * P)
    /// with the device's view V and projection P and F = diag(1, 1, -1, 1); the planes -(row 3 - row 0), -(row 3 + row 0), -(row
    /// 3 - row 1), -(row 3 + row 1) of M.</summary>
    private void UpdatePlanes(in Matrix4x4 world)
    {
        var projection = dx8.Device.GetTransform(3);
        var view = dx8.Device.GetTransform(2);
        var flip = Matrix4x4.Identity;
        flip.M33 = -1f;
        view = EnbD3DXMath.MatrixMultiply(view, flip);
        var m = Matrix4x4.Transpose(EnbD3DXMath.MatrixMultiply(EnbD3DXMath.MatrixMultiply(world, view), projection));
        var row0 = new Vector4(m.M11, m.M12, m.M13, m.M14);
        var row1 = new Vector4(m.M21, m.M22, m.M23, m.M24);
        var row3 = new Vector4(m.M41, m.M42, m.M43, m.M44);
        Planes[0] = -(row3 - row0);
        Planes[1] = -(row3 + row0);
        Planes[2] = -(row3 - row1);
        Planes[3] = -(row3 + row1);
    }

    /// <summary>00468D50: the vertex buffer locked whole; +0x28 (the tessellation factor) of every 0x34-byte vertex 0, then 1 at
    /// the four corners of each quad whose bounds 00468760 does not put outside; unlocked.</summary>
    private void UpdateTessellation()
    {
        VertexBuffer!.Lock(0, VertexCount * 0x34, out var bits, 0);
        var vertices = MemoryMarshal.Cast<byte, float>(bits);
        for (int i = 0; i < VertexCount; i++) vertices[i * 13 + 10] = 0f;
        for (int i = 0; i < QuadCount; i++)
        {
            ref readonly var quad = ref Quads![i];
            if (TestBox(quad.Center, quad.Extent) < 1) continue;
            vertices[(int)quad.Index0 * 13 + 10] = 1f;
            vertices[(int)quad.Index1 * 13 + 10] = 1f;
            vertices[(int)quad.Index2 * 13 + 10] = 1f;
            vertices[(int)quad.Index3 * 13 + 10] = 1f;
        }
        VertexBuffer.Unlock();
    }

    /// <summary>00468760(center, extent) (thiscall, RET 8), over the four planes: the corner nearest the inside (center -
    /// extent on an axis whose normal is not below 0) above the plane gives 0, outside; else the far corner not below it gives 1,
    /// crossing; 2 when no plane decides. Each sum is ((z + x) + y) + distance, compared with 00AE7244 (0).</summary>
    public int TestBox(in Vector3 center, in Vector3 extent)
    {
        float lowX = center.X - extent.X, lowY = center.Y - extent.Y, lowZ = center.Z - extent.Z;
        float highX = center.X + extent.X, highY = extent.Y + center.Y, highZ = extent.Z + center.Z;
        for (int i = 0; i < 4; i++)
        {
            ref readonly var p = ref Planes[i];
            float nearX = p.X >= 0f ? lowX : highX, farX = p.X >= 0f ? highX : lowX;
            float nearY = p.Y >= 0f ? lowY : highY, farY = p.Y >= 0f ? highY : lowY;
            float nearZ = p.Z >= 0f ? lowZ : highZ, farZ = p.Z >= 0f ? highZ : lowZ;
            float near = nearZ * p.Z + nearX * p.X;
            near += nearY * p.Y;
            near += p.W;
            if (near > 0f) return 0;
            float far = farZ * p.Z + farX * p.X;
            far += farY * p.Y;
            far += p.W;
            if (far >= 0f) return 1;
        }
        return 2;
    }
}
