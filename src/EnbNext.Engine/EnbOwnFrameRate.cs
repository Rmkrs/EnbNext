using EnbNext.Assets;
using EnbNext.Presentation;

namespace EnbNext.Engine;

/// <summary>Not in the original client: the counter of frames ("/fps") on the picture with the Modern UI, while the window has no title bar for it: one small line in the corner where the original has its own, inside the strip with the icons. The mouse finds nothing on it. Edit mode moves and scales it while it is there.</summary>
internal sealed class EnbOwnFrameRate(EnbOwnDesk desk, EnbNextFrameTitle counter) : EnbOwnHud(desk)
{
    private string? _shown;

    public override string Name => "FrameRate";
    protected override EnbUiGroup Part => EnbUiGroup.FrameRate;
    protected override int Arrangement => EnbModernMeasures.EdgeRailHidden ? 1 : 0;

    /// <summary>Once a frame, behind the counter.</summary>
    public void Follow()
    {
        if (counter.OnPicture is null) Close();
        else if (!IsOpen) Open();
    }

    protected override bool Read()
    {
        if (ReferenceEquals(_shown, counter.OnPicture)) return false;
        _shown = counter.OnPicture;
        return true;
    }

    protected override void Put() => Text(_shown, new((GutterX + 3) * Zoom, (GutterY + 2) * Zoom, 0, 14 * Zoom), new EnbRgb(.92f, .95f, 1), 11 * Zoom);
}
