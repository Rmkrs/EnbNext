using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// Not in the original client: what the music player of Next asks of the client's music. The pieces it wants wait and play where the client's own do, so there is always one music.
public sealed unsafe partial class EnbMusicManager
{
    /// <summary>The time in which a piece ends that the player passes over.</summary>
    internal const int PassedOverFade = 600;

    /// <summary>The longest fade of a piece the player asked for: it is there at once.</summary>
    internal const int AskedForFade = 1000;

    private EnbNextMusic? _own;
    private bool _asked;            // the next piece that begins was asked for
    private bool _listens;          // to a radio station
    private EnbAudibleSound* _station;
    private int _stationOf;         // the generation of its sound
    private uint _stationAt;

    /// <summary>The music player of Next; none, or one that nobody touches: the music is retail's.</summary>
    internal EnbNextMusic? Own
    {
        get => _own;
        set
        {
            if (_own == value) return;
            if (_own is not null) ForgetOwn();
            _own = value;
        }
    }

    // Its pieces go with it.
    private void ForgetOwn()
    {
        for (int i = 0; i < Types; i++) EnbMusicCategory.Clear(Category(i));
        if (_s->Alone != null && _s->Alone->Vt->GetState(_s->Alone) == 2) StopAlone();
        _asked = false;
        StopStation();
    }

    /// <summary>The sound of the station, not counted; null while there is none.</summary>
    internal EnbAudibleSound* StationSound => _station;

    private void StopStation()
    {
        _listens = false;
        if (_station == null) return;
        _station->Vt->Stop(_station, true);
        EnbHeapRefCountClass.ReleaseRef(&_station->Base.Counted);
        _station = null;
    }

    // In the frame before anything else. True: the player listens to a radio station. The music of the game is silent then, whatever happens, and goes on with another piece when he leaves the station.
    private bool PlaysStation(EnbNextMusic own)
    {
        if (own.Station is not { } now)
        {
            if (!_listens) return false;
            _listens = false;
            if (_station != null) PassOver(ref _station);
            (_s->NextTime, _s->IsOn) = (0, true);
            return false;
        }

        if (!_listens)
        {
            (_listens, _stationOf) = (true, 0);
            if (_s->CurrentType != -1 && Category(_s->CurrentType) is var category && category->Music != null) PassOverPiece(category);
        }

        if (_s->Alone != null) PassOver(ref _s->Alone);
        Change(-1);
        // One that has stopped plays what came of it.
        if (_station != null && now.State is not (EnbRadioState.Playing or EnbRadioState.Waiting)) PassOver(ref _station);
        if (now.State != EnbRadioState.Playing) return true;
        bool plays = _station != null && _station->Vt->IsPlaying(_station);
        uint time = EnbTimerOrigin.GetMilliseconds();
        if (now.Generation == _stationOf && (plays || time - _stationAt < 1000)) return true;
        if (_station != null) PassOver(ref _station);
        (_stationOf, _stationAt) = (now.Generation, time);
        fixed (byte* name = System.Text.Encoding.ASCII.GetBytes(EnbNextMusic.NameOf(now) + "\0")) _station = EnbWWAudioClass.CreateSoundEffect(EnbWWAudio.Engine, name);
        if (_station == null) return true;
        _station->Vt->SetSoundType(_station, 0);
        _station->Vt->SetLoopCount(_station, 0);
        _station->Vt->Play(_station, true);
        return true;
    }

    private static void PassOverPiece(EnbMusicCategory* category)
    {
        PassOver(ref category->Music);
        category->IsFadingOut = false;
        if (category->Queue.Count != 0 && category->Queue.Front.Count <= category->CurrentComponent) EnbMusicCategory.DropFirst(category);
    }

    /// <summary>What plays or is held, not counted; null for silence.</summary>
    internal EnbAudibleSound* Sound => _s->Alone != null ? _s->Alone : _s->CurrentType == -1 ? null : Category(_s->CurrentType)->Music;

