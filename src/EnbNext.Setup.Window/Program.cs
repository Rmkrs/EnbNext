using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Simple;

namespace EnbNext.Setup;

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        SetupLibraries.Guard();
        bool measures = args.Contains("--measure");
        try
        {
            if (SetupHost.GoesElsewhere(args)) return 0;
            SetupLibraries.Prepare(measures ? Path.Combine(Path.GetTempPath(), "EnbNext-Setup-check") : SetupLibraries.FolderFor(Environment.ProcessPath));
        }
        catch (Exception fault) when (fault is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or InvalidDataException or DllNotFoundException or InvalidOperationException)
        {
            if (measures) Console.Error.WriteLine(fault.Message);
            else SetupLibraries.Say(Words.Title, Words.NoStart + "\n\n" + fault.Message);
            return 1;
        }

        return Begin(args, measures);
    }

    // Apart, so that nothing of Avalonia is asked for before its libraries are there.
    private static int Begin(string[] args, bool measures)
    {
        string? package = null;
#if TRIAL
        // An EnbNext that lies on this PC, and never the newest release: the one that is named, or the newest beside this program. The program for players does not have this.
        if (Array.IndexOf(args, "--package") is var at and >= 0 && at + 1 < args.Length) package = Path.GetFullPath(args[at + 1]);
        else if (!measures && !args.Contains("--remove"))
        {
            package = Directory.GetFiles(Path.GetDirectoryName(Environment.ProcessPath)!, "EnbNext-*-win-x64*.zip").MaxBy(File.GetLastWriteTimeUtc);
            if (package is null)
            {
                SetupLibraries.Say(Words.Title, Words.NoTrial);
                return 1;
            }
        }
#endif
        // While it is measured nothing of this PC is looked at.
        ISetup setup = !measures ? SetupHost.Create(package) : new SetupStandIn(StandInStory.NothingThere, TimeSpan.FromSeconds(8));
        int end = AppBuilder.Configure(() => new SetupApp { Setup = setup, Removes = args.Contains("--remove"), Measures = measures, Package = package })
            .UseWin32().UseSkia().UseHarfBuzz().With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software] }).StartWithClassicDesktopLifetime([], ShutdownMode.OnMainWindowClose);
        // What was stopped comes to its end.
        setup.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(10));
        return end;
    }
}

internal sealed class SetupApp : Application
{
    public ISetup? Setup { get; init; }

    public string? Package { get; init; }

    /// <summary>Opens beyond every screen, prints how long that took and what it has loaded, and ends.</summary>
    public bool Measures { get; init; }

    /// <summary>It was started from Windows' list of programs, to remove EnbNext.</summary>
    public bool Removes { get; init; }

    public override void Initialize()
    {
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark; // the bars for scrolling
        Styles.Add(new SimpleTheme());
        Look.AddTo(Styles);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new SetupWindow(Setup!, Removes, package: Package);
            if (Measures) SetupMeasure.Begin(window);
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
