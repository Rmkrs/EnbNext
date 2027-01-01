using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace EnbNext.Setup;

/// <summary>For the check of the finished program (tools/Build-Setup.ps1): how long it takes until the window stands, and which files it has loaded.</summary>
internal static class SetupMeasure
{
    public static void Begin(Window window)
    {
        (window.WindowStartupLocation, window.Position, window.ShowInTaskbar, window.ShowActivated) = (WindowStartupLocation.Manual, new PixelPoint(-30000, -30000), false, false);
        window.Opened += (_, _) => window.RequestAnimationFrame(_ => window.RequestAnimationFrame(_ => Dispatcher.UIThread.Post(() =>
        {
            using var me = Process.GetCurrentProcess();
            foreach (string line in (string[])[$"drawn after {(DateTime.Now - me.StartTime).TotalMilliseconds:F0} ms", $"memory {me.WorkingSet64 >> 20} MB", .. me.Modules.Cast<ProcessModule>().Select(static m => m.FileName)]) Console.Out.WriteLine(line);
            window.Close();
        }, DispatcherPriority.Background)));
    }
}
