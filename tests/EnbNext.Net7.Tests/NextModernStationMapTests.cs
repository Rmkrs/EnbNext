using System.Numerics;
using System.Reflection;
using System.Text;
using EnbNext.Presentation;
using EnbNext.Rendering;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using Rect = EnbNext.Presentation.EnbUiRect;
using static EnbNext.Net7.Tests.EnbStationRoomTests;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>The map of a station in the Modern UI on the ported client, opened by the client's own button of the map, beside the earlier client's (EnbInventoryUi.ModernStationMap). That both draw the same picture of the same station is NextStationWalkTests.TheMapIsTodays; here
/// both have the one the ported client made.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class NextModernStationMapTests : IDisposable
{
    private const BindingFlags Own = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly EnbSClientSequenceTests _around = new();
    private readonly NextModernChatTests _globals = new(); // the font, the faults
    private readonly EnbMouseHandler? _mouse = EnbInputHandlers.Mouse;

    public void Dispose()
    {
        EnbInputHandlers.Mouse = _mouse;
        _globals.Dispose();
        _around.Dispose();
        EnbOwnWords.Forget();
    }

    private static readonly (int Room, int Slot, int Kind)[] s_places = [(0, 0, 1), (0, 1, 7), (1, 0, 0), (1, 1, 1), (1, 2, 2), (1, 3, 3), (2, 0, 1), (3, 0, 4), (3, 1, 6)];

    // In each room, close together, so that some names find no room; two in two rooms have the same; one has no name but that of the person, and one none at all.
    private static readonly Who[] s_people = [.. Enumerable.Range(0, 30).Select(i => new Who(1 + i / 10, i % 10, i / 10 == 1 ? i % 9 : 8, 0, i == 3 ? "" : i == 4 ? " " : i == 17 ? "Person 7" : i % 5 == 0 ? $"Somebody {i} of the Long Names" : "Person " + i, i == 4 ? "" : "Ann" + (char)('a' + i % 20), i == 4 ? "" : "Vale"))];

    /// <summary>Retail's numbers of the button in the bar and of the key (00693E70).</summary>
    internal const int MapButton = 1, MapKey = 0xC;

    private readonly record struct Seen(string Kind, Rect Bounds, float Brightness, EnbInterfaceTextElement? Text)
    {
        public override string ToString() => FormattableString.Invariant($"{Kind} {Bounds.X:F3},{Bounds.Y:F3} {Bounds.Width:F3}x{Bounds.Height:F3} light {Brightness} {Text?.Texture.Width}x{Text?.Texture.Height} {Text?.Fill} {Text?.Opacity}");
    }

    internal sealed class Pair : IDisposable
    {
        public readonly EnbInstalledInterfaceRig Rig;
        public readonly Visitor Client;
        public readonly EnbNextPlay Play;
        public readonly EnbOwnDesk Desk;
        public readonly EnbOwnChat Chat;
        public readonly EnbModernChatStore Store = new();
        public readonly NextModernChatTests.Mouse Mouse = new();
        public readonly List<string> Sounds = [];
        public uint Now = 1000;
        public int Compared;
        private static readonly MethodInfo s_stepCamera = typeof(EnbStationView).GetMethod("StepCamera", Own)!;

        public Pair(EnbInstalledInterfaceRig rig, double scale, int whose)
        {
            Rig = rig;
            Client = (Visitor)EnbSClientSequenceTests.Start(rig, new Visitor());
            Client.IsLoading = false;
            Client.SetMode(0);
            EnbStationRoomTests.Run(Client, rig, 2);
            EnbSClientSequenceTests.Meet(Client, 9, "Jenna", "Vale");
            EnbSClientSequenceTests.Meet(Client, 77, "Loric", "Vale");
            EnbSClientSequenceTests.Meet(Client, 78, "Brenna", "Vale");
            Play = new(Client);
            Dock(Client);
            TellAll(Client, whose, [], s_places, s_people);
            Client.Countdown = 0;
            EnbInputHandlers.Mouse = Mouse;
            Desk = new(rig.Assets.Dx8!) { Scale = scale, Clock = () => Now, Sound = Sounds.Add };
            Store.SetCharacter(555, "Me");
            Store.StartSession();
            Chat = new(Desk, Store, Client) { Character = () => 555 };
            Chat.Open();
            Here.ShowsWay = false;
            Point(new(1, 1));
            Run(1);
        }

        public void Dispose()
        {
            Play.Leave();
            Chat.Dispose();
            Desk.Dispose();
            Store.Dispose();
            if (Client.HasParts) EnbSClientSequenceTests.End(Client);
        }

        public EnbOwnStationMap Here => Chat.Maps.Station;

        /// <summary>A frame as the host makes it; what is worked out beside the game is ready before the next one. Then the earlier client's hears what its world would tell it.</summary>
        public void Run(int frames = 1, bool waits = true)
        {
            for (int i = 0; i < frames; i++)
            {
                Desk.Step();
                EnbStationRoomTests.Run(Client, Rig, 1);
                if (Client.CockpitView135C is not null) s_stepCamera.Invoke(Client.View, null);
                Play.Step();
                if (waits) foreach (var work in Play.Walk.Work) Assert.True(work.Wait(60000));
                Now += 16;
                EnbOwnInterface.Draw(null!);
            }
            NextModernChatTests.NoFault();
        }

        /// <summary>What of the earlier client's world comes from the port's: where the player stands, who is in the room and where, the picture.</summary>
        public void Tell(EnbStationMap? map)
        {
            var self = Play.Walk.Self;
        }

        public void PressMap()
        {
            Assert.True(((EnbPlayerWindows)Client.Player1284!).OnAction(MapButton));
            Run();
        }

        public void Same(string what, EnbStationMap? map)
        {
            Tell(map);
            for (int i = 0; i < 2; i++) EnbOwnInterface.Draw(null!);
            NextModernChatTests.NoFault();
            NextFixed.Window(what, Here);
            var here = Here.Elements.ToList();
            var mine = here.OfType<EnbInterfaceTextElement>().Select(t => new Seen("text", t.Bounds, t.Brightness, t)).ToList();
            var ground = Assert.Single(here.OfType<EnbOwnFrame>());
            NextFixed.Is(here.Count, mine.Count);
            NextFixed.Is(mine.Count);
            foreach (var hit in Here.Hits)
            {
                NextFixed.Is(hit.Bounds);
            }
            Compared += mine.Count;
        }

        public void Point(EnbUiPoint at) => (Mouse.X, Mouse.Y) = ((float)(at.X / Desk.Size.Width), (float)(at.Y / Desk.Size.Height));

        public void Draw()
        {
            for (int i = 0; i < 2; i++) EnbOwnInterface.Draw(null!);
            NextModernChatTests.NoFault();
        }

        public void Put(ushort key, ushort flags = 0)
        {
            Assert.True(EnbOwnInterface.Take(new EnbInputEvent { Key = key, Flags = flags, X = Mouse.X, Y = Mouse.Y }));
            NextModernChatTests.NoFault();
        }

        // A mark lies partly under another at times: a point of it that is its own.
        public bool Over(int part, int index)
        {
            var hits = Here.Hits;
            int at = 0;
            while (hits[at].Part != part || hits[at].Index != index) at++;
            var bounds = hits[at].Bounds;
            Point(new(1, 1));
            Draw();
            for (int x = 1; x < 12; x++)
                for (int y = 1; y < 4; y++)
                {
                    var point = new EnbUiPoint(bounds.X + bounds.Width * x / 12, bounds.Y + bounds.Height * y / 4);
                    if (Here.Hits.Last(h => h.Bounds.Contains(point)) is var top && (top.Part, top.Index) != (part, index)) continue;
                    Point(point);
                    Draw();
                    Assert.Equal((part, index), Here.Hover);
                    return true;
                }
            return false;
        }

        public void Click(ushort button = 1)
        {
            Put(button);
            Put(button, 0x1000);
        }

        /// <summary>The place in the galaxy, as the packet 0x97 brings it.</summary>
        public void Place(string system, string sector, string place)
        {
            var galaxy = Client.Galaxy12A0;
            foreach (var (text, to) in new[] { (system, 0), (sector, 1), (place, 2) })
                fixed (byte* letters = Encoding.Latin1.GetBytes(text + "\0")) (to == 0 ? ref galaxy->System9C : ref to == 1 ? ref galaxy->SectorAC : ref galaxy->PlaceBC).Assign(letters);
        }

        public void Comes(int id, float x, float y)
        {
            Packet(Client, 0x9E, new EnbPacketTestFrame().Int(id).Float(0.5f, x, y, 3f).Int(Client.Room.RoomAC, 1));
            Run();
        }
    }

    private static void With(double scale, int whose, Action<Pair> body, int width = 1280, int height = 960) => EnbSClientSequenceTests.With(rig =>
    {
        using var both = new Pair(rig, scale, whose);
        body(both);
    }, width, height);

    /// <summary>The player on it points where he looks, in each room as the room lies on the map, and turns with him: the tip of the arrow is where the next steps ahead of him would be.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HePointsWhereHeLooks() => With(1, 0, both =>
    {
        both.PressMap();
        both.Here.ShowsWay = true;
        both.Run(8);
        var map = both.Play.Walk.Map!;
        var ways = new HashSet<int>();
        foreach (int room in new[] { 1, 2, 3, 0 })
        {
            both.Client.View.ChangeRoom(room);
            both.Run();
            var person = both.Client.Room.PlayerCC!.Person04!;
            foreach (float turned in new[] { 0f, 1.2f, 3f, -1.9f })
            {
                person.Rotate(turned);
                both.Run();
                var (sin, cos) = MathF.SinCos(both.Play.Walk.Heading!.Value);
                var at = both.Play.Walk.Self!.Value.At;
                var placed = map.Rooms.Single(r => r.Room.Room == both.Play.Walk.Self.Value.Room);
                var ahead = placed.ToMap(at + new Vector2(cos, sin)) - placed.ToMap(at);
                int way = both.Here.WayOn(placed), size = (int)Math.Round(22 * both.Desk.Unit);
                ways.Add(way);
                Assert.True(MathF.Abs(MathF.IEEERemainder(way * MathF.Tau / EnbModernIcons.Headings - MathF.Atan2(ahead.Y, ahead.X), MathF.Tau)) < .11f, $"{room} {turned}: {way} {ahead}");
                // It is on the map, once, and that way it ends in its tip, not in one of its corners (the picture's y goes down).
                var arrow = EnbModernIcons.Heading(size, new(.45f, 1, .55f), way);
                Assert.Single(both.Here.Elements.OfType<EnbInterfaceTextElement>(), e => ReferenceEquals(e.Texture, arrow));
                Vector2 far = default, on = Vector2.Normalize(ahead);
                for (int i = 0; i < size * size; i++)
                {
                    var p = new Vector2(i % size + .5f - size / 2f, size / 2f - i / size - .5f);
                    if (arrow.Pixels.Span[i].A > 100 && Vector2.Dot(p, on) > Vector2.Dot(far, on)) far = p;
                }

                Assert.True(Vector2.Dot(far, on) > size * .4f && MathF.Abs(far.X * on.Y - far.Y * on.X) < size * .15f, $"{room} {turned}: {far} {ahead}");
            }
        }

        Assert.True(ways.Count > 8, string.Join(' ', ways));
    });

    /// <summary>What is on it, place for place: each kind of station, three sizes of the screen, in each room, with and without the names of where it is, others in the room, and the mouse on each place.</summary>
    [InstalledRetailTheory(windowsOnly: true)]
    [InlineData(0, 1, 1280, 960)]
    [InlineData(1, 1.25, 1280, 960)]
    [InlineData(2, 1, 640, 480)]
    [InlineData(3, 1, 1600, 900)]
    public void ItIsAsToday(int whose, double scale, int width, int height) => With(scale, whose, both =>
    {
        both.PressMap();
        NextFixed.Is(both.Here.IsOpen);
        both.Run(8);
        var map = both.Play.Walk.Map;
        Assert.NotNull(map);
        both.Same("open", map);
        both.Place("Sol", "Earth", "Loki Station");
        both.Run();
        both.Same("with its name", map);
        both.Place("", "Earth of a Name so long that it does not Fit beside the Name of the Station, whatever the Size", "A Station with quite a long Name, too");
        both.Run();
        both.Same("with long names", map);
        both.Place("Sol", "Earth", "");
        both.Run();
        both.Same("without the station", map);
        both.Place("Sol", "", "Loki Station");
        both.Run();
        both.Same("without the sector", map);
        both.Client.View.ChangeRoom(1); // where they are, too: nobody comes into the hall of the ships
        both.Run();
        both.Comes(77, 10, 20);
        both.Same("Loric came", map);
        both.Comes(78, 11, 21);
        both.Same("Brenna too", map);
        both.Comes(77, 14, 29);
        both.Same("Loric went on", map);
        Assert.Equal(2, both.Client.Room.OthersD4.Count);
        int marks = both.Here.Hits.Count(h => h.Part == EnbOwnStationMap.Mark), found = 0;
        Assert.True(marks > 30, marks + " places");
        for (int i = 0; i < marks; i++)
        {
            if (!both.Over(EnbOwnStationMap.Mark, i)) continue;
            found++;
            both.Same("over " + i, map);
        }
        Assert.True(found > marks * 3 / 4, $"{found} of {marks}");
        both.Over(EnbOwnWindow.CloseButton, 0);
        both.Same("over the cross", map);
        both.Point(new(1, 1));
        both.Draw();
        foreach (int room in new[] { 2, 1, 3, 1, 0 })
        {
            both.Client.View.ChangeRoom(room);
            both.Run();
            both.Same("in the room " + room, map);
        }
        Assert.True(both.Compared > 2000);
    }, width, height);

    /// <summary>The client's own button opens and closes it, also while the picture is not ready; the key of the map too. The cross and Escape close it, a talk or a terminal that begins does, and the station that is left; it does not come back.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheClientOpensIt() => With(1, 0, both =>
    {
        var windows = (EnbPlayerWindows)both.Client.Player1284!;
        both.Run(10);
        Assert.False(both.Here.IsOpen);
        Assert.Empty(both.Play.Walk.Work); // nobody has asked for it
        windows.OnAction(MapButton);
        both.Run(1, waits: false);
        Assert.True(both.Here.IsOpen);
        both.Same("being drawn", null);
        both.Run(8);
        Assert.True(both.Here.Hits.Count > 10);
        foreach (int id in new[] { MapButton, MapKey })
        {
            windows.OnAction(id);
            both.Run();
            Assert.False(both.Here.IsOpen);
            windows.OnAction(id);
            both.Run();
            Assert.True(both.Here.IsOpen);
        }

        both.Over(EnbOwnWindow.CloseButton, 0);
        both.Sounds.Clear();
        both.Click();
        both.Run();
        NextFixed.Is(both.Here.IsOpen);
        NextFixed.Is((object)both.Sounds);
        both.PressMap();
        both.Point(both.Here.Bounds.Center);
        both.Draw();
        both.Put(0x1B);
        both.Run();
        Assert.False(both.Here.IsOpen);

        // Somebody is spoken to.
        both.PressMap();
        both.Client.View.ChangeRoom(1);
        both.Run();
        both.Client.Room.Byte1FC = both.Client.Room.Byte1FD = false;
        Assert.True(both.Here.IsOpen && both.Client.Room.OnAction(EnbStationRoom.ActionPeople + 2));
        Assert.True(both.Client.Room.SpeakerC4 >= 0 || both.Client.Room.ChosenC0 >= 0);
        both.Run();
        Assert.False(both.Here.IsOpen);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void ItGoesWithTheStation() => With(1, 0, both =>
    {
        both.PressMap();
        both.Run(8);
        Assert.True(both.Here.IsOpen);
        both.Chat.Close();
        both.Run();
        Assert.False(both.Here.IsOpen);
        both.Chat.Open();
        both.Run(2);
        Assert.False(both.Here.IsOpen);
        both.PressMap();
        both.Client.IsLoading = true;
        both.Chat.Maps.Follow();
        Assert.False(both.Here.IsOpen);
        both.Client.IsLoading = false;
        both.Run();
        Assert.False(both.Here.IsOpen);
    });

    /// <summary>A terminal closes it at once, when he turns to it, and so does a window that opens by itself; asked for again beside it, it stays. Asked for while there is no station to show it does not come later.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhatBeginsClosesItOnce() => With(1, 0, both =>
    {
        both.PressMap();
        both.Run(8);
        both.Client.View.ChangeRoom(1);
        both.Run();
        both.Client.Room.Byte1FC = both.Client.Room.Byte1FD = false;
        Assert.True(both.Here.IsOpen && both.Client.Room.OnAction(EnbStationRoom.ActionTerminals + 1));
        Assert.True(both.Client.Room.ChosenC0 == 1 && both.Client.Room.SpeakerC4 < 0 && !both.Client.View.HasPanel);
        both.Chat.Maps.Follow();
        Assert.False(both.Here.IsOpen);
        Assert.True(both.Here.Toggle());
        for (int i = 0; i < 3; i++) both.Chat.Maps.Follow();
        Assert.True(both.Here.IsOpen);
        both.Client.Room.ChosenC0 = -1;
        both.Chat.Maps.Follow();
        Assert.True(both.Here.IsOpen);

        both.Client.View.OpenWindow(EnbStationView.Jobs, 0);
        Assert.True(both.Client.View.HasPanel && both.Client.Room.ChosenC0 < 0 && both.Client.Room.SpeakerC4 < 0);
        both.Chat.Maps.Follow();
        Assert.False(both.Here.IsOpen);
        both.Client.View.CloseWindow();

        both.Client.IsLoading = true;
        Assert.False(both.Here.Toggle());
        both.Chat.Maps.Follow();
        both.Client.IsLoading = false;
        both.Chat.Maps.Follow();
        Assert.False(both.Here.IsOpen);
    });

    /// <summary>One in the room whose name has nothing to read is not on it, nor one beyond its edge; one who walks goes on on it.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoIsOnIt() => With(1, 0, both =>
    {
        EnbSClientSequenceTests.Meet(both.Client, 79, " ", "Vale");
        both.PressMap();
        both.Run(8);
        both.Client.View.ChangeRoom(1);
        both.Run();
        int before = both.Here.Hits.Count(h => h.Part == EnbOwnStationMap.Mark);
        both.Comes(79, 10, 20);
        both.Draw();
        Assert.True(both.Client.Room.OthersD4.ContainsKey(79));
        Assert.Equal(before, both.Here.Hits.Count(h => h.Part == EnbOwnStationMap.Mark));
        both.Comes(77, 11, 21);
        both.Draw();
        Assert.Equal(before + 1, both.Here.Hits.Count(h => h.Part == EnbOwnStationMap.Mark));

        // Where the picture ends nobody is shown.
        both.Comes(78, 5000, 5000);
        both.Draw();
        Assert.True(both.Client.Room.OthersD4.ContainsKey(78));
        Assert.Equal(before + 1, both.Here.Hits.Count(h => h.Part == EnbOwnStationMap.Mark));

        // He walks, and nothing else is another.
        EnbUiRect[] Places() => [.. both.Here.Hits.Where(h => h.Part == EnbOwnStationMap.Mark).Select(h => h.Bounds)];
        var (self, there) = (both.Play.Walk.Self, Places());
        both.Comes(77, 40, 50);
        both.Run(60);
        both.Draw();
        Assert.Equal(self, both.Play.Walk.Self);
        Assert.NotEqual(there, Places());
    });

    /// <summary>A click on each place asks for the walk that the earlier client's asks for, and he goes; the right button does nothing, nor does a click on the player, nor one on somebody who is not there any more when the button goes up.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AClickWalksThere() => With(1, 0, both =>
    {
        both.PressMap();
        both.Run(8);
        both.Client.View.ChangeRoom(1);
        both.Run();
        both.Client.Room.Byte1FC = both.Client.Room.Byte1FD = false;
        both.Comes(77, 40, 20);
        var map = both.Play.Walk.Map!;
        both.Same("on the main deck", map);
        var walk = both.Play.Walk;
        (EnbStationRosterKind, uint, int) Goes() => ((EnbStationRosterKind)typeof(EnbNextStationWalk).GetField("_kind", Own)!.GetValue(walk)!, (uint)typeof(EnbNextStationWalk).GetField("_id", Own)!.GetValue(walk)!, (int)typeof(EnbNextStationWalk).GetField("_to", Own)!.GetValue(walk)!);
        int marks = both.Here.Hits.Count(h => h.Part == EnbOwnStationMap.Mark), walks = 0;
        int? loric = null, door = null;
        for (int i = 0; i < marks; i++)
        {
            if (!both.Over(EnbOwnStationMap.Mark, i)) continue;
            walk.End();
            both.Sounds.Clear();
            both.Click(2);
            Assert.False(walk.IsWalking);
            both.Click();
            NextFixed.Is((object)both.Sounds);
            NextFixed.Is(walk.IsWalking);
            if (!walk.IsWalking) continue; // the player himself
            walks++;
            NextFixed.Is(Goes());
            if (Goes() is (EnbStationRosterKind.Player, 77, _)) loric = i;
            if (Goes() is (EnbStationRosterKind.Door, _, 2)) door ??= i;
            walk.End();
        }
        Assert.True(walks > 25, walks + " walks");
        walk.End();

        // Another one lies there when the button goes up.
        both.Point(new(1, 1));
        both.Draw();
        Assert.True(both.Over(EnbOwnStationMap.Mark, loric!.Value));
        both.Put(1);
        var others = both.Client.Room.OthersD4;
        others.Remove(77, out var away);
        both.Draw();
        both.Put(1, 0x1000);
        Assert.False(walk.IsWalking);
        others[77] = away!;
        both.Point(new(1, 1));
        both.Draw();
        Assert.True(both.Over(EnbOwnStationMap.Mark, loric.Value));
        both.Put(1);
        others.Remove(77);
        others[78] = away!; // at the same place
        both.Draw();
        Assert.Equal((EnbOwnStationMap.Mark, loric.Value), both.Here.Hits.Where(h => h.Bounds.Contains(both.Desk.Pointer)).Select(h => (h.Part, h.Index)).Last());
        both.Put(1, 0x1000);
        Assert.False(walk.IsWalking);
        others.Remove(78);
        others[77] = away!;

        // He really goes, through the door, and the map shows it.
        both.Point(new(1, 1));
        both.Run();
        both.Same("before he goes", map);
        Assert.True(both.Over(EnbOwnStationMap.Mark, door!.Value));
        both.Click();
        both.Point(new(1, 1));
        for (int i = 0; i < 4000 && walk.IsWalking; i++)
        {
            both.Run();
            if (i % 100 == 0) both.Same("on his way " + i, map);
        }
        Assert.Equal(2, both.Client.Room.RoomAC);
        both.Run();
        both.Same("there", map);
        Assert.True(both.Here.IsOpen);
    });

    /// <summary>Quiet, it makes nothing; a dozen times opened and closed leaves nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AQuietMapMakesNothingAndLeavesNothing() => With(1, 0, both =>
    {
        both.PressMap();
        both.Run(8);
        both.Comes(77, 40, 20);
        both.Over(EnbOwnStationMap.Mark, 1);
        both.Run(80); // what is said about it has come
        int layouts = both.Here.Layouts;
        EnbAllocations.None(300, () =>
        {
            both.Now += 16;
            both.Play.Step();
            EnbOwnInterface.Draw(null!);
        });
        Assert.Equal(layouts, both.Here.Layouts);

        both.Point(new(1, 1));
        both.PressMap();
        (uint, int, int) Holds()
        {
            EnbWW3D.MeshRenderer!.DrainPendingDeletes(); // what nobody uses any more waits for the next picture
            var drawn = EnbRendererLists.Held();
            return (EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks() - drawn.Blocks, EnbManagedHandles.Live - drawn.Handles, EnbSurfaceClass.LiveOfThread);
        }

        void Round()
        {
            both.PressMap();
            both.Run(2);
            both.PressMap();
            Assert.False(both.Here.IsOpen);
        }

        Round();
        Round();
        var held = Holds();
        for (int i = 0; i < 12; i++) Round();
        Assert.Equal(held, Holds());
    });

    /// <summary>Somebody at each place of the room, over all four edges of the picture and out of it: his dot and his name are where the earlier client's are, or neither is.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ToTheEdges() => With(1, 0, both =>
    {
        both.PressMap();
        both.Run(8);
        both.Client.View.ChangeRoom(1);
        both.Run();
        both.Comes(77, 10, 20);
        var map = both.Play.Walk.Map!;
        var at = both.Client.Room.OthersD4[77].Person04!.F330;
        int most = 0, least = int.MaxValue;
        foreach (int axis in new[] { 3, 7 })
        {
            float before = at[axis];
            for (int by = -400; by <= 400; by += 4)
            {
                at[axis] = before + by;
                both.Chat.Maps.Follow();
                both.Same(FormattableString.Invariant($"{by} along {axis}"), map);
                int marks = both.Here.Hits.Count(h => h.Part == EnbOwnStationMap.Mark);
                (most, least) = (Math.Max(most, marks), Math.Min(least, marks));
            }

            at[axis] = before;
        }

        Assert.Equal(least + 1, most);
    });

    /// <summary>Who has no name of his own has that of his person, on the map and in "Local".</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhoHasNoNameHasThatOfThePerson() => With(1, 0, both =>
    {
        var things = new EnbOwnStationThings(both.Client);
        Assert.True(things.Read());
        var names = Enumerable.Range(0, things.Count).Select(i => things[i]).Where(t => t.Kind is EnbStationRosterKind.Character or EnbStationRosterKind.Vendor && t.Room == 1).ToDictionary(t => t.Id, t => t.Name);
        Assert.Equal(("Annd Vale", false), (names[3], names.ContainsKey(4)));
        Assert.False(things.Read());
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) things.Read();
        Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        // The server tells the same station again, with somebody else there.
        Who[] others = [.. s_people.Select(w => w is { Room: 1, Slot: 3 } ? w with { First = "Berta" } : w)];
        TellAll(both.Client, 0, [], s_places, others);
        both.Run(2);
        things.Read();
        Assert.Contains("Berta Vale", Enumerable.Range(0, things.Count).Select(i => things[i].Name));
        TellAll(both.Client, 0, [], s_places, s_people);
        both.Run(2);
        both.Client.OwnWalk = both.Play.Walk;
        both.PressMap();
        both.Run(8);
        Assert.Equal("Annd Vale", both.Play.Walk.Map!.Rooms.Single(r => r.Room.Room == 1).Room.Marks.Single(m => m.Key == "npc/1/3").Name);
    });
}
