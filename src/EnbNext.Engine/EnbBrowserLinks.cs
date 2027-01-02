using System.Globalization;
using System.Text;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The pages of the browser that lie over the interface (007CA2D0), as a question, <see cref="EnbPopupBrowserWindow"/> and <see cref="EnbStationNewsWindow"/> use them. <see cref="EnbBrowserLinks"/> is it; the host sets it.</summary>
public interface IEnbBrowserLinks
{
    static IEnbBrowserLinks? Instance { get; set; }
    /// <summary>+0x34: a page was opened (007CA5C0, 007CAD00) and none closed since (007CB240).</summary>
    bool Open34 { get; }
    /// <summary>007CAD00(number, box, page), and 007CA5C0(number, part, page), which takes the box of the part (vt+0xF4) and is the same otherwise. No page: the address that the number has.</summary>
    void Open(int number, in EnbAABoxClass box, ReadOnlySpan<byte> page);
    /// <summary>007CB240(number).</summary>
    void Close(int number);
    /// <summary>007CA570(number): it is still there.</summary>
    bool IsActive(int number);
    /// <summary>Not in retail: once a frame from the window of a page, from the moment it was asked for. The page follows the picture when that gets another size. False: it is not there, for it could not be opened
    /// (<paramref name="failed"/>) or the player left it with Escape; its window closes then.</summary>
    bool Keep(int number, out bool failed);
    /// <summary>Not in retail: the page lies there, in pixels of the picture, wherever it was opened, until it closes; Next's own window has it in itself. Asked for in each frame.</summary>
    void Put(int number, int x, int y, int width, int height);
    /// <summary>007CB2E0(page, always): that page in a window of its own, at the end of the program (<see cref="EnbBrowserLinks.End"/>); when one waits already, only with <paramref name="always"/>.</summary>
    void Show(ReadOnlySpan<byte> page, bool always);
    /// <summary>007665A0 and 007665F0: which character the pages are for; 0: none.</summary>
    void SetCharacter(long id);
    /// <summary>Not in retail, whose windows with a page hide the mouse of the game as long as they are open: whether the pointer is a page's now, or the game's. Null: nobody says so, and the windows hide it.</summary>
    bool? OverPage => null;
    /// <summary>Not in retail: these windows lie over the page, in pixels of the picture; it is neither seen nor pressed there. Also before it was opened.</summary>
    void Cover(int number, IReadOnlyList<EnbNext.Presentation.EnbUiRect> windows) { }
    /// <summary>Not in retail: the page was pressed since this was asked last.</summary>
    bool TakePressed(int number) => false;
}

/// <summary>What the program around the client does with a page: the browser. In retail this is BrowserEngine.DLL (00920240), a control that draws pages over the picture and takes the mouse there. <para>A page gets the mouse over it, and the keys after a
/// click into it; nothing goes the other way: what a page does reaches no window, no key, no file and no command of the game. (Retail gave it an object, 00B07350, with one text of the sound engine: left out.)</para></summary>
public interface IEnbBrowserHost
{
    /// <summary>009205C0: that page, in pixels of the picture. One that is there under the number goes first. It never throws: <see cref="HasFailed"/> says so.</summary>
    void Create(int number, Uri page, string query, int x, int y, int width, int height);
    /// <summary>The same page in another place.</summary>
    void Place(int number, int x, int y, int width, int height);
    /// <summary>00920990.</summary>
    void Destroy(int number);
    /// <summary>00920A80: it is there, or on its way.</summary>
    bool IsOpen(int number);
    /// <summary>It could not be opened; until the next <see cref="Create"/> or <see cref="Destroy"/>.</summary>
    bool HasFailed(int number);
    /// <summary>The page in the browser of the player (ShellExecuteEx, 007CB3D0).</summary>
    void ShowOutside(Uri page);
    /// <summary><see cref="IEnbBrowserLinks.Cover"/>.</summary>
    void Cover(int number, IReadOnlyList<EnbNext.Presentation.EnbUiRect> windows) { }
    /// <summary><see cref="IEnbBrowserLinks.TakePressed"/>.</summary>
    bool TakePressed(int number) => false;
}

/// <summary>BrowserLinkManager (007C97B0..007CF3E0, the static 00BE8890 of 007CA2D0): the eight pages by their numbers (<see cref="EnbWebLinks"/>), where they lie in the picture, and the page that waits for the end of the program. Its addresses are read
/// from the installed client. <para>Left out: the key of the session ("lkey", 007CB6F0, 007CB8F0; it is sent without a value); the flags of each page, which only BrowserEngine.DLL knows; the reader of XML beside it (007E01B0..007E1870 with the texts
/// 007E04F0, 007E0560, 007E05B0), for only EA's registration reads one (005EF0B0).</para></summary>
public sealed class EnbBrowserLinks(IEnbBrowserHost host, string clientExecutable) : IEnbBrowserLinks
{
    // 00AEA67C, 00AEA678: 1 / 640 and 1 / 480 as floats.
    private static readonly float s_perWidth = BitConverter.UInt32BitsToSingle(0x3ACCCCCD), s_perHeight = BitConverter.UInt32BitsToSingle(0x3B088889);

    private struct Place
    {
        public EnbAABoxClass Box;
        public int Width, Height;
        /// <summary>Where it was put (<see cref="IEnbBrowserLinks.Put"/>).</summary>
        public (int X, int Y, int Width, int Height)? Own;
    }

    private readonly Place[] _places = new Place[EnbWebLinks.Count];
    /// <summary>+0x24: the page that waits for the end.</summary>
    private Uri? _waiting24;
    /// <summary>+0x60: "characterid".</summary>
    private long _character;

