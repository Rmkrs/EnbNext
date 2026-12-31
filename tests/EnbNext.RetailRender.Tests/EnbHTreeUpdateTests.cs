using System.Numerics;

namespace EnbNext.RetailRender.Tests;

public sealed unsafe class EnbHTreeUpdateTests
{
    private static EnbMatrix3D Translation(float x, float y, float z) => new() { M11 = 1, M22 = 1, M33 = 1, M14 = x, M24 = y, M34 = z };

    // ROOT, A (child of ROOT, base +1 x), B (child of A, base +2 y).
    private static EnbHTreeClass Tree()
    {
        var root = new EnbTestPivot { Name = "ROOT", Index = 0 };
        var a = new EnbTestPivot { Name = "A", Index = 1, Parent = root, BaseTransform = Translation(1, 0, 0) };
        var b = new EnbTestPivot { Name = "B", Index = 2, Parent = a, BaseTransform = Translation(0, 2, 0) };
        return new EnbHTreeClass().SetPivots([root, a, b]);
    }

    private static EnbMotionChannelClass* Channel(int type, int length, params ReadOnlySpan<float> data) => EnbTestChannels.Motion(type, length, 0, data);

    // Two pivots animated: pivot 1 moves +3 z and turns 90 degrees about z; visibility of pivot 1 off.
    private static EnbHRawAnimClass Anim(float z = 3f)
    {
        float h = MathF.Sqrt(0.5f);
        return new EnbHRawAnimClass { NumFrames = 1, NumPivots = 2 }.With(new EnbNodeMotionStruct(), new EnbNodeMotionStruct
        {
            Z = Channel(2, 1, z), Q = Channel(6, 4, 0, 0, h, h), Visibility = EnbTestChannels.Visible(0, 0, 0),
        });
    }

    [Fact]
    public void TheTransformProductSumsInTheAsmOrder()
    {
        var a = new EnbMatrix3D { M11 = 1f, M12 = MathF.ScaleB(1f, -24), M13 = MathF.ScaleB(1f, -24), M22 = 1, M33 = 1, M14 = 5 };
        var b = EnbMatrix3D.Identity;
        b.M21 = 1f; b.M31 = 1f;
        var m = EnbMatrix3D.MultiplyTransform(a, b);
        // (b0*a00 + b2*a02) + b1*a01 = (1 + 2^-24) + 2^-24 = 1 (each step rounded); the other order would keep 2^-23.
        Assert.Equal(1f, m.M11);
        Assert.Equal(5f, m.M14);
    }

    [Fact]
    public void TheBasePoseChainsTheBasesAndAppliesACapture()
    {
        var tree = Tree();
        tree.Pivots[2].Visible = 0;
        tree.UpdateBasePose(Translation(10, 0, 0));
        Assert.Equal((11f, 0f), (tree.Pivots[1].Transform.M14, tree.Pivots[1].Transform.M24));
        Assert.Equal((11f, 2f), (tree.Pivots[2].Transform.M14, tree.Pivots[2].Transform.M24));
        Assert.Equal(1, tree.Pivots[2].Visible);
        tree.CaptureBone(tree.GetBoneIndex("b"));
        tree.ControlBone(2, Translation(0, 0, 7), false);
        tree.UpdateBasePose(Translation(10, 0, 0));
        Assert.Equal(7f, tree.Pivots[2].Transform.M34);
        Assert.True(tree.IsBoneCaptured(2));
        tree.ReleaseBone(2);
        Assert.False(tree.IsBoneCaptured(2));
        Assert.Equal(0, tree.GetBoneIndex("NONE"));
    }

