using System.Text.Json;
using EnbNext.Engine;

namespace EnbNext.App;

/// <summary>Not in the original client: the radio stations of the player in Next's file (radio.json beside startup.json), which all his clients share. What plays stands in no file.</summary>
internal sealed class NextRadioFile : IEnbRadioStations
{
    private static readonly JsonSerializerOptions s_form = new() { WriteIndented = true };
    private readonly NextFileWriter<List<EnbRadioStation>> _file;

    public NextRadioFile(string folder, Action<string> log)
    {
        _file = new(new(Path.Combine(folder, "radio.json"), static () => [], log, s_form), Take);
        Take(_file.Read());
    }

    public IReadOnlyList<EnbRadioStation> Now { get; private set; } = [];

    // What somebody wrote into it by hand may have anything.
    private void Take(List<EnbRadioStation> there)
    {
        List<EnbRadioStation> all = [.. there.Where(static s => s is { Name.Length: > 0, Address.Length: > 0 }).Take(EnbRadioStation.Most)];
        if (!all.SequenceEqual(Now)) Now = all;
    }

    public void Look() => _file.Look();

    public void Keep(IReadOnlyList<EnbRadioStation> all)
    {
        Now = all;
        _file.Keep([.. all]);
    }

    public void Step() => _file.Step();
    public void Finish(TimeSpan limit) => _file.Finish(limit);
}
