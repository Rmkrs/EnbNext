using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The vertex-shader constants the bump interfaces' applies write: the transposed matrices of their pass and
/// instance applies and the light constants 00A0F610 / 00A0FC20.</summary>
public sealed partial class EnbDX8Wrapper
{

    // 00A0F610's own stack state block, as 00A0FC60's above.
    private static EnbDX8StateBlock?[] s_shaderConstantFrames = new EnbDX8StateBlock?[1];
    private static int s_shaderConstantDepth;

    /// <summary>00A0FC20(render info, ambient, diffuse): 00A0F610 with a specular of 0, 0, 0, 0.</summary>
    public void SetShaderLightConstants(in EnbRenderInfoClass rinfo, in Vector4 ambient, in Vector4 diffuse) =>
        SetShaderLightConstants(rinfo, ambient, diffuse, Vector4.Zero);

    /// <summary>00A0F610(render info, ambient, diffuse, specular): the light constants, each through the cache 00BFFEF0. The
    /// ambient sum starts as 1, 1, 1, 1. With a light environment (+0x10) of a count not 0: its ambient +0xB0 with w 0, and
    /// per slot i 0..3 below the count (at most 4) c16 + i = the light's direction with w 1 and c20 + i = its diffuse with w
    /// 1; a slot past the count keeps the last direction and gets the colour 0, 0, 0, 0. With a count of 0: the scene ambient
    /// 00C00530 with w 1, and the four fixed-function lights out of a stack state block (00982F00): an enabled one gives its
    /// direction negated (type 3, directional) or its position, w 0, scaled by 00447C40 of (x * x + z * z) + y * y unless
    /// that is 0 or unordered (TEST AH,0x40), and its diffuse with w 1; a clear one keeps the vector the slot before left (0
    /// when none did) and gets the colour 0, 0, 0, 0; then the block's references are released. Without an environment the
    /// slots are not written. Last c24 = the ambient sum's r, g, b times the ambient's, c25 = the diffuse, c26 = the
    /// specular.</summary>
    public void SetShaderLightConstants(in EnbRenderInfoClass rinfo, in Vector4 ambient, in Vector4 diffuse, in Vector4 specular)
    {
        var sum = Vector4.One;
        var environment = rinfo.LightEnvironment;
        if (!environment.IsNull)
        {
            int count = environment.Count;
            if (count != 0)
            {
                sum = new Vector4(environment.Ambient, 0f);
                if (count > 4) count = 4;
                // ESP+0x58: written only below the count.
                var direction = Vector4.Zero;
                for (int i = 0; i < 4; i++)
                {
                    var colour = Vector4.Zero;
                    if (i < count)
                    {
                        ref var light = ref environment.Entries[i];
                        direction = new Vector4(light.Direction, 1f);
                        colour = new Vector4(light.Diffuse, 1f);
                    }
                    SetVertexShaderConstants(0x10 + i, new ReadOnlySpan<Vector4>(in direction));
                    SetVertexShaderConstants(0x14 + i, new ReadOnlySpan<Vector4>(in colour));
                }
            }
            else
            {
                sum = new Vector4(SceneAmbient.X, SceneAmbient.Y, SceneAmbient.Z, 1f);
                var block = EnterStateBlock(ref s_shaderConstantFrames, ref s_shaderConstantDepth);
                try
                {
                    CaptureStateBlock(block);
                    // ESP+0x18: written only for an enabled light.
                    var vector = Vector4.Zero;
                    for (int i = 0; i < 4; i++)
                    {
                        var colour = Vector4.Zero;
                        if (block.LightEnabled[i])
                        {
                            ref var light = ref block.Lights[i];
                            vector = light.Type == 3
                                ? new Vector4(-light.Direction.X, -light.Direction.Y, -light.Direction.Z, 0f)
                                : new Vector4(light.Position.X, light.Position.Y, light.Position.Z, 0f);
                            float length2 = (vector.X * vector.X + vector.Z * vector.Z) + vector.Y * vector.Y;
                            if (length2 < 0f || length2 > 0f)
                            {
                                float k = EnbCollisionMath.InvSqrt(length2);
                                vector.X = k * vector.X;
                                vector.Y *= k;
                                vector.Z *= k;
                                vector.W *= k;
                            }
                            colour = new Vector4(light.Diffuse.X, light.Diffuse.Y, light.Diffuse.Z, 1f);
                        }
                        SetVertexShaderConstants(0x10 + i, new ReadOnlySpan<Vector4>(in vector));
                        SetVertexShaderConstants(0x14 + i, new ReadOnlySpan<Vector4>(in colour));
                    }
                }
                finally
                {
                    LeaveStateBlock(block, ref s_shaderConstantDepth);
                }
            }
        }
        sum.X *= ambient.X;
        sum.Y *= ambient.Y;
        sum.Z *= ambient.Z;
        SetVertexShaderConstants(0x18, new ReadOnlySpan<Vector4>(in sum));
        SetVertexShaderConstants(0x19, new ReadOnlySpan<Vector4>(in diffuse));
        SetVertexShaderConstants(0x1A, new ReadOnlySpan<Vector4>(in specular));
    }
}
