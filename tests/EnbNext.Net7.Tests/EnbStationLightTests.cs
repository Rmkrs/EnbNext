using System.Globalization;
using System.Numerics;
using System.Text;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationRoomTests;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>Where the player stands in a room of a station and what the camera sees of him, his ship, and the lights of the room.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbStationLightTests : IDisposable
{
    private readonly EnbSClientSequenceTests _around = new();

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        _around.Dispose();
    }

    private static EnbStationRoom Arrive(Rig rig, Visitor client, int whose = 0, int[]? flags = null)
    {
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
        Dock(client);
        TellAll(client, whose, flags ?? [], [], []);
        client.Countdown = 0;
        Run(client, rig, 1);
        return client.Room;
    }

    // The file of the game, read here by itself: section, key, value.
    private static Dictionary<string, Dictionary<string, string>> ReadLights()
    {
        var file = EnbClientGameObject.Files!.GetFile("starbase_lights.ini")!;
        Assert.True(file.Open(1) != 0);
        byte[] bytes = new byte[file.Size()];
        Assert.Equal(bytes.Length, file.Read(bytes));
        file.Close();
        EnbClientGameObject.Files!.ReturnFile(file);
        var all = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, string>? section = null;
        foreach (string raw in Encoding.Latin1.GetString(bytes).Split('\n'))
        {
            string line = raw.Split(';')[0].Trim();
            if (line.StartsWith('[')) all.TryAdd(line.Trim('[', ']'), section = new(StringComparer.OrdinalIgnoreCase));
            else if (line.IndexOf('=') is > 0 and var i) section?.TryAdd(line[..i].Trim(), line[(i + 1)..].Trim());
        }

        return all;
    }

    private sealed class Button : EnbKeyboardHandler
    {
        public override bool Query(int key, int withModifiers) => key == 2;
    }

    private static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    private static Vector3 Three(string text)
    {
        string[] parts = text.Split(',');
        return new(Number(parts[0]), Number(parts[1]), Number(parts[2]));
    }

    /// <summary>Each light, the light of all and the fill of each section of the file; and what there is without one.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheFileOfTheLights() => With((_, _) =>
    {
        var all = ReadLights();
        int lights = 0, ambients = 0;
        foreach (var (name, keys) in all)
        {
            string[] parts = name.Split('-');
            if (parts.Length != 4 || parts[0] != "STARBASE") continue;
            int whose = int.Parse(parts[1]), room = int.Parse(parts[2]), look = int.Parse(parts[3]);
            for (int i = 0; keys.ContainsKey($"Intensity{i}"); i++, lights++)
            {
                var light = EnbStarbaseLights.MakeLight(whose, room, look, i);
                Assert.Equal((0, 1), (light.Type, light.RefCount));
                Assert.Equal(keys.TryGetValue($"LightRGB{i}", out var rgb) ? Three(rgb) : Vector3.One, light.Diffuse);
                Assert.Equal(keys.TryGetValue($"AmbientRGB{i}", out rgb) ? Three(rgb) : Vector3.Zero, light.Ambient);
                Assert.Equal(Vector3.Zero, light.Specular);
                Assert.Equal((Number(keys[$"Intensity{i}"]), Number(keys.GetValueOrDefault($"Near{i}", "0")), Number(keys.GetValueOrDefault($"Far{i}", "50"))), (light.Intensity, light.AttenuationStart, light.AttenuationEnd));
                light.ReleaseRef();
            }

            if (keys.TryGetValue("Ambient", out var ambient))
            {
                Assert.Equal(Three(ambient), EnbStarbaseLights.GetAmbient(whose, room, look));
                ambients++;
            }

            Assert.Equal(Number(keys.GetValueOrDefault("Fill", "0.75")), EnbStarbaseLights.GetFill(whose, room, look));
        }

        Assert.True(lights > 10 && ambients > 0, $"{lights} {ambients}");
        var none = EnbStarbaseLights.MakeLight(77, 0, 1, 0);
        Assert.Equal((Vector3.Zero, Vector3.One, Vector3.Zero, 1f, 50f, 100f), (none.Ambient, none.Diffuse, none.Specular, none.Intensity, none.AttenuationStart, none.AttenuationEnd));
        none.ReleaseRef();
        // A section that has no such light: it is dark.
        string first = all.Keys.First(x => x.StartsWith("STARBASE-", StringComparison.Ordinal));
        int[] at = [.. first.Split('-')[1..].Select(int.Parse)];
        var dark = EnbStarbaseLights.MakeLight(at[0], at[1], at[2], 90);
        Assert.Equal((Vector3.One, 0f, 0f, 50f), (dark.Diffuse, dark.Intensity, dark.AttenuationStart, dark.AttenuationEnd));
        dark.ReleaseRef();
        Assert.Equal((Vector3.Zero, 0.75f), (EnbStarbaseLights.GetAmbient(77, 0, 1), EnbStarbaseLights.GetFill(77, 0, 1)));
    });

    /// <summary>Every room of the stations of all four, in each of its three looks: a light on each bone "D_LIGHT..", and all of them gone with the room.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TheLightsOfARoom() => With((rig, client) =>
    {
        int own = 0, theirs = 0;
        for (int whose = 0; whose < 4; whose++)
        for (int look = 1; look < 4; look++)
        {
            int flag = look == 3 ? 0xC0 : look == 2 ? 0x40 : 0;
            Arrive(rig, client, whose, [flag, flag, flag, flag]);
            var scene = client.View.Scene70!;
            for (int number = 0; number < 4; number++)
            {
                scene.SetObjectAmbient(new Vector3(9f));
                if (number != 0) Enter(rig, client, number);
                else
                {
                    Enter(rig, client, 1);
                    scene.SetObjectAmbient(new Vector3(9f));
                    Enter(rig, client, 0);
                }

                var room = client.Room;
                var model = room.Mesh84.Model1C!;
                int count = 0;
                while (model.GetBoneIndex($"D_LIGHT{count:00}") != 0) count++;
                if (count == 0)
                {
                    own++;
                    var light = Assert.Single(room.Lights204);
                    Assert.Equal((new Vector3(0.8f, 0.6f, 0.4f), Vector3.Zero, Vector3.Zero, 1f, 0f, 500f), (light.Diffuse, light.Ambient, light.Specular, light.Intensity, light.AttenuationStart, light.AttenuationEnd));
                    Assert.Equal((100f, 50f, 10f, 1f, 1f, 1f), (light.Transform.M14, light.Transform.M24, light.Transform.M34, light.Transform.M11, light.Transform.M22, light.Transform.M33));
                    Assert.True(light.IsForceVisible());
                    Assert.Equal((new Vector3(9f), 0.7f), (scene.ObjectAmbient, scene.FillIntensity));
                }
                else
                {
                    theirs++;
                    Assert.Equal(count, room.Lights204.Count);
                    for (int i = 0; i < count; i++)
                    {
                        var light = room.Lights204[i];
                        var bone = model.GetBoneTransform($"D_LIGHT{i:00}");
                        Assert.Equal((bone.M11, bone.M14, bone.M24, bone.M34), (light.Transform.M11, light.Transform.M14, light.Transform.M24, light.Transform.M34));
                        var told = EnbStarbaseLights.MakeLight(whose, number, look, i);
                        Assert.Equal((told.Diffuse, told.Ambient, told.Intensity, told.AttenuationStart, told.AttenuationEnd), (light.Diffuse, light.Ambient, light.Intensity, light.AttenuationStart, light.AttenuationEnd));
                        told.ReleaseRef();
                    }

                    Assert.Equal((EnbStarbaseLights.GetAmbient(whose, number, look), EnbStarbaseLights.GetFill(whose, number, look)), (scene.ObjectAmbient, scene.FillIntensity));
                }

                Assert.All(room.Lights204, light => Assert.Same(scene, light.PeekScene()));
                var before = room.Lights204.ToArray();
                room.Close();
                Assert.Empty(room.Lights204);
                Assert.All(before, light => Assert.Null(light.PeekScene()));
                room.Open();
            }

            Packet(client, 0x4F, new EnbPacketTestFrame().Int(5).Byte(1, 0));
            Run(client, rig, 2);
        }

        Assert.True(theirs > 0, $"{own} {theirs}");
    });

    private static void Near(Vector3 expected, Vector3 actual) => Assert.True((expected - actual).Length() < 0.001f, $"{expected} {actual}");
    private static Vector3 At(in EnbMatrix3D m) => new(m.M14, m.M24, m.M34);
    private static Vector3 Column(in EnbMatrix3D m, int i) => i switch { 0 => new(m.M11, m.M21, m.M31), 1 => new(m.M12, m.M22, m.M32), _ => new(m.M13, m.M23, m.M33) };

    /// <summary>00787A90 and 00786EB0, by the geometry: what they say in words.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void WhereTheCameraStands() => With((rig, client) =>
    {
        Arrive(rig, client);
        Enter(rig, client, 1);
        var person = client.Room.PlayerCC!.Person04!;
        (person.F310, person.F30C, person.F2F5) = (0.4f, -0.2f, 1);
        var camera = person.GetCameraPlace();
        var bone = person.F2BC!.GetBoneTransform("skel_reference");
        Vector3 x = Column(bone, 0), y = Column(bone, 1), z = Column(bone, 2);
        Vector3 ahead = x * MathF.Cos(0.4f) + y * MathF.Sin(0.4f);
        Near(At(bone) + new Vector3(0f, 0f, person.F234 + 2f) - ahead * 11f, At(camera));
        float down = -0.2f + 0.3f;
        Near(ahead * MathF.Cos(down) - z * MathF.Sin(down), Column(camera, 0));
        Near(y * MathF.Cos(0.4f) - x * MathF.Sin(0.4f), Column(camera, 1));
        Near(z * MathF.Cos(down) + ahead * MathF.Sin(down), Column(camera, 2));

        person.F2F5 = 0;
        camera = person.GetCameraPlace();
        float head = person.F2BC.GetBoneTransform("K_HEAD").M34;
        Near(new Vector3(bone.M14, bone.M24, head + 0.2f) + x * 0.5f, At(camera));
        Near(x * MathF.Cos(-0.2f) - z * MathF.Sin(-0.2f), Column(camera, 0));
        Near(y, Column(camera, 1));
        Near(z * MathF.Cos(-0.2f) + x * MathF.Sin(-0.2f), Column(camera, 2));

        // He stands where he walked to.
        person.F330[3] += 3f;
        person.GetCameraPlace();
        Assert.Equal(person.F330[3], person.Transform.M14);
    });

    /// <summary>He comes through a door: he stands at its camera, and goes on walking as he came.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HeComesThroughADoor() => With((rig, client) =>
    {
        var hangar = Arrive(rig, client);
        Assert.Null(hangar.PlayerCC!.Person04!.PeekScene());        // he has docked, and is in his ship
        client.View.Walk1EC = (true, false, true, false, true);
        client.View.ChangeRoom(1);
        Run(client, rig, 1);
        var deck = client.Room;
        var person = deck.PlayerCC!.Person04!;
        var view = client.View;
        Assert.Same(client.FindAvatar(9), person);
        Assert.Same(view.Scene70, person.PeekScene());
        var bone = deck.Mesh84.Model1C!.GetBoneTransform("cam_door_bk_in");       // the hangar lies behind the deck
        var stands = At(bone) + view.Offset1E0;
        Near(stands, deck.Placed1EC with { Z = stands.Z });
        Assert.InRange(deck.Placed1EC.Z, stands.Z - 1f, stands.Z + 1f);         // the floor carries him
        Assert.Equal((1, 0, 1), (person.F204, (int)person.F230, (int)person.F36C));
        Assert.True((At(person.GetCameraPlace()) - At(view.Camera6C!.Transform)).Length() < 1f);         // the camera is with him at once
        Assert.Equal((true, false, true, false, false, false), (deck.Key214, deck.Key215, deck.Key216, deck.Key217, deck.Key218, deck.Key219));
        Assert.True(deck.Byte1B3 && (person.F2F8 & 1) != 0);
        Assert.Equal((0, 0f), (deck.DoingD0, deck.Seconds1B4));

        // Put at a bone, with the camera on its way.
        view.Walk1EC = default;
        view.Offset1E0 = new Vector3(5f, 5f, 0f);           // where he left the last room: only who comes through a door is moved by it
        person.SetShadow(false);
        deck.PutPlayer("cam_door_bk_in", false, false);
        Assert.NotNull(deck.PlayerCC.Person04!.F2C4);
        Assert.Equal(100f, ((EnbHLodClass)deck.PlayerCC.Person04.F2BC!).LodBias);
        Assert.Same(client.FindAvatar(9), deck.PlayerCC.Person04);
        person = deck.PlayerCC.Person04!;
        Assert.Equal((bone.M11, bone.M12, bone.M14, bone.M24), (person.F330[0], person.F330[1], person.F330[3], person.F330[7]));
        Assert.Equal((0x40, 1f, false, 0), (deck.DoingD0, view.SecondsE4, deck.Byte1B3, person.F2F8 & 3));
        Assert.Equal(new Vector3(bone.M14, bone.M24, person.F330[11]), deck.Placed1EC);
        Assert.InRange(person.F330[11], bone.M34 - 1f, bone.M34 + 1f);

        // Put at a place.
        var place = EnbMatrix3D.Identity;
        (place.M14, place.M24, place.M34) = (4f, 5f, 6f);
        deck.PutPlayer(in place);
        Assert.Same(person, deck.PlayerCC.Person04);
        float floor = person.F330[11];
        Assert.Equal(new Vector3(4f, 5f, floor), deck.Placed1EC);
        Assert.Same(view.Scene70, person.PeekScene());

        deck.PutPlayer("cam_door_bk_in", true, true);
        Assert.Equal(0, deck.DoingD0);              // he has come in
        Assert.Equal((bone.M14 + 5f, bone.M24 + 5f), (deck.Placed1EC.X, deck.Placed1EC.Y));
        // No key is held any more, but the right button of the mouse, if it is.
        deck.Key218 = deck.Key219 = deck.Key21A = true;
        deck.PutPlayer(in place);
        Assert.False(deck.Key218 || deck.Key219 || deck.Key21A);
        EnbInputHandlers.Keyboard = new Button();
        deck.PutPlayer(in place);
        Assert.True(deck.Key21A);

        // Other looks: another person at the same place, and the old one is let go.
        EnbSClientSequenceTests.Meet(client, 77, "Loric", "Vale");
        var mine = deck.PlayerCC.Person04!;
        var old = client.TakeAvatar(77)!;
        old.SetTransform(in place);
        view.Scene70!.AddRenderObject(old);
        int before = old.RefCount;
        deck.PlayerCC.Person04 = old;
        deck.ShowPlayerAnew();
        Assert.Same(mine, deck.PlayerCC.Person04);
        Assert.Null(old.PeekScene());
        Assert.Equal(before - 2, old.RefCount);          // the scene and the room
        mine.ReleaseRef();              // the count of the one that was exchanged by hand
        Assert.Equal((4f, 5f), (deck.Placed1EC.X, deck.Placed1EC.Y));
        Assert.InRange(deck.Placed1EC.Z, floor - 0.01f, floor + 0.01f);
        Assert.Same(view.Scene70, deck.PlayerCC.Person04!.PeekScene());
        Assert.Equal(0x40, deck.DoingD0);

        // The camera goes by where his steps have him, not by where he was drawn last.
        person = deck.PlayerCC.Person04;
        foreach (byte third in new byte[] { 1, 0 })
        {
            person.F2F5 = third;
            float x = person.GetCameraPlace().M14;
            person.F330[3] += 10f;
            Assert.Equal(x + 10f, person.GetCameraPlace().M14, 0.001f);
            // One who leans: the way behind or before him goes up or down as well.
            float z = person.GetCameraPlace().M34;
            person.F330[8] = 0.5f;
            Assert.True(MathF.Abs(person.GetCameraPlace().M34 - z) > (third != 0 ? 5f : 0.2f), third.ToString());
            person.F330[8] = 0f;
        }
    });

    // A model with two levels, that notes which it was shown at.
    private sealed class Levels(string name) : EnbRenderObjClass
    {
        public readonly List<int> Shown = [];
        public float Bias = 1f;
        public override string? GetName() => name;
        public override EnbRenderObjClass Clone() => throw new NotSupportedException();
        public override int GetClassId() => 5;
        public override int GetLodCount() => 2;
        public override void SetLodLevel(int level) => Shown.Add(level);
        public override void SetLodBias(float bias) => Bias = bias;
        public override void Render(ref EnbRenderInfoClass rinfo) { }
    }

    /// <summary>The ship is shown at its lowest level first, and is hard to take detail from: when the room is made, and with another model.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HisShipAtItsLowestLevel() => With((rig, client) =>
    {
        var ship = EnbClientGameObject.Create(client, 1, 9);
        client.AddGameObject(ship);
        var first = new Levels("FIRST");
        ship.SetRenderObj(first, ship.BaseId, 1f);
        var hangar = Arrive(rig, client);
        Assert.Same(first, hangar.Ship184);
        Assert.Equal((1, 100f), (first.Shown[0], first.Bias));
        var other = new Levels("OTHER");
        ship.SetRenderObj(other, ship.BaseId, 1f);
        other.Shown.Clear();
        hangar.Byte18C = true;
        hangar.StepShip();
        Assert.Same(other, hangar.Ship184);
        Assert.Equal((1, 100f), (Assert.Single(other.Shown), other.Bias));
        first.ReleaseRef();
        other.ReleaseRef();
    });

    /// <summary>The ship follows its bone; another model takes its place.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void HisShipHasAnotherModel() => With((rig, client) =>
    {
        var ship = EnbClientGameObject.Create(client, 1, 9);
        client.AddGameObject(ship);
        ship.SetRenderObj(rig.Assets.CreateRenderObj("jbar06")!, ship.BaseId, 1f);
        var hangar = Arrive(rig, client);
        var old = hangar.Ship184!;
        var gadget = hangar.Ship180!;
        Assert.Same(ship.RenderObject, old);
        var bone = hangar.Mesh84.Model1C!.GetBoneTransform("ship");
        old.SetPosition(new Vector3(1f, 2f, 3f));
        hangar.StepShip();
        Assert.Equal((bone.M14, bone.M24, bone.M34, bone.M11), (old.Transform.M14, old.Transform.M24, old.Transform.M34, old.Transform.M11));
        Assert.Same(gadget, hangar.Ship180);

        old.AddRef();
        Assert.NotEqual(0u, gadget.Flags2C & 2);            // it is in the list of the window
        ship.SetRenderObj(rig.Assets.CreateRenderObj("jbar07")!, ship.BaseId, 1f);
        hangar.Byte18C = true;
        hangar.StepShip();
        Assert.Equal((2, null, 0u), (old.RefCount, old.PeekScene(), gadget.Flags2C & 2));
        old.ReleaseRef();
        old.ReleaseRef();           // and the one it was made with
        Assert.False(hangar.Byte18C);
        Assert.True(hangar.Open7C);
        var now = hangar.Ship184!;
        Assert.Same(ship.RenderObject, now);
        Assert.NotSame(old, now);
        Assert.Equal((bone.M14, bone.M24, bone.M34), (now.Transform.M14, now.Transform.M24, now.Transform.M34));
        Assert.Same(client.View.Scene70, now.PeekScene());
        Assert.Equal("ship_extents00", hangar.Ship180!.Object30!.GetName()!.Split('.')[^1], ignoreCase: true);
        hangar.StepShip();
        Assert.Same(now, hangar.Ship184);
    });
}
