namespace EnbNext.RetailRender;

/// <summary>Animatable3DObjClass (vtables 00B14560 / 00B1454C at +8 / 00B14548 at +0x10): +0xBC tree valid, +0xC0 the
/// HTree, +0xC4 the animation mode (1 none, 2 single, 3 blend, 4 combo) and the words +0xC8..+0xE0 the mode reads: mode
/// 2: +0xC8 the animation, +0xCC the frame, +0xD0 the previous frame, +0xD4 the play mode (0 manual, 1 loop, 2 once),
/// +0xD8 the time stamp; mode 3: +0xC8 / +0xCC the two animations, +0xD0 / +0xD4 their frames, +0xD8 / +0xDC their
/// previous frames, +0xE0 the blend ratio; mode 4: +0xC8 the combo.</summary>
public abstract class EnbAnimatable3DObjClass : EnbCompositeRenderObjClass
{
    /// <summary>+0xBC: cleared whenever the members, the transform or the animation change.</summary>
    public bool TreeValid;
    /// <summary>+0xC0: null when built without a tree name.</summary>
    public EnbHTreeClass? HTree;
    /// <summary>+0xC4 (1 by default).</summary>
    public int AnimMode;
    /// <summary>+0xC8 in modes 2 and 3: the (first) animation, holding a reference.</summary>
    public EnbHAnimClass? Anim;
    /// <summary>+0xC8 in mode 4: the combo.</summary>
    public EnbHAnimComboClass? Combo;
    /// <summary>+0xCC in mode 3: the second animation, holding a reference.</summary>
    public EnbHAnimClass? Anim1;
    /// <summary>+0xCC in mode 2: the frame's bits (0 while the second animation of mode 3 was released into it).</summary>
    public uint WordCC;
    /// <summary>+0xD0, +0xD4, +0xD8, +0xDC, +0xE0 as stored (floats or integers by the mode).</summary>
    public uint WordD0, WordD4, WordD8, WordDC, WordE0;

    private static float F(uint bits) => BitConverter.UInt32BitsToSingle(bits);
    private static uint B(float value) => BitConverter.SingleToUInt32Bits(value);

    /// <summary>Mode 2 +0xCC.</summary>
    public float Frame { get => F(WordCC); set => WordCC = B(value); }
    /// <summary>Mode 2 +0xD0 / mode 3 the first frame.</summary>
    public float PrevFrame { get => F(WordD0); set => WordD0 = B(value); }
    /// <summary>Mode 2 +0xD4.</summary>
    public int PlayMode => (int)WordD4;
    /// <summary>Mode 2 +0xD8.</summary>
    public uint Timestamp => WordD8;

    /// <summary>DAT_00BFAE3C, the WW3D sync time in ms (kept on the wrapper as its texture clock).</summary>
    protected static uint SyncTime() => EnbTextureMapperClass.ConstructionTime();

    /// <summary>009C5210(htree name): composite default 00985DF0, AnimMode 1, the animation words 0. A null name leaves
    /// +0xC0 null; any other name is looked up with the asset manager's vt+0x54 Get_HTree (DAT_00BFAEE0) and a found tree
    /// copied into a new one (0x1C, 00988C60); "" or a tree not found gives the default tree (00988AD0 + 00988AF0).</summary>
    protected EnbAnimatable3DObjClass(string? htreeName)
    {
        try
        {
            AnimMode = 1;
            if (htreeName is null) return;
            if (htreeName.Length != 0 && EnbW3DAssetManager.Instance?.GetHTree(htreeName) is { } tree)
            {
                HTree = EnbHTreeClass.CopyFrom(tree);
                return;
            }
            HTree = new EnbHTreeClass();
        }
        catch
        {
            HTree?.Destroy();   // not in retail: nobody has the object yet
            FreeFields();
            throw;
        }
    }

