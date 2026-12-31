using System.Runtime.CompilerServices;

namespace EnbNext.RetailRender;

/// <summary>The pass stack at RenderInfo +0x18: 31 slots inline in the value (no array per construction).</summary>
[InlineArray(31)]
public struct EnbRenderInfoPassStack
{
    private object? _slot0;
}

/// <summary>The override-flag stack at RenderInfo +0xA0: 32 slots inline in the value.</summary>
[InlineArray(32)]
public struct EnbRenderInfoOverrideStack
{
    private uint _slot0;
}

/// <summary>RenderInfoClass, made by 00930F80(camera): +0x00 camera, +0x04..+0x14 zero (+0x10 light environment, +0x14
/// off-screen target), +0x18 pass stack (up to 31), +0x98 count, +0x9C overflow, +0xA0 override-flag stack, +0x120 depth.
/// The pushers 00930FD0 / 00931010 / 00931070 / 00931090 came with the RSL effect pass. A value type: retail builds it in
/// the caller's frame (WW3DRenderScene 00917C80 on a stack slot, torn down by the empty 00930FC0), so every user takes it
/// by ref and nothing allocates per render.</summary>
public struct EnbRenderInfoClass
{
    /// <summary>The address of this render info, as an object the heap can point at: the frame slot it lives in (the shader
    /// mesh nodes keep retail's pointer to it, +0x164 of 00A08750). None for one built outside a frame slot.</summary>
    public EnbRenderInfoFrame? Frame;
    /// <summary>+0x00.</summary>
    public EnbCameraClass Camera;
    /// <summary>+0x10: null on the plain scene path; the lit scene's render 00762520 sets it per object (its own or the
    /// default environment) and WW3D::Render 00917F70's caller 0093DF00 sets it.</summary>
    public EnbLightEnvironmentClass LightEnvironment;
    /// <summary>+0x14.</summary>
    public object? OffscreenTarget;
    /// <summary>+0x18: the pass stack.</summary>
    public EnbRenderInfoPassStack Passes;
    /// <summary>+0x98.</summary>
    public int PassCount;
    /// <summary>+0x9C.</summary>
    public int PassOverflow;
    /// <summary>+0xA0: the override-flag stack (slot 0 = 0).</summary>
    public EnbRenderInfoOverrideStack OverrideFlags;
    /// <summary>+0x120.</summary>
    public int OverrideDepth;

    /// <summary>00930F80: +0 the camera, every other field 0. The teardown 00930FC0 is empty.</summary>
    public EnbRenderInfoClass(EnbCameraClass camera) => Camera = camera;

    /// <summary>00930FD0(pass): below 0x1F passes the pass referenced and pushed (+0x18 + count * 4, count + 1); else the
    /// overflow (+0x9C) + 1.</summary>
    public void PushPass(object? pass)
    {
        if ((uint)PassCount < 0x1F)
        {
            if (pass is EnbMaterialPassClass p) p.RefCount++;
            Passes[PassCount] = pass;
            PassCount++;
            return;
        }
        PassOverflow++;
    }

    /// <summary>00931010: without overflow the count - 1 and that slot's pass released (the slot keeps it); else the
    /// overflow - 1.</summary>
    public void PopPass()
    {
        if (PassOverflow == 0)
        {
            PassCount--;
            if (Passes[PassCount] is EnbMaterialPassClass p) p.ReleaseRef();
        }
        else PassOverflow--;
    }

    /// <summary>00931070(flags): depth + 1, then the flags at +0xA0 + depth * 4.</summary>
    public void PushOverrideFlags(uint flags)
    {
        OverrideDepth++;
        OverrideFlags[OverrideDepth] = flags;
    }

    /// <summary>00931090: depth - 1.</summary>
    public void PopOverrideFlags() => OverrideDepth--;

    /// <summary>Not in retail: what an object that threw while it was drawn has pushed goes again.</summary>
    public void PopTo(int passes, int overflow, int depth)
    {
        while (PassOverflow > overflow || PassCount > passes) PopPass();
        OverrideDepth = depth;
    }

    /// <summary>009310A0: the top of the override stack, rinfo + 0xA0 + depth*4.</summary>
    public readonly uint CurrentOverrideFlags() => OverrideFlags[OverrideDepth];
}

/// <summary>The frame slot of a RenderInfoClass on retail's stack (WW3DRenderScene 00917C80 builds
/// one). The shader-mesh nodes point at it until the flush at the end of the same call, so it is an
/// object here: one a call depth, reused as the stack is.</summary>
public class EnbRenderInfoFrame
{
    /// <summary>The render info.</summary>
    public EnbRenderInfoClass Info;

    /// <summary>00930F80 on this slot.</summary>
    public void Construct(EnbCameraClass camera) => Info = new EnbRenderInfoClass(camera) { Frame = this };
}
