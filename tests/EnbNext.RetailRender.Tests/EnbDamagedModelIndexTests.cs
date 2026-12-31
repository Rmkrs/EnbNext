using System.Numerics;
using System.Text;
using EnbNext.Assets;
using Xunit.Abstractions;

namespace EnbNext.RetailRender.Tests;

/// <summary>A number in a damaged W3D file that names a vertex, a material, a node, a channel or a bone which is not there. The first and the last few
/// numbers of every such chunk of some installed files are changed, one at a time; then the object is made and what walks over its triangles is
/// run.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbDamagedModelIndexTests(ITestOutputHelper output)
{
    // The chunk, the bytes before the first number, from one number to the next, and how many stand together.
    private static readonly (uint Id, string What, int First, int Step, int Together)[] Kinds =
    [
        (0x20, "triangle", 0, 0x20, 3), (0x0E, "bone", 0, 8, 1), (0x22, "shade index", 0, 4, 1), (0x39, "vertex material", 0, 4, 1), (0x3A, "shader", 0, 4, 1), (0x49, "texture", 0, 4, 1),
        (0x28, "passes and lists", 0, 16, 4), (0x92, "tree polygon", 0, 4, 1), (0x93, "tree node", 24, 0x20, 2), (0x102, "parent", 0x10, 0x3C, 1), (0x704, "bone of a part", 0, 0x24, 1),
        (0x202, "channel", 0, 16, 3), (0x203, "bit channel", 0, 8, 2), (0x282, "compressed channel", 0, 8, 2), (0x283, "time coded bits", 0, 8, 2), (0x302, "node", 16, 20, 1), (0x303, "node", 16, 20, 1),
    ];

    private static void Walk(byte[] b, int from, int to, Action<uint, int, int> leaf)
    {
        for (int at = from; at + 8 <= to;)
        {
            uint raw = BitConverter.ToUInt32(b, at + 4);
            int length = (int)(raw & 0x7FFFFFFF);
            if (at + 8 + (long)length > to) return;
            if (raw >> 31 != 0) Walk(b, at + 8, at + 8 + length, leaf);
            else leaf(BitConverter.ToUInt32(b, at), at + 8, length);
            at += 8 + length;
        }
    }

    private static void Use(EnbRenderObjClass obj, EnbW3DAssetManager assets)
    {
        obj.GetBoundingSphere();
        obj.GetBoundingBox();
        for (int i = 0; i < obj.GetNumSubObjects(); i++)
        {
            if (obj.GetSubObject(i) is not { } part) continue;
            Use(part, assets);
            part.ReleaseRef();
        }
        if (obj is not EnbMeshClass { Model: { } model }) return;
        model.GetPlaneEquations();
        model.RecomputeNormals(model.Normals);
        var list = new EnbProjectedFaceList();
        var box = new EnbOBBoxClass { M11 = 1f, M22 = 1f, M33 = 1f, Center = (model.BoxMin + model.BoxMax) * 0.5f, Extent = model.BoxMax - model.BoxMin + Vector3.One };
        model.CollectProjectedFaces(box, -Vector3.UnitZ, list);
        if (!model.VertexInfluences.IsNull && obj.GetHTree() is { } tree)
        {
            var at = new Vector3[model.VertexCount];
            model.DeformSkinPositions(at, tree);
            EnbMeshDeform.DeformRigid(model, at, new Vector3[model.VertexCount], tree);
            model.CollectSkinBoxFaces(box, list, at);
        }
        else if (model.PolygonCount > 0 && model.AABTree is null) model.BuildAABTree();
    }

    private static EnbAABTreeNode Leaf(uint first, uint count) => new() { FrontOrPoly = 0x80000000 | first, BackOrCount = count };
    private static EnbAABTreeNode Inner(uint front, uint back) => new() { FrontOrPoly = front, BackOrCount = back };

    [Fact]
    public void A_tree_whose_nodes_do_not_lead_down_is_none()
    {
        static string? Wrong(EnbAABTreeNode[] nodes, params uint[] polygons) => new EnbAABTreeClass { Nodes = nodes, PolygonIndices = polygons }.WhatIsWrong(4);
        Assert.Null(Wrong([Leaf(0, 2)], 0, 3));
        Assert.Null(Wrong([Inner(1, 2), Leaf(0, 1), Inner(3, 4), Leaf(1, 1), Leaf(2, 0)], 1, 2));
        Assert.NotNull(Wrong([]));
        Assert.NotNull(Wrong([Inner(0, 1), Leaf(0, 1)], 0)); // its own child
        Assert.NotNull(Wrong([Inner(1, 2), Leaf(0, 1), Inner(0, 3), Leaf(0, 1)], 0)); // a ring
        Assert.NotNull(Wrong([Inner(1, 1), Leaf(0, 1)], 0)); // twice the same: 2^n walks in a tree of n such nodes
        Assert.NotNull(Wrong([Inner(1, 2), Leaf(0, 1)], 0)); // a node there is not
        Assert.NotNull(Wrong([Leaf(1, 2)], 0, 1)); // past the list
        Assert.NotNull(Wrong([Leaf(0x7FFFFFFF, 0xFFFFFFFF)], 0));
        Assert.NotNull(Wrong([Leaf(0, 1)], 4)); // a polygon the model has not
    }

    [Fact]
    public void A_bone_the_tree_has_not_is_the_root()
    {
        var tree = EnbHTreeClass.CreateEmpty();
        var root = EnbMatrix3D.Identity;
        root.M14 = 5f;
        var second = EnbMatrix3D.Identity;
        second.M14 = 100f;
        tree.SetPivots([new EnbTestPivot { Transform = root }, new EnbTestPivot { Transform = second }]);
        var model = new EnbMeshModelClass();
        model.ResetGeometry(1, 3, 1);
        model.VertexInfluences = EnbShareBuffer<ushort>.MakeZeroed(3);
        (model.VertexInfluences[0], model.VertexInfluences[1], model.VertexInfluences[2]) = (1, 2, 0xFFFF);
        for (int i = 0; i < 3; i++) { model.Positions[i] = Vector3.UnitX; model.Normals[i] = Vector3.UnitY; }
        Vector3[] at = new Vector3[3], rigid = new Vector3[3], normals = new Vector3[3];
        model.DeformSkinPositions(at, tree);
        EnbMeshDeform.DeformRigid(model, rigid, normals, tree);
        Assert.Equal([new(101f, 0f, 0f), new(6f, 0f, 0f), new(6f, 0f, 0f)], at);
        Assert.Equal(at, rigid);
        Assert.Equal([Vector3.UnitY, Vector3.UnitY, Vector3.UnitY], normals);
        model.ReleaseRef();
    }

    [InstalledRetailFact]
    public void A_number_that_names_what_is_not_there_harms_nothing()
    {
        EnbDamagedModelCountTests.InManager((assets, files, catalog, told) =>
        {
            var seen = new Dictionary<uint, int>();
            var bad = new List<string>();
            int inputs = 0, refused = 0;
            foreach (var at in catalog.AllResources.Where(r => r.Name.EndsWith(".w3d", StringComparison.OrdinalIgnoreCase) && r.DataLength is > 16 and < 60000).OrderBy(r => r.DataLength))
            {
                if (!catalog.TryReadResource(at, out byte[] whole)) continue;
                var numbers = new List<(string What, int At, int Bytes)>();
                Walk(whole, 0, whole.Length, (id, start, length) =>
                {
                    int kind = Array.FindIndex(Kinds, k => k.Id == id);
                    if (kind < 0) return;
                    var (_, what, first, step, together) = Kinds[kind];
                    // Six files of each kind, and of a file its first two chunks of it.
                    int n = seen.GetValueOrDefault(id);
                    if (n >= 12) return;
                    seen[id] = n + 1;
                    int count = (length - first + step - 1) / step;
                    foreach (int i in new[] { 0, 1, count - 1 }.Distinct())
                        for (int k = 0; k < together; k++)
                        {
                            int place = first + i * step + k * 4;
                            if (i >= 0 && place + 4 <= length) numbers.Add((what, start + place, length));
                        }
                });
                foreach (var (what, place, _) in numbers)
                    foreach (int value in new[] { -1, int.MaxValue, 0x10001, 0x7FFF, 0, 0x00050000 })
                    {
                        byte[] b = (byte[])whole.Clone();
                        BitConverter.TryWriteBytes(b.AsSpan(place), value);
                        (files.Name, files.Bytes) = (at.Name, b);
                        told.Clear();
                        int blocks = EnbMaterialBlocks.LiveOfThread;
                        string stage = "load", name = Path.GetFileNameWithoutExtension(at.Name);
                        try
                        {
                            assets.Load3DAssets(at.Name);
                            for (int i = 0; i < assets.Prototypes.Count; i++)
                            {
                                stage = "create";
                                if (assets.CreateRenderObj(assets.Prototypes[i]!.GetName() ?? "") is not { } obj) continue;
                                stage = "use";
                                Use(obj, assets);
                                obj.ReleaseRef();
                            }
                            stage = "play";
                            foreach (var head in assets.HAnims.Animations.Buckets)
                                for (var h = head; h is not null; h = h.NextInHash)
                                    if (h is EnbHAnimClass anim)
                                        for (int pivot = 0; pivot < anim.GetNumPivots(); pivot++)
                                            foreach (float frame in new[] { 0f, 1.5f, anim.GetNumFrames() - 1, anim.GetNumFrames() + 10f, 0f })
                                            {
                                                anim.GetTranslation(pivot, frame);
                                                anim.GetOrientation(pivot, frame);
                                                anim.GetVisibility(pivot, frame);
                                            }
                        }
                        catch (Exception e)
                        {
                            bad.Add($"{stage} {what} {at.Name} +{place:X}={value:X} {e.GetType().Name} {(e.StackTrace ?? "").Split('\n').FirstOrDefault(l => l.Contains("EnbNext"))?.Trim().Split(" in ")[0]}");
                        }
                        foreach (string text in told.Where(t => t.Contains("Exception"))) bad.Add($"{what} {at.Name} +{place:X}={value:X} {text}");
                        if (told.Count > 0) refused++;
                        assets.FreeAllAssets();
                        if (EnbMaterialBlocks.LiveOfThread != blocks) bad.Add($"{stage} {what} {at.Name} +{place:X}={value:X}: {EnbMaterialBlocks.LiveOfThread - blocks} blocks stay");
                        inputs++;
                    }
            }
            output.WriteLine($"{inputs} inputs, {refused} told; chunks {string.Join(' ', seen.Select(s => s.Key.ToString("X") + ":" + s.Value))}");
            Assert.True(bad.Count == 0, bad.Count + "\n" + string.Join("\n", bad.DistinctBy(b => string.Concat(b.Where(c => !char.IsDigit(c))).Split('+')[0] + b.Split(' ').Last()).Take(40)));
            Assert.True(seen.Count >= 12 && refused > 300, output.ToString());
        });
    }
}
