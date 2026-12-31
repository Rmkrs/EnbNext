using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>RectGadget (0x40 bytes, vtable 00AF9B80): a rectangle of the 640 x 480 layout as parts of the screen.
/// Type: +0x40.</summary>
public class EnbRectGadget : EnbGadget
{
    /// <summary>+0x30</summary>
    public float X30;
    /// <summary>+0x34</summary>
    public float Y34;
    /// <summary>+0x38</summary>
    public float Width38;
    /// <summary>+0x3C</summary>
    public float Height3C;

    /// <summary>00660D30(x, y, width, height, events): x and width * 1/640 (00AEA67C), y and height * 1/480
    /// (00AEA678).</summary>
    public EnbRectGadget(int x, int y, int width, int height, uint eventMask) : base(eventMask)
    {
        X30 = (float)x * 0.0015625f;
        Y34 = (float)y * 0.0020833334f;
        Width38 = (float)width * 0.0015625f;
        Height3C = (float)height * 0.0020833334f;
    }

    /// <summary>vt+0x30 00660DD0(x, y): inside, the edges with it.</summary>
    public override bool HitTest(float x, float y)
        => !(x < X30 || float.IsNaN(x)) && !((float)(Width38 + X30) < x) && !(y < Y34 || float.IsNaN(y)) && !((float)(Height3C + Y34) < y);

    /// <summary>vt+0x64 00660E40(box): the centre and half the size, z 0.</summary>
    public override void GetBox(out EnbAABoxClass box)
    {
        box = default;
        box.Center = new((float)(Width38 * 0.5f) + X30, (float)(Height3C * 0.5f) + Y34, 0f);
        box.Extent = new(Width38 * 0.5f, Height3C * 0.5f, 0f);
    }
}
