using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace EnbNext.Setup;

/// <summary>All pictures of the installer, drawn here: no artwork of anybody else is in it.</summary>
internal abstract class Drawing : Control
{
    protected Drawing() => IsHitTestVisible = false;
    protected static IBrush Of(uint colour) => Look.Of(colour);
    protected static IPen Pen(uint colour, double width) => new Pen(Of(colour), width, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round).ToImmutable();
    protected static Geometry Path(string data) => StreamGeometry.Parse(data);
}

/// <summary>The ground of the window: stars, and a planet with its ring at the corner.</summary>
internal sealed class Sky : Drawing
{
    private static readonly IBrush s_ground = Look.Down(0xFF131C40, 0xFF090E20);
    private static readonly IBrush s_planet = new RadialGradientBrush { Center = new(.3, .2, RelativeUnit.Relative), GradientOrigin = new(.3, .2, RelativeUnit.Relative), RadiusX = new(.9, RelativeUnit.Relative), RadiusY = new(.9, RelativeUnit.Relative), GradientStops = { new(Color.FromUInt32(0xFF3F5DA8), 0), new(Color.FromUInt32(0xFF1A2A5C), .55), new(Color.FromUInt32(0xFF0B1126), 1) } }.ToImmutable();

    public override void Render(DrawingContext to)
    {
        to.FillRectangle(s_ground, new(Bounds.Size));
        long r = 7;
        double Next() => (r = r * 16807 % 2147483647) / 2147483647.0;
        for (int i = 0; i < 90; i++)
        {
            double x = Next() * Bounds.Width, y = Next() * Bounds.Height, size = .4 + Next();
            using (to.PushOpacity(.15 + Next() * .55)) to.DrawEllipse(Of(0xFFCFDCFF), null, new(x, y), size, size);
        }

        var planet = new Point(Bounds.Width - 60, 20);
        using (to.PushOpacity(.75)) to.DrawEllipse(s_planet, null, planet, 150, 150);
        using (to.PushOpacity(.35))
        using (to.PushTransform(Matrix.CreateRotation(-18 * Math.PI / 180) * Matrix.CreateTranslation(planet.X, planet.Y))) to.DrawEllipse(null, Pen(0xFF7F9BE0, 3), default, 235, 34);
    }
}

internal enum Sign { None, Done, Missing, Wrong, Skipped, Newer }

/// <summary>The round sign at the right of a step.</summary>
internal sealed class Mark : Drawing
{
    private readonly Sign _sign;
    public Mark(Sign sign, double size = 22) => (_sign, Width, Height, IsVisible) = (sign, size, size, sign != Sign.None);

    public override void Render(DrawingContext to)
    {
        using var scale = to.PushTransform(Matrix.CreateScale(Width / 22, Height / 22));
        to.DrawEllipse(Of(_sign switch { Sign.Done => 0xFF2C8F5B, Sign.Missing => 0xFF8A3F4E, Sign.Wrong => 0xFFD8693F, Sign.Newer => 0xFF3F6FC8, _ => 0xFF55628C }), null, new(11, 11), 10, 10);
        to.DrawGeometry(null, Pen(0xFFFFFFFF, 2.3), Path(_sign switch { Sign.Done => "M6,11.5 L9.5,15 L16,7.5", Sign.Skipped => "M6.5,11 L15.5,11", Sign.Newer => "M11,16 L11,6.5 M7,10.5 L11,6.5 L15,10.5", _ => "M7,7 L15,15 M15,7 L7,15" }));
    }
}

/// <summary>What the two looks are like, in a few lines.</summary>
internal sealed class LookPicture : Drawing
{
    private readonly bool _modern;
    public LookPicture(bool modern) => (_modern, Width, Height) = (modern, 216, 90);

    public override void Render(DrawingContext to)
    {
        using var scale = to.PushTransform(Matrix.CreateScale(Width / 250, Height / 104));
        using var inside = to.PushClip(new RoundedRect(new(0, 0, 250, 104), 4));
        if (_modern) DrawModern(to);
        else DrawOriginal(to);
    }

    private static void Box(DrawingContext to, uint fill, double x, double y, double width, double height, uint edge = 0, double corner = 0) => to.DrawRectangle(Of(fill), edge == 0 ? null : Pen(edge, 1), new RoundedRect(new(x, y, width, height), corner));

