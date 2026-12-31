using System.Globalization;
using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;
using static EnbNext.Net7.Tests.EnbStationRoomTests;
using static EnbNext.Net7.Tests.EnbStationTestWorld;

namespace EnbNext.Net7.Tests;

/// <summary>What moves is at the same place after the same time at 60 turns of the client in a second (16 ms) and at 300 (3 ms). Only what goes by time; a few things take a fixed step in each picture, as in retail, and are not in here.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbTurnRateTests : IDisposable
{
    private const uint Slow = 16, Fast = 3, Both = 48;

    private readonly EnbSClientSequenceTests _around = new();

    public void Dispose()
    {
        EnbSoundDelayedRelease.StartOver();
        _around.Dispose();
    }

    private static string S(float f) => f.ToString("R", CultureInfo.InvariantCulture);

    // ---- in space ----

    /// <summary>The cameras of the manoeuvres, the one behind the ship on its way back to it, and the ship itself while a manoeuvre moves it.</summary>
    [Theory]
    [InlineData(8, EnbCameraManager.State.Land)]
    [InlineData(10, EnbCameraManager.State.Dock)]
    [InlineData(13, EnbCameraManager.State.PlanetLand)]
    [InlineData(15, EnbCameraManager.State.Tractor)]
    [InlineData(17, EnbCameraManager.State.TakeOff)]
    [InlineData(6, EnbCameraManager.State.Gate)]
    [InlineData(12, EnbCameraManager.State.Dock)]
    [InlineData(22, EnbCameraManager.State.Follow)]
    public void TheCamerasInSpace(int cameraEvent, EnbCameraManager.State state)
    {
        var all = new List<List<(EnbCameraManager.State State, Vector3 Place, Quaternion Turn, Vector3 Ship)>>();
        foreach (uint step in new[] { Slow, Fast })
        {
            using var world = new EnbCameraTestWorld();
            string speed = S(0.05f * step);         // of a turn
            world.Play("obj 9 1 30 0 0 0", "fixed 9 1000 -2000 300 0 0 0 1 0 0 0", "pic 9 ship 0 0 0 0 0 0 1", "obj 40 2 300 0 0 0", "fixed 40 9000 4000 -1000 0 0 0 1 0 0 0", "obj 30 11 400 0 0 0", "fixed 30 5000 -2000 300 0 0 0 1 0 0 0",
                "obj 20 2 500 0 0 0", "fixed 20 4000 1500 -200 0 0 0 1 0 0 0", "pic 20 Port 4000 1500 -200 0 0 0 1", "ini PORT SX 600", "ini PORT EX 50", "ini PORT Bone bay", "ini PORT SubObject door", "ini PORT Duration 2", "ini PORT Speed 0.25",
                "set height 5", "run 3 16", "ev 22", "run 30 16", "set land 40", "set dock 20", "set gate 30", "set loot 40", "set seed 7", $"ev {cameraEvent}", "run 1 16");
            if (state is EnbCameraManager.State.Follow or EnbCameraManager.State.Tractor) world.Play($"fixed 9 1000 -2000 300 0 0 0 1 {speed} 0 0");      // it flies
            var said = new List<(EnbCameraManager.State, Vector3, Quaternion, Vector3)>();
            for (int i = 0; i < 20; i++)
            {
                world.Play($"run {3 * Both / step} {step}");
                said.Add((world.Camera.Current, world.Camera.Place, world.Turn, world.Client.GetPlayerObject()!.GetPosition()));
            }

            all.Add(said);
        }

        Assert.Contains(all[0], x => x.State == state);
        for (int i = 0; i < all[0].Count; i++)
        {
            var (a, b) = (all[0][i], all[1][i]);
            // One that ends goes on with the next turn.
            if (a.State != b.State) { Assert.True(i > 0 && (i + 1 == all[0].Count || all[0][i + 1].State == all[1][i + 1].State), $"{i}: {a} {b}"); continue; }
            // The camera looks at where the ship was in the turn before: as much as the ship flies in one of 16 ms is no difference.
            float flown = i == 0 ? 0f : Vector3.Distance(a.Ship, all[0][i - 1].Ship) * Slow / (3 * Both), angle = 2f * MathF.Acos(MathF.Min(1f, MathF.Abs(Quaternion.Dot(a.Turn, b.Turn))));
            float far = MathF.Max(3f, 0.01f * Vector3.Distance(a.Place, a.Ship));
            Assert.True(Vector3.Distance(a.Place, b.Place) < far && angle < 0.05f + flown / Vector3.Distance(a.Place, a.Ship) && Vector3.Distance(a.Ship, b.Ship) < 1f, $"{i}: {a} {b}");
        }
    }

    // ---- in a station ----

    private static void Turn(EnbSClient client, Rig rig, uint milliseconds)
    {
        rig.Pass(milliseconds);
        client.FrameTime += milliseconds;
        client.ProcessObjects();
        client.ActiveView1350!.UpdateView();
        client.UpdatePicture();
    }

    private static float[] At(EnbRenderObjClass o)
    {
        o.ValidateTransform();
        ref readonly var m = ref o.Transform;
        return [m.M14, m.M24, m.M34, 30f * m.M11, 30f * m.M21, 30f * m.M31];
    }

    /// <summary>The ship comes in, the player walks and turns with the camera behind him, and the ship flies out with him.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void InAHangar()
    {
        var all = new List<List<(string What, float[] At)>>();
        foreach (uint step in new[] { Slow, Fast }) With((rig, client) =>
        {
            var said = new List<(string, float[])>();
            all.Add(said);
            EnbSClientSequenceTests.Meet(client, 9, "Jenna", "Vale");
            var ship = EnbClientGameObject.Create(client, 1, 9);
            client.AddGameObject(ship);
            ship.SetRenderObj(rig.Assets.CreateRenderObj("jbar06")!, ship.BaseId, 1f);
            Dock(client);
            TellAll(client, 0, [0], [], []);
            client.Countdown = 0;
            for (int i = 0; i < 4; i++) Turn(client, rig, 16);      // the pictures it waits for, not a time
            var room = client.Room;
            void Go(string what, uint time, params Func<EnbRenderObjClass?>[] things)
            {
                for (uint t = step; t <= time; t += step)
                {
                    Turn(client, rig, step);
                    if (t % (10 * Both) == 0) said.Add(($"{what} {t}", [.. things.SelectMany(x => x() is { } o ? At(o) : [])]));
                }
            }

            Go("in", 150 * Both, () => room.Ship184);
            Go("in, still", 100 * Both, () => room.Ship184);
            var person = room.PlayerCC!.Person04!;
            // By lot he stands somewhere: from here on at one place.
            var place = room.Mesh84.Model1C!.GetBoneTransform("safe_spot");
            room.PutPlayer(in place);
            Go("stands", 40 * Both, () => person, () => client.View.Camera6C);
            room.Key216 = true;
            Go("turns", 10 * Both, () => person, () => client.View.Camera6C);
            (room.Key214, room.Key216) = (true, false);
            Go("walks", 20 * Both, () => person, () => client.View.Camera6C);
            room.Key214 = false;
            Go("stands again", 20 * Both, () => person, () => client.View.Camera6C);
            Assert.True(room.OnAction(EnbStationRoom.ActionShip));
            Go("out", 80 * Both, () => room.Ship184, () => client.View.Camera6C);
        });

        // 3: as far as the ship flies in a turn of 16 ms.
        Assert.Equal(all[0].Count, all[1].Count);
        for (int i = 0; i < all[0].Count; i++)
        {
            var (a, b) = (all[0][i], all[1][i]);
            Assert.Equal((a.What, a.At.Length), (b.What, b.At.Length));
            Assert.True(a.At.Zip(b.At).All(x => MathF.Abs(x.First - x.Second) < 3f), $"{a.What}:\n{string.Join(' ', a.At)}\n{string.Join(' ', b.At)}");
        }
    }
}