    public bool Open34 { get; private set; }

    /// <summary>The host shows the pointer of the system over a page and nowhere else, and says here when.</summary>
    public Func<bool>? Over { get; init; }
    public bool? OverPage => Over?.Invoke();

    /// <summary>Hears why the address of a page could not be read.</summary>
    public Action<string>? Log { get; init; }

    public void Cover(int number, IReadOnlyList<EnbNext.Presentation.EnbUiRect> windows)
    {
        if (Is(number)) host.Cover(number, windows);
    }

    public bool TakePressed(int number) => Is(number) && host.TakePressed(number);

    private static bool Is(int number) => (uint)number < EnbWebLinks.Count;

    /// <summary>007CA5C0 / 007CAD00 (raw): what the box, in the units of the interface (640 x 480, the middle 0, up is more), takes of the picture. A number there is not does nothing.</summary>
    public void Open(int number, in EnbAABoxClass box, ReadOnlySpan<byte> page)
    {
        if (!Is(number)) return;
        Open34 = true;
        if (PageOf(number, page) is not { } address)
        {
            host.Destroy(number);
            return;
        }
        ref var place = ref _places[number];
        (place.Width, place.Height) = Size();
        place.Box = box;
        place.Own = null;
        var (x, y, width, height) = PixelsOf(in place);
        host.Create(number, address, address.Scheme == "data" || number == EnbWebLinks.LauncherNews ? "" : "characterid=" + _character.ToString(CultureInfo.InvariantCulture) + "&lkey=", x, y, width, height); // 007CC890, 00B9B7E8, 00B8142C
    }

    private static (int Width, int Height) Size()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        return (dx8.DisplayWidth, dx8.DisplayHeight); // 009178F0
    }

    // 007CA611..007CA6A6, 007CAD4B..007CADB4.
    private static (int X, int Y, int Width, int Height) PixelsOf(in Place place)
    {
        float across = place.Width * s_perWidth, down = place.Height * s_perHeight;
        var (centre, extent) = (place.Box.Center, place.Box.Extent);
        return ((int)EnbX87.Ftol((centre.X + 320f - extent.X) * across), (int)EnbX87.Ftol((240f - centre.Y - extent.Y) * down), // 00AEF77C, 00AEF774
            (int)EnbX87.Ftol((extent.X + extent.X) * across), (int)EnbX87.Ftol((extent.Y + extent.Y) * down));
    }

    /// <summary>The address of a page. What a server sends is no address of anything on this PC: a page of the web, or the text of the question "HTML" ("about:" and what it says), which is given to the browser as it is, without a way to anywhere.</summary>
    private Uri? PageOf(int number, ReadOnlySpan<byte> page)
    {
        page = page[..EnbIniClass.StrLen(page)];
        if (page.IsEmpty)
        {
            try { return EnbWebLinks.AddressOf(clientExecutable, number); }
            catch (Exception fault) when (fault is IOException or UnauthorizedAccessException or InvalidDataException or BadImageFormatException)
            {
                // What Windows says of a code of its own, without the name of the folder.
                string why = (uint)fault.HResult >> 16 == 0x8007 ? new System.ComponentModel.Win32Exception(fault.HResult & 0xFFFF).Message : fault.Message;
                Log?.Invoke(string.Create(CultureInfo.InvariantCulture, $"BROWSER: the address of page {number} could not be read out of client.exe: {fault.GetType().Name} 0x{fault.HResult:X8}, {why}"));
                return null;
            }
        }
        if (page.StartsWith("about:<"u8)) return new Uri("data:text/html;charset=iso-8859-1;base64," + Convert.ToBase64String(page["about:"u8.Length..]));
        return WebPage(page);
    }

    private static Uri? WebPage(ReadOnlySpan<byte> page)
        => Uri.TryCreate(Encoding.Latin1.GetString(page), UriKind.Absolute, out var address) && address.Scheme is "http" or "https" && address!.UserInfo.Length == 0 ? address : null;

    public void Close(int number)
    {
        if (!Is(number)) return;
        host.Destroy(number);
        Open34 = false;
    }

    public bool IsActive(int number) => Is(number) && host.IsOpen(number);

    public bool Keep(int number, out bool failed)
    {
        failed = Is(number) && host.HasFailed(number);
        if (!IsActive(number)) return false;
        ref var place = ref _places[number];
        if ((place.Width, place.Height) != Size())
        {
            (place.Width, place.Height) = Size();
            var (x, y, width, height) = place.Own ?? PixelsOf(in place);
            host.Place(number, x, y, width, height);
        }
        return true;
    }

    public void Put(int number, int x, int y, int width, int height)
    {
        if (!IsActive(number) || _places[number].Own == (x, y, width, height)) return;
        _places[number].Own = (x, y, width, height);
        host.Place(number, x, y, width, height);
    }

    public void Show(ReadOnlySpan<byte> page, bool always)
    {
        if (_waiting24 is not null && !always) return;
        _waiting24 = WebPage(page[..EnbIniClass.StrLen(page)]);
    }

    public void SetCharacter(long id) => _character = id;

    /// <summary>007CB3D0 and 00920510, at the end of the program (005278FE, 00527908): the page that waits is shown outside, and those that are still there go. Retail tells an error in a box; here nobody would read it.</summary>
    public void End()
    {
        for (int i = 0; i < EnbWebLinks.Count; i++) host.Destroy(i);
        Open34 = false;
        if (_waiting24 is { } page) host.ShowOutside(page);
        _waiting24 = null;
    }
}
