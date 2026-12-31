using System.Collections.Immutable;
using System.Numerics;
using EnbNext.Assets;
using EnbNext.Presentation;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

public unsafe partial class EnbSClient
{
    /// <summary>Not in the original client: what of the player's lies on the star map; none: the map is retail's.</summary>
    internal EnbNextMapMarks? OwnMarks { get; set; }
}

/// <summary>Not in the original client: the markers of the player and his waypoint on the star map, where the sector ends there, and what a click on it does. The star map itself has them in its scene (EnbStarMapPip.Marks.cs), so they are in the client's own window
/// and in that of the Modern UI alike. EnbNavigationMapUi.Notes and .Shade.</summary>
internal sealed class EnbNextMapMarks
{
    /// <summary>The waypoint that is none of his markers has this id.</summary>
    internal static readonly Guid Pin = Guid.Empty;

    /// <summary>So far from its middle a mark goes, in units of the 640 by 480 screen, however large the map is.</summary>
    internal const float Radius = 4f;

    /// <summary>What the map says while a marker is to be placed.</summary>
    internal const string Hint = "Click the map to place a marker. Right-click cancels.";
    internal const string AddTip = "Add Map Marker\nClick, then click the map to place a marker.\nLeft-click a marker to point the waypoint arrow at it;\nclick it again to clear the arrow.\nRight-click a marker to edit or delete it.";

    /// <summary>One of them. <see cref="Under"/> is said below it while the mouse is on it.</summary>
    internal readonly record struct Mark(Guid Id, Vector3 Place, string Name, string Under, bool IsActive);

    private readonly EnbNextWaypoints _own;
    private readonly EnbSClient _client;
    private readonly List<Mark> _marks = [];
    private (ImmutableList<EnbMapNote>? Notes, EnbWaypoint? Active, uint Sector, bool Markers, bool Arrow) _read;
    private bool _adding;
    private uint? _here;

    public EnbNextMapMarks(EnbNextWaypoints own, EnbSClient client)
    {
        (_own, _client) = (own, client);
        Edit = new(own);
    }

    public IReadOnlyList<Mark> All => _marks;
    public EnbNextMarkerEdit Edit { get; }

    /// <summary>The one the mouse is on.</summary>
    public Guid? Hovered { get; private set; }

    /// <summary>Counts what changed of the marks and of the one under the mouse.</summary>
    public int Version { get; private set; }

    private uint? Sector => _client.IsInAvatarPresentation ? null : _own.Routes.CurrentSector();

    /// <summary>The button for a new marker is there.</summary>
    public bool CanAdd => _own.ShowsMarkers && Sector is not null;

    /// <summary>The next click on the map places one.</summary>
    public bool IsAdding => _adding && CanAdd;

    public void ToggleAdding() => _adding = CanAdd && !_adding;

    /// <summary>The edges of the sector; what lies beyond them is dark. Null: nothing is.</summary>
    public (Vector2 Least, Vector2 Most)? Extent
        => _own.ShadesOutside && Sector is not null && _client.SectorXMax > _client.SectorXMin && _client.SectorYMax > _client.SectorYMin
            ? (new(_client.SectorXMin, _client.SectorYMin), new(_client.SectorXMax, _client.SectorYMax)) : null;

    /// <summary>Once a frame, whether there is a map or not.</summary>
    internal void Step()
    {
        // What was begun in a sector ends with it (while the client loads there is none): the dialog has the mouse and the keys, and would keep a marker for where the player no longer is.
        var here = Sector;
        if (_own.ShowsMarkers && here == _here) return;
        _here = here;
        _adding = false;
        Edit.Close();
    }

    /// <summary>Once a frame while the star map is shown: which there are now.</summary>
    internal void Read()
    {
        var book = _own.Book;
        uint sector = Sector ?? 0;
        if (ReferenceEquals(book.Notes, _read.Notes) && ReferenceEquals(book.Active, _read.Active) && (sector, _own.ShowsMarkers, _own.ShowsArrow) == (_read.Sector, _read.Markers, _read.Arrow)) return;
        _read = (book.Notes, book.Active, sector, _own.ShowsMarkers, _own.ShowsArrow);
        Version++;
        _marks.Clear();
        if (sector == 0) return;
        if (_own.ShowsArrow && book.Active is { NoteId: null } pin && pin.Sector == sector)
            _marks.Add(new(Pin, pin.Position, pin.Label.Length > 0 ? pin.Label : "Waypoint", _own.ShowsMarkers ? "Right-click to save as marker" : "", false));
        if (!_own.ShowsMarkers) return;
        foreach (var note in book.Notes)
            if (note.Sector == sector) _marks.Add(new(note.Id, note.Position, note.Name, note.Note, _own.ShowsArrow && book.Active?.NoteId == note.Id));
    }

