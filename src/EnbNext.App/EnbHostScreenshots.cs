using EnbNext.Engine;
using EnbNext.Rendering;
using SkiaSharp;

namespace EnbNext.App;

/// <summary>The pictures of the screen for the ported client, made (<see cref="SdlScreenshot"/>): on Windows by the compositor, on a thread that keeps no frame waiting; else out of the frame that is drawn. One at a time: a key that is
/// held gives no second one. The gamma of 1.3 that retail asks for is in the output already.</summary> <param name="folder">Where retail has them: Screenshots beside client.exe.</param> <param name="capture">The window as it is shown,
/// from any thread; null: <paramref name="read"/> takes it.</param> <param name="read">The back buffer, on the device's thread.</param> <param name="failed">Hears of one that was not made.</param> <param name="brightness">The ramp that
/// the window is shown with: retail's pictures of the screen are without it, for they come from in front of the screen's ramp.</param>
internal sealed class EnbHostScreenshots(string folder, Func<SKBitmap>? capture, Func<SKBitmap>? read, Action<Exception>? failed = null, Func<byte[]?>? brightness = null) : IEnbScreenshots
{
    private (string Name, EnbScreenshotFormat Format)? _wanted;
    private volatile Task? _making;

    public void Take(string name, float gamma, int format)
    {
        if (_wanted is not null || _making is { IsCompleted: false }) return;
        var kind = format switch { 0 => EnbScreenshotFormat.Tga, 1 => EnbScreenshotFormat.Bmp, _ => EnbScreenshotFormat.Jpeg };
        if (capture is { } picture) _making = Task.Run(() => Make(picture, name, kind, brightness?.Invoke()));
        else _wanted = (name, kind);
    }

    /// <summary>Behind the last thing drawn in a frame, before it is shown.</summary>
    public void FrameDrawn()
    {
        if (_wanted is not null) TakeWanted();
    }

    // By itself: what the task takes along is made at the start of the method, and there is a frame behind each turn.
    private void TakeWanted()
    {
        var wanted = _wanted!.Value;
        _wanted = null;
        SKBitmap image;
        try { image = read!(); }
        catch (Exception ex)
        {
            failed?.Invoke(ex);
            return;
        }
        _making = Task.Run(() => Make(() => image, wanted.Name, wanted.Format));
    }

    private string? _saved;

    /// <summary>The name of a picture that has just been written, once; for the chat, on the client's thread.</summary>
    public string? TakeSaved() => _saved is null ? null : Interlocked.Exchange(ref _saved, null);

    /// <summary>At the end of the client: the one that is being written comes to its end.</summary>
    public bool Finish(TimeSpan limit) => _making?.Wait(limit) ?? true;

    // A picture that cannot be made is told, whatever the reason; it never ends the client.
    private void Make(Func<SKBitmap> picture, string name, EnbScreenshotFormat format, byte[]? shown = null)
    {
        try
        {
            using var image = picture();
            Directory.CreateDirectory(folder);
            Volatile.Write(ref _saved, Path.GetFileName(SdlScreenshot.SaveOutput(image, folder, name, format, shown)));
        }
        catch (Exception ex) { failed?.Invoke(ex); }
    }
}
