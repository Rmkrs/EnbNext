using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The state a group of sorted triangles takes in the batched sorted draw 00983410: 00983BF0 with its helpers
/// 00984090 (one light) and 00983FE0 (one transform), which write lights and transforms to the device directly.</summary>
public sealed partial class EnbDX8Wrapper
{
    /// <summary>00C00688: one more per device light call of 00983BF0 / 00984090.</summary>
    public int C00688 { get; private set; }

    /// <summary>00983BF0(block): the shader stored with dirty 0x8000 when 00BBB034 is set or it differs; a different
    /// material takes a reference (+1), releases the cached one (-1; vt+0 at 0), is
    /// stored and marks 0x4000; each stage below caps +0x124 likewise with its texture and 0x40 &lt;&lt; stage. Then the
    /// lights straight to the device while the enable bytes +0x1C8.. form a run: each enabled one set (SetLight vt+0xB0,
    /// LightEnable(i, 1) vt+0xB8, 00BFAEF8[i] = 1; C00688 + 1, call count + 2); the first disabled one i &lt; 3 goes
    /// through 00984090(i, 0); with the first three enabled, light 3 is set when its byte is set, else turned off when
    /// 00BFAEF8[3] is set. (The block's light addresses are never null, so retail's null tests there never take.) Last
    /// 00983FE0(0x100, world +0x1CC) and 00983FE0(2, view +0x20C). The wrapper's own light and transform slots are not
    /// written.</summary>
    public void ApplySortGroupState(EnbDX8StateBlock block)
    {
        if (ForceShader || block.Shader != Shader)
        {
            Dirty |= EnbDX8DirtyMask.Shader;
            Shader = block.Shader;
        }
        var material = block.Material;
        if (!ReferenceEquals(material, CachedMaterial))
        {
            if (material is not null) material.RefCount++;
            if (CachedMaterial is EnbVertexMaterialClass old) old.ReleaseRef();
            Dirty |= EnbDX8DirtyMask.Material;
            CachedMaterial = material;
        }
        for (int stage = 0; stage < Caps!.MaxTextureStages; stage++)
        {
            var texture = block.Textures[stage];
            if (ReferenceEquals(texture, CachedTextures[stage])) continue;
            if (texture is not null) texture.RefCount++;
            if (CachedTextures[stage] is EnbTextureClass old) old.ReleaseRef();
            CachedTextures[stage] = texture;
            Dirty |= (EnbDX8DirtyMask)(0x40u << stage);
        }
        int off;
        if (!block.LightEnabled[0]) off = 0;
        else
        {
            SendLight(0, block.Lights[0]);
            if (!block.LightEnabled[1]) off = 1;
            else
            {
                SendLight(1, block.Lights[1]);
                if (!block.LightEnabled[2]) off = 2;
                else
                {
                    SendLight(2, block.Lights[2]);
                    if (block.LightEnabled[3]) SendLight(3, block.Lights[3]);
                    else TurnLightOff(3);
                    off = -1;
                }
            }
        }
        if (off >= 0) TurnLightOff(off);
        SendTransform(0x100, block.World);
        SendTransform(2, block.View);
    }

    /// <summary>00984090(i, light) with a light: C00688 + 1, SetLight (vt+0xB0), call count + 1, LightEnable(i, 1)
    /// (vt+0xB8), 00BFAEF8[i] = 1, call count + 1.</summary>
    private void SendLight(int index, in EnbDX8Light light)
    {
        C00688++;
        Device.SetLight(index, light);
        CallCount++;
        Device.LightEnable(index, true);
        _appliedLightEnabled[index] = true;
        CallCount++;
    }

    /// <summary>00984090(i, 0): only when 00BFAEF8[i] is set: cleared, C00688 + 1, LightEnable(i, 0) (vt+0xB8), call
    /// count + 1.</summary>
    private void TurnLightOff(int index)
    {
        if (!_appliedLightEnabled[index]) return;
        _appliedLightEnabled[index] = false;
        C00688++;
        Device.LightEnable(index, false);
        CallCount++;
    }

    /// <summary>00983FE0(state, m): when 008DEEC0 finds m different from the device's copy (00BFAFB8 + state*0x40: the
    /// world 00BFEFB8, the view 00BFB038), the copy is replaced, C00678 + 1, the device SetTransform (vt+0x94), call count
    /// + 1. The dirty mask and the wrapper's world / view slots are left alone.</summary>
    private void SendTransform(uint state, in Matrix4x4 m)
    {
        ref Matrix4x4? applied = ref state == 0x100 ? ref _appliedWorld : ref _appliedView;
        if (applied == m) return;
        applied = m;
        C00678++;
        Device.SetTransform(state, m);
        CallCount++;
    }
}