    /// <summary>The mouse is at this place of the map, whose units are so many of space, or not on it.</summary>
    internal void Point(Vector2? mouse, float scale)
    {
        Guid? found = null;
        float nearest = float.MaxValue;
        if (mouse is { } at)
            foreach (var mark in _marks)
            {
                var way = new Vector2(mark.Place.X * scale, mark.Place.Y * scale) - at;
                if (Math.Abs(way.X) > Radius || Math.Abs(way.Y) > Radius || way.LengthSquared() >= nearest) continue;
                (found, nearest) = (mark.Id, way.LengthSquared());
            }

        if (found == Hovered) return;
        Hovered = found;
        Version++;
    }

    /// <summary>A click on the map that was no drag, at this place in space. False: it is the map's own.</summary>
    internal bool Click(Vector2 place, bool right)
    {
        if (Sector is not { } sector) return false;
        var book = _own.Book;
        if (Hovered == Pin && _own.ShowsArrow && book.Active is { NoteId: null } pin)
        {
            if (!right && !IsAdding)
            {
                book.SetActive(null);
                Sound();
                return true;
            }

            if (!_own.ShowsMarkers) return false;
            _adding = false;
            Edit.Open(pin.Sector, pin.SectorName, pin.Position, null, pin.Label, true);
            return true;
        }

        if (!_own.ShowsMarkers) return false;
        if (Hovered is { } id && book.Notes.Find(n => n.Id == id) is { } note)
        {
            if (right || IsAdding)
            {
                _adding = false;
                Edit.Open(note.Sector, note.SectorName, note.Position, note, "", false);
                return true;
            }

            if (!_own.ShowsArrow) return false;       // it only turns the arrow
            if (book.Active?.NoteId == id) book.SetActive(null);
            else book.Activate(note);
            Sound();
            return true;
        }

        if (!IsAdding) return false;
        _adding = false;
        if (!right) Edit.Open(sector, _own.Routes.Galaxy?.Find(sector)?.Name ?? "This sector", new(place, 0f), null, "", false);
        return true;
    }

    private static void Sound() => EnbRslSoundSystem.LoadAudioResource("TextClick03.wav"u8, 2);

    internal static EnbRgb ColourOf(in Mark mark, bool hovered) => hovered ? new(1, .95f, .3f) : mark.Id == Pin ? new(.4f, .85f, 1) : mark.IsActive ? new(.3f, 1, .3f) : new(1, .55f, .1f);

    internal static EnbTextureImage PictureOf(in Mark mark, bool hovered)
        => mark.Id == Pin ? EnbModernIcons.MapPin(hovered ? new(1, 242 / 255f, 77 / 255f) : new(.4f, 217 / 255f, 1))
            : EnbModernIcons.MapNote(hovered ? new(1, 242 / 255f, 77 / 255f) : mark.IsActive ? new(77 / 255f, 1, 77 / 255f) : new(1, 140 / 255f, 26 / 255f));
}

/// <summary>Not in the original client: a marker as it is written or changed, behind the dialog that shows it.</summary>
internal sealed class EnbNextMarkerEdit(EnbNextWaypoints own)
{
    public bool IsOpen { get; private set; }

    /// <summary>Counts the openings.</summary>
    public int Opened { get; private set; }

    /// <summary>The marker that is changed; none: it is a new one.</summary>
    public EnbMapNote? Known { get; private set; }
    public uint Sector { get; private set; }
    public string SectorName { get; private set; } = "";
    public Vector3 Position { get; private set; }
    public string FirstName { get; private set; } = "";

    /// <summary>It was the waypoint: the arrow stays on the marker that comes of it.</summary>
    public bool FromWaypoint { get; private set; }

