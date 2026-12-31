using EnbNext.Assets;

namespace EnbNext.RetailRender;

/// <summary>The land's height field (0x98 bytes), made by 004634F0 from the land ini's [HEIGHTMAP] and held at
/// LandClass +0x90.</summary>
public sealed class EnbLandHeightField
{
    /// <summary>+0x00: the heights (the 64-byte aligned view of the +0x04 block), size * size, row-major.</summary>
    public ushort[] Heights = [];
    /// <summary>+0x08: the largest height read from the file (the downsample in 004637C0 does not update it).</summary>
    public ushort MaxHeight;
    /// <summary>+0x0C: HSCALE / size.</summary>
    public float ScaleX = 1f;
    /// <summary>+0x10: HSCALE / size.</summary>
    public float ScaleY = 1f;
    /// <summary>+0x14: VSCALE / +0x08.</summary>
    public float ScaleZ = 1f;
    /// <summary>+0x18: WRAPPING.</summary>
    public bool Wrapping;
    /// <summary>+0x1C: 008C8F60(size), the row shift.</summary>
    public int Shift;
    /// <summary>+0x20: the samples per side.</summary>
    public uint Size;
    /// <summary>+0x24: size * size.</summary>
    public int Count;
    /// <summary>+0x28: size - 1.</summary>
    public uint Mask;
    /// <summary>+0x2C: +0x24 - 1.</summary>
    public int LastIndex;
    /// <summary>+0x30: size / 2.</summary>
    public uint Half;
    /// <summary>+0x34: HEIGHT_MAP (100 bytes).</summary>
    public string HeightMapName = "";

    /// <summary>004634F0(iniName, maxSize) (cdecl; 004691D0 pushes maxSize = DAT_00C006A0 +0x60, the D3DCAPS8 at +0x08
    /// plus 0x58: MaxTextureWidth): the ini read (IniDocumentLoadFile: none gives null); HEIGHT_MAP (IniGetString,
    /// default "", 100), HSCALE / VSCALE (009CA770, 1.0), WRAPPING into +0x18 (009CB860, false), FLIP_PGM (true); the PGM
    /// through 004637C0(name, flip, maxSize), a failure gives null; then +0x2C = +0x24 - 1, +0x28 = size - 1, +0x1C =
    /// 008C8F60(size), +0x30 = size >> 1, +0x0C = +0x10 = HSCALE / (float)size (FILD qword, FDIVR, rounded once), +0x14 =
    /// VSCALE / (float)+0x08.</summary>
    public static EnbLandHeightField? Load(IEnbFileFactory files, string iniName, uint maxSize)
    {
        if (EnbRenderStateListStore.ReadIni(files, iniName) is not { } ini) return null;
        var field = new EnbLandHeightField
        {
            HeightMapName = EnbRetailIni.GetString(ini, "HEIGHTMAP", "HEIGHT_MAP", "", 100),
        };
        float hscale = EnbRetailIni.GetFloat(ini, "HEIGHTMAP", "HSCALE", 1f);
        float vscale = EnbRetailIni.GetFloat(ini, "HEIGHTMAP", "VSCALE", 1f);
        field.Wrapping = EnbRetailIni.GetBool(ini, "HEIGHTMAP", "WRAPPING", false);
        bool flip = EnbRetailIni.GetBool(ini, "HEIGHTMAP", "FLIP_PGM", true);
        if (!field.LoadPgm(files, field.HeightMapName, flip, maxSize)) return null;
        field.LastIndex = field.Count - 1;
        field.Mask = field.Size - 1;
        field.Shift = Log2(field.Size);
        float s = hscale / (float)field.Size;
        field.Half = field.Size >> 1;
        field.ScaleX = s;
        field.ScaleY = s;
        field.ScaleZ = vscale / (float)field.MaxHeight;
        return field;
    }