    /// <summary>009C53F0: composite copy 00985EF0, no tree, the words reset, then operator= 009C5540: the composite
    /// operator= 009860D0 (name and base model name, no base fields), tree-valid cleared, AnimMode 1, the words 0 and a full
    /// copy (00988C60) of the source's tree.</summary>
    protected EnbAnimatable3DObjClass(EnbAnimatable3DObjClass source) : base(source)
    {
        try
        {
            TreeValid = false;
            AnimMode = 1;
            HTree = source.HTree is { } tree ? EnbHTreeClass.CopyFrom(tree) : null;
        }
        catch
        {
            HTree?.Destroy();   // not in retail: nobody has the object yet
            FreeFields();
            throw;
        }
    }

    /// <summary>vt+0x50 = 009C5840: the matrix set (00941C20), then +0xBC = 0.</summary>
    public override void SetTransform(in EnbMatrix3D m)
    {
        base.SetTransform(m);
        TreeValid = false;
    }

    /// <summary>vt+0x54 = 009C5860: Set_Position (00941CF0), then +0xBC = 0.</summary>
    public override void SetPosition(System.Numerics.Vector3 p)
    {
        base.SetPosition(p);
        TreeValid = false;
    }

    // The release every setter starts with: mode 2 drops +0xC8, mode 3 drops +0xC8 and +0xCC (each reference - 1, then
    // cleared); mode 4 keeps its combo.
    private void ReleaseAnimations()
    {
        if (AnimMode == 2)
        {
            if (Anim is { } a) { a.ReleaseRef(); Anim = null; }
        }
        else if (AnimMode == 3)
        {
            if (Anim is { } a) { a.ReleaseRef(); Anim = null; }
            if (Anim1 is { } b) { b.ReleaseRef(); Anim1 = null; WordCC = 0; }
        }
    }

    // The embedded-sound bone of 009C5980 / 009C5A80 / 009C5BB0: the event list's bone name (00909D30) as a bone index
    // (vt+0xB0) to the animation's vt+0x54.
    private void SetEmbeddedSoundBone(EnbHAnimClass? anim)
    {
        if (EnbAnimationEventTable.BoneNameOf(anim) is { } bone) anim!.SetEmbeddedSoundBone(GetBoneIndex(bone));
    }

    /// <summary>009C58E0 Clear_Animation: the release, mode 1, +0xBC = 0.</summary>
    public void ClearAnimation()
    {
        ReleaseAnimations();
        AnimMode = 1;
        TreeValid = false;
    }

    /// <summary>vt+0xA0 = 009C58E0 (vtable 00B14560 +0xA0): Set_Animation() is <see cref="ClearAnimation"/>.</summary>
    public override void SetAnimation() => ClearAnimation();

    /// <summary>009C5980 Set_Animation(anim, frame, play mode): no animation sets mode 1 alone; else the animation's
    /// reference + 1, the release, mode 2, +0xC8 = anim, +0xD0 = the old +0xCC, +0xCC = frame, +0xD8 = now (BFAE3C),
    /// +0xD4 = the play mode, the embedded-sound bone. +0xBC = 0.</summary>
    public override void SetAnimation(EnbHAnimClass? anim, float frame, int playMode)
    {
        if (anim is null)
        {
            AnimMode = 1;
            TreeValid = false;
            return;
        }
        anim.RefCount++;
        ReleaseAnimations();
        AnimMode = 2;
        Anim = anim;
        WordD0 = WordCC;
        Frame = frame;
        WordD8 = SyncTime();
        WordD4 = (uint)playMode;
        SetEmbeddedSoundBone(anim);
        TreeValid = false;
    }

    /// <summary>009C5A80 Set_Animation(anim0, frame0, anim1, frame1, ratio): the release; +0xD8 = the old +0xD0, +0xDC = the
    /// old +0xD4; mode 3; +0xC8 / +0xCC the animations, +0xD0 / +0xD4 the frames, +0xE0 the ratio; +0xBC = 0; each animation
    /// present gains a reference and gets its embedded-sound bone.</summary>
    public override void SetAnimation(EnbHAnimClass? anim0, float frame0, EnbHAnimClass? anim1, float frame1, float ratio)
    {
        ReleaseAnimations();
        WordD8 = WordD0;
        WordDC = WordD4;
        AnimMode = 3;
        Anim = anim0;
        Anim1 = anim1;
        WordCC = 0;
        WordD0 = B(frame0);
        WordD4 = B(frame1);
        WordE0 = B(ratio);
        TreeValid = false;
        if (anim0 is not null)
        {
            anim0.RefCount++;
            SetEmbeddedSoundBone(anim0);
        }
        if (Anim1 is { } second)
        {
            second.RefCount++;
            SetEmbeddedSoundBone(anim1);
        }
    }

