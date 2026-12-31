using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The bar beside or below the star map that shows which part of the sector it shows (starmap_pip_support.cpp, vtable 00B06D60, 0x118 bytes): a line of Line3DClass, grey and 2 wide.
/// The scene of the star map makes two when it is made (006927C0).</summary>
public sealed class EnbStarMapLineRenderObj : EnbLine3DClass
{
    /// <summary>00B9F758: starmap_pip_support.cpp.</summary>
    private const uint File = 0x00B9F758;

    /// <summary>+0x10C, +0x110: the corner of the map it lies at.</summary>
    public Vector2 Corner10C;
    /// <summary>+0x114: how long the whole range is.</summary>
    public float Size114 = 1f;

    /// <summary>ConstructStarMapLineRenderable 007C3AC0 (raw): from (0, 0, 0) to (1, 1, 1), 2 wide, all four colours 0.8.</summary>
    public EnbStarMapLineRenderObj() : base(Vector3.Zero, Vector3.One, 2f, 0.8f, 0.8f, 0.8f, 0.8f)
    {
    }

    /// <summary>The destructor 007C3BC0 (raw): one that is still in a scene is reported ("!Peek_Scene()" 00B9F748, line 0x97).</summary>
    protected override void Destruct()
    {
        if (Scene is not null) EnbRetailReport.ReportAssertionFailure(0x00B9F748, File, 0x97);
        base.Destruct();
    }

    /// <summary>StarMapLineRenderableSetViewportBounds 007C3C60(corner, size) (RET 8; raw).</summary>
    public void SetRange(Vector2 corner, float size) => (Corner10C, Size114) = (corner, size);

    /// <summary>StarMapAxisLineUpdateForPanAndZoom 007C3CA0(total, shown, start, along x) (RET 0x10; raw): the shown part of the total, from the start on, each 1 at most (also when it is
    /// no number), over the size; 1 below the corner along x, or 1 beside it downwards. A total of 0 or no number is reported ("!total_range" 00B9F798, line 0xA2) and changes nothing.</summary>
    public void SetPart(float total, float shown, float start, bool alongX)
    {
        if (total == 0f || float.IsNaN(total))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9F798, File, 0xA2);
            return;
        }
        float length = Part(shown, total) * Size114, at = Part(start, total) * Size114;
        if (alongX)
        {
            float x = at + Corner10C.X, y = Corner10C.Y - 1f;
            SetEndpoints(new Vector3(x, y, 0f), new Vector3(x + length, y, 0f));
        }
        else
        {
            float x = Corner10C.X + 1f, y = Corner10C.Y - at;
            SetEndpoints(new Vector3(x, y, 0f), new Vector3(x, y - length, 0f));
        }
    }

    // FLD 1, FCOMP, TEST AH,1
    private static float Part(float part, float total)
    {
        float ratio = part / total;
        return ratio <= 1f ? ratio : 1f;
    }
}
