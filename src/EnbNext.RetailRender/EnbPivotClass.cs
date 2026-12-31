namespace EnbNext.RetailRender;

/// <summary>One HTree pivot (0xB0 bytes), as 009C5070 builds it: +0x00 name (char[16]), +0x10 index, +0x14 parent,
/// +0x18 base transform, +0x48 transform, +0x78 visible, +0x79 captured, +0x7C the control transform, +0xAC its
/// world-translation byte. It lies in the array of its tree (<see cref="EnbHTreeClass.Pivots"/>), which has the names (<see cref="EnbHTreeClass.NameOf"/>).</summary>
public unsafe struct EnbPivotClass
{
    /// <summary>+0x10.</summary>
    public int Index;
    /// <summary>+0x14: in the same array; null: none.</summary>
    public EnbPivotClass* Parent;
    /// <summary>+0x18..+0x44: the base transform (3x4), identity from 009C5070.</summary>
    public EnbMatrix3D BaseTransform;
    /// <summary>+0x48: the transform HLOD reads, identity from 009C5070.</summary>
    public EnbMatrix3D Transform;
    /// <summary>+0x78: visible (1 from 009C5070; 0 = animation-hidden).</summary>
    public byte Visible;
    /// <summary>+0x79: captured (0 from 009C5070; 0098A130 sets it, 0098A150 clears it): the HTree updates apply the control
    /// transform (009C5120) and force the pivot visible.</summary>
    public byte Captured;
    /// <summary>+0x7C: the control transform (identity from 009C5070; 0098A190 sets it).</summary>
    public EnbMatrix3D ControlTransform;
    /// <summary>+0xAC: with it 009C5120 applies only the control rotation and adds its translation unrotated (0 from
    /// 009C5070; 0098A190 sets it).</summary>
    public byte ControlWorldTranslation;

    /// <summary>009C5070.</summary>
    public static void Construct(EnbPivotClass* self)
    {
        *self = default;
        self->BaseTransform = self->Transform = self->ControlTransform = EnbMatrix3D.Identity;
        self->Visible = 1;
    }
}
