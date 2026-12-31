using EnbNext.Net7.Retail;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the choice of the music reads of the sclient beside its base <see cref="EnbClientBase"/>. A sclient that has a part yet answers for it; the rest is as
/// if it were not there.</summary>
public interface IEnbMusicPlace
{
    /// <summary>+0x136C: 0 in space, 1 and 5 on land, 6 silence.</summary>
    int Mode => 0;
    /// <summary>+0x1C of the camera +0x12A8 (0079B630 asks for 6, 0079B650 for 3); null without a camera.</summary>
    int? CameraState => null;
    /// <summary>The view +0x1350 is there and is +0x135C: a starbase is shown.</summary>
    bool ShowsStarbase => false;
    /// <summary>+0x18 of what the view +0x135C has at +0x1B4, the race of the starbase; null when it has none there. The sclient has it.</summary>
    int? StarbaseRace => null;
    /// <summary>+0x10 of the data (+0xF8) of the avatar that the map +0x1394 has for the player's object id +0x112C; null when it has none.</summary>
    int? PlayerRace => null;
}

/// <summary>UpdateGameplayMusicContext 0074BFB0 (raw, whole), in every frame of the sclient: which music goes with where the player is.</summary>
public static unsafe class EnbMusicByPlace
{
    private const uint AuxDataText = 0x00B9A2C4, SClientFile = 0x00B98684;
    private const int AnyRace = 8;

    /// <summary>The kind for the place, or combat, whatever the place, while an object attacks the player. Nothing happens before the player has an avatar. The level is the
    /// sum of the three. A "MusicID" that the last update brought plays alone.
    /// <para>Not as in retail: a level that is not valid counts 0, and so do all three without the player's data (reported, 0x1057); retail reads them through
    /// null.</para></summary>
    public static void Update(EnbMusicManager music, EnbClientBase client, IEnbMusicPlace place)
    {
        int starbase = AnyRace;
        EnbMusicType kind = Choose(place, ref starbase);
        // Not in the original client: the player may keep combat out of the music (EnbMusicPlayer.CombatMusic).
        for (var node = music.Own is { Player.CombatMusic: false } ? null : client.GameObjects.First; node is not null; node = EnbClientRegistry<EnbClientGameObject>.Next(node))
        {
            if (node.NodeObject!.Relationship.IsAttacking == 0) continue;
            kind = EnbMusicType.Combat;
            break;
        }
        if (place.PlayerRace is not { } race) return;
        var player = (EnbLocalPlayerAuxData*)client.LocalPlayer.Player;
        if (player == null) EnbRetailReport.ReportAssertionFailure(AuxDataText, SClientFile, 0x1057);
        int level = player == null ? 0 : Valid(&player->RPGInfo.CombatLevel) + Valid(&player->RPGInfo.TradeLevel) + Valid(&player->RPGInfo.ExploreLevel);
        music.Update(kind, level, race, starbase);
        if (player != null && player->MusicID.Property.State > 1) music.PlayAlone(player->MusicID.Value);
    }

    private static EnbMusicType Choose(IEnbMusicPlace place, ref int starbase)
    {
        int mode = place.Mode;
        if (mode == 6) return EnbMusicType.None;
        int? camera = place.CameraState;
        if (camera == 6) return EnbMusicType.None;
        if (camera == 3) return EnbMusicType.Stargate;
        if (place.ShowsStarbase)
        {
            if (place.StarbaseRace is { } race) starbase = race > 2 ? AnyRace : race;
            return EnbMusicType.Starbase;
        }
        return mode is 1 or 5 ? EnbMusicType.Planet : EnbMusicType.Wander;
    }

    private static int Valid(EnbAuxDataValue<int>* level) => level->Property.State != 0 ? level->Value : 0;
}