    private static void DrawModern(DrawingContext to)
    {
        Box(to, 0xFF070C1C, 0, 0, 250, 104);
        to.DrawEllipse(Of(0xFF35508F), null, new(150, 46), 24, 24);
        to.DrawEllipse(Of(0x73070C1C), null, new(158, 40), 24, 24);
        foreach (var (x, y, w, h) in ((double, double, double, double)[])[(8, 8, 62, 20), (180, 8, 62, 20), (186, 40, 56, 46), (8, 56, 66, 30)]) Box(to, 0xFF1A2650, x, y, w, h, 0xFF4A5F9F, 3);
        foreach (var (x, y, w) in ((double, double, double)[])[(13, 12, 24), (185, 12, 24), (191, 45, 22)]) Box(to, 0xFFFFD94D, x, y, w, 3, 0, 1);
        foreach (var (x, w) in ((double, double)[])[(13, 50), (185, 42)]) Box(to, 0xFF5F8FF0, x, 18, w, 3, 0, 1);
        foreach (var (x, w) in ((double, double)[])[(13, 44), (185, 34)]) Box(to, 0xFF6FD69A, x, 23, w, 2);
        foreach (var (x, y, w) in ((double, double, double)[])[(191, 52, 44), (191, 58, 38), (191, 64, 44), (191, 70, 30), (13, 62, 54), (13, 68, 46), (13, 74, 50)]) Box(to, 0xBFC5CFEA, x, y, w, 2);
        for (int i = 0; i < 10; i++) Box(to, 0xFF22305F, 66 + i * 12, 91, 10, 10, 0xFF5A70B5, 2);
    }

    private static void DrawOriginal(DrawingContext to)
    {
        Box(to, 0xFF05070C, 0, 0, 250, 104);
        to.DrawEllipse(Of(0xFF4A5A52), null, new(135, 36), 20, 20);
        to.DrawEllipse(Of(0x7305070C), null, new(142, 31), 20, 20);
        to.DrawGeometry(Of(0xFF4B5350), Pen(0xFF8B958F, 1.5), Path("M0,104 V70 L26,62 H74 L88,78 H162 L176,62 H224 L250,70 V104 Z"));
        to.DrawGeometry(Of(0xFF0D1A14), Pen(0xFF2A3A32, 1), Path("M12,98 V76 L30,70 H68 L76,82 V98 Z M174,98 V82 L182,70 H220 L238,76 V98 Z"));
        foreach (var (y, w) in ((double, double)[])[(80, 40), (86, 34), (92, 42)]) Box(to, 0xFF48B070, 22, y, w, 2);
        to.DrawEllipse(null, Pen(0xFF48B070, 1), new(206, 84), 10, 10);
        to.DrawGeometry(null, Pen(0xFF48B070, .7), Path("M206,74 V94 M196,84 H216"));
        for (int i = 0; i < 6; i++) Box(to, 0xFF202724, 90 + i * 12, 86, 10, 11, 0xFF717B76);
        to.DrawGeometry(Of(0xFF4B5350), Pen(0xFF8B958F, 1), Path("M0,0 H56 L48,12 H0 Z M250,0 H194 L202,12 H250 Z"));
    }
}

/// <summary>The sign of the program: the planet of the window with its ring, and an arrow down to it. Setup.ico is made of it.</summary>
internal sealed class Badge : Drawing
{
    public Badge(double size) => (Width, Height) = (size, size);

    private static readonly IBrush s_ground = Look.Down(0xFF24356F, 0xFF0B1126), s_planet = Look.Down(0xFF7FA6F5, 0xFF2C4690);

    public override void Render(DrawingContext to)
    {
        using var scale = to.PushTransform(Matrix.CreateScale(Width / 64, Height / 64));
        to.DrawRectangle(s_ground, Pen(0xFF5770BB, 1.5), new RoundedRect(new(1.5, 1.5, 61, 61), 14));
        Geometry ring = new EllipseGeometry(new(-27, -7.5, 54, 15));
        var tilt = Matrix.CreateRotation(-18 * Math.PI / 180) * Matrix.CreateTranslation(32, 39);
        // The ring behind the planet, the planet, the ring before it.
        using (to.PushTransform(tilt)) to.DrawGeometry(null, Pen(0xFFFFD94D, 3.4), ring);
        to.DrawEllipse(s_planet, null, new(32, 39), 15.5, 15.5);
        using (to.PushTransform(tilt))
        using (to.PushClip(new Rect(-40, 1, 80, 20))) to.DrawGeometry(null, Pen(0xFFFFD94D, 3.4), ring);
        to.DrawGeometry(null, Pen(0xFF0B1126, 9), Path("M32,8 V27 M24.5,20 L32,27.5 L39.5,20"));
        to.DrawGeometry(null, Pen(0xFFFFFFFF, 5), Path("M32,8 V27 M24.5,20 L32,27.5 L39.5,20"));
    }
}
