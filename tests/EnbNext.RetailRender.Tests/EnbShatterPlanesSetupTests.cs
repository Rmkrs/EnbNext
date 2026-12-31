using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The ShatterPlanes set-up 009AD650, the node builder 009AD120 and the tear-down 009AD810 /
/// 009AD8E0.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbShatterPlanesSetupTests
{
    private static EnbTestPivot Pivot(int index, EnbTestPivot? parent, in EnbMatrix3D local) =>
        new() { Index = index, Parent = parent, BaseTransform = local };

    private static EnbMatrix3D Move(float x, float y, float z) =>
        new() { M11 = 1f, M22 = 1f, M33 = 1f, M14 = x, M24 = y, M34 = z };

    // Pivot 1 at z 5 (normal +z, distance 5); pivot 2 under it at z 8 (front), pivot 3 at z 3 (back).
    private static EnbHTreeClass Split()
    {
        var root = Pivot(0, null, EnbMatrix3D.Identity);
        var plane = Pivot(1, root, Move(0f, 0f, 5f));
        var above = Pivot(2, plane, Move(0f, 0f, 3f));
        var below = Pivot(3, plane, Move(0f, 0f, -2f));
        return new EnbHTreeClass().SetPivots([root, plane, above, below]);
    }

    // Pivot 1 turned 90 degrees about x (column 3 = (0, -1, 0)) at y 2: distance -2, no children.
    private static EnbHTreeClass Turned()
    {
        var root = Pivot(0, null, EnbMatrix3D.Identity);
        var turn = new EnbMatrix3D { M11 = 1f, M22 = 0f, M23 = -1f, M32 = 1f, M33 = 0f, M24 = 2f };
        var plane = Pivot(1, root, turn);
        return new EnbHTreeClass().SetPivots([root, plane]);
    }

    private static EnbW3DAssetManager Assets(params (string Name, EnbHTreeClass Tree)[] trees)
    {
        var assets = new EnbW3DAssetManager();
        foreach (var (name, tree) in trees) assets.HTrees.Put(tree, name);
        return assets;
    }

    private static void Clear()
    {
        for (int i = 0; i < EnbShatterMeshBuilder.Elements.Count; i++) EnbShatterMeshBuilder.Elements[i] = null;
        EnbShatterMeshBuilder.Elements.Count = 0;
        EnbShatterMeshBuilder.TearDownPlanes();
    }

    [Fact]
    public void SetUpBuildsOneTreePerNameUntilAMiss()
    {
        var saved = EnbW3DAssetManager.Instance;
        try
        {
            Clear();
            EnbW3DAssetManager.Instance = Assets(("ShatterPlanes0", Split()), ("ShatterPlanes1", Turned()), ("ShatterPlanes3", Split()));
            EnbShatterMeshBuilder.SetUpPlanes();

            Assert.Equal(0x20, EnbShatterMeshBuilder.Elements.Capacity);
            Assert.Equal(2, EnbShatterMeshBuilder.Planes.Count);
            Assert.Equal(4, EnbShatterMeshBuilder.Planes.Capacity);

            var top = EnbShatterMeshBuilder.Planes[0]!;
            Assert.Equal(new Vector3(0f, 0f, 1f), top.Normal);
            Assert.Equal(5f, top.Distance);
            Assert.Equal(-1, top.FrontLeaf);
            Assert.Equal(-1, top.BackLeaf);
            var front = top.Front!;
            var back = top.Back!;
            Assert.Equal(8f, front.Distance);
            Assert.Equal(3f, back.Distance);
            Assert.Equal((0, 1), (front.FrontLeaf, front.BackLeaf));
            Assert.Equal((2, 3), (back.FrontLeaf, back.BackLeaf));
            Assert.Null(front.Front);
            Assert.Null(back.Back);

            var turned = EnbShatterMeshBuilder.Planes[1]!;
            Assert.Equal(new Vector3(0f, -1f, 0f), turned.Normal);
            Assert.Equal(-2f, turned.Distance);
            Assert.Equal((0, 1), (turned.FrontLeaf, turned.BackLeaf));
            Assert.Null(turned.Front);
            Assert.Null(turned.Back);
        }
        finally
        {
            Clear();
            EnbW3DAssetManager.Instance = saved;
        }
    }

    [Fact]
    public void ChildOnThePlaneGoesBackAndTheLastMatchWins()
    {
        var root = Pivot(0, null, EnbMatrix3D.Identity);
        var plane = Pivot(1, root, Move(0f, 0f, 5f));
        var on = Pivot(2, plane, Move(1f, 0f, 0f));
        var below = Pivot(3, plane, Move(0f, 0f, -1f));
        var tree = new EnbHTreeClass().SetPivots([root, plane, on, below]);
        tree.UpdateBasePose(EnbMatrix3D.Identity);
        int leaves = 0;
        var node = new EnbShatterPlaneNode(tree, 1, ref leaves);

        Assert.Null(node.Front);
        Assert.Equal(0, node.FrontLeaf);
        Assert.NotNull(node.Back);
        Assert.Equal(4f, node.Back!.Distance);
        Assert.Equal(3, leaves);
    }

    [Fact]
    public void DistanceIsTheX87OrderOfTheTransformColumns()
    {
        var root = Pivot(0, null, EnbMatrix3D.Identity);
        var m = new EnbMatrix3D { M11 = 1f, M13 = 0.1f, M14 = 3.3f, M22 = 1f, M23 = 0.7f, M24 = 1.9f, M33 = 0.3f, M34 = 7.1f };
        var tree = new EnbHTreeClass().SetPivots([root, Pivot(1, root, m)]);
        tree.UpdateBasePose(EnbMatrix3D.Identity);
        int leaves = 0;
        var node = new EnbShatterPlaneNode(tree, 1, ref leaves);
        var t = tree.Pivots[1].Transform;
        float expected = (t.M33 * t.M34 + t.M23 * t.M24) + t.M13 * t.M14;
        Assert.Equal(BitConverter.SingleToInt32Bits(expected), BitConverter.SingleToInt32Bits(node.Distance));
        Assert.Equal(new Vector3(t.M13, t.M23, t.M33), node.Normal);
    }

    [Fact]
    public void TearDownDeletesTheTreesAndShrinksTheirVector()
    {
        var saved = EnbW3DAssetManager.Instance;
        try
        {
            Clear();
            EnbW3DAssetManager.Instance = Assets(("ShatterPlanes0", Split()));
            EnbShatterMeshBuilder.SetUpPlanes();
            var top = EnbShatterMeshBuilder.Planes[0]!;
            var front = top.Front!;
            EnbShatterMeshBuilder.Elements.Add(null);

            EnbShatterMeshBuilder.TearDownPlanes();

            Assert.Equal(0, EnbShatterMeshBuilder.Elements.Count);
            Assert.Equal(0x20, EnbShatterMeshBuilder.Elements.Capacity);
            Assert.Equal(0, EnbShatterMeshBuilder.Planes.Count);
            Assert.Equal(0, EnbShatterMeshBuilder.Planes.Capacity);
            Assert.Null(top.Front);
            Assert.Null(top.Back);
            Assert.Null(front.Front);
        }
        finally
        {
            Clear();
            EnbW3DAssetManager.Instance = saved;
        }
    }
}