    /// <summary>00465D30(box, vertices) (thiscall, RET 8): the box's reach on x and y ((|m2 * e.z| + |m1 * e.y|) + |m0 *
    /// e.x| per row), its low and high cell on each axis (center -+ reach over the cell size, plus (float)+0x30; an inverted pair
    /// swapped), widened by 1.0 and cut to integers by __ftol; then per row and column in that range the cell's two triangles at
    /// the end of the vector, (0,0) (1,1) (0,1) and (0,0) (1,0) (1,1): x and y from the cell less +0x30 times the cell size, z the
    /// height (each index wrapped by +0x28) times +0x14.</summary>
    public void AddFootprint(in EnbOBBoxClass box, ref EnbNext.RetailMath.EnbHeapVector<System.Numerics.Vector3> vertices)
    {
        float reachX = MathF.Abs(box.M13 * box.Extent.Z) + MathF.Abs(box.M12 * box.Extent.Y);
        reachX += MathF.Abs(box.M11 * box.Extent.X);
        float reachY = MathF.Abs(box.M23 * box.Extent.Z) + MathF.Abs(box.M22 * box.Extent.Y);
        reachY += MathF.Abs(box.M21 * box.Extent.X);
        float half = (float)Half;
        float x0 = (box.Center.X - reachX) / ScaleX;
        x0 += half;
        float y0 = (box.Center.Y - reachY) / ScaleY;
        y0 += half;
        float x1 = (reachX + box.Center.X) / ScaleX;
        x1 += half;
        float y1 = (reachY + box.Center.Y) / ScaleY;
        y1 += half;
        if (x0 > x1) (x0, x1) = (x1, x0);
        if (y0 > y1) (y0, y1) = (y1, y0);
        int left = unchecked((int)EnbX87.Ftol(x0 - 1f));
        int right = unchecked((int)EnbX87.Ftol(x1 + 1f));
        int bottom = unchecked((int)EnbX87.Ftol(y1 + 1f));
        int top = unchecked((int)EnbX87.Ftol(y0 - 1f));
        for (int row = top; row <= bottom; row++)
        {
            for (int column = left; column <= right; column++)
            {
                float x = (float)unchecked(column - (int)Half) * ScaleX;
                float y = (float)unchecked(row - (int)Half) * ScaleY;
                float farX = x + ScaleX;
                float farY = y + ScaleY;
                uint line = ((uint)row & Mask) << Shift, nextLine = (unchecked((uint)row + 1) & Mask) << Shift;
                uint cell = (uint)column & Mask, nextCell = unchecked((uint)column + 1) & Mask;
                var v00 = new System.Numerics.Vector3(x, y, (float)Heights[line + cell] * ScaleZ);
                var v10 = new System.Numerics.Vector3(farX, y, (float)Heights[line + nextCell] * ScaleZ);
                var v11 = new System.Numerics.Vector3(farX, farY, (float)Heights[nextLine + nextCell] * ScaleZ);
                var v01 = new System.Numerics.Vector3(x, farY, (float)Heights[nextLine + cell] * ScaleZ);
                vertices.Append(v00);
                vertices.Append(v11);
                vertices.Append(v01);
                vertices.Append(v00);
                vertices.Append(v10);
                vertices.Append(v11);
            }
        }
    }

    /// <summary>00463E00(point, u, v) (thiscall, RET 0xC): the point in cells: x / +0x0C + (float)+0x30, y / +0x10 +
    /// (float)+0x30.</summary>
    public void ToCells(in System.Numerics.Vector3 point, out float u, out float v)
    {
        float half = (float)Half;
        u = point.X / ScaleX;
        u += half;
        v = point.Y / ScaleY;
        v += half;
    }

