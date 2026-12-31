namespace EnbNext.RetailRender;

/// <summary>The device writes the shader-mesh pass applies make outside the wrapper's dirty-state apply: their material
/// (00A0B007 / 00A0CED9 / 00A0D9CB) and their light setup 00A0FC60.</summary>
public sealed partial class EnbDX8Wrapper
{

    // 00A0FC60's stack state block (ESP+0xC .. +0x278): one per nesting depth, as retail's stack gives a nested call its
    // own frame; made the first time its depth is reached, constructed at entry and released at exit as retail does;
    // nothing survives the call.
    private static EnbDX8StateBlock?[] s_shaderLightFrames = new EnbDX8StateBlock?[1];
    private static int s_shaderLightDepth;

    /// <summary>00A0FC60: a stack state block (0046C620 via 00414795: the shader 0x8441B; the material, the two stream
    /// objects, the index object and the eight textures 0), the live block copied into it (00982F00 with 00BFFC80); then
    /// for each light i 0..3 whose enable byte (+0x1C8 + i) is set: for i 0 the block's light 0 gets Specular r, g, b =
    /// 1.0f and Ambient r, g, b = the scene ambient 00C00530..38 (alphas kept); the light's address is never null, so
    /// C00688 + 1, SetLight(i, block light) (vt+0xB0), the call count, LightEnable(i, 1) (vt+0xB8), 00BFAEF8[i] = 1, the
    /// call count. A light whose byte is clear is left as it is. Last the block's references are released in retail's
    /// order (the material, the two stream objects, the index object, the eight textures). Light blocks 00982F00 does not
    /// copy (past the first clear enable) hold what an earlier pass left in this frame.</summary>
    public void ApplyShaderLights()
    {
        var block = EnterStateBlock(ref s_shaderLightFrames, ref s_shaderLightDepth);
        try
        {
            CaptureStateBlock(block);
            for (int i = 0; i < 4; i++)
            {
                if (!block.LightEnabled[i]) continue;
                if (i == 0)
                {
                    ref var light = ref block.Lights[0];
                    light.Specular.X = 1f;
                    light.Specular.Y = 1f;
                    light.Specular.Z = 1f;
                    light.Ambient.X = SceneAmbient.X;
                    light.Ambient.Y = SceneAmbient.Y;
                    light.Ambient.Z = SceneAmbient.Z;
                }
                SendLight(i, block.Lights[i]);
            }
        }
        finally
        {
            LeaveStateBlock(block, ref s_shaderLightDepth);
        }
    }

    // The construction of a stack state block (0046C620 via 00414795: the shader 0x8441B; the material, the two stream
    // objects, the index object and the eight textures 0) in the function's frame of this depth.
    private static EnbDX8StateBlock EnterStateBlock(ref EnbDX8StateBlock?[] frames, ref int depth)
    {
        int at = depth++;
        if (at == frames.Length) Array.Resize(ref frames, at + 1);
        var block = frames[at] ??= new EnbDX8StateBlock();
        block.Shader = 0x8441B;
        block.Material = null;
        block.IndexClass = null;
        block.IndexBuffer = null;
        for (int stream = 0; stream < 2; stream++)
        {
            block.StreamClasses[stream] = null;
            block.StreamBuffers[stream] = null;
        }
        for (int stage = 0; stage < 8; stage++) block.Textures[stage] = null;
        return block;
    }

    // The block's references released in retail's order (the material, the two stream objects, the index object, the
    // eight textures): the block's destructor, run by the return and by unwinding.
    private static void LeaveStateBlock(EnbDX8StateBlock block, ref int depth)
    {
        block.Material?.ReleaseRef();
        block.Material = null;
        for (int stream = 0; stream < 2; stream++)
        {
            block.StreamClasses[stream]?.ReleaseRef();
            block.StreamClasses[stream] = null;
            block.StreamBuffers[stream] = null;
        }
        block.IndexClass?.ReleaseRef();
        block.IndexClass = null;
        block.IndexBuffer = null;
        for (int stage = 0; stage < 8; stage++)
        {
            block.Textures[stage]?.ReleaseRef();
            block.Textures[stage] = null;
        }
        depth--;
    }
}
