using System.Numerics;
using System.Reflection;
using EnbNext.Net7.Retail;
using EnbNext.Presentation;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Placed = EnbNext.Net7.Tests.EnbTargetReticleTests.Placed;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using Seen = EnbNext.Net7.Tests.EnbGutterRadarTests.Seen;

namespace EnbNext.Net7.Tests;

/// <summary>Labels, icons, the strip and wrecks on the ported radar beside the earlier client's (EnbGutterUi): the same objects before the same camera, the same options, the same mouse.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextLabelsTests : IDisposable
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;

    public void Dispose()
    {
        EnbInputHandlers.Mouse = _mouse;
        EnbTimerOrigin.Reset();
        EnbPlayerRelationship.Forget();
    }

    /// <summary>An object as both are told of it; the camera is at 0, 0, 0 and looks along -z, and 100 away the picture is 100 wide.</summary>
    private sealed record Thing(uint Id, byte Type, float X, float Y, string Name, EnbReaction Reaction = EnbReaction.Shun, int Level = 0, bool Attacks = false, bool Navigation = false, string Guild = "", float? Shield = null, float Z = -100, bool Beacon = false);

    // None is new between 0.4 and 0.5 of the picture: there the side a label begins on is retail's (007B63C0), and the earlier client's takes the other one.
    private static readonly Thing[] s_things =
    [
        new(20, 0, 20, 10, "Red Dragon", EnbReaction.KillOnSight, 12), new(21, 0, -20, 15, "Hauler", EnbReaction.Friendly, 3), new(22, 1, -30, -20, "Glenn", Level: 50, Guild: "Progen", Shield: .806f),
        new(23, 1, 25, -30, "Tester", Shield: .5f), new(24, 0xB, 5, 35, "Jupiter Gate", Navigation: true), new(25, 3, -12, -35, "Jupiter", Navigation: true), new(26, 0x26, 40, -5, "Asteroid"),
        new(27, 4, -42, 12, "Crate"), new(28, 0x19, 33, 33, "Corpse of a Drone"), new(29, 0, 10, -12, "Attacker", EnbReaction.KillOnSight, 11, Attacks: true), new(30, 0, 300, 120, "At the edge", EnbReaction.Shun, 7),
        new(31, 0x23, -35, 38, "Drone"), new(32, 1, -300, 120, "Far player", Level: 8), new(33, 0, 20, 5, "Behind", EnbReaction.Friendly, 9, Z: 100), new(34, 0, -15, 22, "Shunned", EnbReaction.Shun), new(35, 0x25, 13, 27, "Nav Alpha", Navigation: true),
    ];

    private sealed class Pair : IDisposable
    {
        public readonly Seen Seen;
        public readonly EnbRadarSystem Radar;
        public readonly EnbNextLabels Labels = new();
        public uint Time;
        public bool SkipsCorpses;
        public uint? Target;
        private const int Wide = 1024, High = 768;
        private Vector2? _mouse;

        public EnbSClient Client => Seen.World.Client;

        public Pair(Rig rig, Thing[] things)
        {
            EnbTimerOrigin.Reset(() => Time);
            EnbTimerOrigin.GetMilliseconds();
            Seen = new(rig, new EnbSClient());
            Radar = new(Client);
            Client.OwnLabels = Labels;
            PutMouse(null);
            // The earlier client's camera looks along its own x, its left is y and its up is z.
            var looks = Quaternion.CreateFromRotationMatrix(new(0, 0, -1, 0, -1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1));
            float mine = Client.GetPlayerObject()!.GetDistanceRadius();
            foreach (var thing in things) Add(thing);
        }

        private void Add(Thing thing)
        {
            Vector3 place = new(thing.X, thing.Y, thing.Z);
            var obj = new Placed(Client, thing.Type, thing.Id, place, 2);
            Client.AddGameObject(obj);
            bool isNamed = obj.FindAuxDataTextForTests() != null;
            if (isNamed) NextOwnWorld.Name(obj, thing.Name);
            obj.SetRelationship(new() { Reaction = thing.Reaction, IsAttacking = thing.Attacks ? (byte)1 : (byte)0 });
            if (thing.Type == 0x25) (((EnbDecorationAuxData*)obj.AuxDataTree)->AppearsInRadar.Value, ((EnbDecorationAuxData*)obj.AuxDataTree)->RadarRange.Value) = (1, 1000);
            if (thing.Navigation) EnbNavigationData.ApplyPacket(EnbNavigationData.FindOrCreate(obj.Address, true), 1e6f, 1, 1, 0);
            if (thing.Type < 2)
            {
                var ship = (EnbShipAuxData*)obj.AuxDataTree;
                NextOwnWorld.Set(&ship->CombatLevel, thing.Level);
                if (thing.Guild.Length > 0)
                {
                    EnbRuntimeHeap.Free(ship->GuildName.Value);
                    fixed (byte* bytes = System.Text.Encoding.Latin1.GetBytes(thing.Guild + "\0")) ship->GuildName.Value = EnbRuntimeHeap.StrDup(bytes);
                    ship->GuildName.Property.State = 1;
                    (ship->GuildRank.Value, ship->GuildRank.Property.State) = (0, 1);
                    (ship->OtherGuildTagColor.Value, ship->OtherGuildTagColor.Property.State) = (new() { X = .1f, Y = .2f, Z = .3f }, 1);
                }

                if (thing.Shield is { } shield) SetShield(obj, shield);
            }

            Seen.World.Rig.Said.Clear();
        }

        public static void SetShield(EnbClientGameObject obj, float part)
        {
            EnbAuxDataName name = default;
            name.Construct(EnbAuxDataNames.ShieldPercent);
            var shield = EnbAuxDataTrees.FindInterpolated(obj.AuxDataTree, &name);
            Assert.True(shield != null);
            (shield->LastValue, shield->Ended, shield->Object.Property.State, shield->LastTime) = (part, true, 1, 0);
        }

        public EnbClientGameObject Find(uint id) => Client.FindClientObjectByObjectId(id)!;
        public EnbGutterData? Here(uint id) => EnbGutterData.FindOrCreate(Find(id), false);

        public void PutMouse(Vector2? at)
        {
            _mouse = at;
            var place = at ?? new(.5f, .02f);
            EnbInputHandlers.Mouse = new EnbInterfaceTextTestSetup.Pointer(place.X, place.Y);
            Seen.Mouse.Update();
        }

        public void SetTarget(uint? id)
        {
            Target = id;
            Radar.SetTarget(id is { } some ? Find(some) : null);
        }

        /// <summary>The same options for both, as SdlApplication gives them to the earlier client's.</summary>
        public void Set(bool always, int kinds = EnbObjectLabels.All, bool modern = false, bool strip = false, int icons = 0, bool corpses = false)
        {
            (Labels.AlwaysShown, Labels.Kinds, Labels.IsModern, Labels.HidesStrip, Labels.HiddenIcons, Labels.HidesCorpses) = (always, kinds, modern, strip, icons, corpses);
            SkipsCorpses = modern && corpses;
        }

        public void Here()
        {
            Client.FrameTime = Time + 5000;
            Radar.Refresh(Seen.Radar, null, Seen.World.Scene);
        }

        /// <summary>Some frames of both; the time stands still in the last ones.</summary>
        public void Pass(uint time)
        {
            Time = time;
            for (int i = 0; i < 3; i++)
            {
                Here();
            }
        }

        public void Dispose()
        {
            Client.OwnLabels = null;
            Radar.Destroy();
            Seen.Dispose();
        }
    }

    private static string TextOf(EnbInterfaceTextElementRenderObj? text) => text is null || text.PeekScene() is null || text.Byte300 == 0 ? "" : System.Text.Encoding.Latin1.GetString(text.Text.Text);

    /// <summary>For each object: the icon, and of the label its texts, their colours, the side it is on and how large its name is.</summary>
    private static int Same(Pair both, string what)
    {
        int labels = 0;
        foreach (var thing in s_things)
        {
            var here = both.Here(thing.Id);
            string of = what + ": " + thing.Name;
            bool isUnder = both.Radar.UnderMouse?.ObjectId == thing.Id;
            NextFixed.Is(isUnder);
            var reticle = isUnder ? both.Seen.Radar.Mouse0C.Text3C : null;
            if (here?.Name1C?.PeekScene() is null) continue;
            NextFixed.Is(of, TextOf(here.OwnDistance), TextOf(reticle), TextOf(here.Name1C), TextOf(here.Guild20), here.Name1C.Colour494, here.Guild20?.Colour494, here.Name1C.Transform.M11, here.Name1C.Style.Dword2C, here.Name1C.Style.Dword30);
            labels++;
            Assert.True(TextOf(here.OwnDistance).Length == 0 || TextOf(reticle).Length == 0, of + ": twice");
            var name = here.Name1C;
            Assert.Equal(name.Transform.M11, name.Transform.M22);
            if (TextOf(here.OwnDistance).Length > 0) Assert.Equal((name.Style.Dword2C, name.Style.Dword30, name.GetStaticSortLevel()), (here.OwnDistance!.Style.Dword2C, here.OwnDistance.Style.Dword30, here.OwnDistance.GetStaticSortLevel()));
        }

        // The corners round the target.
        var target = both.Seen.Radar.Target08;
        NextFixed.Is(what, (what, target.Object40 is not null && target.Model08!.PeekScene() is not null));
        return labels;
    }

    private static readonly uint[] s_times = [500, 1500, 1800, 2700];

    [InstalledRetailFact(windowsOnly: true)]
    public void TheLabelsAreAsToday() => Rig.With(rig =>
    {
        using var both = new Pair(rig, s_things);
        foreach (bool modern in new[] { false, true })
        {
            both.Set(true, modern: modern);
            foreach (uint time in s_times)
            {
                both.Pass(time);
                Assert.Equal(13, Same(both, $"all {modern} {time}"));
            }

            for (int kind = 0; kind < EnbObjectLabels.Count; kind++)
            {
                both.Set(true, 1 << kind, modern);
                both.Pass(900);
                int count = Same(both, $"{EnbObjectLabels.Names[kind]} {modern}");
                if (kind is EnbObjectLabels.Hostiles or EnbObjectLabels.Players) Assert.Equal(kind == EnbObjectLabels.Players ? 2 : 4, count); // the players in the picture always
                both.Set(true, ~(1 << kind) & EnbObjectLabels.All, modern);
                both.Pass(950);
                Same(both, $"without {EnbObjectLabels.Names[kind]} {modern}");
            }

            // One that is target, in sight, at the edge and behind; and the mouse on each.
            both.Set(true, modern: modern);
            foreach (uint id in new uint[] { 20, 22, 29, 30, 33 })
            {
                both.SetTarget(id);
                foreach (uint time in s_times)
                {
                    both.Pass(time);
                    Same(both, $"target {id} {modern} {time}");
                }
            }

            both.SetTarget(null);
            foreach (int kinds in new[] { EnbObjectLabels.All, 0, 1 << EnbObjectLabels.Npcs })
            {
                both.Set(true, kinds, modern);
                foreach (var thing in s_things)
                {
                    if (both.Here(thing.Id) is not { } marker) continue;
                    both.PutMouse(new(marker.MapPositionX, marker.MapPositionY));
                    both.Pass(400);
                    Assert.Equal(thing.Id, both.Radar.UnderMouse?.ObjectId);
                    Same(both, $"mouse on {thing.Id}, {kinds} {modern}");
                }

                both.PutMouse(null);
                both.Pass(410);
                Same(both, "off");
            }
        }
    });

    /// <summary>Who speaks has dots for a name, in a colour of his own; and a new name comes at once, whether the level is known or not.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoSpeaksHasDots() => Rig.With(rig =>
    {
        using var both = new Pair(rig, s_things);
        both.Set(true);
        both.Pass(100);
        both.Find(20).StartTime174(new(.2f, .7f, .9f));
        both.Pass(110);
        Same(both, "speaks");
        NextFixed.Is(TextOf(both.Here(20)!.Name1C));
        typeof(EnbClientGameObject).GetProperty("TimeLeft174")!.SetValue(both.Find(20), 0f);
        both.Pass(120);
        Same(both, "is silent");
        ((EnbShipAuxData*)both.Find(20).AuxDataTree)->CombatLevel.Value = 13;
        both.Here();
        Assert.Equal("13  Red Dragon", TextOf(both.Here(20)!.Name1C));
        NextOwnWorld.Name(both.Find(20), "Blue Dragon");
        ((EnbShipAuxData*)both.Find(20).AuxDataTree)->Name.Property.State = 2;
        both.Here();
        Assert.Equal("13  Blue Dragon", TextOf(both.Here(20)!.Name1C));
    });

    /// <summary>Under the mouse alone, without a label that stays, the text is retail's, which has the shield of any ship.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void UnderTheMouseTheDistanceIsRetails() => Rig.With(rig =>
    {
        using var both = new Pair(rig, s_things);
        Pair.SetShield(both.Find(20), .5f);
        both.Set(true, 0);
        both.Pass(100);
        both.PutMouse(new(both.Here(20)!.MapPositionX, both.Here(20)!.MapPositionY));
        both.Pass(110);
        Assert.Equal(("0.10k (50%)", ""), (TextOf(both.Seen.Radar.Mouse0C.Text3C), TextOf(both.Here(20)!.OwnDistance)));
        both.Set(true);
        both.Pass(120);
        Assert.Equal(("", "0.10k"), (TextOf(both.Seen.Radar.Mouse0C.Text3C), TextOf(both.Here(20)!.OwnDistance)));
    });

    /// <summary>The mouse has a picture, beside which retail puts the name of what is under it; a label that stays does not go there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ALabelThatStaysDoesNotGoToTheMouse() => Rig.With(rig =>
    {
        using var both = new Pair(rig, s_things);
        EnbMousePictures.Acquire();
        both.Seen.Mouse.SetPicture00515120(EnbMousePictures.Talk);
        (Vector3 At, Vector3 Beside, Vector3 Distance) Places(bool stays)
        {
            both.Set(true, stays ? EnbObjectLabels.All : 0);
            both.Pass(400);
            var here = both.Here(20)!;
            Vector3 name = new(here.Name1C!.Transform.M14, here.Name1C.Transform.M24, 0);
            return (name, here.Name1C.Position47C, here.OwnDistance is { } far ? new(far.Transform.M14, far.Transform.M24, 0) : default);
        }

        both.Pass(400);
        var before = Places(true);
        both.PutMouse(new(both.Here(20)!.MapPositionX, both.Here(20)!.MapPositionY));
        both.Pass(400);
        Assert.Equal(20u, both.Radar.UnderMouse?.ObjectId);
        Assert.Equal(before, Places(true));
        Assert.NotEqual(before.Beside, Places(false).Beside);
        both.PutMouse(null);
        both.Pass(400);
        both.Seen.Mouse.Destroy();
        EnbMousePictures.Release();
    });

    /// <summary>How far it is, is written five times a second.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheDistanceIsWrittenFiveTimesASecond() => Rig.With(rig =>
    {
        using var both = new Pair(rig, [new(20, 0, 20, 10, "Red Dragon")]);
        both.Set(true);
        both.Pass(1000);
        string before = TextOf(both.Here(20)!.OwnDistance);
        ((Placed)both.Find(20)).At = new(40, 20, -200);
        both.Pass(1199);
        Assert.Equal(before, TextOf(both.Here(20)!.OwnDistance));
        both.Pass(1200);
        Assert.Equal("0.10k", before);
        Assert.Equal("0.20k", TextOf(both.Here(20)!.OwnDistance));
        // Nearer than 1 there is nothing to say.
        ((Placed)both.Find(20)).At = new(0, 0, -3);
        ((Placed)both.Find(20)).Wide = 3;
        both.Pass(1500);
        Assert.False(both.Here(20)!.TellsDistance);
    });

    private sealed class Whole : EnbSClient
    {
        public void Radar() => UpdateStation();
    }

    /// <summary>The ported client itself: the strip of its cockpit, a wreck and the label of a ship follow the options of who flies along, those of the Modern UI only while that is open.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientItselfDoesIt()
    {
        using var globals = new NextModernChatTests();
        using var around = new EnbSClientSequenceTests();
        EnbSClientSequenceTests.With(rig =>
        {
            var client = (Whole)EnbSClientSequenceTests.Start(rig, new Whole());
            var desk = new EnbOwnDesk(rig.Assets.Dx8!);
            var chat = new EnbOwnChat(desk, new EnbModernChatStore(), client);
            var play = new EnbNextPlay(client);
            try
            {
                client.IsLoading = false;
                client.SetMode(0);
                EnbInputHandlers.Mouse = new NextModernChatTests.Mouse();
                void Pass()
                {
                    for (int i = 0; i < 3; i++)
                    {
                        EnbOwnInterface.Draw(null!);
                        client.Radar();
                        client.MainView1354!.RefreshRadar(null);
                        EnbSClientSequenceTests.Run(client, rig, 1);
                    }

                    NextModernChatTests.NoFault();
                }

                client.PlayerObjectId = client.ShipObjectId = 9;
                client.LocalPlayer.Initialize(9);
                ((EnbLocalPlayerAuxData*)client.LocalPlayer.Player)->GroupInfo.Object.Property.State = 1;
                client.AddGameObject(new Placed(client, 1, 9, Vector3.Zero, 5));
                var wreck = new Placed(client, 0x19, 501, new Vector3(0, 0, 50), 5);
                client.AddGameObject(wreck);
                var model = rig.Assets.CreateRenderObj("hud01a")!;
                wreck.SetRenderObj(model, 0, 1f);
                model.ReleaseRef();
                var cockpit = (EnbCockpitWindow)client.MainView1354!.Interface1D0!;
                Pass();
                Assert.False(wreck.RenderObject!.IsHidden() || cockpit.GutterB0!.IsHidden());
                (play.Labels.HidesStrip, play.Labels.HidesCorpses) = (true, true);
                Pass();
                Assert.False(play.Labels.IsModern || wreck.RenderObject.IsHidden() || cockpit.GutterB0.IsHidden());
                chat.Open();
                Pass();
                Assert.True(play.Labels.IsModern && wreck.RenderObject.IsHidden() && cockpit.GutterB0.IsHidden());
                chat.Close();
                Pass();
                Assert.False(play.Labels.IsModern || wreck.RenderObject.IsHidden() || cockpit.GutterB0.IsHidden());
            }
            finally
            {
                play.Leave();
                chat.Dispose();
                desk.Dispose();
                EnbSClientSequenceTests.End(client);
            }
        });
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void IconsAndTheStripGoAsToday() => Rig.With(rig =>
    {
        using var both = new Pair(rig, s_things);
        both.Set(true, modern: true, icons: EnbObjectLabels.All);
        both.Pass(300);
        Same(both, "no icons");
        Assert.Equal(3, s_things.Count(t => both.Here(t.Id)!.IconRenderObject!.IsNotHiddenAtAll()));
        // Its icon is no box for the mouse any more.
        var marker = both.Here(20)!;
        both.PutMouse(new(marker.MapPositionX + .003f, marker.MapPositionY - .003f)); // the middle of the icon lies just where the object itself begins
        both.Set(true, modern: true, icons: 1 << EnbObjectLabels.Hostiles);
        both.Pass(310);
        both.Pass(320);
        Same(both, "the mouse where an icon was");
        Assert.Null(both.Radar.UnderMouse);
        both.Set(true, 1 << EnbObjectLabels.Npcs, true, icons: EnbObjectLabels.All);
        both.PutMouse(null);
        both.Pass(330);
        Same(both, "only with a label");
        // Not without the Modern UI.
        both.Set(true, icons: EnbObjectLabels.All, strip: true, corpses: true);
        both.Pass(340);
        Same(both, "today's own interface");
        both.Set(false, modern: true, strip: true);
        foreach (uint? target in new uint?[] { null, 30, 33, 20 })
        {
            both.SetTarget(target);
            both.Pass(350);
            Same(both, "no strip, target " + target);
            var edge = both.Here(30)!;
            both.PutMouse(new(edge.MapPositionX, edge.MapPositionY));
            both.Pass(360);
            Same(both, "no strip, the mouse at the edge, target " + target);
            Assert.Null(both.Radar.UnderMouse);
            both.PutMouse(null);
        }

        // In the very frame in which it goes, with the corners round what was under the mouse.
        both.SetTarget(null);
        both.Set(false, modern: true);
        var last = both.Here(30)!;
        both.PutMouse(new(last.MapPositionX, last.MapPositionY));
        both.Pass(365);
        Assert.NotNull(both.Seen.Radar.Mouse0C.Model08!.PeekScene());
        both.Set(false, modern: true, strip: true);
        both.Here();
        Assert.True(both.Seen.Radar.Mouse0C.Model08.PeekScene() is null && both.Seen.Radar.Mouse0C.Text3C!.PeekScene() is null);
        both.PutMouse(null);
        both.SetTarget(30);
        both.Set(false, modern: true);
        both.Pass(370);
        Same(both, "the strip again");
        Assert.NotNull(both.Seen.Radar.Target08.Model08!.PeekScene());
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AWreckIsNotSeen() => Rig.With(rig =>
    {
        using var both = new Pair(rig, s_things);
        var wreck = both.Find(28);
        EnbRenderObjClass Give()
        {
            var made = rig.Assets.CreateRenderObj("hud01a")!;
            wreck.SetRenderObj(made, 0, 1f);
            made.ReleaseRef();
            return made;
        }

        var model = Give();
        both.Set(false, modern: true);
        both.Pass(100);
        Same(both, "there");
        both.Set(false, modern: true, corpses: true);
        both.SetTarget(28);
        both.Pass(110);
        Same(both, "away");
        Assert.True(model.IsHidden() && !both.Find(20).IsHiddenByNext);
        // Another model of it is not seen either.
        var other = Give();
        both.Pass(120);
        Assert.True(other.IsHidden());
        both.Set(false, corpses: true);
        both.Pass(130);
        Assert.False(other.IsHidden());
        Same(both, "there again");
    });

    /// <summary>Who cannot mine does not see what can be mined, when he wants it so: no model, no icon, no label, and the mouse does not find it. It can be his target all the same.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AHarvestableIsNotSeenByWhoCannotMine() => Rig.With(rig =>
    {
        using var both = new Pair(rig, s_things);
        var rock = both.Find(26);
        var model = rig.Assets.CreateRenderObj("hud01a")!;
        rock.SetRenderObj(model, 0, 1f);
        model.ReleaseRef();
        bool Seen(bool modern, bool hides, bool mines)
        {
            both.Set(true, modern: modern);
            (both.Labels.HidesHarvestables, both.Labels.CanMine) = (hides, mines);
            both.Pass(both.Time + 10);
            bool shown = both.Here(26)?.Name1C?.PeekScene() is not null;
            Assert.Equal(shown, !rock.RenderObject!.IsHidden());
            Assert.True(both.Here(28)?.Name1C?.PeekScene() is not null && both.Here(20)?.Name1C?.PeekScene() is not null);
            return shown;
        }

        Assert.True(Seen(true, false, false));
        var at = both.Here(26)!;
        both.PutMouse(new(at.MapPositionX, at.MapPositionY));
        Assert.True(Seen(true, true, true));
        Assert.Equal(26u, both.Radar.UnderMouse?.ObjectId);
        Assert.False(Seen(true, true, false));
        Assert.NotEqual(26u, both.Radar.UnderMouse?.ObjectId ?? 0);
        both.SetTarget(26);
        Assert.False(Seen(true, true, false));
        Assert.Equal(26u, both.Radar.Target?.ObjectId);
        Assert.True(Seen(false, true, false)); // the Modern UI's alone
        Assert.False(Seen(true, true, false));
        Assert.True(Seen(true, true, true)); // he has learned it
    });

    /// <summary>What cannot be mined and is not seen in space is not in the list "Local" either, and no target key comes to it; the target itself stays in the list. A wreck stays in both.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AHiddenHarvestableIsInNoList() => Rig.With(rig =>
    {
        using var both = new Pair(rig, s_things);
        var view = both.Client.MainView1354!;
        var saved = view.Interface1D0;
        var cockpit = new NextOwnWorld.Cockpit();
        view.Interface1D0 = cockpit;
        var local = new EnbOwnContacts(both.Client);
        var keys = new EnbTargeting(both.Client);
        (bool Local, bool Keys) Listed(uint id)
        {
            local.Read();
            bool found = false;
            EnbClientGameObject? at = null;
            for (int i = 0; i < 40; i++) found |= (at = keys.FindNext(at))?.ObjectId == id;
            return (local.Find(id) is not null, found);
        }

        both.Set(true, modern: true, corpses: true);
        foreach (bool hides in new[] { false, true })
            foreach (bool mines in new[] { false, true })
            {
                (both.Labels.HidesHarvestables, both.Labels.CanMine) = (hides, mines);
                bool there = !hides || mines;
                Assert.Equal((there, there), Listed(26));
                Assert.Equal((true, true), Listed(28));
            }

        both.Labels.CanMine = false;
        cockpit.ShownTarget = both.Find(26);
        Assert.Equal((true, false), Listed(26));
        both.Labels.IsModern = false;
        Assert.Equal((true, true), Listed(26));
        view.Interface1D0 = saved;
    });

    /// <summary>What burns at a wreck that is not seen is not seen either, also when it begins there meanwhile; and it is there again with it, as long as its time is not over. In the client itself. (The earlier client's draws it.)</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatBurnsAtAWreckGoesWithIt()
    {
        using var around = new EnbSClientSequenceTests();
        EnbSClientSequenceTests.With(rig =>
        {
            var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
            try
            {
                client.IsLoading = false;
                foreach (var (type, id) in new (byte, uint)[] { (1, 9), (0x19, 28), (0, 20) })
                {
                    var obj = new Placed(client, type, id, new(id, 10, -100), 2);
                    client.AddGameObject(obj);
                    var model = rig.Assets.CreateRenderObj("hud01a")!;
                    obj.SetRenderObj(model, 0, 1f);
                    model.ReleaseRef();
                }

                client.ShipObjectId = 9;
                var labels = client.OwnLabels = new() { IsModern = true };
                client.SetMode(0);
                EnbSClientSequenceTests.Run(client, rig, 2);
                // SClientRunFrame 00742B60 looks at all objects for the radar in each frame (00512A00).
                void Frames(int count)
                {
                    for (int i = 0; i < count; i++)
                    {
                        EnbSClientSequenceTests.Run(client, rig, 1);
                        client.MainView1354!.RefreshRadar(null);
                    }
                }

                uint next = 1000;
                EnbRenderObjClass Burn(uint at, bool between, uint milliseconds = uint.MaxValue)
                {
                    var shown = rig.Assets.CreateRenderObj("hud01a")!;
                    EnbEffectBase effect;
                    if (between)
                    {
                        var two = new EnbRenderObjectEffect(client, next++, client.FrameTime, milliseconds, 0, shown);
                        two.SetSourceObjectId(at);
                        two.SetTargetObjectId(9);
                        effect = two;
                    }
                    else
                    {
                        var one = new EnbRObjEffect(client, next++, client.FrameTime, milliseconds, 0, shown);
                        one.SetSourceObjectId(at);
                        effect = one;
                    }

                    ((EnbNext.Engine.Packets.IEnbPacketSClient)client).AddEffect(effect);
                    return shown;
                }

                EnbRenderObjClass[] atWreck = [Burn(28, false), Burn(28, true)], others = [Burn(20, false), Burn(20, true)];
                var brief = Burn(28, false, 300);
                // The two others that show something of their own: a line, and a jet of particles, which may make itself anew when it begins.
                var line = new EnbSegmentedLineClass();
                line.SetSubdivisionLevels(3);
                var drawn = new EnbLineEffectObject(client, next++, client.FrameTime, uint.MaxValue, 0, line, 0f, 0f, 0, 0, 0f, 0f, 1f);
                var emitter = EnbParticleJetEffectTests.Emitter(new(1000f, 0f, 0f));
                var jet = new EnbParticleJetEffect(client, next++, client.FrameTime, uint.MaxValue, 0, emitter, .5f);
                foreach (var effect in (EnbEffectObjectBase[])[drawn, jet])
                {
                    effect.SetSourceObjectId(28);
                    effect.SetTargetObjectId(9);
                    ((EnbNext.Engine.Packets.IEnbPacketSClient)client).AddEffect(effect);
                }

                void Seen(bool wreck, string what)
                {
                    Frames(2);
                    Assert.True(client.FindClientObjectByObjectId(28)!.RenderObject!.IsHidden() != wreck, what + ": the wreck");
                    for (int i = 0; i < atWreck.Length; i++) Assert.Equal((what, i, true, !wreck), (what, i, atWreck[i].PeekScene() is not null, atWreck[i].IsHidden()));
                    Assert.Equal((what, !wreck, !wreck), (what, drawn.Line!.IsHidden(), jet.Emitter!.IsHidden()));
                    foreach (var shown in others) Assert.True(shown.PeekScene() is not null && !shown.IsHidden(), what + ": at another one");
                }

                Seen(true, "there");
                labels.HidesCorpses = true;
                Seen(false, "away");
                // One that begins now is not seen for a moment either.
                atWreck = [.. atWreck, Burn(28, false)];
                client.ProcessEffects();
                Assert.True(atWreck[^1].PeekScene() is not null && atWreck[^1].IsHidden());
                Seen(false, "still away");
                Frames(20);
                Assert.Null(brief.PeekScene()); // its time went on
                labels.HidesCorpses = false;
                Seen(true, "there again");
                foreach (var shown in (EnbRenderObjClass[])[.. atWreck, .. others, brief, line, emitter]) shown.ReleaseRef();
            }
            finally { EnbSClientSequenceTests.End(client); }
        });
    }

    /// <summary>With an <see cref="EnbNextLabels"/> as it is made, and after all of it was on and is off again, every part of the radar is as without one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AllOffNothingIsOther() => Rig.With(rig =>
    {
        using var both = new Pair(rig, s_things);
        both.SetTarget(29);
        string All(uint time)
        {
            both.Pass(time);
            both.Here();
            static string Text(EnbInterfaceTextElementRenderObj? t) => t is null || t.PeekScene() is null ? "-" : $"{TextOf(t)} {t.Transform} {t.Position47C} {t.Colour494} {t.Style.Dword2C} {t.Style.Dword30} {t.GetStaticSortLevel()} {t.Byte4E6}";
            return string.Join('\n', s_things.Select(t => both.Here(t.Id) is not { } g ? "none" : $"{t.Name}: {g.IconRenderObject!.Transform} {g.IconRenderObject.PeekScene() is not null} {g.IconRenderObject.IsNotHiddenAtAll()} {Text(g.Name1C)} | {Text(g.Guild20)} | {Text(g.OwnDistance)}")) + Text(both.Seen.Radar.Mouse0C.Text3C);
        }

        foreach (Vector2? mouse in new Vector2?[] { null, new(.7f, .4f) })
        {
            both.PutMouse(mouse);
            both.Client.OwnLabels = null;
            string retail = All(700);
            Assert.Contains("Attacker (11)", retail);
            both.Client.OwnLabels = both.Labels;
            both.Set(false);
            Assert.Equal(retail, All(700));
            both.Set(true, modern: true, strip: true, icons: EnbObjectLabels.All, corpses: true);
            Assert.NotEqual(retail, All(700));
            both.Set(false);
            Assert.Equal(retail, All(700));
            both.Set(true, modern: true, strip: true, icons: EnbObjectLabels.All, corpses: true);
            All(700);
            both.Client.OwnLabels = null;
            Assert.Equal(retail, All(700));
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void TheLinesDoNotLieOnOneAnother() => Rig.With(rig =>
    {
        using var both = new Pair(rig, s_things);
        both.Set(true);
        both.Pass(100);
        foreach (uint id in new uint[] { 22, 23, 20, 25 })
        {
            var here = both.Here(id)!;
            float Line(EnbInterfaceTextElementRenderObj text)
            {
                text.ValidateTransform();
                return text.Transform.M24 + text.Position47C.Y;
            }

            here.Name1C!.ClipSize(out _, out float high);
            float first = Line(here.Name1C), icon = here.MapPositionY * -480f + 240f;
            float last = Line(here.OwnDistance!);
            bool guild = here.Guild20!.Byte300 != 0;
            Assert.Equal(guild ? 2 * high : high, first - last, 1);
            if (guild) Assert.Equal(high, first - Line(here.Guild20), 1);
            // Below its object the first line begins 0.011 under it, above it the last one ends 0.011 over it.
            Assert.Equal(here.Name1C.Style.Dword2C == 1 ? icon - .011f * 480f : icon + .011f * 480f, here.Name1C.Style.Dword2C == 1 ? first : last, 1);
        }
    });

    /// <summary>A name that breathes grows about its middle, on each side of its object.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ANameGrowsAboutItsMiddle() => Rig.With(rig =>
    {
        uint[] ids = [40, 41, 42, 43];
        using var both = new Pair(rig, [.. ids.Select((id, i) => new Thing(id, 0, i % 2 == 0 ? 25 : -25, i < 2 ? 25 : -25, "Attacker", EnbReaction.KillOnSight, 11, Attacks: true))]);
        both.Set(true, modern: true);
        Vector3 Middle(uint id)
        {
            var name = both.Here(id)!.Name1C!;
            name.ClipSize(out float wide, out float high);
            var at = name.Transform;
            return new(at.M14 + (name.Style.Dword30 == 4 ? -wide : wide) * .5f * at.M11, at.M24 + (name.Style.Dword2C == 1 ? -high : high) * .5f * at.M22, at.M11);
        }

        both.Pass(1800);
        var before = ids.Select(Middle).ToArray();
        both.Pass(2700);
        Assert.Equal(4, ids.Select(id => (both.Here(id)!.Name1C!.Style.Dword2C, both.Here(id)!.Name1C!.Style.Dword30)).Distinct().Count());
        for (int i = 0; i < 4; i++)
        {
            var after = Middle(ids[i]);
            Assert.Equal((1f, 1.075f), (before[i].Z, MathF.Round(after.Z, 4)));
            Assert.True(Vector2.Distance(new(before[i].X, before[i].Y), new(after.X, after.Y)) < .01f, $"{i} {before[i]} {after}");
        }
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietFrameMakesNothing() => Rig.With(rig =>
    {
        using var both = new Pair(rig, s_things);
        both.SetTarget(29);
        both.Set(true, modern: true, icons: 1, corpses: true);
        void Frame()
        {
            both.Time += 16;
            both.Here();
        }

        for (int i = 0; i < 900; i++) Frame();
        EnbAllocations.None(300, Frame);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AShipThatGoesLeavesNothing() => Rig.With(rig =>
    {
        using var both = new Pair(rig, s_things);
        both.Set(true, modern: true, icons: 1);
        (int, int) before = default;
        for (int round = 0; round < 60; round++)
        {
            var ship = new Placed(both.Client, 1, 600, new(10, 10, -100), 2);
            both.Client.AddGameObject(ship);
            NextOwnWorld.Name(ship, "Comes and goes");
            for (int i = 0; i < 3; i++) both.Here();
            Assert.True(both.Here(600)!.TellsDistance);
            uint address = ship.Address;
            both.Client.RemoveGameObject(600);
            // As the client does with whatever is bound to an object (0079D390).
            Assert.True(EnbGutterData.Delete(address) && EnbRadarData.Delete(address));
            both.Here();
            (int, int) now = (EnbManagedHandles.Live, EnbGutterData.BoundCount);
            if (round == 9) before = now;
            else if (round > 9) Assert.Equal((round, before), (round, now));
        }
    });

    /// <summary>Who flies along brings the options, and the Modern UI says that it is there.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoFliesAlongHasThem() => Rig.With(_ =>
    {
        var client = new EnbSClient();
        var play = new EnbNextPlay(client);
        Assert.Same(play.Labels, client.OwnLabels);
        Assert.False(play.Labels.AlwaysShown || play.Labels.HidesStrip || play.Labels.HidesCorpses || play.Labels.IsModern || play.Labels.HiddenIcons != 0);
        Assert.Equal(EnbObjectLabels.All, play.Labels.Kinds);
        play.Take(new() { AlwaysShowLabels = true, LabelKinds = 5, HideGutterRail = true, HiddenIconKinds = 6, HideCorpses = true, AttackerNames = true });
        Assert.True(play.Labels.AttackerNames);
        Assert.Equal((true, 5, true, 6, true), (play.Labels.AlwaysShown, play.Labels.Kinds, play.Labels.HidesStrip, play.Labels.HiddenIcons, play.Labels.HidesCorpses));
        play.Take(new());
        Assert.False(play.Labels.AttackerNames);
        Assert.Equal((false, EnbObjectLabels.All, false, 0, false), (play.Labels.AlwaysShown, play.Labels.Kinds, play.Labels.HidesStrip, play.Labels.HiddenIcons, play.Labels.HidesCorpses));
        // The player's own ship, which retail can show too, has none.
        client.PlayerObjectId = client.ShipObjectId = 9;
        client.LocalPlayer.Initialize(9);
        Placed mine = new(client, 1, 9, Vector3.Zero, 5), other = new(client, 1, 10, Vector3.Zero, 5);
        client.AddGameObject(mine);
        client.AddGameObject(other);
        play.Labels.AlwaysShown = true;
        Assert.Equal((false, true, false), (play.Labels.Labels(mine, true), play.Labels.Labels(other, true), play.Labels.Labels(other, false)));
        play.Leave();
        Assert.Null(client.OwnLabels);
        client.Destroy();
    });
}
