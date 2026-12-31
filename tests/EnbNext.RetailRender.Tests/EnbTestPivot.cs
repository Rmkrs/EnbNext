namespace EnbNext.RetailRender.Tests;

/// <summary>What a test says of one pivot; <see cref="EnbTestTrees.SetPivots"/> makes the tree's own of it.</summary>
public sealed class EnbTestPivot
{
    public string Name = "";
    public int Index;
    /// <summary>One of the pivots given beside this one.</summary>
    public EnbTestPivot? Parent;
    public EnbMatrix3D BaseTransform = EnbMatrix3D.Identity, Transform = EnbMatrix3D.Identity;
    public byte Visible = 1;

    /// <summary>What the tree has there now, without its parent.</summary>
    public static EnbTestPivot Of(EnbHTreeClass? tree, int index)
    {
        ref readonly var pivot = ref tree!.Pivots[index];
        return new() { Name = tree.NameOf(index), Index = pivot.Index, BaseTransform = pivot.BaseTransform, Transform = pivot.Transform, Visible = pivot.Visible };
    }
}

public static unsafe class EnbTestTrees
{
    /// <summary>Gives the tree these pivots in place of its own.</summary>
    public static EnbHTreeClass SetPivots(this EnbHTreeClass tree, params EnbTestPivot[] pivots)
    {
        tree.Make([.. pivots.Select(p => p.Name)]);
        fixed (EnbPivotClass* own = tree.Pivots)
            for (int i = 0; i < pivots.Length; i++)
            {
                var pivot = pivots[i];
                (own[i].Index, own[i].BaseTransform, own[i].Transform, own[i].Visible) = (pivot.Index, pivot.BaseTransform, pivot.Transform, pivot.Visible);
                if (pivot.Parent == null) continue;
                int parent = Array.IndexOf(pivots, pivot.Parent);
                Assert.True(parent >= 0, "the parent of " + pivot.Name + " is not among them");
                own[i].Parent = own + parent;
            }
        return tree;
    }

    /// <summary>The place in the tree of pivot i's parent; -1: it has none; -2: the parent is not in this tree.</summary>
    public static int ParentOf(this EnbHTreeClass tree, int index)
    {
        fixed (EnbPivotClass* own = tree.Pivots)
        {
            var parent = tree.Pivots[index].Parent;
            if (parent == null) return -1;
            long place = parent - own;
            return place >= 0 && place < tree.PivotCount && own + place == parent ? (int)place : -2;
        }
    }
}
