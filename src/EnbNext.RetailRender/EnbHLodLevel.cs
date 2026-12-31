namespace EnbNext.RetailRender;

/// <summary>The 0x28-byte HLOD level: +0x00 the sub-object vector (vtable 00B13490: data +0x04, count +0x10, growth 10),
/// +0x18 max screen size, +0x1C cost, +0x20 cost per size, +0x24 value.</summary>
public sealed class EnbHLodLevel : EnbDynamicVectorClass<EnbHLodSubObject>
{
    /// <summary>+0x00, the level itself: the vector 00B13490 of {object, pivot} (made empty by 0098FD80, step 10; Resize 0098FDE0, Clear
    /// 0098FB70).</summary>
    public EnbDynamicVectorClass<EnbHLodSubObject> SubObjects => this;
    /// <summary>+0x18 (FLT_MAX by default).</summary>
    public float MaxScreenSize = float.MaxValue;
    /// <summary>+0x1C.</summary>
    public float Cost;
    /// <summary>+0x20.</summary>
    public float CostPerSize;
    /// <summary>+0x24.</summary>
    public float Value;
}
