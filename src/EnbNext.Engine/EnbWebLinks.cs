using EnbNext.Assets;

namespace EnbNext.Engine;

/// <summary>The pages of the web that the game's windows ask for by a number (BrowserLinkManager 007C97B0..007CF3E0, a static of 007CA2D0). Every one of them opens in the browser inside a window (<see
/// cref="EnbBrowserLinks"/>). <para>The addresses are Next's (<see cref="EnbRetailInformationAddress"/>, <see cref="EnbRetailNewsAddress"/>), read from the installed client.</para></summary>
public static class EnbWebLinks
{
    /// <summary>"RNW", "SUPPORT", "BUG" (the popup browser), "PIT" (the news of a station), "PRIVACY" (the account screens, which Next has not), "CREDITS", "HELP", and "HTMLDIALOG": the question "HTML", which brings its
    /// own text.</summary>
    /// <remarks>"LauncherNews" is Next's own and not in retail: the page of Net-7's launcher (<see cref="EnbNextNewsWindow"/>, which has its address).</remarks>
    public const int News = 0, Support = 1, Bug = 2, StationNews = 3, Privacy = 4, Credits = 5, Help = 6, Question = 7, LauncherNews = 8, Count = 9;

    /// <summary>The address of a link; null for those without one, and for any other number (retail: above 7 nothing).</summary>
    public static Uri? AddressOf(string clientExecutable, int link) => link switch
    {
        StationNews => EnbRetailNewsAddress.Load(clientExecutable),
        News or Support or Bug or Credits or Help => EnbRetailInformationAddress.Load(clientExecutable, link),
        _ => null,
    };
}
