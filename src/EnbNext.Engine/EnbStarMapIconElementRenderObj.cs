using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The star map's model icon element (0xF4; vtables 00B069B8 / 00B069A0 at +8 / 00B0699C at +0x10), built
/// inline by StarMapObjectPresentationInitializeGraphics 007BEF50 on the walled UI element 00976320. Slots that differ
/// from the element's 00B12A44 (vtdiff): vt+4 007BF470 (the element's destructor 009767F0, then the free with bit 0) and
/// vt+0xD0 Cast_Ray 007BF450 (XOR AL,AL; RET 4: false); the rest are the element's.</summary>
public class EnbStarMapIconElementRenderObj : EnbInterfaceElementRenderObj
{
    /// <summary>007BEF50's inline constructor: the element 00976320(maxPolygons, maxVertices), then the three vtables.</summary>
    public EnbStarMapIconElementRenderObj(int maxPolygons, int maxVertices) : base(maxPolygons, maxVertices) { }

    /// <summary>vt+0xD0 = 007BF450: false.</summary>
    public override bool CastRay(ref EnbRayCollisionTest test) => false;
}
