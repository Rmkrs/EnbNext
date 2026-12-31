using System.Runtime.InteropServices;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// What is heard in a frame.
public unsafe partial class EnbSClient : IEnbMusicPlace
{
    int IEnbMusicPlace.Mode => Mode;
    bool IEnbMusicPlace.ShowsStarbase => IsInAvatarPresentation;
    int? IEnbMusicPlace.StarbaseRace => (CockpitView135C as EnbStationView)?.Info1B4 is var info && info != null ? info->Field18 : null;
    int? IEnbMusicPlace.PlayerRace => Avatars.Find(PlayerObjectId)?.Avatar is { } avatar ? MemoryMarshal.Read<int>(avatar.AvatarData.Bytes.AsSpan(0x10)) : null;

    /// <summary>00742F28: 0075B320 of 00BE82A4, behind the packets: who speaks next.</summary>
    protected virtual void ProcessTalk()
    {
        if (EnbSpeechChannels.Current != null) EnbSpeechChannels.Current->Update();
    }

    /// <summary>00750A70, from the packet 00737F00: the music hears of the sector, and it has its own sounds.</summary>
    public void EnterSectorSounds(int sector) => SectorSounds1330 = EnbSectorAmbient.Enter(Music132C, SectorSounds1330, sector);

    /// <summary>0074489A..00744A43: from where the player hears (0043FA20), the music by the place (0074BFB0), the sounds of the sector by the height (0043C660), the frame of the engine
    /// (0043FAA0). While the loading map is shown (null, 007446FD..00744737) the music wanders, without a level, and the sounds of the sector end. A client without a sound library hears
    /// nothing; in retail there is none. In a station from its view's camera (+0x6C).</summary>
    protected virtual void UpdateSound(EnbRenderObjClass? from)
    {
        if (EnbWWAudio.Engine == null) return;
        if (from == null)
        {
            if (Music132C != null)
            {
                Music132C.Update(EnbMusicType.Wander, 0, 0, 8);
                EnbSoundLibrary.OnFrameUpdate(Options!);
            }

            SectorSounds1330?.Destroy();
            SectorSounds1330 = null;
            return;
        }

        var ear = ListenerOf(from);
        EnbSoundLibrary.SetListenerTransform(&ear);
        if (Music132C != null) EnbMusicByPlace.Update(Music132C, this, this);
        SectorSounds1330?.Update((int)FrameTime, ear.M34);
        EnbSoundLibrary.OnFrameUpdate(Options!);
    }
}