    /// <summary>004654E0(test): the test box's 8 corners for i, j, k in -1, 1 (i outermost): e = (ext.x*i, ext.y*j,
    /// ext.z*k), corner ((B01*e.y + B02*e.z) + e.x*B00) + C.x, ((B10*e.x + B11*e.y) + B12*e.z) + C.y, ((B20*e.x + B21*e.y) +
    /// B22*e.z) + C.z; then the same 8 plus the move (+0x48). Min / max x and y over the 16 from the first: min keeps itself
    /// when below or unordered (TEST AH,0x1), max keeps itself only when above (TEST AH,0x41). The cell range by __ftol: x0
    /// = ((min.x / +0x0C) + half) - 1.0, x1 = ((max.x / +0x0C) + half) + 1.0, y0 / y1 the same with +0x10, half =
    /// (float)+0x30. y0 above y1 -> false. Per row y0..y1 and column x0..x1 (skipped when x0 is above x1): fx0 = (float)(x -
    /// half) * +0x0C, fy0 = (float)(y - half) * +0x10, fx1 = fx0 + +0x0C, fy1 = fy0 + +0x10, h(c, r) = the height at ((r
    /// &amp; +0x28) &lt;&lt; +0x1C) + (c &amp; +0x28) times +0x14. Triangle 1 {(fx0, fy0, h00), (fx1, fy1, h11), (fx0, fy1,
    /// h01)} with a = v1 - v0, b = v2 - v0 (b.x the constant 0.0), n = (a.y*b.z - a.z*b.y, a.z*b.x - b.z*a.x, b.y*a.x -
    /// a.y*b.x), (n.z*n.z + n.y*n.y) + n.x*n.x; triangle 2 {(fx0, fy0, h00), (fx1, fy0, h10), (fx1, fy1, h11)} the same
    /// cross with (n.x*n.x + n.y*n.y) + n.z*n.z (004481E0 inline); each sum not equal (or unordered, TEST AH,0x40) scales n
    /// by 00405F1A; each through 008CCBE0(the test box, the move, the triangle, (0, 0, 0), the result), or-ed, no early
    /// out.</summary>
    public bool CastOBBox(ref EnbOBBoxCollisionTest test)
    {
        ref readonly var box = ref test.Box;
        var move = test.Move;
        Span<System.Numerics.Vector3> p = stackalloc System.Numerics.Vector3[16];
        int n = 0;
        for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2)
                for (int k = -1; k <= 1; k += 2)
                {
                    float ex = box.Extent.X * (float)i, ey = box.Extent.Y * (float)j, ez = box.Extent.Z * (float)k;
                    float x = box.M12 * ey + box.M13 * ez; x = x + ex * box.M11; x = x + box.Center.X;
                    float y = box.M21 * ex + box.M22 * ey; y = y + box.M23 * ez; y = y + box.Center.Y;
                    float z = box.M31 * ex + box.M32 * ey; z = z + box.M33 * ez; z = z + box.Center.Z;
                    p[n++] = new System.Numerics.Vector3(x, y, z);
                }
        for (int m = 0; m < 8; m++)
            p[8 + m] = new System.Numerics.Vector3(p[m].X + move.X, p[m].Y + move.Y, move.Z + p[m].Z);
        float minX = p[0].X, maxX = p[0].X, minY = p[0].Y, maxY = p[0].Y;
        for (int m = 1; m < 16; m++)
        {
            float px = p[m].X, py = p[m].Y;
            if (!(minX < px || float.IsNaN(minX) || float.IsNaN(px))) minX = px;
            if (!(maxX > px)) maxX = px;
            if (!(minY < py || float.IsNaN(minY) || float.IsNaN(py))) minY = py;
            if (!(maxY > py)) maxY = py;
        }
        float half = (float)Half;
        int x0 = unchecked((int)EnbX87.Ftol((minX / ScaleX + half) - 1f));
        int x1 = unchecked((int)EnbX87.Ftol((maxX / ScaleX + half) + 1f));
        int y1 = unchecked((int)EnbX87.Ftol((maxY / ScaleY + half) + 1f));
        int y0 = unchecked((int)EnbX87.Ftol((minY / ScaleY + half) - 1f));
        bool hit = false;
        if (y0 > y1) return false;
        for (int y = y0; y <= y1; y++)
        {
            if (x0 > x1) continue;
            for (int x = x0; x <= x1; x++)
            {
                CellTriangles(x, y, out var v00, out var v10, out var v11, out var v01, out var n1, out var n2);
                hit |= EnbCollisionMath.CastOBBoxTriangle(box, move, n1, v00, v11, v01, System.Numerics.Vector3.Zero, ref test.Result);
                hit |= EnbCollisionMath.CastOBBoxTriangle(box, move, n2, v00, v10, v11, System.Numerics.Vector3.Zero, ref test.Result);
            }
        }
        return hit;
    }

    /// <summary>The two triangles of a cell and their normals as 004647C0, 00465030 and 004654E0 have them inline (the same x87 order
    /// in all three; <see cref="CastOBBox"/> describes it): {v00, v11, v01} with <paramref name="n1"/> and {v00, v10, v11} with
    /// <paramref name="n2"/>.</summary>
    private void CellTriangles(int x, int y, out System.Numerics.Vector3 v00, out System.Numerics.Vector3 v10, out System.Numerics.Vector3 v11,
        out System.Numerics.Vector3 v01, out System.Numerics.Vector3 n1, out System.Numerics.Vector3 n2)
    {
        int s = Shift & 0x1F;
        float fx0 = (float)unchecked(x - (int)Half) * ScaleX;
        float fy0 = (float)unchecked(y - (int)Half) * ScaleY;
        uint col0 = Mask & (uint)x;
        uint row0 = (Mask & (uint)y) << s;
        uint col1 = (uint)(x + 1) & Mask;
        uint row1 = ((uint)(y + 1) & Mask) << s;
        float h00 = (float)Heights[(int)(col0 + row0)] * ScaleZ;
        float fx1 = fx0 + ScaleX;
        float h10 = (float)Heights[(int)(row0 + col1)] * ScaleZ;
        float fy1 = fy0 + ScaleY;
        float h11 = (float)Heights[(int)(row1 + col1)] * ScaleZ;
        float h01 = (float)Heights[(int)(row1 + col0)] * ScaleZ;
        v00 = new System.Numerics.Vector3(fx0, fy0, h00);
        v11 = new System.Numerics.Vector3(fx1, fy1, h11);
        v01 = new System.Numerics.Vector3(fx0, fy1, h01);
        v10 = new System.Numerics.Vector3(fx1, fy0, h10);

        float bx = 0f, by = fy1 - fy0, bz = h01 - h00;
        float ax = fx1 - fx0, ay = fy1 - fy0, az = h11 - h00;
        float nx = ay * bz - az * by;
        float ny = az * bx - bz * ax;
        float nz = by * ax - ay * bx;
        float length2 = nz * nz + ny * ny; length2 = length2 + nx * nx;
        if (!(length2 == 0f || float.IsNaN(length2)))
        {
            double f = EnbCollisionMath.InvSqrt(length2);
            nx = (float)(nx * f); ny = (float)(ny * f); nz = (float)(nz * f);
        }
        n1 = new System.Numerics.Vector3(nx, ny, nz);

        ax = fx1 - fx0; ay = fy0 - fy0; az = h10 - h00;
        bx = fx1 - fx0; by = fy1 - fy0; bz = h11 - h00;
        nx = ay * bz - az * by;
        ny = az * bx - bz * ax;
        nz = by * ax - ay * bx;
        length2 = nx * nx + ny * ny; length2 = length2 + nz * nz;
        if (!(length2 == 0f || float.IsNaN(length2)))
        {
            double f = EnbCollisionMath.InvSqrt(length2);
            nx = (float)(f * nx); ny = (float)(f * ny); nz = (float)(f * nz);
        }
        n2 = new System.Numerics.Vector3(nx, ny, nz);
    }

    /// <summary>FISTP of an integral double into 32 bits: outside the range (or NaN) 0x80000000.</summary>
    private static int Fistp(double v) => v >= int.MinValue && v <= int.MaxValue ? (int)v : int.MinValue;

    /// <summary>004647C0(test) (thiscall): a ray on the field. The height under its start (00464600) above the start (ordered) -> StartBad 1
    /// and false. Both ends in cells (x / +0x0C + (float)+0x30, y / +0x10 + (float)+0x30). Without WRAPPING the ray is cut to the cells 0 ..
    /// size - 1: per axis an unmoved ray (0 or unordered) outside -> false, else the two fractions of the borders in order; the later entry
    /// and the earlier exit; entry above 1 or exit below 0 -> false; both held in 0 .. 1. Then the cells under the ray from the one of its
    /// start: with lx, ly the cells it runs along each axis (ceil(ly) + ceil(lx) steps, at least one), the distance to the next border times
    /// the other axis' length says which axis steps next (the x axis when below or unordered). In each cell both triangles (<see
    /// cref="CellTriangles"/>) go through 008C91E0, or-ed; the first cell with a hit ends the walk.</summary>
    public bool CastRay(ref EnbRayCollisionTest test)
    {
        ref readonly var p0 = ref test.Ray.P0;
        ref readonly var p1 = ref test.Ray.P1;
        if (HeightAt(p0.X, p0.Y) > p0.Z)
        {
            test.Result.StartBad = true;
            return false;
        }
        float half = (float)Half;
        float u0 = p0.X / ScaleX + half;
        float v0 = p0.Y / ScaleY + half;
        float u1 = p1.X / ScaleX + half;
        float v1 = p1.Y / ScaleY + half;
        if (!Wrapping)
        {
            float last = (float)(Size - 1);
            float du = u1 - u0;
            float dv = v1 - v0;
            float enterU = 0f, leaveU = 1f, enterV = 0f, leaveV = 1f;
            if (du == 0f || float.IsNaN(du))
            {
                if (!(u0 >= 0f) || u0 > last) return false;
            }
            else
            {
                enterU = -(u0 / du);
                leaveU = (last - u0) / du;
                if (enterU > leaveU) (enterU, leaveU) = (leaveU, enterU);
            }
            if (dv == 0f || float.IsNaN(dv))
            {
                if (!(v0 >= 0f) || v0 > last) return false;
            }
            else
            {
                enterV = -(v0 / dv);
                leaveV = (last - v0) / dv;
                if (enterV > leaveV) (enterV, leaveV) = (leaveV, enterV);
            }
            float enter = enterU > enterV ? enterU : enterV;
            float leave = !(leaveU >= leaveV) ? leaveU : leaveV;
            if (enter > 1f) return false;
            if (!(leave >= 0f)) return false;
            if (!(enter >= 0f)) enter = 0f;
            if (leave > 1f) leave = 1f;
            u1 = leave * du + u0;
            v1 = leave * dv + v0;
            u0 = enter * du + u0;
            v0 = enter * dv + v0;
        }
        bool right = !(u0 >= u1), up = !(v0 >= v1);
        float lengthU = right ? u1 - u0 : u0 - u1;
        float lengthV = up ? v1 - v0 : v0 - v1;
        float nextU = (right ? (float)(EnbX87.CrtCeil(u0) - u0) : (float)(u0 - EnbX87.CrtFloor(u0))) * lengthV;
        float nextV = (up ? (float)(EnbX87.CrtCeil(v0) - v0) : (float)(v0 - EnbX87.CrtFloor(v0))) * lengthU;
        int x = Fistp(EnbX87.CrtFloor(u0));
        int y = Fistp(EnbX87.CrtFloor(v0));
        int steps = Fistp((float)(EnbX87.CrtCeil(lengthU) + EnbX87.CrtCeil(lengthV)));
        if (steps == 0) steps = 1;
        for (; steps > 0; steps--)
        {
            CellTriangles(x, y, out var v00, out var v10, out var v11, out var v01, out var n1, out var n2);
            bool hit = EnbCollisionMath.CastTriangle(test.Ray, n1, v00, v11, v01, ref test.Result);
            hit |= EnbCollisionMath.CastTriangle(test.Ray, n2, v00, v10, v11, ref test.Result);
            if (hit) return true;
            if (!(nextU >= nextV))
            {
                x = unchecked(x + (right ? 1 : -1));
                nextU = nextU + lengthV;
            }
            else
            {
                y = unchecked(y + (up ? 1 : -1));
                nextV = nextV + lengthU;
            }
        }
        return false;
    }

    /// <summary>00465030(test) (thiscall): an axis-aligned box on the field. The cells under the sweep's range (+0x30 .. +0x44),
    /// from floor(min / +0x0C + (float)+0x30) to ceil(max ...) on both axes and both ends included; the indices wrap by +0x28, whatever
    /// WRAPPING says. In each both triangles through 008C9BD0(box, move, triangle, result), or-ed, no early out.</summary>
    public bool CastAABox(ref EnbAABoxCollisionTest test)
    {
        float half = (float)Half;
        int x0 = Fistp(EnbX87.CrtFloor(test.SweepMin.X / ScaleX + half));
        int y0 = Fistp(EnbX87.CrtFloor(test.SweepMin.Y / ScaleY + half));
        int x1 = Fistp(EnbX87.CrtCeil(test.SweepMax.X / ScaleX + half));
        int y1 = Fistp(EnbX87.CrtCeil(test.SweepMax.Y / ScaleY + half));
        bool hit = false;
        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                CellTriangles(x, y, out var v00, out var v10, out var v11, out var v01, out var n1, out var n2);
                hit |= EnbCollisionMath.CastAABoxTriangle(test.Box, test.Move, n1, v00, v11, v01, ref test.Result);
                hit |= EnbCollisionMath.CastAABoxTriangle(test.Box, test.Move, n2, v00, v10, v11, ref test.Result);
            }
        }
        return hit;
    }

    /// <summary>00463CD0(x, y): the height at ((+0x28 &amp; y) &lt;&lt; (+0x1C &amp; 31)) + (+0x28 &amp; x), times +0x14.</summary>
    public float ScaledHeightAt(uint x, uint y)
        => (float)Heights[(int)(((Mask & y) << (Shift & 0x1F)) + (Mask & x))] * ScaleZ;

    /// <summary>00466140(x, y): the low byte of the height at ((+0x28 &amp; y) &lt;&lt; (+0x1C &amp; 31)) + (+0x28 &amp; x).</summary>
    public byte LowByteAt(uint x, uint y)
        => (byte)Heights[(int)(((Mask & y) << (Shift & 0x1F)) + (Mask & x))];

    /// <summary>008C8F60(n): the index of the highest set bit, plus one when more than one bit is set; 0 for 0.</summary>
    public static int Log2(uint n)
    {
        int result = 0, bits = 0, index = 0;
        while (n != 0)
        {
            if ((n & 1) != 0) { bits++; result = index; }
            n >>= 1;
            index++;
        }
        return bits > 1 ? result + 1 : result;
    }

    /// <summary>004637C0(name, flip, maxSize): the file (factory vt+4; vt+0x14 Is_Available(0), else false), opened (1),
    /// read whole (vt+0x30 size, NUL ended); strtok " \r\n\t" (00B71648) with the first token holding "P2" (strstr
    /// 00A26870), else false; tokens through atoi until one is non-zero (the width), then the height and the maximum
    /// value; width != height gives false; size * size heights (atoi kept as ushort), +0x08 the largest; the file given back
    /// (vt+8). With flip, rows i and size-1-i swapped for i &lt; size / 2. When maxSize &lt; size: box averages of
    /// (size / maxSize)^2 samples (uint sum / (f*f)) into a maxSize^2 grid, +0x20 = maxSize, +0x24 = maxSize^2.</summary>
    private bool LoadPgm(IEnbFileFactory files, string name, bool flip, uint maxSize)
    {
        if (files.GetFile(name) is not { } file) return false;
        if (!file.IsAvailable(0)) return false;
        file.Open(1);
        var bytes = new byte[file.Size()];
        int read = file.Read(bytes);
        string text = System.Text.Encoding.Latin1.GetString(bytes, 0, Math.Max(read, 0));
        int nul = text.IndexOf('\0');
        if (nul >= 0) text = text[..nul];
        var tokens = new Tokenizer(text);
        string? first = tokens.Next();
        if (first is null || !first.Contains("P2", StringComparison.Ordinal)) return false;
        int width;
        do width = Atoi(tokens.Next()); while (width == 0);
        int height = Atoi(tokens.Next());
        Atoi(tokens.Next());
        if (width != height) return false;
        Size = (uint)width;
        Count = width * width;
        Heights = new ushort[Count];
        MaxHeight = 0;
        for (int i = 0; i < Count; i++)
        {
            ushort v = (ushort)Atoi(tokens.Next());
            if (MaxHeight < v) MaxHeight = v;
            Heights[i] = v;
        }
        files.ReturnFile(file);
        if (flip)
        {
            int n = (int)Size;
            var row = new ushort[n];
            for (int i = 0; (uint)i < Size >> 1; i++)
            {
                Array.Copy(Heights, i * n, row, 0, n);
                Array.Copy(Heights, (n - i - 1) * n, Heights, i * n, n);
                Array.Copy(row, 0, Heights, (n - i - 1) * n, n);
            }
        }
        if (maxSize < Size)
        {
            uint f = Size / maxSize;
            var small = new ushort[maxSize * maxSize];
            for (uint y = 0; y < maxSize; y++)
            for (uint x = 0; x < maxSize; x++)
            {
                uint sum = 0;
                for (uint r = 0; r < f; r++)
                for (uint c = 0; c < f; c++)
                    sum += Heights[(y * f + r) * Size + x * f + c];
                small[y * maxSize + x] = (ushort)(sum / (f * f));
            }
            Heights = small;
            Size = maxSize;
            Count = (int)(maxSize * maxSize);
        }
        return true;
    }

    /// <summary>atoi (00A27762): leading white space, a sign, decimal digits; a null token (the PGM ended early) is read
    /// through null, as retail.</summary>
    private static int Atoi(string? s)
    {
        _ = s!.Length;
        int i = 0, sign = 1, v = 0;
        while (i < s.Length && (s[i] is ' ' or '\t' or '\n' or '\v' or '\f' or '\r')) i++;
        if (i < s.Length && (s[i] is '+' or '-')) { if (s[i] == '-') sign = -1; i++; }
        while (i < s.Length && s[i] is >= '0' and <= '9') v = unchecked(v * 10 + (s[i++] - '0'));
        return sign * v;
    }

    private sealed class Tokenizer(string text)
    {
        private int _pos;
        public string? Next()
        {
            while (_pos < text.Length && IsDelimiter(text[_pos])) _pos++;
            if (_pos >= text.Length) return null;
            int start = _pos;
            while (_pos < text.Length && !IsDelimiter(text[_pos])) _pos++;
            string token = text[start.._pos];
            if (_pos < text.Length) _pos++;
            return token;
        }
        private static bool IsDelimiter(char c) => c is ' ' or '\r' or '\n' or '\t';
    }

    /// <summary>00463E70(x, y, out p) (from its asm): p.x = FILD(x - +0x30) * +0x0C, p.y = FILD(y - +0x30) * +0x10, p.z =
    /// FILD(the height at ((+0x28 &amp; y) &lt;&lt; +0x1C) + (+0x28 &amp; x)) * +0x14, each product rounded once.</summary>
    public System.Numerics.Vector3 SamplePoint(uint x, uint y)
    {
        float px = EnbX87.MulI32((int)(x - Half), ScaleX);
        float py = EnbX87.MulI32((int)(y - Half), ScaleY);
        float pz = EnbX87.MulI32(Heights[(int)(((Mask & y) << (Shift & 0x1F)) + (Mask & x))], ScaleZ);
        return new System.Numerics.Vector3(px, py, pz);
    }

    /// <summary>00463D90(h, x, y) (from its asm): q = h / +0x14; q &gt; 65535.0f (00AE8734; FCOM, TEST AH,0x41) -&gt; 65535.0f;
    /// the low 16 bits of __ftol(q) stored at ((+0x28 &amp; y) &lt;&lt; +0x1C) + (+0x28 &amp; x).</summary>
    public void SetHeight(float h, uint x, uint y)
    {
        float q = h / ScaleZ;
        float limit = BitConverter.UInt32BitsToSingle(0x477FFF00);
        if (q > limit) q = limit;
        Heights[(int)(((Mask & y) << (Shift & 0x1F)) + (Mask & x))] = (ushort)EnbX87.Ftol(q);
    }

    /// <summary>00463E00(p, out u, out v): u = p.x / +0x0C + (float)+0x30, v = p.y / +0x10 + (float)+0x30.</summary>
    public void WorldToGrid(float x, float y, out float u, out float v)
    {
        u = EnbX87.AddU32(Half, x / ScaleX);
        v = EnbX87.AddU32(Half, y / ScaleY);
    }

    /// <summary>00463BF0(out p, uv): x = ((u - 0.5) * +0x0C) * (float)+0x20, y = ((v - 0.5) * +0x10) * (float)+0x20 (FILD qword
    /// of the size; each step rounded to 24 bits), z = 00464600(x, y).</summary>
    public System.Numerics.Vector3 GridPoint(float u, float v)
    {
        float x = EnbX87.MulU32(Size, (u - 0.5f) * ScaleX);
        float y = EnbX87.MulU32(Size, (v - 0.5f) * ScaleY);
        return new System.Numerics.Vector3(x, y, HeightAt(x, y));
    }

    /// <summary>00464290(out n, p) (from its asm and decompile): fx = x / +0x0C + half, fy = y / +0x10 + half (each
    /// rounded once), ix / iy = __ftol(floor(f)) (00A26D75, 00A264EC); a = h(ix, iy), b = h(ix+1, iy+1), each * +0x14,
    /// indices masked by +0x28, rows shifted by +0x1C. fy - iy &lt;= fx - ix or unordered (FCOMP, TEST AH,0x41): c =
    /// h(ix+1, iy) * +0x14, d = c - a, n = (-(sy * d), d * sx - (b - a) * sx, sy * sx); otherwise c = h(ix, iy+1) * +0x14,
    /// d = c - a, n = (sy * d - (b - a) * sy, -(d * sx), sy * sx) (sx = +0x0C, sy = +0x10). Unless ((n.y^2 + n.z^2) +
    /// n.x^2) is 0.0f or unordered (TEST AH,0x40), each component times 00447C40(((n.z^2 + n.y^2) + n.x^2)).</summary>
    public System.Numerics.Vector3 NormalAt(float x, float y)
    {
        float fx = EnbX87.AddU32(Half, x / ScaleX);
        float fy = EnbX87.AddU32(Half, y / ScaleY);
        uint ix = (uint)EnbX87.Ftol(EnbX87.CrtFloor(fx));
        uint iy = (uint)EnbX87.Ftol(EnbX87.CrtFloor(fy));
        uint m = Mask;
        int s = Shift & 0x1F;
        uint col1 = (ix + 1) & m;
        uint row0 = (m & iy) << s;
        uint row1 = ((iy + 1) & m) << s;
        float a = EnbX87.MulU32(Heights[row0 + (m & ix)], ScaleZ);
        float b = EnbX87.MulU32(Heights[col1 + row1], ScaleZ);
        float sx = ScaleX, sy = ScaleY;
        float nx, ny, nz;
        if (!(fy - (float)(int)iy > fx - (float)(int)ix))
        {
            float d = EnbX87.MulU32(Heights[col1 + row0], ScaleZ) - a;
            nx = -(sy * d);
            ny = d * sx - (b - a) * sx;
            nz = sy * sx;
        }
        else
        {
            float d = EnbX87.MulU32(Heights[row1 + (m & ix)], ScaleZ) - a;
            nx = sy * d - (b - a) * sy;
            ny = -(d * sx);
            nz = sy * sx;
        }
        float xx = nx * nx;
        float len = (ny * ny + nz * nz) + xx;
        if (len == 0f || float.IsNaN(len)) return new System.Numerics.Vector3(nx, ny, nz);
        double k = EnbCollisionMath.InvSqrt((nz * nz + ny * ny) + xx);
        return new System.Numerics.Vector3((float)(k * nx), (float)(k * ny), (float)(k * nz));
    }

    /// <summary>00464600(p): the height under (x, y), from its asm: fx = x / +0x0C + half, fy = y / +0x10 + half (each
    /// rounded once), ix / iy = __ftol(floor(f)) (00A26D75 runs with the round-down word 0x173F), dx = fx - ix, dy = fy - iy; a = h(ix, iy), b = h(ix+1, iy+1), each
    /// * +0x14, indices masked by +0x28, rows shifted by +0x1C. dx &lt; dy or unordered (FCOMP, TEST AH,1): c = h(ix, iy+1) * +0x14,
    /// ((a - c) * (1 - dy) + (b - c) * dx) + c; otherwise c = h(ix+1, iy) * +0x14, ((a - c) * (1 - dx) + (b - c) * dy) + c.
    /// Every step rounded to 24 bits.</summary>
    public float HeightAt(float x, float y)
    {
        float fx = EnbX87.AddU32(Half, x / ScaleX);
        float fy = EnbX87.AddU32(Half, y / ScaleY);
        int ix = (int)EnbX87.Ftol(EnbX87.CrtFloor(fx));
        int iy = (int)EnbX87.Ftol(EnbX87.CrtFloor(fy));
        float dx = fx - (float)ix;
        float dy = fy - (float)iy;
        uint m = Mask;
        int s = Shift & 0x1F;
        uint row0 = ((uint)iy & m) << s;
        uint row1 = ((uint)(iy + 1) & m) << s;
        uint col0 = (uint)ix & m;
        uint col1 = (uint)(ix + 1) & m;
        float a = EnbX87.MulU32(Heights[col0 + row0], ScaleZ);
        float b = EnbX87.MulU32(Heights[col1 + row1], ScaleZ);
        if (dx < dy || float.IsNaN(dx) || float.IsNaN(dy))
        {
            float c = EnbX87.MulU32(Heights[col0 + row1], ScaleZ);
            return ((a - c) * (1f - dy) + (b - c) * dx) + c;
        }
        else
        {
            float c = EnbX87.MulU32(Heights[col1 + row0], ScaleZ);
            return ((a - c) * (1f - dx) + (b - c) * dy) + c;
        }
    }
}
