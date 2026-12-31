namespace EnbNext.Engine;

/// <summary>The client half of 007511A0 after its render calls: 009EF0B0 on the audio manager DAT_00C404D8.
/// The presentation steps of SClientUpdateScenePresentation 00744690 on the same audio manager are its members too.</summary>
public interface IEnbAudioCache
{
    void Flush();
    /// <summary>00744690 while sclient +0x1374 counts down, before the render: DAT_00BB9C40 / DAT_00BBB5D0 saved, audio
    /// +0x19A5 = 1, both globals cleared.</summary>
    void MuteForPresentation();
    /// <summary>00744690 after the render: DAT_00BB9C40 / DAT_00BBB5D0 restored to the saved values.</summary>
    void RestoreAfterPresentation();
    /// <summary>009F4720(DAT_00C404D8), when the countdown reaches 0: audio +0x19A5 cleared and vt+0x9C on each sound of
    /// the current bank.</summary>
    void ResumeBankSounds();
}
