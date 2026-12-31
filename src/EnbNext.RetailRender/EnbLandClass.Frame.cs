using System.Numerics;

namespace EnbNext.RetailRender;

public sealed partial class EnbLandClass
{
    /// <summary>DAT_00B7188C: the first-level distance per land detail (int dwords, read from client.exe:
    /// 8, 16, 24, 32, 48, 64, 96, 128; the graphics options clamp the detail to 0..3).</summary>
    public static readonly int[] DetailDistances = [8, 16, 24, 32, 48, 64, 96, 128];

    /// <summary>0046B3C0(camera, detail) (thiscall, RET 8), the land's per-frame patch pass. The camera translation (00941E60); s
    /// = (float)(qword)+0xF0 * field +0xC; half = s * 0.5; inv = 1.0 / s; ix / iy / iz = __ftol(inv * x / y / z). When +0x136 is 1
    /// or (ix, iy, iz) differ from (+0x10C, +0x110, +0x114): +0x136 = 0; per patch (i outer, j inner, patch [w * j + i]) the grid
    /// cell (a, b) = (i - half, j - half), or with a wrapping field (+0x18) (((i - ix) &amp; mask) - half + ix, ((j - iy) &amp;
    /// mask) - half + iy); +0x20 = 0, +0x18 = a * s, +0x1C = b * s; the distance sqrt((dz * dz + dy * dy) + dx * dx) with dx = x -
    /// (+0x18 + half), dy = y - (+0x1C + half), dz = z - field +0x14 * +0x28, times 1.0 / field +0xC, __ftol; the level is the
    /// first k &lt; 4 with that below DAT_00B7188C[detail] &lt;&lt; k, else 4; +0x14 = 0, +0x2C = 0. Then 0046AA40((half + ix)
    /// &amp; mask, (half + iy) &amp; mask); then per patch with a level the edge bits (1: the left neighbour's level below, 2: the
    /// right one's, 4: the one above, 8: the one below, the grid wrapping by the mask); (+0x10C, +0x110, +0x114) = (ix, iy, iz).
    /// Always: per patch its box (centre ((ex + px) + px) * 0.5 ... extent ((ex + px) - px) * 0.5 ... with ex = field +0xC * span,
    /// ey = span * field +0x10, ez = (float)field +0x8 * field +0x14) tested by 00944E80; the patch +0x24 and the slot +0x18C[k]
    /// +0x20 = not outside, the slot +0x24 = the patch level. Last, with DAT_00BDC0D8 +0x11 set, 00466F40(camera, detail, a scale
    /// block): an empty function (RET), so nothing.</summary>
    public void UpdatePatches(EnbCameraClass camera, int detail)
    {
        camera.ValidateTransform();
        float camX = camera.Transform.M14, camY = camera.Transform.M24, camZ = camera.Transform.M34;
        var field = HeightField!;
        float s = (float)(ulong)(uint)PatchSpan * field.ScaleX;
        float half = s * 0.5f;
        float inv = 1f / s;
        float invScale = 1f / field.ScaleX;
        int ix = (int)EnbX87.Ftol(inv * camX);
        int iy = (int)EnbX87.Ftol(inv * camY);
        uint iz = (uint)EnbX87.Ftol(inv * camZ);
        int w = (int)PatchGridWidth;
        uint mask = PatchGridMask;
        int gridHalf = (int)PatchGridHalf;
        var patches = Patches!;
        if (Field136 || Field10C != ix || Field114 != iz || Field110 != iy)
        {
            Field136 = false;
            for (int i = 0; i < w; i++)
            {
                for (int j = 0; j < w; j++)
                {
                    var p = patches[w * j + i]!;
                    int a, b;
                    if (field.Wrapping)
                    {
                        a = (int)((uint)(i - ix) & mask) - gridHalf + ix;
                        b = (int)((uint)(j - iy) & mask) - gridHalf + iy;
                    }
                    else
                    {
                        a = i - gridHalf;
                        b = j - gridHalf;
                    }
                    float ax = (float)a * s;
                    float by = (float)b * s;
                    p.Z = 0f;
                    p.X = ax;
                    p.Y = by;
                    float dx = camX - (ax + half);
                    float dy = camY - (by + half);
                    float dz = camZ - field.ScaleZ * p.MidHeight;
                    float d2 = dz * dz + dy * dy + dx * dx;
                    float d = MathF.Sqrt(d2);
                    int dist = (int)EnbX87.Ftol(d * invScale);
                    int limit = DetailDistances[detail];
                    int level = 0;
                    for (; level < 4; level++)
                    {
                        if (dist < limit) break;
                        limit <<= 1;
                    }
                    p.Level = level;
                    p.EdgeFlags = 0;
                    p.Visited = false;
                }
            }
            SpreadLevels((int)((uint)(gridHalf + ix) & mask), (int)((uint)(gridHalf + iy) & mask));
            for (int i = 0; i < w; i++)
            {
                for (int j = 0; j < w; j++)
                {
                    var p = patches[w * j + i]!;
                    int level = p.Level;
                    if (level == 0) continue;
                    if (patches[(int)((uint)(i - 1) & mask) + w * j]!.Level < level) p.EdgeFlags |= 1;
                    if (patches[(int)((uint)(i + 1) & mask) + j * w]!.Level < level) p.EdgeFlags |= 2;
                    if (patches[(int)((uint)(j - 1) & mask) * w + i]!.Level < level) p.EdgeFlags |= 4;
                    if (patches[(int)((uint)(j + 1) & mask) * w + i]!.Level < level) p.EdgeFlags |= 8;
                }
            }
            Field10C = ix;
            Field110 = iy;
            Field114 = iz;
        }
        for (int i = 0; i < w; i++)
        {
            for (int j = 0; j < w; j++)
            {
                int k = w * j + i;
                var p = patches[k]!;
                var slot = PatchSlots![k];
                float span = (float)(ulong)(uint)PatchSpan;
                float h = (float)field.MaxHeight;
                float ex = field.ScaleX * span;
                float ey = span * field.ScaleY;
                float ez = h * field.ScaleZ;
                float px = p.X, py = p.Y, pz = p.Z;
                float mx = ex + px;
                float my = ey + py;
                float mz = ez + pz;
                var box = new EnbAABoxClass
                {
                    Center = new Vector3((mx + px) * 0.5f, (my + py) * 0.5f, (mz + pz) * 0.5f),
                    Extent = new Vector3((mx - px) * 0.5f, (my - py) * 0.5f, (mz - pz) * 0.5f),
                };
                bool outside = CullPatchBox(camera, box);
                p.Visible = !outside;
                slot.Field20 = !outside;
                slot.Field24 = (uint)p.Level;
            }
        }
        // DAT_00BDC0D8 +0x11: 00466F40 (through 00408BCA) is an empty function.
    }

