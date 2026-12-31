using System.Globalization;
using System.Text;

namespace EnbNext.Engine;

/// <summary>What Next does itself with a line the player typed, before the client looks at it. Now: "/fps" with the Modern UI. The host gives it to <see cref="EnbSClient.OwnCommands"/>.</summary>
public sealed class EnbNextCommands(EnbNextFrameTitle title) : IEnbOwnCommands
{
    public bool Run(ReadOnlySpan<byte> line)
    {
        // Without the Modern UI "/fps" is the original's: the line on the picture. As there the first letters are enough, so that not both are shown.
        if (line.Length < 4 || !Ascii.EqualsIgnoreCase(line[..4], "/fps"u8) || !title.IsModern()) return false;
        title.Toggle();
        return true;
    }
}

/// <summary>How many frames a second the client makes, for the tooltip of the connection indicator: counted over a second, by the renderer.</summary>
internal sealed class EnbNextFrameRate
{
    private readonly LivePerformanceSnapshot _last = new();
    private long _began;
    private int _frames;
    private bool _has;

    /// <summary>The last second that was counted; null: none yet. The same object each time.</summary>
    public LivePerformanceSnapshot? Now => _has ? _last : null;

    /// <summary>The start of a frame, by the clock of <see cref="System.Diagnostics.Stopwatch"/>.</summary>
    public void Step(long timestamp)
    {
        if (_began == 0)
        {
            _began = timestamp;
            return;
        }

        _frames++;
        long ticks = timestamp - _began;
        if (ticks < System.Diagnostics.Stopwatch.Frequency) return;
        _last.Write(_frames * (double)System.Diagnostics.Stopwatch.Frequency / ticks, 0, 0, 0, 0, 0, 0, 0, 0, default, 0, "");
        (_began, _frames, _has) = (timestamp, 0, true);
    }
}

/// <summary>The counter of frames in the title of the window (with the Modern UI "/fps" puts it there, without it the original shows its own on the picture). When the interface is changed over while one of them is shown, the other takes its place, so that
/// "/fps" can always switch off what is seen. The host calls <see cref="Step"/> once a frame; while no counter is shown that makes nothing.</summary>
public sealed class EnbNextFrameTitle(EnbSClient client, Func<bool> isModern, Func<string> windowTitle, Action<string> setTitle)
{
    private readonly FrameTitleAverage _average = new();

    public Func<bool> IsModern { get; } = isModern;
    public bool IsShown { get; private set; }

    public void Toggle() => Show(!IsShown);

    private void Show(bool on)
    {
        IsShown = on;
        _average.Reset();
        if (!on) setTitle(windowTitle());
    }

    /// <summary>The start of a frame, by the clock of <see cref="System.Diagnostics.Stopwatch"/>; the title is written twice a second.</summary>
    public void Step(long timestamp)
    {
        if (IsShown != IsModern() && (IsShown || client.Byte1155))
        {
            bool modern = !IsShown;
            client.Byte1155 = !modern;
            client.DebugPage14EC = modern ? 0 : 1;
            Show(modern);
        }
        if (IsShown && _average.Add(timestamp, out double milliseconds))
            setTitle(string.Create(CultureInfo.InvariantCulture, $"{windowTitle()} — {1000 / milliseconds:F1} FPS | {milliseconds:F2} ms"));
    }
}
