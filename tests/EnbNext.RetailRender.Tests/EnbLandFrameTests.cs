using System.Numerics;

namespace EnbNext.RetailRender.Tests;

/// <summary>The land's per-frame patch pass 0046B3C0 with the level spread 0046AA40 and the box test 00944E80.</summary>
public sealed class EnbLandFrameTests
{
    // A 4 x 4 patch grid without a device: the pass reads only the patch fields and the slots.
    private static EnbLandClass Land(int span, float scaleZ = 1f, ushort maxHeight = 0, bool wrapping = false)
    {
        var land = new EnbLandClass
        {
            HeightField = new EnbLandHeightField { Size = 64, ScaleX = 1f, ScaleY = 1f, ScaleZ = scaleZ, MaxHeight = maxHeight, Wrapping = wrapping },
            PatchSpan = span,
            PatchGridWidth = 4,
            PatchGridMask = 3,
            PatchGridHalf = 2,
            PatchCount = 16,
            Patches = new EnbLandPatch?[16],
            PatchSlots = new EnbLandPatchSlot[16],
        };
        for (int i = 0; i < 16; i++)
        {
            land.Patches[i] = new EnbLandPatch(land);
            land.PatchSlots[i] = new EnbLandPatchSlot();
        }
        return land;
    }

    private static EnbCameraClass Camera(float x, float y, float z)
    {
        var camera = new EnbCameraClass();
        camera.SetPosition(new Vector3(x, y, z));
        return camera;
    }

    private static EnbLandPatch P(EnbLandClass land, int i, int j) => land.Patches![4 * j + i]!;

    [Fact]
    public void LevelsFollowTheDistanceTableAndTheSpreadLowersAFarPatch()
    {
        // s = 8 * 1.0, half 4, inv 0.125; the camera at (4, 4, 0): cell (0, 0, 0). Patch (i, j) sits at ((i - 2) * 8,
        // (j - 2) * 8); its distance is |(2 - i, 2 - j)| * 8 against 8 << k (detail 0).
        var land = Land(8);
        P(land, 1, 2).MidHeight = 100f; // dz = -100: distance 100 -> level 4 before the spread.
        land.UpdatePatches(Camera(4f, 4f, 0f), 0);
        Assert.Equal((0, 0, 0u), (land.Field10C, land.Field110, land.Field114));
        Assert.False(land.Field136);
        Assert.Equal((-16f, -16f, 0f), (P(land, 0, 0).X, P(land, 0, 0).Y, P(land, 0, 0).Z));
        Assert.Equal((8f, 0f), (P(land, 3, 2).X, P(land, 3, 2).Y));
        var levels = Enumerable.Range(0, 16).Select(k => land.Patches![k]!.Level).ToArray();
        // Rows j = 0..3, i = 0..3: sqrt(512) = 22 -> 2, sqrt(320) = 17 -> 2, 16 -> 2, sqrt(128) = 11 -> 1, 8 -> 1, 0 -> 0;
        // (1, 2) is lowered from 4 to its neighbour (2, 2)'s 0 + 1.
        Assert.Equal(new[]
        {
            2, 2, 2, 2,
            2, 1, 1, 1,
            2, 1, 0, 1,
            2, 1, 1, 1,
        }, levels);
        Assert.All(land.Patches!, p => Assert.True(p!.Visited));
        // Edge bits: (1, 2): the right neighbour (2, 2) is lower -> 2. (0, 2): the left one wraps to (3, 2) (1) and the
        // right one (1, 2) is 1 -> 1 | 2. (2, 1): the one below, (2, 2), is lower -> 8. (2, 2) has level 0: none.
        Assert.Equal(2u, P(land, 1, 2).EdgeFlags);
        Assert.Equal(3u, P(land, 0, 2).EdgeFlags);
        Assert.Equal(8u, P(land, 2, 1).EdgeFlags);
        Assert.Equal(0u, P(land, 2, 2).EdgeFlags);
        // (0, 0) level 2: left (3, 0) 2, right (1, 0) 2, above (0, 3) 2, below (0, 1) 2: none.
        Assert.Equal(0u, P(land, 0, 0).EdgeFlags);
    }

    [Fact]
    public void TheSameCellKeepsTheLevelsUntilFlag136()
    {
        var land = Land(8);
        var camera = Camera(4f, 4f, 0f);
        land.UpdatePatches(camera, 0);
        P(land, 0, 0).Level = 3;
        camera.SetPosition(new Vector3(7.5f, 7.5f, 0f)); // still cell (0, 0, 0)
        land.UpdatePatches(camera, 0);
        Assert.Equal(3, P(land, 0, 0).Level);
        Assert.Equal(3u, land.PatchSlots![0].Field24);
        land.Field136 = true;
        land.UpdatePatches(camera, 0);
        Assert.Equal(2, P(land, 0, 0).Level);
    }

    [Fact]
    public void AWrappingFieldCentresTheGridOnTheCamerasCell()
    {
        // The camera in cell (5, -3) (__ftol truncates -3.125 to -3): a = ((i - 5) & 3) - 2 + 5, b = ((j + 3) & 3) - 2 - 3.
        var land = Land(8, wrapping: true);
        land.UpdatePatches(Camera(5 * 8 + 1, -3 * 8 - 1, 0f), 1);
        Assert.Equal((5, -3), (land.Field10C, land.Field110));
        Assert.Equal(6f * 8, P(land, 0, 0).X);   // (-5 & 3) = 3 -> 6
        Assert.Equal(-2f * 8, P(land, 0, 0).Y);  // (3 & 3) = 3 -> -2
        Assert.Equal(4f * 8, P(land, 2, 0).X);  // (-3 & 3) = 1 -> 4
    }

    [Fact]
    public void EachPatchBoxIsTestedAgainstTheFrustum()
    {
        // s = 64; the camera at (32, 32, 50) looks down -z; the boxes run z 0 .. 10 (MaxHeight 10 * ScaleZ 1).
        var land = Land(64, 1f, 10);
        var camera = Camera(32f, 32f, 50f);
        land.UpdatePatches(camera, 3);
        var seen = new HashSet<bool>();
        for (int k = 0; k < 16; k++)
        {
            var p = land.Patches![k]!;
            float mx = 64f + p.X, my = 64f + p.Y, mz = 10f + p.Z;
            var box = new EnbAABoxClass
            {
                Center = new Vector3((mx + p.X) * 0.5f, (my + p.Y) * 0.5f, (mz + p.Z) * 0.5f),
                Extent = new Vector3((mx - p.X) * 0.5f, (my - p.Y) * 0.5f, (mz - p.Z) * 0.5f),
            };
            bool visible = camera.Frustum.TestBox(box) != 1;
            Assert.Equal(visible, p.Visible);
            Assert.Equal(visible, land.PatchSlots![k].Field20);
            Assert.Equal((uint)p.Level, land.PatchSlots[k].Field24);
            seen.Add(visible);
        }
        // The patch under the camera, (2, 2): box centre (32, 32, 5), extent (32, 32, 5).
        Assert.True(P(land, 2, 2).Visible);
        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public void TheBoxTestIsOutsideOnlyForResultOne()
    {
        var camera = new EnbCameraClass();
        Assert.False(EnbLandClass.CullPatchBox(camera, new EnbAABoxClass { Center = new Vector3(0, 0, -10), Extent = Vector3.One }));
        Assert.True(EnbLandClass.CullPatchBox(camera, new EnbAABoxClass { Center = new Vector3(0, 0, 10), Extent = Vector3.One }));
    }
}