    /// <summary>00944E80(camera, box) (thiscall, RET 4): CameraUpdateProjection 00944EB0, then 008E2000(camera +0xC8, box)
    /// == 1 (outside).</summary>
    public static bool CullPatchBox(EnbCameraClass camera, in EnbAABoxClass box)
    {
        camera.UpdateProjection();
        return camera.Frustum.TestBox(box) == 1;
    }

    /// <summary>0046AA40(x, y) (thiscall, RET 8), the level spread from the camera's patch: a deque of (x, y) pairs on the stack (<see cref="EnbHeapStdDeque{T}"/>,
    /// 0046C570 / 0046BF70) seeded with (x, y); while it is not empty the front patch, when its byte +0x2C is clear: +0x2C = 1, L = min(+0x10 + 1, 4); its neighbours
    /// (x + 1, y) when x + 1 &lt; w, (x - 1, y) when x - 1 &gt;= 0, (x, y + 1) when y + 1 &lt; w, (x, y - 1) when y - 1 &gt;= 0, each with +0x2C clear, pushed at the
    /// back (0046C5D0 / 0046C320) and its +0x10 lowered to L when L is below it (unsigned); then the front popped. The grid does not wrap here.</summary>
    public unsafe void SpreadLevels(int x, int y)
    {
        int w = (int)PatchGridWidth;
        var patches = Patches!;
        EnbHeapStdDeque<(int X, int Y)> queue = default;
        queue.PushBack((x, y));
        while (queue.Count != 0)
        {
            var (cx, cy) = queue.Front;
            var p = patches[cy * w + cx]!;
            if (!p.Visited)
            {
                p.Visited = true;
                uint l = (uint)patches[cy * w + cx]!.Level + 1;
                if (4 < l) l = 4;
                Visit(cx + 1, cy, cx + 1 < w);
                Visit(cx - 1, cy, -1 < cx - 1);
                Visit(cx, cy + 1, cy + 1 < w);
                Visit(cx, cy - 1, -1 < cy - 1);

                void Visit(int nx, int ny, bool inside)
                {
                    if (!inside) return;
                    var n = patches[ny * w + nx]!;
                    if (n.Visited) return;
                    queue.PushBack((nx, ny));
                    if (l < (uint)n.Level) n.Level = (int)l;
                }
            }
            queue.PopFront();
        }
        queue.Destruct();
    }
}
