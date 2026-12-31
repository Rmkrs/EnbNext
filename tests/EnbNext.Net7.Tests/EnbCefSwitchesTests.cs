using System.Text.RegularExpressions;
using EnbNext.App;

namespace EnbNext.Net7.Tests;

/// <summary>The browser in the game is told to run no errands of its own. The browser itself is not started here: that the switches are handed over is read in the code on both sides.</summary>
public sealed class EnbCefSwitchesTests
{
    /// <summary>No page opens a window of the system: alert, confirm and prompt are answered in the bridge, printing is taken away in every frame before the page's own scripts run. (That it works was seen with the real browser; here only that nobody takes it out.)</summary>
    [Fact]
    public void NoPageOpensAWindowOfTheSystem()
    {
        string bridge = Source("Native", "Cef", "Browser.cpp"), helper = Source("Native", "Cef", "Helper.cpp");
        Assert.Contains("h->api.get_jsdialog_handler=", bridge);
        Assert.Contains("*suppress=1;return 0;", bridge);
        Assert.Contains("window.print=none", helper);
        Assert.Contains("r->api.on_context_created=", helper);
        Assert.Contains("cef_execute_process(&args,App(),nullptr)", helper);
    }

    private static string Source(params string[] way)
    {
        string? root = AppContext.BaseDirectory;
        while (root is not null && !File.Exists(Path.Combine(root, "EnbNext.slnx"))) root = Path.GetDirectoryName(root);
        return File.ReadAllText(Path.Combine([root!, "src", "EnbNext.App", .. way]));
    }

    [Fact]
    public void ItsOwnErrandsAreOff()
    {
        string[] lines = EnbCefSwitches.LinesFor(false).Split('\n');
        Assert.Equal(EnbCefSwitches.All, lines);
        // Where the desktop has a keyring that the player has to open, no page waits for it.
        Assert.Equal([.. lines, "password-store=basic"], EnbCefSwitches.LinesFor(true).Split('\n'));
        Assert.Equal(EnbCefSwitches.LinesFor(OperatingSystem.IsLinux()), EnbCefSwitches.Lines);
        Assert.All(lines, static l => Assert.Matches("^[a-z]+(-[a-z]+)+(=[A-Za-z]+(,[A-Za-z]+)*)?$", l)); // no leading dashes: CEF puts them
        Assert.Equal(lines.Length, lines.Select(static l => l.Split('=')[0]).Distinct().Count()); // a second one would take the place of the first
        foreach (string needed in new[] { "disable-background-networking", "disable-component-update", "disable-domain-reliability", "disable-field-trial-config", "disable-client-side-phishing-detection", "disable-breakpad", "metrics-recording-only" }) Assert.Contains(needed, lines);
        // What a page needs is left alone: scripts, cookies, storage, pictures, the certificates.
        Assert.DoesNotContain(lines, static l => Regex.IsMatch(l, "javascript|cookie|storage|images|web-security|certificate-errors|gpu|incognito", RegexOptions.IgnoreCase));
    }

    /// <summary>The cookies lie there. On Windows the folder is only made.</summary>
    [Fact]
    public void TheFolderOfThePagesIsThePlayersAlone()
    {
        string folder = Path.Combine(Path.GetTempPath(), "enbnext-cef-" + Guid.NewGuid().ToString("N")), inner = Path.Combine(folder, "client-0");
        try
        {
            Directory.CreateDirectory(inner); // as the versions before made it
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(inner, (UnixFileMode)0b111_111_101);
            foreach (string one in new[] { folder, inner, Path.Combine(folder, "client-1") })
            {
                CefBrowserService.MakeOwn(one);
                Assert.True(Directory.Exists(one));
                if (!OperatingSystem.IsWindows()) Assert.Equal((UnixFileMode)0b111_000_000, File.GetUnixFileMode(one));
            }

            Assert.Matches(@"MakeOwn\(Path\.GetDirectoryName\(cache\)!\);MakeOwn\(cache\);", Source("CefBrowserService.cs"));
        }
        finally { Directory.Delete(folder, true); }
    }

    [Fact]
    public void TheyAreHandedOver()
    {
        Assert.Matches(@"enb_cef_initialize\([^;]*,root,cache,EnbCefSwitches\.Lines\)", Source("CefBrowserService.cs"));
        Assert.Matches(@"int enb_cef_initialize\((\[MarshalAs\(UnmanagedType\.LPUTF8Str\)\]string \w+,?){4}\)", Source("CefNative.cs"));
        string native = Source("Native", "Cef", "Browser.cpp");
        Assert.Contains("enb_cef_initialize(const char* helper,const char* resources,const char* cache,const char* switches)", native);
        Assert.Matches(@"runtime->switches=switches\?switches:"""";auto app=App\(\);", native);
        Assert.Matches(@"on_before_command_line_processing=[\s\S]*?append_switch\([\s\S]*?append_switch_with_value\(", native);
    }
}
