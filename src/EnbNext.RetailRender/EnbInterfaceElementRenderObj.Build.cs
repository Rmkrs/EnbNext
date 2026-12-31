using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The UI element's building methods the game calls (raw included): append a vertex 00976010, the vertex
/// material slot 00976A60, the texture slot 00976D40, the rebuild 00976760, the move 00976970 and the vtable
/// 00B12A44 slots vt+0x1C4..vt+0x1E4. The material info's vectors are the port's lists: an append always
/// succeeds.</summary>
public partial class EnbInterfaceElementRenderObj
{
    /// <summary>vt+0x1C4 = 0067E880: the model's material info (+0x80), no reference added.</summary>
    public virtual EnbMaterialInfoClass PeekMaterialInfo() => Model!.MaterialInfo;

    /// <summary>vt+0x1D4 = 009768B0(x, y, z): the position of the next vertex (+0xE0) in the model's positions (+0x30).</summary>
    public virtual void SetNextVertexPosition(float x, float y, float z)
    {
        Span<Vector3> positions = Model.Positions;
        positions[FieldE0].X = x;
        positions[FieldE0].Y = y;
        positions[FieldE0].Z = z;
    }

    /// <summary>vt+0x1D8 = 00976900(i, x, y, z): vertex i's position.</summary>
    public virtual void SetVertexPosition(int index, float x, float y, float z)
    {
        ref var p = ref Model!.Positions![index];
        p.X = x;
        p.Y = y;
        p.Z = z;
    }

    /// <summary>vt+0x1DC = 00976930(i, out x, out y, out z): vertex i's position.</summary>
    public virtual void GetVertexPosition(int index, out float x, out float y, out float z)
    {
        ref var p = ref Model!.Positions![index];
        x = p.X;
        y = p.Y;
        z = p.Z;
    }

    /// <summary>vt+0x1E4 = 0067EEC0: ~(+0xE4) &amp; 1, true on an even strip count (00976010 then swaps the last two
    /// indices).</summary>
    public virtual bool IsEvenStripCount() => (~FieldE4 & 1) != 0;

    /// <summary>The colour pack of 00976010 / 0067EA70 under FLDCW 0xC00 (chop): the four components each * 255.0
    /// (0x437F0000; FLD ST4 then FMUL ST(i), ST0 for i = 4, 3, 2 and FMULP: every product a single rounding at PC 24),
    /// FISTP each: z | w &lt;&lt; 24 | x &lt;&lt; 16 | y &lt;&lt; 8. The game's 006B7230 inlines the same sequence.</summary>
    public static uint PackColour(ReadOnlySpan<float> c)
    {
        const float Scale = 255f;
        int w = (int)EnbX87.MulChop(c[3], Scale), z = (int)EnbX87.MulChop(c[2], Scale), y = (int)EnbX87.MulChop(c[1], Scale),
            x = (int)EnbX87.MulChop(c[0], Scale);
        return (uint)(z | w << 24 | x << 16 | y << 8);
    }

    /// <summary>vt+0x1E0 = 0067EA70(vertex, colour, block): when the block's byte (+0xD8 + block) is clear, the
    /// description's colour array of the block (0048FE60, made when missing) gets the block's current colour (+0xB8 + 0x10
    /// * block, clamped as 00490070 inlines it, packed) on every vertex below +0xE0 and the byte is set; then the block
    /// takes the colour (its four dwords) and the vertex's word the colour clamped and packed.</summary>
    public virtual void SetVertexColour(int vertex, Vector4 colour, int block)
    {
        Span<float> c = stackalloc float[4];
        if (ColourFlags[block] == 0)
        {
            var words = Model!.Material!.GetColourArray(block, true)!;
            c[0] = Colours[block].X;
            c[1] = Colours[block].Y;
            c[2] = Colours[block].Z;
            c[3] = Colours[block].W;
            EnbPointGroupClass.ClampColour(c);
            uint packed = PackColour(c);
            for (int i = 0; i < FieldE0; i++) words[i] = packed;
            ColourFlags[block] = 1;
        }
        Colours[block].X = colour.X;
        Colours[block].Y = colour.Y;
        Colours[block].Z = colour.Z;
        Colours[block].W = colour.W;
        var array = Model!.Material!.GetColourArray(block, true)!;
        c[0] = colour.X;
        c[1] = colour.Y;
        c[2] = colour.Z;
        c[3] = colour.W;
        EnbPointGroupClass.ClampColour(c);
        array[vertex] = PackColour(c);
    }

