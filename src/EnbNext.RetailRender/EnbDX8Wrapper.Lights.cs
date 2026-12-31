using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>Set_Light_Environment 00926460: the per-task light setup 0097A230, 0093F620 and 00917F70 call before drawing.</summary>
public sealed partial class EnbDX8Wrapper
{
    /// <summary>00C00648: the light environment last given.</summary>
    public EnbLightEnvironmentClass LightEnvironment { get; private set; }

    /// <summary>009261C0 (no null check in retail: its only caller, the scene render 009661C0 at 00966252, passes the
    /// object of a light multi-list node, which every linked node carries): a D3DLIGHT8 is built (zeroed first; type 0 -> point 1, 1 -> directional 3, 2 -> spot 2, any other type
    /// leaves the D3D type 0; colours times the intensity with alpha 1; position the translation by 00941E60
    /// (Validate_Transform, then +0x28 / +0x38 / +0x48); range the attenuation end; attenuation 1, 1.0 / start when
    /// |start - end| (a float) is not below the double 1e-5 at 00B10C78 (FCOMP double, TEST AH,1: below or unordered
    /// gives 0), 0; theta = phi = the spot angle) and stored through SetLight (cache 00BFFCA8 + index*0x68, flag 1,
    /// dirty 4 &lt;&lt; index).</summary>
    public void SetLightClass(int index, EnbLightClass light)
    {
        uint type = light.Type switch
        {
            0 => 1u,
            1 => 3u,
            2 => 2u,
            _ => 0u,
        };
        light.ValidateTransform();
        float k = light.Intensity;
        var built = new EnbDX8Light
        {
            Type = type,
            Diffuse = new Vector4(light.Diffuse * k, 1f),
            Specular = new Vector4(light.Specular * k, 1f),
            Ambient = new Vector4(light.Ambient * k, 1f),
            Position = new Vector3(light.Transform.M14, light.Transform.M24, light.Transform.M34),
            Direction = light.Direction,
            Range = light.AttenuationEnd,
            Falloff = light.Falloff,
            Attenuation0 = 1f,
            Attenuation1 = (double)MathF.Abs(light.AttenuationStart - light.AttenuationEnd) >= AttenuationEpsilon ? 1f / light.AttenuationStart : 0f,
            Attenuation2 = 0f,
            Theta = light.SpotAngle,
            Phi = light.SpotAngle,
        };
        SetLight(index, built);
    }

    /// <summary>00B10C78: the double 1e-5 009261C0 compares |start - end| with.</summary>
    private const double AttenuationEpsilon = 1e-5;

    /// <summary>The light step of the scene render 009661C0: the four enabled flags 00BFFE48[0..3] cleared and
    /// Dirty |= 0x3C, then 009261C0 for the first four lights of the list, in order.</summary>
    public void SetSceneLights(EnbMultiListClass<EnbLightClass> lights)
    {
        for (int i = 0; i < 4; i++) _lightEnabled[i] = false;
        Dirty |= (EnbDX8DirtyMask)0x3C;
        int index = 0;
        foreach (var light in lights)
        {
            if (index == 4) break;
            SetLightClass(index++, light);
        }
    }

    /// <summary>00C00530..38: the scene ambient WW3DRenderScene keeps before its render-state write.</summary>
    public Vector3 SceneAmbient { get; private set; }

    /// <summary>The ambient write of WW3DRenderScene 00917C80 (the colour from scene vt+0x20, passed in): the three floats
    /// to 00C00530..38, then RS 0x8B = 0 &lt;&lt; 24 | R &lt;&lt; 16 | G &lt;&lt; 8 | B, each channel (int)(c * 255) with the
    /// x87 rounding control set to chop (asm 00917E65: FSTCW, AND 0xF3FF, OR 0xC00, FLDCW, four FISTP, FLDCW restore),
    /// through the render-state cache.</summary>
    public void SetSceneAmbient(Vector3 ambient)
    {
        SceneAmbient = ambient;
        SetRenderState(0x8B, ChopPack(ambient));
    }

