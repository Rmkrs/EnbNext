namespace EnbNext.RetailRender;

/// <summary>RenderObjClass Bits (+0x18).</summary>
[Flags]
public enum EnbRenderObjBits : uint
{
    None = 0,
    /// <summary>0x1: Set_Collision_Type keeps it set.</summary>
    Collision = 0x1,
    /// <summary>0x100: the frustum-cull result Set_Visible (vt+0x17C, 004630B0) writes.</summary>
    Visible = 0x100,
    /// <summary>0x200: cleared by Set_Hidden.</summary>
    NotHidden = 0x200,
    /// <summary>0x400: cleared by Set_Animation_Hidden.</summary>
    NotAnimationHidden = 0x400,
    /// <summary>0x800: no frustum test (vt+0x190, 00463180).</summary>
    ForceVisible = 0x800,
    BoundsValid = 0x2000,
    /// <summary>0x4000: Set_Translucent.</summary>
    Translucent = 0x4000,
    /// <summary>0x10000: Render 0098DD50 gives the additional models the HLOD's LOD level (who sets it is not traced).</summary>
    SyncAdditionalLod = 0x10000,
    /// <summary>0x8000: Visibility_Check 00965F40 skips Prepare_LOD (who sets it is not traced).</summary>
    NoLodPrepare = 0x8000,
    SubObjectTransformsDirty = 0x20000,
}
