using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;
using static EnbNext.Net7.Tests.EnbChatCommandTests;

namespace EnbNext.Net7.Tests;

/// <summary>The shake of the interface (006E2BA0..006E3F90) in the main view of a client that made itself, from what the server says of the ship.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
[NextFixed]
public sealed unsafe class EnbCameraEffectsTests : IDisposable
{
    private readonly EnbChatCommandTests _client = new();
    private readonly EnbRandom2Class _random = EnbCameraEffects.Random;

    public void Dispose()
    {
        EnbCameraEffects.Random = _random;
        EnbTimerOrigin.Reset();
        _client.Dispose();
    }

    private static EnbShipAuxData* Ship(EnbSClient client) => (EnbShipAuxData*)client.FindClientObjectByObjectId(9)!.AuxDataTree;

    private static void Set(EnbAuxDataValue<float>* value, float to, uint state)
    {
        value->Value = to;
        value->Property.State = state;
    }

    // What the server said is no longer new.
    private static void Old(EnbShipAuxData* ship)
    {
        foreach (nint value in new[] { (nint)(&ship->Shake.ForceX), (nint)(&ship->Shake.ForceY), (nint)(&ship->Shake.ForceZ), (nint)(&ship->Shake.Damage) }) ((EnbAuxDataValue<float>*)value)->Property.State = 1;
    }