    /// <summary>009C5BB0 Set_Animation(combo): the release, mode 4, +0xC8 = the combo, +0xBC = 0; each entry's animation
    /// (00931C00) gets its embedded-sound bone. vt+0x94 of 00B14560.</summary>
    public override void SetAnimation(EnbHAnimComboClass? combo)
    {
        ReleaseAnimations();
        AnimMode = 4;
        Anim = null;
        Combo = combo;
        TreeValid = false;
        if (combo is null) return;
        for (int i = 0; i < combo.Count; i++) SetEmbeddedSoundBone(combo.GetAnim(i));
    }

    /// <summary>009C6270 Compute_Current_Frame: 0.0 outside mode 2; in mode 2 the frame (+0xCC), and with a play mode
    /// (+0xD4) f = ((rate (vt+0x14) * (float)(now - stamp)) * 0.001f (00AE7E14)) + frame, each step a float. Loop (1): at
    /// or past frames - 1 (vt+0x10) f - (frames - 1), and still at or past it 0.0; once (2): at or past it frames - 1.</summary>
    public float ComputeCurrentFrame()
    {
        if (AnimMode != 2) return 0f;
        float f = Frame;
        if (WordD4 == 0) return f;
        float dt = (float)(uint)(SyncTime() - WordD8);
        float rate = Anim!.GetFrameRate();
        f = rate * dt * BitConverter.UInt32BitsToSingle(0x3A83126Fu) + f;
        if (WordD4 == 1)
        {
            if (Anim.GetNumFrames() - 1 <= f) f = f - (Anim.GetNumFrames() - 1);
            if (Anim.GetNumFrames() - 1 <= f) return 0f;
        }
        else if (WordD4 == 2)
        {
            if (Anim.GetNumFrames() - 1 <= f) return Anim.GetNumFrames() - 1;
        }
        return f;
    }

    // The frame advance 009C5700 / 009C57B0 / 009C5DD0 share: the old +0xD0 kept, +0xD0 = +0xCC, +0xCC = 009C6270 (as a
    // float), +0xD8 = now; a new frame equal to the new +0xD0 puts the old +0xD0 back; +0xBC = 0.
    private void AdvanceFrame()
    {
        uint kept = WordD0;
        WordD0 = WordCC;
        float frame = ComputeCurrentFrame();
        Frame = frame;
        WordD8 = SyncTime();
        if (frame == PrevFrame) WordD0 = kept;
        TreeValid = false;
    }

    /// <summary>009C5700 (from Render): with a tree and visible (vt+0x174): mode 2 with a play mode advances the frame; then
    /// an invalid tree or Bits 0x20000 updates the sub-object transforms (vt+0x90).</summary>
    protected void UpdateForRender()
    {
        if (HTree is null || !IsNotHiddenAtAll()) return;
        if (AnimMode == 2 && WordD4 != 0) AdvanceFrame();
        if (!TreeValid || (Bits & EnbRenderObjBits.SubObjectTransformsDirty) != 0) UpdateSubObjectTransforms();
    }

    // The bone transform 00909F90 receives: the pivot of the animation's embedded-sound bone (vt+0x58).
    private ref EnbPivotClass SoundBone(EnbHAnimClass anim) => ref HTree!.Pivots[anim.GetEmbeddedSoundBone()];