    /// <summary>00976010: append the vertex +0xE0. Passes from the description's count (+0x7C +0) - 1 down to 0: with the
    /// pass's +0xA0 byte, the material info's (vt+0x1C4) vertex material at the pass's +0x90 id (referenced when set) given
    /// to vertex +0xE0 (00946D20), then released. Blocks 0 / 1 with their +0xD8 byte: the block's colour copied, clamped
    /// (00490070), packed (<see cref="PackColour"/>) into the description's colour array of the block (0048FE60, made when
    /// missing) at +0xE0. Then +0xE0 and +0xE4 + 1; from the third strip vertex a triangle at polygon +0xDC (16-bit words):
    /// without a fan (+0xEC 0) (+0xE0 - 3, - 2, - 1), on an even strip count (vt+0x1E4) the last two swapped (- 1, - 2);
    /// with a fan (+0xE8, +0xE0 - 2, - 1). Passes from the count - 1 down to 0 with the pass's +0xB4 byte: the material
    /// info's texture at the pass's +0xA4 id (00951E00, referenced) given to polygon +0xDC stage 0 (00946EB0), then
    /// released. Last +0xDC + 1 and the model's +0x74 / +0x78 = +0xDC / +0xE0. Returns 1.</summary>
    public bool AppendVertex()
    {
        var model = Model!;
        int passes = model.Material!.PassCount;
        for (int pass = passes - 1; pass >= 0; pass--)
        {
            if (SlotBytesA0[pass] == 0) continue;
            int id = SlotIds90[pass];
            var vertexMaterials = PeekMaterialInfo()!.VertexMaterials;
            var vmat = vertexMaterials[id];
            vmat?.AddRef();
            Model!.Material!.SetVertexVertexMaterial(FieldE0, vmat, pass);
            vmat?.ReleaseRef();
        }
        Span<float> c = stackalloc float[4];
        for (int block = 0; block < 2; block++)
        {
            if (ColourFlags[block] == 0) continue;
            var words = Model!.Material!.GetColourArray(block, true)!;
            int at = FieldE0;
            c[0] = Colours[block].X;
            c[1] = Colours[block].Y;
            c[2] = Colours[block].Z;
            c[3] = Colours[block].W;
            EnbPointGroupClass.ClampColour(c);
            words[at] = PackColour(c);
        }
        FieldE0++;
        FieldE4++;
        if (FieldE4 < 3) return true;
        Span<ushort> indices = Model.PolygonIndices;
        int t = NumPolys * 3;
        if (FieldEC == 0)
        {
            indices[t] = unchecked((ushort)(FieldE0 - 3));
            indices[t + 1] = unchecked((ushort)(FieldE0 - 2));
            indices[t + 2] = unchecked((ushort)(FieldE0 - 1));
            if (IsEvenStripCount())
            {
                indices[t + 1] = unchecked((ushort)(FieldE0 - 1));
                indices[t + 2] = unchecked((ushort)(FieldE0 - 2));
            }
        }
        else
        {
            indices[t] = unchecked((ushort)FieldE8);
            indices[t + 1] = unchecked((ushort)(FieldE0 - 2));
            indices[t + 2] = unchecked((ushort)(FieldE0 - 1));
        }
        passes = Model!.Material!.PassCount;
        for (int pass = passes - 1; pass >= 0; pass--)
        {
            if (SlotBytesB4[pass] == 0) continue;
            int id = SlotIdsA4[pass];
            var texture = PeekMaterialInfo()!.Textures[id];
            texture.AddRef();
            Model!.Material!.SetPolygonTexture(NumPolys, texture, pass, 0);
            texture?.ReleaseRef();
        }
        NumPolys++;
        Model!.DynamicPolygonCount = NumPolys;
        Model!.DynamicVertexCount = FieldE0;
        return true;
    }