    /// <summary>Milliseconds from its beginning. The client does not follow the place of a sound that plays for ever.</summary>
    internal static uint PlaceOf(EnbAudibleSound* sound)
    {
        uint place = sound->Vt->GetPlace(sound), duration = sound->Vt->GetDuration(sound);
        if (sound->Vt->GetLoopCount(sound) == 0 && sound->Vt->IsPlaying(sound)) place = EnbSoundClock.Now() - sound->StartTime;
        return duration == 0 ? place : place % duration;
    }

    // In the frame before anything else. True: the one theme that plays alone is held.
    private bool HoldsAlone(EnbNextMusic own)
    {
        if (_s->Alone == null) return false;
        var player = own.Player;
        if (player.Chosen is not null || player.Step > 0 || player.Step < 0 && own.HasPrevious && PlaceOf(_s->Alone) <= EnbNextMusic.BackToStart)
        {
            PassOver(ref _s->Alone);
            return false;
        }

        Move(own, _s->Alone);
        return Hold(player, _s->Alone);
    }

    // In the frame, when the kind is known. True: the music is held.
    private bool Obey(EnbNextMusic own, int type, int starbaseRace)
    {
        var player = own.Player;
        EnbMusicCategory* category = Category(type);
        if (own.TakeChanged()) Trim();
        if (category->Music != null && Move(own, category->Music)) category->IsFadingOut = false;
        bool next = player.Step > 0;
        var asked = player.Chosen ?? (player.Step < 0 ? own.TakePrevious() : null);
        (player.Chosen, player.Step) = (null, 0);
        if (next || asked is not null)
        {
            if (_s->WantedSector != -1) EnterSector();
            if (category->Music != null) PassOverPiece(category);
            if (asked is not null) EnbMusicCategory.AddFirst(category, own.ThemeOf(asked.Theme));
            else if (category->Queue.Count == 0) Fill(type, starbaseRace);
            (_s->NextTime, _s->IsOn, _asked) = (0, true, true);
        }

        return Hold(player, category->Music);
    }

    // The player moves within the piece, or goes back to its beginning. A piece that already fades out comes back.
    private static bool Move(EnbNextMusic own, EnbAudibleSound* sound)
    {
        var player = own.Player;
        double? to = player.Seek;
        player.Seek = null;
        if (player.Step < 0 && (!own.HasPrevious || PlaceOf(sound) > EnbNextMusic.BackToStart)) (to, player.Step) = (0, 0);
        if (to is not { } seconds) return false;
        uint duration = sound->Vt->GetDuration(sound);
        sound->Vt->SetPlace(sound, (uint)(Math.Clamp(seconds, 0, Math.Max(0, duration / 1000.0 - .5)) * 1000));
        if (sound->Fade != 2) return false;
        sound->Fade = 0;
        sound->Vt->SetVolume(sound, 1f);
        return true;
    }

    private static bool Hold(EnbMusicPlayer player, EnbAudibleSound* sound)
    {
        if (sound != null)
        {
            if (player.Paused && sound->Vt->IsPlaying(sound))
            {
                sound->Vt->Pause(sound);
                if (sound->Duration != 0) sound->Place %= sound->Duration;      // one that plays for ever
            }
            else if (!player.Paused && sound->Vt->GetState(sound) == 2) sound->Vt->Resume(sound);
        }

        return player.Paused;
    }

    // One that is held ends by it too.
    private static void PassOver(ref EnbAudibleSound* sound)
    {
        sound->Vt->FadeOut(sound, PassedOverFade);
        EnbHeapRefCountClass.ReleaseRef(&sound->Base.Counted);
        sound = null;
    }

    // Another choice of races, or other files of the player's: what plays ends, what waits is chosen anew.
    private void Trim()
    {
        for (int i = 0; i < Types; i++)
        {
            EnbMusicCategory* category = Category(i);
            if (category->Music == null) EnbMusicCategory.Clear(category);
            else EnbMusicCategory.DropAllButFirst(category);
        }
    }

    // A piece has begun.
    private void Began(EnbMusicCategory* category)
    {
        var component = (EnbMusicComponent*)category->Queue.Front.First[category->CurrentComponent - 1];
        if (_asked && component->FadeIn > AskedForFade) category->Music->Vt->FadeIn(category->Music, AskedForFade);
        _asked = false;
        _own!.Began(component->FileName);
    }
}
