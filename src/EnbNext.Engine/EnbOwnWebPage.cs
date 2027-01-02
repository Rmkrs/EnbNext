using EnbNext.Presentation;
using EnbNext.Rendering;

namespace EnbNext.Engine;

/// <summary>Not in the original client: a page of the client's browser (the credits, the manual, the knowledge base, support) in a window of the Modern UI. The client's window (<see cref="EnbPopupBrowserWindow"/>) asks for the page and knows when it goes; here it gets its
/// place, is moved, made larger and comes to the front, and its page goes with it.</summary>
internal sealed class EnbOwnWebPage(EnbOwnDesk desk, EnbSClient client) : EnbOwnPage(desk)
{
    private EnbPopupBrowserWindow? _page;
    private string _title = "";
    private EnbUiRect _area;
    private readonly List<EnbUiRect> _over = [];

    public override string Name => "Page";
    protected override bool HasSettings => false;
    protected override EnbUiPoint LeastSize => new(380, 260);

    internal EnbPopupBrowserWindow? Page => EnbPopupBrowserWindow.OpenOf(client);
    protected override bool Stands => Page is not null;
    protected override object? About => Page;
    protected override void CloseTheirs() => Page!.OnAction(EnbPopupBrowserWindow.ExitId);
    public override bool Replaces(nuint window) => Page?.Key == window;

    protected override bool HasChanged()
    {
        if (Page is not { } page || page == _page) return false;
        (_page, _title) = (page, page.Title);
        _over.Clear();
        return true;
    }

    internal override void Draw()
    {
        base.Draw();
        if (_page is { } page) Desk.ShowPage(this, page.PageC8, _area, _over);
    }

    protected override void Build()
    {
        if (Page is null) return;
        double u = Unit, title = 16 * u, gap = 6 * u, pad = 10 * u, head = Head;
        var size = SizeOr(new(900, 640));
        double width = Math.Round(size.X * u), height = Math.Round(size.Y * u);
        var bounds = PlaceAt(width, height, (Desk.Size.Width - width) / 2, (Desk.Size.Height - height) * .4);
        Frame(EnbOwnFrameKind.Window, bounds, Body);
        double x = bounds.X + pad, y = bounds.Y + pad, wide = width - pad * 2;
        Text(Cut(_title, wide - head - gap, title), new(x, y, wide - head - gap, head), Title, title);
        Cross(new(bounds.X + width - pad - head, y, head, head));
        y += head + gap;
        // The page, above the corner to take it by.
        _area = new(x, y, wide, Math.Max(0, bounds.Y + height - pad - 14 * u - y));
        Picture(EnbModernIcons.Fill(new(0, 0, 0), 150), _area);
        Text("Loading the page...", new(_area.X, _area.Y + _area.Height / 2 - head / 2, _area.Width, head), new(.75f, .8f, .92f), Letters, 1);
        Corner();
    }

    protected override void Closed()
    {
        base.Closed();
        _page = null;
        _over.Clear();
    }
}
