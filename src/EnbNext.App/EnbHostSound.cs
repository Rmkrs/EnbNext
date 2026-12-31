using EnbNext.Engine;

namespace EnbNext.App;

/// <summary>The sound of the ported client: Miles' calls go to the software mixer, whose own thread looks for an output, goes over to the one that is the default now, and mixes on by the clock while there is none (<see cref="EnbOpenAlMilesDevice"/>).
/// So a PC without a sound card, or one that goes away in play, needs nothing here.</summary>
internal sealed class EnbHostSound : IDisposable
{
    private static EnbHostSound? s_only;
    private readonly EnbMilesSoftwareDevice _mixer;
    private readonly bool _muted;

    private EnbHostSound(EnbMilesSoftwareDevice mixer, bool muted)
    {
        (_mixer, _muted) = (mixer, muted);
        _mixer.Silent = muted;
    }

    /// <summary>Two switches: ENB_AUDIO_SILENT=1 opens no output, ENB_AUDIO_MUTE_OUTPUT=1 opens one on which nothing is heard.</summary>
    internal static EnbHostSound? Start(string applicationDirectory, Func<string, string?> environment)
        => Start(applicationDirectory, new EnbMilesSoftwareDevice { OutputGain = environment("ENB_AUDIO_SILENT") == "1" ? null : 1f }, environment("ENB_AUDIO_MUTE_OUTPUT") == "1");

    /// <summary>Behind <see cref="EnbHostFiles.Give"/>, for the libraries are read here: retail's own start of the sound (0043E8D0), then Next's nine speeches. Once for each process, as Miles was; null: it was there already.</summary>
    internal static EnbHostSound? Start(string applicationDirectory, EnbMilesSoftwareDevice mixer, bool muted)
    {
        if (s_only is not null) return null;
        var sound = s_only = new EnbHostSound(mixer, muted);
        EnbMiles.Device = mixer;
        EnbSoundLibrary.Startup();
        EnbNextSounds.Add(applicationDirectory);
        return sound;
    }

    /// <summary>Whenever the front or the player's choice changes, or once a turn: another window is in front and the player wants quiet then. The sounds go on unheard, so everything is where it would be when the window is in front again. What is queued
    /// already, about a tenth of a second, is heard still.</summary>
    internal void Front(bool front, bool quietBehind) => _mixer.Silent = _muted || (quietBehind && !front);

    /// <summary>The end (0043E9E0), which finds nothing to do a second time. A driver that does not answer holds it up for <see cref="EnbOpenAlMilesDevice.MostWait"/> at most.</summary>
    public void Dispose() => EnbSoundLibrary.Shutdown();
}
