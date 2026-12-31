namespace EnbNext.RetailRender;

/// <summary>The vertex material presets DAT_00C006FC..00C00703 (two slots), made by 00930ED0 when the device is created
/// (00921EF0) and released by 00930F30 when it goes (00921DA0); 00930F60(i) hands one out with a reference.</summary>
public static class EnbVertexMaterialPresets
{
    /// <summary>DAT_00C006FC[0..1].</summary>
    public static readonly EnbVertexMaterialClass?[] Presets = new EnbVertexMaterialClass?[2];

    /// <summary>00930ED0: each slot a new 0x70-byte VertexMaterialClass (0092E8D0); slot 0: byte +0x6C = 1, +0x18 (the
    /// diffuse source) = 1, byte +0x6C = 1, byte +0x60 (lighting) = 0; slot 1: byte +0x6C = 1, byte +0x60 = 0.</summary>
    public static void Init()
    {
        for (int i = 0; i < Presets.Length; i++) Presets[i] = new EnbVertexMaterialClass();
        var first = Presets[0]!;
        first.Dirty = true;
        first.DiffuseSource = 1;
        first.Dirty = true;
        first.Lighting = false;
        var second = Presets[1]!;
        second.Dirty = true;
        second.Lighting = false;
    }

    /// <summary>00930F30: each slot's reference released (vt+0 at 0) and the slot cleared.</summary>
    public static void Release()
    {
        for (int i = 0; i < Presets.Length; i++)
        {
            Presets[i]?.ReleaseRef();
            Presets[i] = null;
        }
    }

    /// <summary>00930F60(i) (cdecl): slot i's reference + 1 (no null test, no range check), and slot i.</summary>
    public static EnbVertexMaterialClass Get(int index)
    {
        var preset = Presets[index]!;
        preset.RefCount++;
        return preset;
    }
}