    /// <summary>00976A60(vmat, inPlace, pass): the pass's vertex material id (+0x90 + 4 * pass) in the material info
    /// (vt+0x1C4). Already that material -> its id. A material other than the pass's current one while the pass's +0xA0 byte
    /// is clear: the current one (referenced) goes to every vertex (below +0x28) of the pass's per-vertex array (00947190
    /// made, 00945E10 each), is released, and the byte is set. Then without inPlace the info's materials are searched (each
    /// referenced and released around the compare) and the found index taken, else the material (referenced) appended
    /// (007B45D0) and the last index taken; with inPlace it is appended (referenced) at once. With the byte still clear the
    /// description's pass material (00946C80) becomes the id's. Returns the id.</summary>
    public int SetVertexMaterialSlot(EnbVertexMaterialClass? vmat, bool inPlace, int pass)
    {
        if (PeekMaterialInfo()!.VertexMaterials.Count != 0)
        {
            int current = SlotIds90[pass];
            if (current != -1 && ReferenceEquals(PeekMaterialInfo()!.VertexMaterials[current], vmat)) return SlotIds90[pass];
        }
        if (SlotBytesA0[pass] == 0 && PeekMaterialInfo()!.VertexMaterials.Count != 0)
        {
            int current = SlotIds90[pass];
            if (current != -1 && !ReferenceEquals(PeekMaterialInfo()!.VertexMaterials[current], vmat))
            {
                var old = PeekMaterialInfo()!.VertexMaterials[SlotIds90[pass]];
                old?.AddRef();
                var model = Model!;
                var perVertex = model.Material!.GetVertexMaterialArray(pass, true)!;
                for (int v = 0; v < model.VertexCount; v++) perVertex.Set(v, old);
                old!.ReleaseRef();
                SlotBytesA0[pass] = 1;
            }
        }
        if (!inPlace)
        {
            bool found = false;
            for (int i = 0; i < PeekMaterialInfo()!.VertexMaterials.Count; i++)
            {
                var entry = PeekMaterialInfo()!.VertexMaterials[i];
                entry?.AddRef();
                if (ReferenceEquals(vmat, entry))
                {
                    SlotIds90[pass] = i;
                    entry!.ReleaseRef();
                    found = true;
                    break;
                }
                entry!.ReleaseRef();
            }
            if (!found)
            {
                var list = PeekMaterialInfo()!.VertexMaterials;
                vmat?.AddRef();
                list.Add(vmat!);
                SlotIds90[pass] = PeekMaterialInfo()!.VertexMaterials.Count - 1;
            }
        }
        else
        {
            var list = PeekMaterialInfo()!.VertexMaterials;
            vmat?.AddRef();
            list.Add(vmat!);
            SlotIds90[pass] = PeekMaterialInfo()!.VertexMaterials.Count - 1;
        }
        if (SlotBytesA0[pass] == 0)
            Model!.Material!.SetVertexMaterial(PeekMaterialInfo()!.VertexMaterials[SlotIds90[pass]], pass);
        return SlotIds90[pass];
    }

