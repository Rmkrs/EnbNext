using EnbNext.App;
using EnbNext.Engine;
using EnbNext.Presentation;
using EnbNext.RetailRender;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The catalogue of the items and the music player in the whole ported client, as the program makes it (<see cref="EnbHostProgram.Make"/>, <see cref="EnbOwnThings"/>).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextCatalogueAndMusicProgramTests : IDisposable
{
    private static readonly EnbQualityOfLifeOptions s_modern = new(ModernUi: true);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enb-items-music-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    internal static EnbOwnModern Enters(Whole client)
    {
        client.Login();
        var session = client.Enter();
        // The server of the tests tells of no sector: it is there, with his ship.
        session.IsLoading = false;
        session.ResetLoadedMap();
        session.MainView1354!.OrbitalSector = 1;
        if (session.PlayerObjectId == 0) session.PlayerObjectId = session.ShipObjectId = 9;
        if (session.GetPlayerObject() is null) session.AddGameObject(EnbClientGameObject.Create(session, 1, session.PlayerObjectId));
        session.SetMode(0); // space is shown: without a picture nothing is laid out
        client.Until(() => client.Own.Things?.Modern is not null, "the windows of the Modern UI");
        return client.Own.Things!.Modern!;
    }

    private static string Kept(Whole client) => File.ReadAllText(Path.Combine(client.Folder, "startup.json")).Replace(" ", "");

    /// <summary>The items are read when the window opens, and are there; its place and its size are kept.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheCatalogueOpensWithItsItems() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: s_modern);
        var modern = Enters(client);
        var items = modern.Items;
        Assert.False(items.IsOpen);
        Assert.False(client.Own.Things!.Play.Catalogue.IsReady);
        Assert.True(items.Toggle());
        client.Until(() => items.Found.Count > 0, "the items");
        Assert.True(client.Own.Things.Play.Catalogue.IsReady);
        Assert.Equal(client.Own.Things.Play.Catalogue.Count, items.Found.Count);
        Assert.Contains(items.Hits, static h => h.Part == EnbOwnCatalogueWindow.Row);
        var places = client.Own.Things.Desk.Places!;
        places.Moved("Items", new(.25, .125));
        places.Resized("Items", new(810, 530));
        Assert.Equal((new EnbUiPoint(.25, .125), new EnbUiPoint(810, 530)), (places.PlaceOf("Items"), places.SizeOf("Items")));
        client.Until(() => Kept(client).Contains("\"ModernItemsWidth\":810", StringComparison.Ordinal), "its size in startup.json");
        // Another sector is loaded: it goes, and does not come back by itself.
        client.Host.Session!.IsLoading = true;
        client.Until(() => !items.IsOpen, "the window goes");
        Assert.False(items.Toggle()); // nor when it is asked for meanwhile
        client.Host.Session.IsLoading = false;
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        Assert.False(items.IsOpen);
        Assert.True(items.Toggle());
        Assert.False(items.Toggle());
        Assert.True(client.Host.Turn());
        Assert.False(items.IsOpen);
        client.Host.End();
        Assert.Empty(client.Told);
    });

    /// <summary>The player's choices of the music reach startup.json; the folder of his own music is made with its two folders and shown; with the interface the window goes and stays closed, and the choices stay.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheMusicKeepsItsChoices() => EnbHostLoopTests.Alone(server =>
    {
        List<string> shown = [];
        using var client = new Whole(_root, server, choices: s_modern) { OnShowFolder = shown.Add };
        var modern = Enters(client);
        var player = client.Own.Things!.Play.Music.Player;
        Assert.Equal((true, 0), (player.CombatMusic, player.Races));
        var music = modern.Music;
        Assert.True(music.Toggle());
        for (int i = 0; i < 3; i++) Assert.True(client.Host.Turn());
        Assert.True(music.IsOpen);

        player.CombatMusic = false;
        player.ToggleRace(2);
        int races = player.Races;
        Assert.NotEqual(0, races);
        music.ChoiceChanged!();
        Assert.Equal((false, races), (client.Host.Window.Preferences.MusicCombat, client.Host.Window.Preferences.MusicRaces));
        client.Until(() => Kept(client) is var kept && kept.Contains("\"MusicCombat\":false", StringComparison.Ordinal) && kept.Contains("\"MusicRaces\":" + races, StringComparison.Ordinal), "the choices in startup.json");

        string folder = Path.Combine(client.Folder, "music");
        Assert.Equal(folder, player.Folder);
        Assert.False(Directory.Exists(Path.Combine(folder, "Combat")));
        music.OpenFolder!(player.Folder);
        Assert.Equal([folder], shown);
        Assert.True(Directory.Exists(Path.Combine(folder, "Combat")) && Directory.Exists(Path.Combine(folder, "Planet")));

        client.Host.Session!.IsLoading = true;
        client.Until(() => !music.IsOpen, "the window goes with the sector");
        Assert.False(music.Toggle());
        client.Host.Session.IsLoading = false;
        Assert.True(client.Host.Turn());
        Assert.False(music.IsOpen);
        Assert.True(music.Toggle() && modern.Items.Toggle());
        client.Host.Window.Change(static p => p with { QualityOfLife = s_modern with { ModernUi = false } });
        client.Until(() => client.Own.Things.Modern is null, "retail's interface");
        Assert.False(music.IsOpen || modern.Items.IsOpen);
        client.Host.Window.Change(static p => p with { QualityOfLife = s_modern });
        client.Until(() => client.Own.Things.Modern is not null, "Next's interface");
        Assert.False(client.Own.Things.Modern!.Music.IsOpen);
        Assert.Equal((false, races), (player.CombatMusic, player.Races));

        // What cannot be shown is told, without the words of the fault.
        Assert.Empty(client.Told);
        client.OnShowFolder = static _ => throw new IOException("madeup");
        client.Own.Things.Modern.Music.OpenFolder!(player.Folder);
        string told = Assert.Single(client.Told);
        Assert.Contains("music", told);
        Assert.DoesNotContain("madeup", told);
    });

    /// <summary>What was kept is there from the first moment of a session.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheNextSessionHasTheChoices() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, before: static c => c.Host.Window.Change(static p => p with { MusicCombat = false, MusicRaces = 5 }), choices: s_modern);
        Enters(client);
        var player = client.Own.Things!.Play.Music.Player;
        Assert.Equal((false, 5), (player.CombatMusic, player.Races));
    });
}