    /// <summary>"Waypoint" is offered beside "Save".</summary>
    public bool OffersWaypoint => own.ShowsArrow && !FromWaypoint;
    public string Caption => Known is not null ? "Edit map marker" : FromWaypoint ? "Save waypoint as marker" : "New map marker";
    public string Where => $"{SectorName}   {EnbWayCommand.Format(Position)} km";

    internal void Open(uint sector, string sectorName, Vector3 position, EnbMapNote? note, string name, bool fromWaypoint)
    {
        (Sector, SectorName, Position, Known, FirstName, FromWaypoint, IsOpen) = (sector, sectorName, position, note, note?.Name ?? name, fromWaypoint, true);
        Opened++;
    }

    public void Close() => IsOpen = false;

    /// <summary>It is kept, and with <paramref name="waypoint"/> the arrow points to it.</summary>
    public void Save(string name, string note, bool waypoint)
    {
        if (!IsOpen) return;
        IsOpen = false;
        var book = own.Book;
        EnbMapNote kept;
        if (Known is { } known && book.Notes.Find(n => n.Id == known.Id) is { } old)
        {
            book.Update(old with { Name = name, Note = note });
            kept = book.Notes.Find(n => n.Id == old.Id)!;
        }
        else kept = book.Add(Sector, SectorName, Position, name, note);
        if (waypoint || FromWaypoint) book.Activate(kept);
    }

    public void Delete()
    {
        if (!IsOpen || Known is not { } known) return;
        IsOpen = false;
        own.Book.Remove(known.Id);
    }
}

/// <summary>Not in the original client: the dialog of a marker, in both interfaces: its name and a line about it. Enter keeps it, Escape does not, Tab goes to the other line; as long as it is open it has the mouse and the keys.</summary>
internal sealed class EnbOwnMarkerDialog : EnbOwnRetailWindow, IDisposable
{
    internal const int NameLength = 32, NoteLength = 80;
    internal const int Save = 1, Waypoint = 2, Delete = 3, Cancel = 4, All = 5;

    private static readonly EnbRgb s_white = new(1, 1, 1), s_yellow = new(1, 1, .1f), s_green = new(.1f, 1, .1f), s_grey = new(.7f, .7f, .7f);
    private readonly EnbNextMarkerEdit _edit;
    private readonly List<EnbOwnRetailText> _texts = [];
    private readonly EnbOwnRetailText _measure = new("FONT_SMALL");
    private int _used, _opened;
    private EnbOwnTextBox _line;

    internal EnbOwnTextBox NameLine { get; }
    internal EnbOwnTextBox NoteLine { get; }

    public EnbOwnMarkerDialog(EnbOwnDesk desk, EnbNextMarkerEdit edit) : base(desk)
    {
        _edit = edit;
        _line = NameLine = MakeLine(NameLength);
        NoteLine = MakeLine(NoteLength);
        NameLine.OtherKey = key => Key(key, NoteLine);
        NoteLine.OtherKey = key => Key(key, NameLine);
    }

    public override string Name => "MapMarker";
    protected internal override int Layer => OverAll;

    private void Key(ushort key, EnbOwnTextBox other)
    {
        if (key == 0xD) Keep(false);
        else if (key == 0x1B) Close();
        else if (key == 9) Desk.Type(_line = other);
    }

    /// <summary>Once a frame.</summary>
    internal void Follow()
    {
        if (!_edit.IsOpen)
        {
            if (IsOpen) Close();
            return;
        }

        if (_opened == _edit.Opened && IsOpen)
        {
            // Nobody else has the keys, also after a click beside both lines.
            if (Desk.Typing == NameLine || Desk.Typing == NoteLine) _line = Desk.Typing;
            else Desk.Type(_line);
            return;
        }

        _opened = _edit.Opened;
        NameLine.Editor.Text = _edit.FirstName;
        NoteLine.Editor.Text = _edit.Known?.Note ?? "";
        NameLine.Editor.CaretIndex = NameLine.Text.Length;
        NoteLine.Editor.CaretIndex = NoteLine.Text.Length;
        Open();
        Desk.Type(_line = NameLine);
    }

    protected override void Closed() => _edit.Close();

    private void Keep(bool waypoint)
    {
        _edit.Save(NameLine.Text, NoteLine.Text, waypoint);
        Close();
    }

    private double Wide(ReadOnlySpan<char> text) => !text.IsEmpty && _measure.Set(text) ? Units(_measure.Width) : 0;