    [Fact]
    public void AWorldTranslationControlAddsTheTranslationUnrotated()
    {
        var pivot = new EnbPivotClass
        {
            Transform = new EnbMatrix3D { M12 = -1, M21 = 1, M33 = 1 },
            ControlTransform = Translation(1, 0, 0), ControlWorldTranslation = 1,
        };
        EnbHTreeClass.ApplyControl(ref pivot);
        Assert.Equal((1f, 0f), (pivot.Transform.M14, pivot.Transform.M24));
        pivot.ControlWorldTranslation = 0;
        pivot.Transform = new EnbMatrix3D { M12 = -1, M21 = 1, M33 = 1 };
        EnbHTreeClass.ApplyControl(ref pivot);
        Assert.Equal((0f, 1f), (pivot.Transform.M14, pivot.Transform.M24));
    }

    [Fact]
    public void ASingleAnimationMovesTurnsAndHidesItsPivots()
    {
        var tree = Tree();
        tree.Value18 = 2f;
        tree.Pivots[2].Visible = 0;
        tree.UpdateAnimation(EnbMatrix3D.Identity, Anim(), 0f);
        var a = tree.Pivots[1];
        // The scaled translation (0, 0, 6) through A's rotation, then the turn multiplied in.
        Assert.Equal((1f, 0f, 6f), (a.Transform.M14, a.Transform.M24, a.Transform.M34));
        var turn = EnbMatrix3D.FromQuaternion(new Quaternion(0, 0, MathF.Sqrt(0.5f), MathF.Sqrt(0.5f)));
        Assert.Equal(turn.M12, a.Transform.M12);
        Assert.Equal(0, a.Visible);
        // B is past the animation's two pivots: chained only, its visibility kept.
        Assert.Equal(0, tree.Pivots[2].Visible);
        Assert.Equal(EnbMatrix3D.MultiplyTransform(a.Transform, tree.Pivots[2].BaseTransform).M14, tree.Pivots[2].Transform.M14);
    }

    [Fact]
    public void ABlendWeighsTheTwoAnimations()
    {
        var single = Tree();
        single.UpdateAnimation(EnbMatrix3D.Identity, Anim(4f), 0f);
        var blend = Tree();
        blend.UpdateBlend(EnbMatrix3D.Identity, Anim(0f), 0f, Anim(4f), 0f, 1f);
        // The keys are the same rotation; its dot just under 1 takes the table slerp, so the rotation is close, the
        // translation exact.
        Assert.Equal(single.Pivots[1].Transform.M34, blend.Pivots[1].Transform.M34);
        Assert.Equal(single.Pivots[1].Transform.M12, blend.Pivots[1].Transform.M12, 4);
        var half = Tree();
        half.UpdateBlend(EnbMatrix3D.Identity, Anim(0f), 0f, Anim(4f), 0f, 0.5f);
        Assert.Equal(2f, half.Pivots[1].Transform.M34);
    }

    [Fact]
    public void AComboOfOneFullWeightMatchesTheSingleAnimation()
    {
        var single = Tree();
        single.UpdateAnimation(EnbMatrix3D.Identity, Anim(), 0f);
        var combo = new EnbHAnimComboClass();
        combo.Entries.Add(new EnbHAnimComboEntry { Anim = Anim(), Frame = 0f, Weight = 1f });
        var tree = Tree();
        tree.UpdateCombo(EnbMatrix3D.Identity, combo);
        Assert.Equal(single.Pivots[1].Transform, tree.Pivots[1].Transform);
        Assert.Equal(0, tree.Pivots[1].Visible);
        // A pivot map weight of 0 skips the entry: the pivot keeps its chained base.
        combo.Entries[0].PivotMap = EnbEventObjectAllocationTests.Map(1f, 0f, 1f);
        tree.UpdateCombo(EnbMatrix3D.Identity, combo);
        Assert.Equal(Translation(1, 0, 0), tree.Pivots[1].Transform);
        Assert.Equal((1f, 0.5f), (combo.GetWeight(0), 0.5f));
        combo.SetPrevFrame(0, 3f);
        Assert.Equal(3f, combo.GetPrevFrame(0));
    }
}
