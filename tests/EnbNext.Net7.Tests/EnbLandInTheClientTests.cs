using System.Numerics;
using EnbNext.Engine;
using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;
using Rig = EnbNext.Net7.Tests.EnbInstalledInterfaceRig;

namespace EnbNext.Net7.Tests;

/// <summary>The ported client draws the land of a planet; seen from the client's own start of a sector to its frame.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed unsafe class EnbLandInTheClientTests
{
    /// <summary>A client on that planet, the camera over the middle of its land and looking along it.</summary>
    internal static void OnAPlanet(Rig rig, int sector, Action<EnbSClient, EnbLandClass> body)
    {
        var client = EnbSClientSequenceTests.Start(rig, new EnbSClient());
        try
        {
            client.IsLoading = false;
            client.SetMode(1);
            (client.FogStart, client.FogEnd) = (2000f, 20000f);     // the server says it (0x42); without it all is fog
            client.EnterSector(458, sector);        // "Planet Skydome"; the server names one. Without a name it is 0x3FC on a land, a small thing that one does not see
            var view = client.MainView1354!;
            var land = view.Land!;
            Look(view, land, new(0.7f, 0.7f), 400f);
            view.Interface1DC!.Vt60();     // the sky comes to the camera, as in each step of the view
            for (int i = 0; i < 5; i++) client.UpdatePicture();     // the first three show nothing (Countdown)
            body(client, land);
        }
        finally { EnbSClientSequenceTests.End(client); }
    }

    internal static void Look(EnbMainView view, EnbLandClass land, Vector2 along, float above)
    {
        var field = land.HeightField!;
        // Over the hills near by, where the land is not lost in the fog.
        float highest = 0f, middle = field.HeightAt(0f, 0f);
        for (uint y = 0; y < (uint)field.Size; y += 16) for (uint x = 0; x < (uint)field.Size; x += 16) highest = MathF.Max(highest, field.SamplePoint(x, y).Z);
        var forward = Vector3.Normalize(new Vector3(along, -0.35f));
        var right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitZ));
        var up = Vector3.Cross(right, forward);
        // A camera looks along its -z.
        view.Camera!.SetTransform(new EnbMatrix3D
        {
            M11 = right.X, M12 = up.X, M13 = -forward.X, M14 = 0f,
            M21 = right.Y, M22 = up.Y, M23 = -forward.Y, M24 = 0f,
            M31 = right.Z, M32 = up.Z, M33 = -forward.Z, M34 = MathF.Min(highest, middle + 1500f) + above,
        });
    }

    private static int Polygons(EnbSClient client)
    {
        client.UpdatePicture();
        return EnbW3DAssetManager.Instance!.Dx8!.DrawnPolygons;
    }

    // What its parts draw, by its own numbers.
    private static int Expected(EnbLandClass land)
    {
        int all = 0;
        for (int i = 0; i < (int)land.PatchCount; i++)
        {
            var patch = land.Patches![i]!;
            if (patch.Visible) all += (int)land.StripIndexCounts[patch.Level];
        }

        return all;
    }

    [InstalledRetailFact(windowsOnly: true)]
    public void TheGroundTheSeaAndTheDecorationsAreInTheFrame()
    {
        bool sea = false, decorations = false;
        foreach (int sector in s_sectors)
        {
            EnbSClientSequenceTests.With(rig => OnAPlanet(rig, sector, (client, land) =>
            {
                int with = Polygons(client);
                land.SetHidden(true);
                int without = Polygons(client);
                land.SetHidden(false);
                Assert.Equal(with, Polygons(client));
                int ground = Expected(land);
                Assert.True(ground > 500, $"{sector}: {ground} of the ground");
                Assert.True(with - without >= ground, $"{sector}: {with} with the land, {without} without, {ground} of the ground alone");
                if (land.HasSea)
                {
                    sea = true;
                    Assert.True(with - without > ground + 2 * land.SeaPassCount * 40 * land.PatchGridWidth, $"{sector}: the sea is missing: {with} {without} {ground}");
                }

                if (!land.Field192 || !(land.Field190 || land.Field191)) return;
                land.Field192 = false;      // its switch for them
                int bare = Polygons(client);
                land.Field192 = true;
                Assert.True(with > bare, $"{sector}: {with} with the decorations, {bare} without");
                decorations = true;
            }));
        }

        Assert.True(sea && decorations, $"{sea} {decorations}");
    }

    // Of the eleven lands of the game: a sea alone, a sea with decorations of its own, decorations alone, neither.
    private static readonly int[] s_sectors = [1309, 1493, 2290, 2409];

    /// <summary>The land knows who draws it, because whoever loads it says so.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void TodaysClientDrawsNoSecondGround() => EnbSClientSequenceTests.With(rig => OnAPlanet(rig, 1493, (client, land) =>
    {
        int with = Polygons(client);
        Assert.Equal(true, land.DrawnByItsScene);
        land.DrawnByItsScene = false;
        int without = Polygons(client);
        land.SetHidden(true);
        Assert.Equal(Polygons(client), without);
        Assert.True(with > without);
        land.SetHidden(false);
        // Nobody said it: that is a fault, not a choice.
        land.DrawnByItsScene = null;
        var info = default(EnbRenderInfoClass);
        Assert.Throws<InvalidOperationException>(() => land.Render(ref info));
        land.DrawnByItsScene = true;
    }));

    /// <summary>Quiet frames over a land make nothing, and landings and launches leave nothing.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void AFrameMakesNothingAndAHundredLandingsLeaveNothing() => EnbSClientSequenceTests.With(rig => OnAPlanet(rig, 1493, (client, land) =>
    {
        for (int i = 0; i < 40; i++) client.UpdatePicture();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) client.UpdatePicture();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        (int, int, uint) Now() => (EnbMaterialBlocks.LiveOfThread, EnbManagedHandles.Live, EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks());
        (int, int, uint) held = default;
        for (int i = 0; i < 100; i++)
        {
            EnbSectorJoinData join = default;
            join.Sector = 1493;
            client.HandOff(&join, "a"u8, "b"u8, "c"u8, "d"u8);
            Assert.Null(client.MainView1354!.Land);
            client.UpdatePicture();
            if (i == 3) held = Now();
            else if (i > 3) Assert.Equal((i, held), (i, Now()));
            client.EnterSector(-1, 1493);
            Look(client.MainView1354!, client.MainView1354!.Land!, new(0.7f, 0.7f), 400f);
            client.UpdatePicture();
        }
    }));
}