    protected override void Build()
    {
        _used = 0;
        double kx = Desk.Size.Width / 640, ky = Desk.Size.Height / 480;
        if (!_measure.Set("Name")) return;
        double pad = 8 * kx, gap = 4 * ky, row = Units(_measure.Height) + 6 * ky;
        Span<int> buttons = stackalloc int[4];
        int count = 0;
        buttons[count++] = Save;
        if (_edit.OffersWaypoint) buttons[count++] = Waypoint;
        if (_edit.Known is not null) buttons[count++] = Delete;
        buttons[count++] = Cancel;
        double wide = 0;
        for (int i = 0; i < count; i++) wide = Math.Max(wide, Wide(CaptionOf(buttons[i])));
        wide = Math.Max(54 * kx, wide + 14 * kx);
        double captions = Math.Max(Wide("Name"), Wide("Note")) + 6 * kx, all = count * (wide + gap) - gap;
        double width = Math.Max(Math.Max(260 * kx, Wide(_edit.Where) + pad * 2), all + pad * 2), height = pad * 2 + row * 5 + gap * 4;
        Bounds = new(Math.Round((Desk.Size.Width - width) / 2), Math.Round(Desk.Size.Height * .42 - height / 2), width, height);
        // Nothing behind it is pressed.
        Place(All, 0, new(0, 0, Desk.Size.Width, Desk.Size.Height));
        Frame(EnbOwnFrameKind.Window, Bounds);
        double y = Bounds.Y + pad, left = Bounds.X + pad, inner = width - pad * 2;
        Say(_edit.Caption, left, new(left, y, inner, row), s_green);
        y += row + gap;
        Say(_edit.Where, left, new(left, y, inner, row), s_grey);
        y += row + gap;
        Field("Name", NameLine, 0, new(left, y, inner, row), captions, kx);
        y += row + gap;
        Field("Note", NoteLine, 1, new(left, y, inner, row), captions, kx);
        y += row + gap * 2;
        double x = Bounds.X + (width - all) / 2;
        for (int i = 0; i < count; i++)
        {
            var place = new EnbUiRect(x, y, wide, row + 2 * ky);
            x += wide + gap;
            string caption = CaptionOf(buttons[i]);
            Frame(EnbOwnFrameKind.Option, place, buttons[i]);
            Say(caption, place.Center.X - Wide(caption) / 2, place, Hover.Part == buttons[i] ? s_yellow : s_white);
        }
    }

    private void Field(string caption, EnbOwnTextBox line, int index, EnbUiRect row, double captions, double kx)
    {
        Say(caption, row.X, row, s_white);
        var place = new EnbUiRect(row.X + captions, row.Y, row.Width - captions, row.Height);
        Frame(EnbOwnFrameKind.Info, place, Line, index);
        line.Bounds = place;
        // As much of it as there is room for, with the caret in it.
        var shown = line.Shown;
        double room = place.Width - 8 * kx;
        int caret = line.IsTyping ? Math.Clamp(line.Editor.CaretIndex, 0, line.Text.Length) : 0, from = 0, to = shown.Length;
        while (from < caret && Wide(shown[from..(caret + 1)]) > room) from++;
        while (to > caret + 1 && Wide(shown[from..to]) > room) to--;
        if (to > from) Say(shown[from..to], place.X + 4 * kx, place, s_white);
    }

    private static string CaptionOf(int button) => button switch { Save => "Save", Waypoint => "Waypoint", Delete => "Delete", _ => "Cancel" };

    private void Say(ReadOnlySpan<char> text, double x, EnbUiRect row, EnbRgb colour)
    {
        if (_used == _texts.Count) _texts.Add(new("FONT_SMALL"));
        var line = _texts[_used++];
        if (line.Set(text)) PutText(line, x, row.Center.Y - Units(line.Height) / 2, colour);
    }

    protected override void Click(int part, int index, bool right)
    {
        if (right) return;
        switch (part)
        {
            case Save: Keep(false); break;
            case Waypoint: Keep(true); break;
            case Delete:
                _edit.Delete();
                Close();
                break;
            case Cancel: Close(); break;
        }
    }

    public void Dispose()
    {
        Close();
        _measure.Dispose();
        foreach (var text in _texts) text.Dispose();
        _texts.Clear();
    }
}
