using System.Diagnostics;
using System.Runtime.InteropServices;

namespace EnbNext.Engine;

/// <summary>What plays the mix. All calls come from the mixing thread.</summary>
internal unsafe interface IEnbMixOutput
{
    /// <summary>False when there is no output now; it is asked again later.</summary>
    bool Open(int rate, int pieces, int pieceFrames);
    /// <summary>The pieces it can take now, or -1 when the output is lost.</summary>
    int Free();
    void Queue(short* piece);
    /// <summary>After the pieces are queued: starts, or starts again when it ran dry.</summary>
    void Play();
    /// <summary>Goes over to the default output when that has changed. False: it must be closed and opened again.</summary>
    bool FollowDefault();
    void Close();
}

/// <summary>The output of the software mixer: one thread that keeps a few pieces queued in an output. Queued are 5 pieces of 1024
/// frames, 116 ms at 44100 Hz. Retail plays through waveOut, which Windows moves to the new default device; so when the
/// output is lost or is no longer the default one, this thread opens the default output again, once a second while there is none.
/// Meanwhile the mix goes on by the clock, so each sound is where it would be and still ends in time. Nobody waits for any of it.</summary>
public sealed unsafe class EnbOpenAlMilesDevice : IDisposable
{
    public const int Pieces = 5, PieceFrames = 1024;
    /// <summary>Milliseconds the end of the sound waits for its thread. A driver may not come back from opening an output, or from closing one; the client ends all the same.</summary>
    public const int MostWait = 1000;
    /// <summary>Seconds the clock mode makes up for in one go: longer than the opening of an output takes.</summary>
    private const double MostBehind = 2;

    private readonly EnbMilesSoftwareDevice _mixer;
    private readonly int _rate;
    private readonly IEnbMixOutput? _output;
    private readonly Func<double> _seconds;
    private readonly Thread _thread;
    private volatile bool _stop, _hasOutput;
    private long _piecesMixed, _clockFrames;
    private double _clockStart, _nextLook, _askedAt;
    private bool _open, _asked;

    /// <summary>Whether an output plays what is mixed. The thread opens it, so this comes some time after the constructor.</summary>
    public bool HasOutput => _hasOutput;
    public bool Stopped => _stop;
    public long PiecesMixed => Interlocked.Read(ref _piecesMixed);

    /// <param name="gain">0 for a test: the device runs and stays silent.</param>
    /// <param name="openDevice">False: no device is opened at all.</param>
    public EnbOpenAlMilesDevice(EnbMilesSoftwareDevice mixer, int rate, float gain = 1, bool openDevice = true)
        : this(mixer, rate, openDevice ? new EnbAlMixOutput(gain) : null, static () => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency) { }

    internal EnbOpenAlMilesDevice(EnbMilesSoftwareDevice mixer, int rate, IEnbMixOutput? output, Func<double> seconds)
    {
        _mixer = mixer;
        _rate = rate;
        _output = output;
        _seconds = seconds;
        _thread = new Thread(Run) { IsBackground = true, Name = "Sound mixer", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    /// <summary>Waits until the thread has ended, however long that takes: for tests, and for whoever let the driver answer.</summary>
    public void Dispose()
    {
        _stop = true;
        _thread.Join();
    }

    /// <summary>The thread mixes nothing after this. It is only waited for by a caller that does not hold the mixer's lock, and no longer than <see cref="MostWait"/>: what the mixer frees behind this the thread does not touch
    /// any more (EnbMilesSoftwareDevice.MixPieces), and it closes its output when the driver lets it.</summary>
    public void Stop(bool wait)
    {
        _stop = true;
        if (wait) _thread.Join(MostWait);
    }

    /// <summary>No failure of the output or of a sound may end the process: it is reported, and the thread goes on by the clock.</summary>
    private void Run()
    {
        short* piece = (short*)NativeMemory.AllocZeroed(PieceFrames * 2 * sizeof(short));
        StartClock(0);
        while (!_stop)
        {
            try { Round(piece); }
            catch (Exception e) { Failed(e); }
            Thread.Sleep(5);
        }
        if (_open) CloseOutput();
        NativeMemory.Free(piece);
    }

    private void Round(short* piece)
    {
        bool look = _seconds() >= _nextLook;
        if (look) _nextLook = _seconds() + 1;
        if (!_open)
        {
            if (look && _output != null)
            {
                bool first = !_asked;
                _asked = true;
                _askedAt = _seconds();
                try { _open = _output.Open(_rate, Pieces, PieceFrames); }
                catch { CloseOutput(); throw; }   // it may have opened the device before it failed
                if (first) StartClock(0);   // no sound was started yet: nothing is behind
            }
            MixByClock(piece);   // also what the opening took
            _hasOutput = _open;
            if (!_open) return;
        }
        int free = look && !_output!.FollowDefault() ? -1 : _output!.Free();
        if (free < 0)
        {
            // The clock runs on from the moment the queue was last full.
            CloseOutput();
            AskAgain();
            return;
        }
        if (free > 0) StartClock(Pieces * PieceFrames);
        for (; free > 0 && !_stop; free--)
        {
            Mix(piece);
            _output.Queue(piece);
        }
        _output.Play();
    }

    private void CloseOutput()
    {
        _hasOutput = _open = false;
        try { _output!.Close(); }
        catch (Exception e) { EnbProblemReports.Report("Sound output", e.ToString()); }
    }

    private void Failed(Exception e)
    {
        EnbProblemReports.Report("Sound output", e.ToString());
        if (!_open) return;   // an opening that failed: again after a second
        CloseOutput();
        AskAgain();
    }

    /// <summary>At once, but no two openings within a second: an output that opens and fails right after is not opened without end.</summary>
    private void AskAgain() => _nextLook = Math.Max(_seconds(), _askedAt + 1);

    private void Mix(short* piece)
    {
        try { _mixer.Mix(piece, PieceFrames, this); }
        catch (Exception e)
        {
            EnbProblemReports.Report("Sound mixer", e.ToString());
            new Span<short>(piece, PieceFrames * 2).Clear();
        }
        Interlocked.Increment(ref _piecesMixed);
    }

    private void StartClock(int framesAhead)
    {
        _clockStart = _seconds();
        _clockFrames = framesAhead;
    }

    /// <summary>What the clock is ahead, but no more than MostBehind: after a sleep of the PC the time that passed is skipped, not mixed.</summary>
    private void MixByClock(short* piece)
    {
        double now = _seconds();   // once: a sleep between two readings would be mixed
        double behind = now - _clockStart - _clockFrames / (double)_rate;
        if (behind > MostBehind) _clockStart += behind - MostBehind;
        long due = (long)((now - _clockStart) * _rate);
        while (_clockFrames + PieceFrames <= due && !_stop)
        {
            _clockFrames += PieceFrames;   // first: a piece that fails is not tried again
            Mix(piece);
        }
    }
}
