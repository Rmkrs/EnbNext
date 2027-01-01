namespace EnbNext.Setup;

/// <summary>How long a download still takes. The bytes alone do not say it where there are many files: a small one costs its question and answer and brings next to nothing. Nothing is said before enough has come, and what is said does not jump.</summary>
internal sealed class Remaining
{
    /// <summary>What each file costs besides its bytes (seconds), until that is over.</summary>
    private const double PerFile = .12;
    private const double Piece = 2, First = 5, Enough = 2 << 20;

    private double _at = double.NaN, _speed = double.NaN, _said = double.NaN, _came;
    private long _bytes;
    private int _files;

    /// <param name="seconds">Since it began.</param>
    /// <returns>Null: it cannot be said yet.</returns>
    public TimeSpan? After(double seconds, SetupProgress now)
    {
        if (double.IsNaN(_at)) (_at, _bytes, _files) = (seconds, now.Bytes, now.Files);
        double passed = seconds - _at;
        if (passed >= Piece)
        {
            long bytes = Math.Max(0, now.Bytes - _bytes);
            int files = Math.Max(0, now.Files - _files);
            (_at, _bytes, _files, _came) = (seconds, now.Bytes, now.Files, _came + bytes);
            // Of nothing but small files nobody learns how fast the line is.
            if (files == 0 || bytes / files > 64 << 10)
            {
                double speed = bytes / Math.Max(passed - files * PerFile, passed / 4);
                _speed = double.IsNaN(_speed) ? speed : _speed + .25 * (speed - _speed);
            }

            if (_speed > 1)
            {
                double left = (now.Of - now.Bytes) / _speed + Math.Max(0, now.OfFiles - now.Files) * PerFile, was = _said - passed;
                _said = double.IsNaN(_said) || was <= 0 ? left : was + .25 * (left - was);
            }
        }

        return seconds >= First && _came >= Math.Min(Enough, now.Of / 20.0) && !double.IsNaN(_said) ? TimeSpan.FromSeconds(Math.Clamp(_said - (seconds - _at), 0, 1e6)) : null;
    }
}
