using System.Diagnostics.CodeAnalysis;

namespace EnbNext.RetailRender;

/// <summary>SpecialRenderInfoClass, the argument of every Special_Render (vt+0x28): the RenderInfoClass head (00930F80) and +0x124 the render type (0 = VIS: the members draw
/// into the rasterizer; HLOD 0098DE40 takes its top level for 1), +0x128 the VIS rasterizer and +0x12C the BW renderer, which are not ported: no caller in client.exe starts
/// their pass, Special_Render (vt+0x28). No vtable: the RenderInfo head (00930F80) starts with the camera. Created on the caller's stack by 00493620 and 004941A0 (refs) and
/// torn down by 00931100, so it is a value type; where retail passes it as a RenderInfoClass&amp; (004941A0 -> 0093DF00 -> 00917F70 -> vt+0x24) the port passes <c>ref
/// Head</c>.</summary>
public struct EnbSpecialRenderInfoClass
{
    private EnbRenderInfoClass _head;

    /// <summary>+0x00..+0x120: the RenderInfo head.</summary>
    [UnscopedRef]
    public ref EnbRenderInfoClass Head => ref _head;

    /// <summary>+0x124.</summary>
    public int RenderType;
    /// <summary>009310B0(camera, renderType) (thiscall, RET 8): the RenderInfo head as 00930F80 (+0 the camera; +4..+0x14,
    /// +0x98, +0x9C, +0x120, +0xA0 = 0), +0x124 = renderType, +0x128 = +0x12C = 0.</summary>
    public EnbSpecialRenderInfoClass(EnbCameraClass camera, int renderType)
    {
        _head = new EnbRenderInfoClass(camera);
        RenderType = renderType;
    }
}

/// <summary>The frame slot of a SpecialRenderInfoClass whose head is rendered as a plain RenderInfoClass (004941A0 -> 0093DF00 ->
/// 00917F70 -> vt+0x24): a ShdMeshClass's nodes point at that head until the flush in 00917F70, so it is an object
/// here.</summary>
public sealed class EnbSpecialRenderInfoFrame : EnbRenderInfoFrame
{
    /// <summary>+0x124.</summary>
    public int RenderType;

    /// <summary>009310B0(camera, render type) on this slot (+0x128 and +0x12C, 0, are not read by that path).</summary>
    public void Construct(EnbCameraClass camera, int renderType)
    {
        Construct(camera);
        RenderType = renderType;
    }
}