    /// <summary>009C5DD0, the hierarchy update vt+0x90 implementations call (after 00942130, empty): mode 1 the base pose
    /// (009895B0) with the object's transform; mode 2 the advance (with a play mode), then 00989670 with the animation and
    /// frame, and when the animation has embedded sounds (vt+0x50) +0xD0 = 00909F90(anim, +0xD0, +0xCC, its bone's
    /// pivot); mode 3 the blend 00989890 and the events of both (prev +0xD8 / +0xDC, cur +0xD0 / +0xD4); mode 4 the combo
    /// 00989BC0 and each entry's events (prev 00931C60, cur 00931C30, stored by 00931C40). +0xBC = 1.</summary>
    public void UpdateHierarchy()
    {
        switch (AnimMode)
        {
            case 1:
                HTree?.UpdateBasePose(Transform);
                break;
            case 2:
                if (WordD4 != 0) AdvanceFrame();
                if (Anim is { } anim && HTree is { } tree) tree.UpdateAnimation(Transform, anim, Frame);
                TreeValid = true;
                if (Anim!.HasEmbeddedSounds()) PrevFrame = EnbAnimationEventTable.Fire(Anim, PrevFrame, Frame, SoundBone(Anim));
                break;
            case 3:
                HTree?.UpdateBlend(Transform, Anim!, F(WordD0), Anim1!, F(WordD4), F(WordE0));
                TreeValid = true;
                if (Anim!.HasEmbeddedSounds()) WordD8 = B(EnbAnimationEventTable.Fire(Anim, F(WordD8), F(WordD0), SoundBone(Anim)));
                if (Anim1!.HasEmbeddedSounds()) WordDC = B(EnbAnimationEventTable.Fire(Anim1, F(WordDC), F(WordD4), SoundBone(Anim1)));
                break;
            case 4:
                HTree?.UpdateCombo(Transform, Combo!);
                TreeValid = true;
                for (int i = 0; i < Combo!.Count; i++)
                    if (Combo.GetAnim(i) is { } entry && entry.HasEmbeddedSounds())
                        Combo.SetPrevFrame(i, EnbAnimationEventTable.Fire(entry, Combo.GetPrevFrame(i), Combo.GetFrame(i), SoundBone(entry)));
                break;
        }
        TreeValid = true;
    }

    /// <summary>vt+0xA8 = 009C5880: the tree's pivot count (+0x10), 1 without a tree.</summary>
    public override int GetNumBones() => HTree?.PivotCount ?? 1;

    /// <summary>vt+0xA4 = Peek_Animation 009C5C90: +0xC8 in mode 2 (+0xC4), else null.</summary>
    public override EnbHAnimClass? PeekAnimation() => AnimMode == 2 ? Anim : null;

    /// <summary>vt+0xAC = Get_Bone_Name 009C58A0(i): with a tree its pivot i's name (0098A050: the tree's +0x14 + i *
    /// 0xB0, the name first in the pivot); without one "RootTransform" (00BBB5EC).</summary>
    public override string? GetBoneName(int index) => HTree is { } tree ? tree.NameOf(index) : "RootTransform";

    /// <summary>009C6450(tree) (thiscall RET 4; the HLOD's vt+0x1D0 0098FB00 calls it): a set +0xC0 destroyed (00988C20) and
    /// freed; +0xC0 = a new 0x1C copy (00988C60) of the tree.</summary>
    public void SetHTree(EnbHTreeClass tree)
    {
        HTree?.Destroy();
        HTree = null;
        HTree = EnbHTreeClass.CopyFrom(tree);
    }

    /// <summary>vt+0xCC = 0098BDC0 (00B14560 and 00B1327C): +0xC0.</summary>
    public override EnbHTreeClass? GetHTree() => HTree;

    /// <summary>vt+0xB0 = 009C58C0: the tree's 0098A000 of the name, 0 without a tree.</summary>
    public override int GetBoneIndex(ReadOnlySpan<char> name) => HTree?.GetBoneIndex(name) ?? 0;

    /// <summary>vt+0xB4 = 009C5CF0(i): validate (vt+0x4C); with a tree, an invalid one updates (vt+0x90) and pivot i's
    /// transform is returned; without one the object's transform.</summary>
    public override EnbMatrix3D GetBoneTransform(int index)
    {
        ValidateTransform();
        if (HTree is null) return Transform;
        if (!TreeValid) UpdateSubObjectTransforms();
        return HTree.Pivots[index].Transform;
    }