    /// <summary>00976D40(texture, inPlace, pass): as 00976A60 for the pass's texture id (+0xA4 + 4 * pass) over the
    /// info's textures (+0x24 / +0x30) with the +0xB4 byte: the current one (00951E00, referenced without a test) goes
    /// to every polygon (below +0x24) of the pass's stage 0 per-polygon array (009470C0 made, 00946010 each); the search
    /// reads each through 00951E00; the append is 00951D50; with the byte clear the description's stage 0 texture
    /// (00946CC0) becomes the id's (referenced around the call). Returns the id.</summary>
    public int SetTextureSlot(EnbTextureClass? texture, bool inPlace, int pass)
    {
        if (PeekMaterialInfo()!.Textures.Count != 0)
        {
            int current = SlotIdsA4[pass];
            if (current != -1 && ReferenceEquals(PeekMaterialInfo()!.Textures[current], texture)) return SlotIdsA4[pass];
        }
        if (SlotBytesB4[pass] == 0 && PeekMaterialInfo()!.Textures.Count != 0)
        {
            int current = SlotIdsA4[pass];
            if (current != -1 && !ReferenceEquals(PeekMaterialInfo()!.Textures[current], texture))
            {
                var old = PeekMaterialInfo()!.Textures[SlotIdsA4[pass]];
                old.AddRef();
                var model = Model!;
                var perPolygon = model.Material!.GetPolygonTextureArray(pass, 0, true)!;
                for (int p = 0; p < model.PolygonCount; p++) perPolygon.Set(p, old);
                old.ReleaseRef();
                SlotBytesB4[pass] = 1;
            }
        }
        bool found = false;
        if (!inPlace)
        {
            for (int i = 0; i < PeekMaterialInfo()!.Textures.Count; i++)
            {
                var entry = PeekMaterialInfo()!.Textures[i];
                entry.AddRef();
                if (ReferenceEquals(texture, entry))
                {
                    SlotIdsA4[pass] = i;
                    entry.ReleaseRef();
                    found = true;
                    break;
                }
                entry.ReleaseRef();
            }
        }
        if (!found)
        {
            PeekMaterialInfo()!.AddTexture(texture!);
            SlotIdsA4[pass] = PeekMaterialInfo()!.Textures.Count - 1;
        }
        if (SlotBytesB4[pass] == 0)
        {
            var current = PeekMaterialInfo()!.Textures[SlotIdsA4[pass]];
            current.AddRef();
            Model!.Material!.SetTexture(current, pass, 0);
            current.ReleaseRef();
        }
        return SlotIdsA4[pass];
    }

    /// <summary>00976760(maxPolygons, maxVertices): the reset (vt+0x1D0); the model released, +0x8C 0, a new 009750B0(maxPolygons, maxVertices); passes 3..0: +0xA4 / +0x90 ids
    /// -1, the +0xA0 byte 0. Not in retail's order, which lets the old model go first: the new one is made before that. When there is no memory for it the exception goes on,
    /// and the element keeps a model, an empty one; without any it would throw in every picture from then on.</summary>
    public void Rebuild(int maxPolygons, int maxVertices)
    {
        ResetElement();
        var old = Model;
        Model = new EnbRender2DClass(maxPolygons, maxVertices);
        if (!old.IsNull) old.ReleaseRef();
        for (int i = 3; i >= 0; i--)
        {
            SlotIdsA4[i] = -1;
            SlotIds90[i] = -1;
            SlotBytesA0[i] = 0;
        }
    }

    /// <summary>00976970(offset): every vertex below vt+0x1CC moved: x = FLD x, FADD offset.x; y = FLD offset.y,
    /// FADD y; z the same (each a single-precision sum); then the model's Bits |= 1, |= 2.</summary>
    public void Translate(Vector3 offset)
    {
        Span<Vector3> positions = Model.Positions;
        for (int i = 0; i < GetFieldE0(); i++)
        {
            positions[i].X = positions[i].X + offset.X;
            positions[i].Y = offset.Y + positions[i].Y;
            positions[i].Z = offset.Z + positions[i].Z;
        }
        Model!.Bits |= (EnbMeshModelBits)1;
        Model!.Bits |= (EnbMeshModelBits)2;
    }
}
