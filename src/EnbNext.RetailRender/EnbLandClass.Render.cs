using EnbNext.RetailMath;
using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender;

public sealed partial class EnbLandClass
{
    /// <summary>Not of retail: whether the scene that has the land draws it, as in retail. The client that loads the land says it
    /// (<c>EnbMainView.LoadLand</c>): the earlier client loads the ported land too, for its heights and its light, and draws a
    /// ground of its own. Null: nobody has said it, a fault. It goes with the earlier client.</summary>
    public bool? DrawnByItsScene;

    /// <summary>vt+0x24 00474B30(rinfo) (RET 4; the vtable 00AE8994, through 004027FC), with the wrapper of the asset manager, as retail's static functions have it: <see cref="RenderLand"/>.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        if (DrawnByItsScene == true) RenderLand(EnbW3DAssetManager.Instance!.Dx8!, ref rinfo);
        else if (DrawnByItsScene is null) throw new InvalidOperationException("Nobody has said who draws this land.");
    }

    /// <summary>00BE3420: the sea's vertices, four a quad, one static vector for every land: a DynamicVectorClass of Vector3
    /// (vtable 00AE9AEC, growth step 10) that 00474B30 makes at its first call and empties at each.</summary>
    public static EnbHeapDynamicVector<Vector3> SeaVertices = EnbHeapDynamicVector<Vector3>.Empty;

    /// <summary>00474B30(rinfo) (thiscall, RET 4): the land's Render, the four parts below in their order.</summary>
    public void RenderLand(EnbDX8Wrapper dx8, ref EnbRenderInfoClass rinfo)
    {
        RenderPatches(dx8, ref rinfo);
        RenderSea(dx8);
        RenderProjectors(dx8);
        RenderDecorations(dx8);
    }

    /// <summary>00474B30..00475421, the first part of the land's Render: stage 0's texture +0x118 (or +0x11C with +0x137 set), stage 1's +0x124, the
    /// shader +0x12C and the vertex material +0x128 into the state cache; 00BE3420 emptied; the patch size (field +0x0C and +0x10 times the unsigned +0xF0);
    /// the displacement draw 00466F60. Then per level 0..4, over the +0x104 patches, each visible patch of that level: without the displacement object's +0x11
    /// its world transform (the field's three scales, the patch position), the level's strip indices (+0x94) and the patch's vertices, the strip draw with
    /// +0xA8 of the level, and for a level above 0 with edge bits the edge indices (+0xBC) and 004745D0; with a sea the patch's quad at the sea level into
    /// 00BE3420. The counts go to the draws as words.</summary>
    public void RenderPatches(EnbDX8Wrapper dx8, ref EnbRenderInfoClass rinfo)
    {
        dx8.SetTexture(0, Textures118[Field137 ? 1 : 0]);
        dx8.SetTexture(1, DetailTexture);
        dx8.SetShader(Shader);
        dx8.SetCachedMaterial(VertexMaterial);
        SeaVertices.ActiveCount = 0;
        var field = HeightField!;
        float span = (float)(uint)PatchSpan;
        bool displaced = EnbLandDisplacement.Current!.Active;
        float dx = field.ScaleX * span;
        float dy = span * field.ScaleY;
        EnbLandDisplacement.Current.Render(ref rinfo);
        for (int level = 0; level <= 4; level++)
        {
            for (int i = 0; i < (int)PatchCount; i++)
            {
                var patch = Patches![i]!;
                if (!patch.Visible || patch.Level != level) continue;
                if (!displaced)
                {
                    dx8.SetWorldTransform(new Matrix4x4(
                        field.ScaleX, 0f, 0f, 0f,
                        0f, field.ScaleY, 0f, 0f,
                        0f, 0f, field.ScaleZ, 0f,
                        patch.X, patch.Y, patch.Z, 1f));
                    dx8.SetIndexBuffer(StripIndexBuffers[level], 0);
                    dx8.SetVertexBuffer(patch.Vertices, 0);
                    dx8.DrawTriangleStrip(0, (ushort)patch.Land.StripIndexCounts[level], 0, (ushort)patch.VertexCount);
                    if (level != 0 && patch.EdgeFlags != 0)
                    {
                        dx8.SetIndexBuffer(EdgeIndexBuffers[level], 0);
                        patch.DrawEdges(dx8);
                    }
                }
                if (HasSea) AddSeaQuad(patch.X, patch.Y, dx, dy, SeaLevel);
            }
        }
    }

    /// <summary>00475421..00476D25, with a sea: the skirt around the land, then the sea's passes. h = the unsigned
    /// (field size / 2) * field +0x0C; per ring i 0..9 (x0 = i * dx + h, y0 = i * dy + h, x1 = -h - (i + 1) * dx, y1 = -h - (i +
    /// 1) * dy) a quad on each of the four sides for each of the +0xFC patches along the land's edge (the sides from -h on), then
    /// ten more a side that turn the corners. The dynamic index access holds 0, 1, 2, 0, 2, 3 for each quad; the world is the
    /// identity, written as any other world. Per pass (+0x174) a dynamic vertex access of all the vertices: the position, the
    /// normal (0, 0, 1), and the cell coordinates over the field size times the pass's two detail scales (+0x164 + 8 * pass); the
    /// diffuse color is not written. The pass's textures, shader and material, and the triangle list. An exception gives the lock
    /// and both accesses back, as the exception frame of 00474B30 does.</summary>
    public void RenderSea(EnbDX8Wrapper dx8)
    {
        if (!HasSea) return;
        var field = HeightField!;
        float span = (float)(uint)PatchSpan;
        float dx = field.ScaleX * span;
        float dy = span * field.ScaleY;
        float half = (float)(field.Size >> 1) * field.ScaleX;
        float minusHalf = -half;
        for (int i = 0; i < 10; i++)
        {
            float y0 = (float)i * dy;
            y0 += half;
            float x0 = (float)i * dx;
            x0 += half;
            float next = (float)(i + 1);
            float y1 = next * dy;
            y1 = minusHalf - y1;
            float x1 = next * dx;
            x1 = minusHalf - x1;
            for (int j = 0; j < (int)PatchGridWidth; j++)
            {
                float x = (float)j * dx;
                x -= half;
                float y = (float)j * dy;
                y -= half;
                AddSeaQuad(x, y0, dx, dy, SeaLevel);
                AddSeaQuad(x0, y, dx, dy, SeaLevel);
                AddSeaQuad(x, y1, dx, dy, SeaLevel);
                AddSeaQuad(x1, y, dx, dy, SeaLevel);
            }
            for (int j = 0; j < 10; j++)
            {
                float x = (float)(j - 10) * dx;
                x -= half;
                AddSeaQuad(x, y0, dx, dy, SeaLevel);
                float y = (float)j * dy;
                y += half;
                AddSeaQuad(x0, y, dx, dy, SeaLevel);
                x = (float)j * dx;
                x += half;
                AddSeaQuad(x, y1, dx, dy, SeaLevel);
                y = (float)(j + 1) * dy;
                y = minusHalf - y;
                AddSeaQuad(x1, y, dx, dy, SeaLevel);
            }
        }

        int count = SeaVertices.ActiveCount;
        int triangles = count / 2;
        using var ib = new EnbDynamicIBAccess(dx8, 2, unchecked((ushort)(triangles * 3)));
        var indices = ib.Lock();
        for (int quad = 0; quad < triangles / 2; quad++)
        {
            ushort first = unchecked((ushort)(quad * 4));
            int at = quad * 6;
            indices[at] = first;
            indices[at + 1] = unchecked((ushort)(first + 1));
            indices[at + 2] = unchecked((ushort)(first + 2));
            indices[at + 3] = first;
            indices[at + 4] = unchecked((ushort)(first + 2));
            indices[at + 5] = unchecked((ushort)(first + 3));
        }
        ib.Unlock();
        dx8.SetDynamicIndexBuffer(ib, 0);
        dx8.SetWorldTransform(Matrix4x4.Identity);
        for (int pass = 0; pass < SeaPassCount; pass++)
        {
            using var vb = new EnbDynamicVBAccess(dx8, 2, 0x252, unchecked((ushort)count));
            var target = vb.Lock();
            try
            {
                WriteSeaVertices(target, vb.Buffer!.Layout, field, count, SeaDetailScales[pass * 2], SeaDetailScales[pass * 2 + 1]);
            }
            finally
            {
                vb.Unlock();
            }
            dx8.SetDynamicVertexBuffer(vb);
            dx8.SetTexture(0, SeaTextures[pass * 2]);
            dx8.SetTexture(1, SeaTextures[pass * 2 + 1]);
            dx8.SetShader(Shaders150[pass]);
            dx8.SetCachedMaterial(SeaVertexMaterials[pass]);
            dx8.DrawTriangleList(0, triangles, 0, unchecked((ushort)count));
        }
    }

    /// <summary>00BE3440: the land vertices under one projector, one static std::vector for every land; it keeps its storage.</summary>
    public static EnbHeapVector<Vector3> ProjectorVertices;

    /// <summary>00476D25..004771D3: the identity as the world, written as any other world; per projector (+0x121C): 00BE3440 emptied
    /// (0047D3D0), filled with the land under the projector's world box (00465D30), the projector's material pass into the state cache
    /// (0093D6C0, 0092E720), and a copy of the vector given by value to 00477E20.</summary>
    public unsafe void RenderProjectors(EnbDX8Wrapper dx8)
    {
        dx8.SetWorldTransform(Matrix4x4.Identity);
        for (int i = 0; i < Projectors.Count; i++)
        {
            var projector = Projectors[i]!;
            ProjectorVertices.Clear();
            HeightField!.AddFootprint(projector.WorldBox, ref ProjectorVertices);
            projector.PeekMaterialPass()!.ApplyCachedState(dx8);
            int count = ProjectorVertices.Count;
            var copy = (Vector3*)EnbRetailHeap.AllocateMemory((uint)(count * sizeof(Vector3)));
            ProjectorVertices.Entries.CopyTo(new Span<Vector3>(copy, count));
            DrawProjected(dx8, copy, count);
        }
    }

    /// <summary>00477E20(vertices) (cdecl, the vector by value): n = the count, 30000 from 30000 on (00AE9B08); a dynamic
    /// index access of 0..n - 1 and a dynamic vertex access with the positions only, z raised by 3.0 when the caps have no z-bias
    /// (+0x11C); both bound, the index access at base 0 first; D3DRS_ZBIAS 1, the n / 3 triangles, ZBIAS 0, both through the state
    /// cache with their counts. The vertex access, the index access and the vector's block (FreeMemory 00412B7A) are given back at
    /// the end, and by the exception frame.</summary>
    private static unsafe void DrawProjected(EnbDX8Wrapper dx8, Vector3* vertices, int count)
    {
        try
        {
            float limited = count;
            if (!(limited < 30000f)) limited = 30000f;
            int n = (int)EnbX87.Ftol(limited);
            float raise = dx8.Caps!.ZBias ? 0f : 3f;
            using var ib = new EnbDynamicIBAccess(dx8, 2, unchecked((ushort)n));
            var indices = ib.Lock();
            for (int i = 0; i < n; i++) indices[i] = (ushort)i;
            ib.Unlock();
            using var vb = new EnbDynamicVBAccess(dx8, 2, 0x252, unchecked((ushort)n));
            var target = vb.Lock();
            var layout = vb.Buffer!.Layout;
            for (int i = 0, at = layout.PositionOffset; i < n; i++, at += layout.Stride)
            {
                var position = target[at..];
                BinaryPrimitives.WriteSingleLittleEndian(position, vertices[i].X);
                BinaryPrimitives.WriteSingleLittleEndian(position[4..], vertices[i].Y);
                BinaryPrimitives.WriteSingleLittleEndian(position[8..], raise + vertices[i].Z);
            }
            vb.Unlock();
            dx8.SetDynamicIndexBuffer(ib, 0);
            dx8.SetDynamicVertexBuffer(vb);
            dx8.SetRenderState(0x2F, 1);
            dx8.DrawTriangleList(0, n / 3, 0, n);
            dx8.SetRenderState(0x2F, 0);
        }
        finally
        {
            EnbRetailHeap.FreeMemory(vertices);
        }
    }

    /// <summary>004771D3..004773D3, with +0x192. With +0x190 the ".d" decorations: stage 0's texture +0x178, none on stage 1, the shader
    /// +0x17C and the material +0x180; per patch slot in view (+0x20) at a level below 3 with vertices (+0x10) its vertex and index
    /// buffer and the +0x14 / 3 triangles. With +0x191 the ".s" ones the same way with +0x184, +0x188 and the slot's second pair (+0x08,
    /// +0x0C, +0x18, +0x1C), between D3DRS_ZBIAS 1 and 0.</summary>
    public void RenderDecorations(EnbDX8Wrapper dx8)
    {
        if (!Field192) return;
        if (Field190)
        {
            dx8.SetTexture(0, DecorationTexture);
            dx8.SetTexture(1, null);
            dx8.SetShader(Shader17C);
            dx8.SetCachedMaterial(DecorationMaterial);
            DrawDecorations(dx8, 0);
        }
        if (Field191)
        {
            dx8.SetTexture(0, DecorationTexture);
            dx8.SetTexture(1, null);
            dx8.SetShader(Shader184);
            dx8.SetCachedMaterial(DecorationMaterialS);
            dx8.SetRenderState(0x2F, 1);
            DrawDecorations(dx8, 2);
            dx8.SetRenderState(0x2F, 0);
        }
    }

    // The two loops of 00474B30 over the patch slots: the pair of buffers and counts from index first on.
    private void DrawDecorations(EnbDX8Wrapper dx8, int first)
    {
        for (int i = 0; i < (int)PatchCount; i++)
        {
            var slot = PatchSlots![i];
            if (!slot.Field20 || (int)slot.Field10[first] <= 0 || slot.Field24 >= 3) continue;
            dx8.SetVertexBuffer((EnbVertexBufferClass?)slot.Refs[first], 0);
            dx8.SetIndexBuffer((EnbIndexBufferClass?)slot.Refs[first + 1], 0);
            dx8.DrawTriangleList(0, (int)slot.Field10[first + 1] / 3, 0, (ushort)slot.Field10[first]);
        }
    }

    // 00476A3B..00476BA7: the vertices of one sea pass.
    private static void WriteSeaVertices(Span<byte> target, EnbFVFInfoClass layout, EnbLandHeightField field, int count,
        float scale0, float scale1)
    {
        float inverse = 1f / (float)field.Size;
        var source = SeaVertices.Entries;
        for (int i = 0, at = 0; i < count; i++, at += layout.Stride)
        {
            ref readonly var p = ref source[i];
            var position = target[(at + layout.PositionOffset)..];
            BinaryPrimitives.WriteSingleLittleEndian(position, p.X);
            BinaryPrimitives.WriteSingleLittleEndian(position[4..], p.Y);
            BinaryPrimitives.WriteSingleLittleEndian(position[8..], p.Z);
            var normal = target[(at + layout.NormalOffset)..];
            BinaryPrimitives.WriteSingleLittleEndian(normal, 0f);
            BinaryPrimitives.WriteSingleLittleEndian(normal[4..], 0f);
            BinaryPrimitives.WriteSingleLittleEndian(normal[8..], 1f);
            field.ToCells(p, out float u, out float v);
            u *= inverse;
            v *= inverse;
            var uv = target[(at + layout.TexCoordOffsets[0])..];
            BinaryPrimitives.WriteSingleLittleEndian(uv, u * scale0);
            BinaryPrimitives.WriteSingleLittleEndian(uv[4..], scale0 * v);
            uv = target[(at + layout.TexCoordOffsets[1])..];
            BinaryPrimitives.WriteSingleLittleEndian(uv, scale1 * u);
            BinaryPrimitives.WriteSingleLittleEndian(uv[4..], scale1 * v);
        }
    }

    // The four corners 00474B30 adds for each quad: (x, y), (x + dx, y), (x + dx, y + dy), (x, y + dy), all at z.
    private static void AddSeaQuad(float x, float y, float dx, float dy, float z)
    {
        SeaVertices.Add(new Vector3(x, y, z));
        SeaVertices.Add(new Vector3(x + dx, y, z));
        SeaVertices.Add(new Vector3(x + dx, y + dy, z));
        SeaVertices.Add(new Vector3(x, y + dy, z));
    }
}