    /// <summary>vt+0xB8 = 009C5CB0(name): with a tree vt+0xB4 of 0098A000(name); without one validate and the object's
    /// transform.</summary>
    public override EnbMatrix3D GetBoneTransform(ReadOnlySpan<char> name)
    {
        if (HTree is null)
        {
            BoneIsMissing?.Invoke(this, name);
            ValidateTransform();
            return Transform;
        }

        int index = HTree.GetBoneIndex(name);
        if (index == 0 && BoneIsMissing is { } told && !HTree.IsNameOf(0, name)) told(this, name);
        return GetBoneTransform(index);
    }

    /// <summary>vt+0xBC = 009C5D40(i): 0098A130 on the tree.</summary>
    public override void CaptureBone(int index) => HTree?.CaptureBone(index);
    /// <summary>vt+0xC0 = 009C5D60(i): 0098A150 on the tree.</summary>
    public override void ReleaseBone(int index) => HTree?.ReleaseBone(index);
    /// <summary>vt+0xC4 = 009C5D80(i): 0098A170 on the tree, false without one.</summary>
    public override bool IsBoneCaptured(int index) => HTree?.IsBoneCaptured(index) ?? false;

    /// <summary>vt+0xC8 = 009C5DA0(i, m, world translation): with a tree 0098A190 and +0xBC = 0.</summary>
    public override void ControlBone(int index, in EnbMatrix3D transform, bool worldTranslation)
    {
        if (HTree is null) return;
        HTree.ControlBone(index, transform, worldTranslation);
        TreeValid = false;
    }

    /// <summary>009C61A0 Simple_Evaluate_Bone(i, frame): with a tree, mode 2 validates (vt+0x4C) and evaluates 00989370
    /// with the animation; modes 0 and 1 validate and evaluate 00989490; otherwise (or without a tree) the object's
    /// transform and false.</summary>
    public bool SimpleEvaluateBone(int index, float frame, out EnbMatrix3D result)
    {
        if (HTree is { } tree)
        {
            if (AnimMode == 2)
            {
                ValidateTransform();
                return tree.SimpleEvaluatePivot(Anim!, index, frame, Transform, out result);
            }
            if (AnimMode is 0 or 1)
            {
                ValidateTransform();
                return tree.SimpleEvaluatePivot(index, Transform, out result);
            }
        }
        result = Transform;
        return false;
    }

    /// <summary>vt+0x1CC = 009C60E0(i, out): in a mode other than 0, 1 and 2 (+0xC4) the hierarchy update (vt+0x90) and
    /// pivot i's transform from the tree (+0xC0, its pivots +0x14, transform +0x48 of each 0xB0 pivot), returning false;
    /// otherwise Simple_Evaluate_Bone (vt+0x1C8) at Compute_Current_Frame 009C6270.</summary>
    public bool SimpleEvaluateBone(int index, out EnbMatrix3D result)
    {
        if (AnimMode is not (0 or 1 or 2))
        {
            UpdateSubObjectTransforms();
            result = HTree!.Pivots[index].Transform;
            return false;
        }
        float frame = ComputeCurrentFrame();
        return SimpleEvaluateBone(index, frame, out result);
    }

    /// <summary>The destructor body 009C5490: mode 2 releases +0xC8, mode 3 +0xC8 and +0xCC (each cleared); the tree
    /// (+0xC0) destroyed (00988C20) and freed; then the composite's 00986050 (its two names) and the render object's.</summary>
    protected override void Destruct()
    {
        if (AnimMode == 2)
        {
            Anim?.ReleaseRef();
            Anim = null;
        }
        else if (AnimMode == 3)
        {
            Anim?.ReleaseRef();
            Anim = null;
            Anim1?.ReleaseRef();
            Anim1 = null;
        }
        HTree?.Destroy();
        HTree = null;
        base.Destruct();
    }
}