    /// <summary>00965460's first writes: 00C00654 = the scene's fog-on byte (+0x1C); 00C00658 = 0 &lt;&lt; 24 | the
    /// scene's fog colour (+0x20..+0x28) packed by chop (asm 009654A7..00965516); and 00BBB034 = 1 (00965531), so that the next
    /// shader is written whole. No render state here: 0093B510 reads both when the shader's fog bits are dirty, and two scenes can have the same shader first.</summary>
    public void SetSceneFogColor(bool on, Vector3 colour)
    {
        FogOn = on;
        FogColor = ChopPack(colour);
        ForceShader = true;
    }

    /// <summary>00924CC0(clearTarget, clearZ, colour, z, stencil): the depth-stencil surface's format (device +0x84, then
    /// EnbDX8CallCount + 1; GetDesc +0x20, Release) says whether it has stencil (0x49 D15S1, 0x4B D24S8, 0x4F D24X4S4); flags = target 1, z 2 plus 4 only
    /// with stencil; with flags 0 no call; otherwise the colour packed by chop (R &lt;&lt; 16 | G &lt;&lt; 8 | B, alpha 0),
    /// device +0x90 Clear and EnbDX8CallCount + 1.</summary>
    public void Clear(bool clearTarget, bool clearZ, Vector3 colour, float z, uint stencil)
    {
        bool hasStencil = false;
        var surface = Device.GetDepthStencilSurface();
        CallCount++;
        if (surface is not null)
        {
            uint format = surface.GetDesc().Format;
            hasStencil = format is 0x49 or 0x4B or 0x4F;
            surface.Release();
        }
        uint flags = clearTarget ? 1u : 0u;
        if (clearZ) flags |= hasStencil ? 6u : 2u;
        if (flags == 0) return;
        Device.Clear(flags, ChopPack(colour), z, stencil);
        CallCount++;
    }

    // Each channel c * 255 multiplied and converted with the rounding control at chop (truncation toward zero).
    private static uint ChopPack(Vector3 c)
    {
        static uint Chop(float v) => (uint)EnbHslAdjust.Chop255(v);
        return 0u << 24 | Chop(c.X) << 16 | Chop(c.Y) << 8 | Chop(c.Z);
    }

    /// <summary>00965460's range writes: RS 0x24 FOGSTART = start (scene +0x2C) and RS 0x25 FOGEND = end (scene +0x30), as
    /// float bits (its fog colour write is SetSceneFogColor).</summary>
    public void SetSceneFog(float start, float end)
    {
        SetRenderState(0x24, BitConverter.SingleToUInt32Bits(start));
        SetRenderState(0x25, BitConverter.SingleToUInt32Bits(end));
    }

    /// <summary>Set_Light_Environment 00926460(env, enable): 00C00648 = env. With enable and an env: RS 0x8B (D3DRS_AMBIENT) = 0
    /// &lt;&lt; 24 | R &lt;&lt; 16 | G &lt;&lt; 8 | B of the env's ambient +0xB0 (each channel times 255 and FISTP with the
    /// rounding control at chop, as the scene ambient packs it) through the render-state cache 00BFF664; then a zeroed D3DLIGHT8
    /// of type 3 (directional) takes, per entry i below the count +0, the direction minus the entry's +0x10..+0x18 and the
    /// diffuse its +0x28..+0x30 (alpha 0), copied to 00BFFCA8 + i*0x68 with 00BFFE48[i] = 1 and dirty 4 &lt;&lt; i; the slots
    /// from the count to 3 get 00BFFE48 = 0 and dirty 4 &lt;&lt; i.</summary>
    public void ApplyLightEnvironment(EnbLightEnvironmentClass environment, bool enable)
    {
        LightEnvironment = environment;
        if (!enable || environment.IsNull) return;
        int count = environment.Count;
        SetRenderState(0x8B, ChopPack(environment.Ambient));
        var built = new EnbDX8Light { Type = 3 };
        int i = 0;
        for (; i < count; i++)
        {
            ref var entry = ref environment.Entries[i];
            built.Diffuse = new Vector4(entry.Diffuse, 0f);
            built.Direction = new Vector3(-entry.Direction.X, -entry.Direction.Y, -entry.Direction.Z);
            SetLight(i, built);
        }
        for (; i < 4; i++) SetLight(i, null);
    }
}
