using System.Numerics;
using System.Runtime.InteropServices;

namespace EnbNext.RetailRender;

/// <summary>SphereClass (0x10), as RenderObjClass keeps it at +0x4C (centre +0x4C/+0x50/+0x54, radius +0x58).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct EnbSphereClass
{
    public Vector3 Center;
    public float Radius;
}
