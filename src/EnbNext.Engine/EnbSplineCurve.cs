using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A curve of the client's SplineDatabase (SClient +0x1148, splines.wsd): the pointer 00485440 hands out (the found
/// entry's +0x10 object, its +0x20). Here it is the spline that has the curve: a spline packet (00737C10) deletes the curve of a spline it
/// brings anew and makes another, and retail's holders go on with the deleted one.</summary>
public sealed unsafe class EnbSplineCurve
{
    public readonly uint Crc;
    private readonly EnbSpline* _spline;

    private EnbSplineCurve(EnbSpline* spline, uint crc)
    {
        _spline = spline;
        Crc = crc;
    }

    /// <summary>vt+0x14(time, &amp;out): the curve's value at the time; 0 for a spline that has none.</summary>
    public void Evaluate(float time, out float value)
    {
        float at = 0f;
        var curve = _spline->Curve;
        if (curve != null) curve->Vt->Evaluate(curve, time, &at);
        value = at;
    }

    /// <summary>00485440(name, &amp;r, &amp;g, &amp;b) on the database: name + \"_R\" (00B71DD8) copied into a new buffer, its
    /// ComputeCStringCrc32 looked up in the hash (bucket crc &amp; 0x1FF); an entry with a curve gives r; the last character
    /// becomes 'G' (0048A670) for g, then 'B' for b. Each output is written as its entry is found; the first miss returns
    /// false and leaves the remaining outputs as they were.</summary>
    public static bool LookupRgb(EnbSplineDatabase* database, string name, ref EnbSplineCurve? r, ref EnbSplineCurve? g, ref EnbSplineCurve? b)
        => Find(database, name, 'R', ref r) && Find(database, name, 'G', ref g) && Find(database, name, 'B', ref b);

    private static bool Find(EnbSplineDatabase* database, string name, char part, ref EnbSplineCurve? curve)
    {
        Span<byte> text = stackalloc byte[0x80];
        int length = Math.Min(name.Length, text.Length - 2);
        for (int i = 0; i < length; i++) text[i] = (byte)name[i];
        text[length] = (byte)'_';
        text[length + 1] = (byte)part;
        uint crc = EnbCRC.Memory(text[..(length + 2)], 0);
        var spline = database->FindSpline(crc);
        if (spline == null) return false;
        curve = new EnbSplineCurve(spline, crc);
        return true;
    }
}
