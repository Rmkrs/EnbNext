using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Not in the original client: a color chosen with the mouse: a disc with all hues, white in its middle, and under it a bar from black to the brightest. Where they lie says the window that has them; it draws them (<see cref="EnbOwnWindow.ShowWheel"/>).</summary>
internal sealed class EnbOwnWheel
{
    public EnbOwnColour Colour = new(0, 0, 1);
    public EnbUiRect Disc, Bar;

    /// <summary>The color of a point on the disc, or beside it. Close to the middle is white and close to the rim the full color: nobody meets one point.</summary>
    public EnbOwnColour OnDisc(EnbUiPoint at)
    {
        double dx = at.X - Disc.Center.X, dy = at.Y - Disc.Center.Y, way = Math.Atan2(dy, dx) / Math.Tau, far = Math.Sqrt(dx * dx + dy * dy) / (Disc.Width / 2);
        return Colour with { Hue = (float)(way < 0 ? way + 1 : way), Strength = far < .03 ? 0 : far > .97 ? 1 : (float)far };
    }

    public EnbOwnColour OnBar(EnbUiPoint at) => Colour with { Light = (float)Math.Clamp((at.X - Bar.X) / Bar.Width, 0, 1) };
}