    private static uint Now(int milliseconds)
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        dx8.PreviousTextureClock = dx8.TextureClock;
        return dx8.TextureClock += (uint)milliseconds;
    }

    /// <summary>Forces, damages and warps of all sizes, many at once: as recorded while the shake of the client before the port, which was measured against retail's code, was the same to the last bit; and the camera stands where it says.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ItShakesAsBefore() => _client.With(client =>
    {
        var ship = Ship(client);
        var view = client.MainView1354!;
        var effects = view.Effects48;
        var camera = view.GetUiCamera()!;
        var place = camera.Transform;
        EnbCameraEffects.Random = new EnbRandom2Class(7);
        ship->Shake.Object.Property.State = 1;
        var dice = new Random(5);
        float Any(float most) => (float)(dice.NextDouble() * 2 - 1) * most;
        int most = 0, moved = 0, none = 0;
        for (int i = 0; i < 6000; i++)
        {
            Old(ship);
            if (dice.Next(8) == 0)
            {
                var force = new Vector3(Any(20f), dice.Next(4) == 0 ? 0f : Any(20f), Any(20f));
                Set(&ship->Shake.ForceX, force.X, 2);
                Set(&ship->Shake.ForceY, force.Y, force.Y == 0f ? 0u : 1u);
                Set(&ship->Shake.ForceZ, force.Z, 2);
            }
            if (dice.Next(9) == 0)
            {
                bool known = dice.Next(3) != 0, whole = dice.Next(3) == 0;
                float shield = 100f + Math.Abs(Any(1000f)), left = whole ? 1f : MathF.Abs(Any(1f)), damage = Any(700f);
                Set(&ship->MaxShieldPower, shield, known ? 1u : 0u);
                ship->ShieldPercent.Object.Property.State = whole ? 0u : 1u;
                ship->ShieldPercent.LastValue = left;
                ship->ShieldPercent.Ended = true;
                Set(&ship->Shake.Damage, damage, 2);
            }
            int time = dice.Next(4) == 0 ? dice.Next(200) : 16;
            Now(time);
            bool ran = effects.Count > 0 || ship->Shake.ForceX.Property.State == 2 || ship->Shake.Damage.Property.State == 2;
            effects.Step();
            NextFixed.Is(effects.Count);
            if (ran) NextFixed.Is(effects.Offset18);
            Assert.Equal(effects.Count > 0, effects.Moved14);
            if (effects.Moved14)
            {
                moved++;
                Assert.Equal((place.M14 + effects.Offset18.X, place.M24 + effects.Offset18.Y, place.M34), (camera.Transform.M14, camera.Transform.M24, camera.Transform.M34));
            }
            else
            {
                none++;
                Assert.Equal(place, camera.Transform);
            }
            most = Math.Max(most, effects.Count);
        }
        Assert.True(most > 6 && moved > 1000 && none > 100, $"{most} at most, {moved} moved, {none} not");
        effects.Destroy();
        Assert.Equal(0, effects.Count);
        Old(ship);
    });

    /// <summary>From the update of the ship to the end of it, frame by frame, with the bridge.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void OneForceIsOneShake() => _client.With(client =>
    {
        var ship = Ship(client);
        var effects = client.MainView1354!.Effects48;
        for (int i = 0; i < 3; i++) Frame(client);
        Assert.Equal(0, effects.Count);
        uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        ship->Shake.Object.Property.State = 1;
        Set(&ship->Shake.ForceX, 1f, 2);
        Set(&ship->Shake.ForceY, 0.5f, 2);
        Frame(client);
        Old(ship);
        Assert.Equal(1, effects.Count);
        int frames = 1;
        var bridge = client.Bridge128C!;
        while (effects.Count > 0 && frames < 200)
        {
            if (frames == 10)
            {
                Assert.Equal(default, bridge.EyeOffset58);      // nobody sees the bridge
                bridge.Held14 = new EnbSimpleSceneClass();
                Now(16);
                effects.Step();
                Assert.True(effects.Offset18.X > 1f && effects.Offset18.Y > 0.5f);
                Assert.Equal(new Vector3(effects.Offset18.X * (1f / 320f) * 4f, effects.Offset18.Y * (1f / 320f) * 4f, 0f), bridge.EyeOffset58);
            }
            Now(16);
            effects.Step();
            frames++;
        }
        Assert.InRange(frames, 38, 44);                         // two thirds of a second
        Assert.Equal((default, default, false), (effects.Offset18, bridge.EyeOffset58, effects.Moved14));
        bridge.Held14!.ReleaseRef();
        bridge.Held14 = null;
        Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());

        // The person on the bridge is hit. (Without the talk of the persons here, so each gesture is reported and none is seen.)
        EnbSClientSequenceTests.Meet(client, 9, "Jenna", "");
        var person = client.FindAvatar(9)!;
        var talk = person.Nlp;
        person.Nlp = null;
        bridge.Avatar10 = person;
        bridge.Field7C = 0x60000;
        bridge.Shake(new Vector3(1f, 0f, 0f));
        Assert.Equal((0x60000, default(Vector3)), (bridge.Field7C, bridge.EyeOffset58));
        bridge.Held14 = new EnbSimpleSceneClass();
        bridge.Shake(new Vector3(0f, 0f, 3f));
        Assert.Equal((0x60000, default(Vector3)), (bridge.Field7C, bridge.EyeOffset58));
        bridge.Shake(new Vector3(0f, 2f, 3f));
        Assert.Equal((0x30000, new Vector3(0f, 8f, 0f)), (bridge.Field7C, bridge.EyeOffset58));
        Assert.Equal([0xF37], _client.Reports);
        _client.Reports.Clear();
        person.Nlp = talk;
        bridge.Avatar10 = null;
        bridge.Held14.ReleaseRef();
        bridge.Held14 = null;
        bridge.Field7C = 0x60000;

        // Forces that end each other are none, and neither is one that is no longer new.
        Set(&ship->Shake.ForceX, 1f, 2);
        Set(&ship->Shake.ForceY, -1f, 1);
        Set(&ship->Shake.ForceZ, 5f, 0);
        effects.Step();
        Assert.Equal(0, effects.Count);
        Old(ship);
        effects.Step();
        Assert.Equal(0, effects.Count);
        Set(&ship->Shake.ForceX, 1f, 2);
        Set(&ship->Shake.ForceY, -5f, 1);
        Set(&ship->Shake.ForceZ, 5f, 1);
        effects.Step();
        Assert.Equal(1, effects.Count);
        Old(ship);
    });

    [InstalledRetailFact(windowsOnly: true)]
    public void AWarpThatBeginsShakesForASecond() => _client.With(client =>
    {
        var ship = Ship(client);
        var effects = client.MainView1354!.Effects48;
        Frame(client);
        ship->WarpAvailable.Value = 2;
        ship->WarpAvailable.Property.State = 1;
        ship->PrivateWarpState.Value = 2;
        ship->PrivateWarpState.Property.State = 2;
        Frame(client);
        ship->PrivateWarpState.Property.State = 1;
        Assert.Equal(1, effects.Count);
        int frames = 1;
        float up = 0f;
        for (; effects.Count > 0 && frames < 200; frames++)
        {
            Now(16);
            effects.Step();
            Assert.Equal(0f, effects.Offset18.Z);
            up = Math.Max(up, effects.Offset18.Y);
        }
        Assert.True(up > 5f);
        Assert.InRange(frames, 60, 66);
    });

    /// <summary>What the movies ask for, and what nobody may.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void ForSoManySeconds() => _client.With(client =>
    {
        uint time = 5000;
        EnbTimerOrigin.Reset(() => time);
        EnbTimerOrigin.GetMilliseconds();
        time += 100;
        var effects = client.MainView1354!.Effects48;
        EnbCameraEffects.Random = new EnbRandom2Class(3);
        var picks = new EnbRandom2Class(3);
        effects.Add(EnbCameraEffects.Timed, 0.05f, 0.25f);
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        for (int i = 0; i < 6; i++)
        {
            effects.Step();
            float x = picks.Pick(-100, 100) * 0.05f, y = picks.Pick(-100, 100) * 0.05f;
            EnbPixelGrid.Snap(ref x, ref y);
            Assert.Equal((1, new Vector3(x, y, 0f)), (effects.Count, effects.Offset18));
            time += i == 3 ? 49u : i == 5 ? 1u : 50u;       // the last but one millisecond, and the end
        }
        effects.Step();
        Assert.Equal((0, default(Vector3)), (effects.Count, effects.Offset18));

        effects.Add(4, 1f, 1f);
        Assert.Equal([0xFA], _client.Reports);
        Assert.Equal(0, effects.Count);
        _client.Reports.Clear();

        // A sum without end is none.
        effects.Add(EnbCameraEffects.Timed, float.PositiveInfinity, 1f);
        effects.Step();
        Assert.Equal((1, 0f, 0f), (effects.Count, effects.Offset18.X, effects.Offset18.Y));
        effects.Destroy();
    });

    /// <summary>A block for each effect while it runs, none after it, and nothing for the garbage collector.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void NothingStays() => _client.With(client =>
    {
        var ship = Ship(client);
        var effects = client.MainView1354!.Effects48;
        ship->Shake.Object.Property.State = 1;
        void Round()
        {
            Set(&ship->Shake.ForceX, 3f, 2);
            Set(&ship->Shake.Damage, 50f, 2);
            effects.Add(EnbCameraEffects.Warp, 1f, 0f);
            for (int i = 0; i < 70; i++)
            {
                Now(16);
                effects.Step();
                ship->Shake.ForceX.Property.State = ship->Shake.Damage.Property.State = 1;
            }
        }
        Round();
        uint used = EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        EnbAllocations.None(100, Round);
        Assert.Equal((0, used), (effects.Count, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks()));

        // With the view.
        effects.Add(EnbCameraEffects.Warp, 1f, 0f);
        Assert.Equal(used + 1, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        effects.Destroy();
        Assert.Equal(used, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        effects.Add(EnbCameraEffects.Warp, 1f, 0f);
    });
}
