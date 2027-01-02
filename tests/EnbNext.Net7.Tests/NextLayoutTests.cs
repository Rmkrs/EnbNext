using EnbNext.Assets;
using EnbNext.Presentation;
using Whole = EnbNext.Net7.Tests.EnbHostLoopTests.Client;

namespace EnbNext.Net7.Tests;

/// <summary>The profiles of the layout, in Next's file.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextLayoutTests : IDisposable
{
    private readonly string _root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "enb-layout-" + Guid.NewGuid().ToString("N"))).FullName;

    public void Dispose() => Directory.Delete(_root, true);

    private static readonly EnbUiPlacement s_space = new(.25, .1, 1.5), s_station = new(-.05, .2, .8), s_other = new(.4, .3, 1.25);

    // Two profiles, each with a place in space and in a station.
    private static (Guid First, Guid Second) Make(string file)
    {
        var today = new EnbUiLayoutProfiles(file);
        today.Begin();
        today.Create("One", false);
        today.Set(EnbUiGroup.DamageMeter, s_space);
        today.SetContext(true, new(1024, 768));
        today.Set(EnbUiGroup.DamageMeter, s_station);
        var first = today.Selected!.Id;
        today.Create("Two", false);
        today.SetContext(false, new(1024, 768));
        today.Set(EnbUiGroup.DamageMeter, s_other);
        today.SetOption("TargetFrame/Verbs=150", true);
        var second = today.Selected!.Id;
        Assert.True(today.Save(), today.Error);
        return (first, second);
    }

    private static void Turns(Whole client, int count = 3)
    {
        for (int i = 0; i < count; i++) Assert.True(client.Host.Turn());
    }

    /// <summary>The profile of the character moves and scales the parts, in space and in a station each by its own places, and what is clicked is where it is seen; another character's profile, or none, is his alone. Nothing of it writes a file.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheProfileOfTheCharacterHolds() => EnbHostLoopTests.Alone(server =>
    {
        string file = "";
        (Guid First, Guid Second) ids = default;
        using var client = new Whole(_root, server, before: client => ids = Make(file = Path.Combine(client.Folder, "ui-layouts.json")));
        byte[] before = File.ReadAllBytes(file);
        EnbCharacterInterfaceSettings.Load(0, 13547390629083873280, Path.Combine(client.Folder, "characters")).Save(false, false, ids.First); // the first of EnbLoginTaskTests.List
        client.Login();
        var session = client.Enter();
        session.IsLoading = false;
        session.ResetLoadedMap();
        session.MainView1354!.OrbitalSector = 1;
        if (session.PlayerObjectId == 0) session.PlayerObjectId = session.ShipObjectId = 9;
        if (session.GetPlayerObject() is null) session.AddGameObject(EnbClientGameObject.Create(session, 1, session.PlayerObjectId));
        session.SetMode(0);
        var (things, options) = (client.Own.Things!, client.Own.Options);
        Assert.Equal(EnbCharacterInterfaceSettings.PathFor(0, 13547390629083873280, client.Folder), EnbCharacterInterfaceSettings.PathFor(client.Host.Account, client.Host.Character, client.Folder));
        var layout = things.Desk.Layout!;
        Assert.Equal(ids.First, layout.Document.Selected);
        options.Keep(options.Kept with { Multibox = new(EnableDamageMeter: true, ShowDamageMeter: true) });
        Turns(client);
        var meter = (EnbOwnDamageMeter)typeof(EnbNextDamage).GetField("_window", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(things.Play.Damage)!;
        Assert.True(meter.IsOpen);
        void Stands(EnbUiPlacement at)
        {
            Assert.Equal(at, layout.Placement(EnbUiGroup.DamageMeter));
            var place = meter.Hits.First(static h => h.Part == EnbOwnDamageMeter.Direction).Bounds.Center;
            Assert.True(meter.Contains(at.Apply(place, things.Desk.Size)));
        }

        Assert.False(session.IsInAvatarPresentation);
        Assert.Equal(things.Desk.Size, layout.Size);
        Stands(s_space);
        var view = session.ActiveView1350;
        session.ActiveView1350 = session.CockpitView135C = new EnbPacketTestClient.Cockpit(); // the view of a station
        Assert.True(session.IsInAvatarPresentation);
        client.Own.Behind(client.Host.Kernel!);
        Stands(s_station);
        (session.ActiveView1350, session.CockpitView135C) = (view, null);
        client.Own.Behind(client.Host.Kernel!);
        Stands(s_space);

        // With the route planner changed the profile stays; and with another profile the planner.
        options.Keep(options.Kept with { RoutePlanner = true });
        Turns(client);
        Stands(s_space);
        client.Until(() => EnbCharacterInterfaceSettings.Load(client.Host.Account, client.Host.Character, Path.Combine(client.Folder, "characters")) is { RoutePlanner: true } now && now.LayoutProfile == ids.First, "both are in his file");
        client.Host.End();
        Assert.Equal(before, File.ReadAllBytes(file));
        Assert.DoesNotContain(client.Told, static line => line.Contains("profiles", StringComparison.Ordinal));
    });

    /// <summary>"Navigation and UI layout" is one set for all his characters: another client chooses a profile, and it holds here within a second; one that is not there is Default. The profile that is chosen here is in his file, and the planner stays.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AnotherClientChoosesForAll() => EnbHostLoopTests.Alone(server =>
    {
        (Guid First, Guid Second) ids = default;
        using var client = new Whole(_root, server, before: client =>
        {
            ids = Make(Path.Combine(client.Folder, "ui-layouts.json"));
            File.WriteAllText(Path.Combine(client.Folder, "settings-scopes.json"), "{\"Navigation\":true}");
        });
        client.Login();
        client.Enter();
        var layout = client.Own.Things!.Desk.Layout!;
        Assert.True(layout.Locked);
        string all = Path.Combine(client.Folder, "all-characters", "navigation.json");
        void Other(Guid profile)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(all)!);
            File.WriteAllText(all, "{\"RoutePlanner\":true,\"AutoPilot\":false,\"LayoutProfile\":\"" + profile + "\"}");
        }

        client.Own.Things.Desk.Look();
        int version = client.Own.Things.Desk.Version;
        Other(ids.Second);
        client.Until(() => layout.Document.Selected == ids.Second, "what the other client chose");
        client.Own.Things.Desk.Look();
        Assert.NotEqual(version, client.Own.Things.Desk.Version); // every window is laid out anew
        Assert.True(layout.Placement(EnbUiGroup.DamageMeter) == s_other && layout.Option("TargetFrame/Verbs=150"));
        Assert.True(client.Own.Options.Kept.RoutePlanner);
        Other(Guid.NewGuid());
        client.Until(() => layout.Locked, "Default");
        Assert.Equal(Guid.Empty, layout.Document.Selected);
        EnbCharacterInterfaceSettings His() => EnbCharacterInterfaceSettings.Load(client.Host.Account, client.Host.Character, Path.Combine(client.Folder, "characters"));
        Assert.NotEqual(Guid.Empty, His().LayoutProfile); // nobody wrote it

        // Chosen here, with what the editor uses.
        layout.Begin();
        layout.Select(ids.First);
        Assert.True(layout.Save(), layout.Error);
        client.Until(() => His().LayoutProfile == ids.First && His().RoutePlanner, "it is in his file");
        client.Until(() => File.ReadAllText(all).Contains(ids.First.ToString(), StringComparison.Ordinal), "and in the one for all");
        Assert.Equal(ids.Second, new EnbUiLayoutProfiles(Path.Combine(client.Folder, "ui-layouts.json")).Document.Selected); // the choice is the character's; what stood in the file stays

        // While he is at it nothing takes it away.
        Assert.True(client.Own.Things.Editor.Begin());
        layout.Set(EnbUiGroup.DamageMeter, s_station);
        Other(ids.Second);
        client.Until(() => client.Own.Options.Kept.RoutePlanner && His().LayoutProfile == ids.Second, "the other client again");
        Turns(client);
        Assert.True(layout.Editing && layout.Document.Selected == ids.First && layout.Placement(EnbUiGroup.DamageMeter) == s_station);
        Assert.Empty(client.Told); // nor does it fail at it
        client.Own.Things.Editor.Close();
        Turns(client);
        Assert.False(layout.Editing);
    });

    /// <summary>"Local" and the music stand at first beside the small buttons when those stand upright at the right edge, and not over them; and the edges that Edit mode draws go with them, with the mouse at rest.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheSmallButtonsUprightStayFree() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new Whole(_root, server, choices: new(ModernUi: true));
        EnbOwnThingsTests.Enters(client).SetMode(0);
        var things = client.Own.Things!;
        var (desk, modern) = (things.Desk, things.Modern!);
        if (!modern.Chat.Local.IsOpen) modern.Chat.Local.Toggle();
        modern.Music.Toggle();
        Turns(client);
        double edge = desk.Size.Width - 12 * desk.Unit;
        EnbOwnWindow[] windows = [modern.Chat.Local, modern.Music];
        Assert.All(windows, w => Assert.InRange(w.Bounds.Right, edge - 1, edge + 1));
        Assert.True(things.Editor.Begin());
        Turns(client);
        desk.Layout!.SetOption(EnbModernMeasures.MicroVerticalOption, true);
        Turns(client, 1);
        int drawn = things.Editor.Layouts;
        Turns(client, 1);
        Assert.Equal(drawn + 1, things.Editor.Layouts);
        Turns(client, 2);
        Assert.Equal(drawn + 1, things.Editor.Layouts);
        var buttons = desk.ButtonsAt!()!.Value;
        Assert.True(buttons.Height > buttons.Width);
        Assert.All(windows, w => Assert.True(w.Bounds.Right < buttons.X));
        things.Editor.Close();
        Turns(client);
    });

    /// <summary>A file that cannot be read: everything stands where it does by itself, the player's file stays as it is, and it is told.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AFileThatCannotBeReadStays() => EnbHostLoopTests.Alone(server =>
    {
        const string broken = "{\"Version\":1,\"Profiles\":[{";
        using var client = new Whole(_root, server, before: static client => File.WriteAllText(Path.Combine(client.Folder, "ui-layouts.json"), broken));
        client.Login();
        client.Enter();
        Assert.True(client.Own.Things!.Desk.Layout!.Locked);
        Assert.Contains(client.Told, static line => line.StartsWith("ui-layouts.json could not be read", StringComparison.Ordinal));
        client.Host.End();
        Assert.Equal(broken, File.ReadAllText(Path.Combine(client.Folder, "ui-layouts.json")));
    });
}
