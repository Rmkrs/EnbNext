namespace EnbNext.App;

/// <summary>What a page of the browser may open. A page of the web may go on to pages of the web. A text that a server had the client show ("data:text/html;...") may go nowhere. Nothing else is opened: no file, no program.</summary>
internal static class BrowserPageRules
{
    internal enum Verdict { Loads, Refused, Navigates, Asks }

    /// <summary>The kinds of the browser's questions: the page itself goes somewhere, or wants a window of its own.</summary>
    internal const int Navigation = 4, Popup = 5;

    internal static bool MayOpen(Uri page) => page.Scheme is "http" or "https" || IsText(page.OriginalString);

    private static bool IsText(string page) => page.StartsWith("data:text/html;", StringComparison.OrdinalIgnoreCase);

    /// <summary>What becomes of <paramref name="value"/>, where a page of <paramref name="address"/> wants to go. <see cref="Verdict.Navigates"/>: <paramref name="target"/> is loaded in its place, a window of its own in the same page, and the
    /// <paramref name="query"/> goes along to the page's own host. <see cref="Verdict.Asks"/>: a request to the game (the buttons of the wiki's window), never loaded.</summary>
    internal static Verdict Decide(int kind, string value, Uri address, string query, out Uri? target)
    {
        target = null;
        if (value == "about:blank") return Verdict.Loads;
        if (IsText(address.OriginalString)) return kind == Navigation && IsText(value) ? Verdict.Loads : Verdict.Refused;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return Verdict.Refused;
        if (uri.Host.Equals(EnbWikiPages.PageRequestHost, StringComparison.OrdinalIgnoreCase))
        {
            target = uri;
            return Verdict.Asks;
        }
        target = uri.Host.Equals(address.Host, StringComparison.OrdinalIgnoreCase) ? EnbNext.Net7.Net7StationBrowser.AppendQuery(uri, query) : uri;
        return kind == Popup || target.AbsoluteUri != uri.AbsoluteUri ? Verdict.Navigates : Verdict.Loads;
    }
}
